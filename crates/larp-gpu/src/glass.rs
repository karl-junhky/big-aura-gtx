//! `LARP_GLASS_SHADE=<share>` (off by default, needs `LARP_LIGHT_GRID=1`): the sky in the
//! glass of cars and windows, dimmed where the surroundings are darker than the sky.
//!
//! Without rays the reflections' miss program ([`crate::ambient::Role::Miss`]) gives each ray
//! of glass the sky's light, so glass in the shade or under a roof shines white. The image it
//! writes holds the reflections of every other surface too (what the screen-space march found
//! for concrete, roads, paint), noisy, for the title's denoiser. An earlier try bounded that
//! whole image and was rejected in play.
//!
//! So here only texels the miss program itself has just written are touched: the image is
//! noted right before the program ([`before`]) and a texel that still holds what was noted is
//! left alone, bit for bit ([`after`]).

use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Mutex, OnceLock};

use windows::Win32::Graphics::Direct3D12::*;
use windows::core::s;

use crate::host::{HostList, host};

/// The share of the light around that glass may reflect of the sky.
pub(crate) fn share() -> Option<f32> {
    static SET: OnceLock<Option<f32>> = OnceLock::new();
    *SET.get_or_init(|| parse(&std::env::var("LARP_GLASS_SHADE").unwrap_or_default()))
}

fn parse(set: &str) -> Option<f32> {
    set.trim().parse::<f32>().ok().filter(|v| v.is_finite() && *v > 0.0).map(|v| v.min(8.0))
}

/// `cells` and `points` are those of [`crate::ambient`] (their places in its source).
const SOURCE: &str = r#"
#define RS "RootConstants(num32BitConstants=4, b0), DescriptorTable(UAV(u0)), UAV(u1), UAV(u2), UAV(u3)"
#define CELLS (64 * 36)
#define PX 160
#define PY 90
#define POINTS_READY (PX * PY * 3)
#define HEAD 3
cbuffer Set : register(b0) { float share; float air; uint texels; uint unused; };
RWTexture2D<float4> reflected : register(u0);
RWStructuredBuffer<float4> cells : register(u1);
RWStructuredBuffer<float4> points : register(u2);
// Three elements of state (the light most of the view has, how far outdoors it is, whether
// they were made), then each texel's halves.
RWStructuredBuffer<uint2> noted : register(u3);
static const float3 LUMA = float3(0.2126, 0.7152, 0.0722);
// Exact for R11G11B10_FLOAT and R16G16B16A16_FLOAT.
uint2 halves(float4 c) {
    return uint2(f32tof16(c.r) | (f32tof16(c.g) << 16), f32tof16(c.b) | (f32tof16(c.a) << 16));
}
bool bad(float3 c) { return any(isnan(c)) || any(isinf(c)); }

[RootSignature(RS)]
[numthreads(8, 8, 1)]
void note(uint3 at : SV_DispatchThreadID) {
    uint w, h;
    reflected.GetDimensions(w, h);
    if (at.x >= w || at.y >= h || w * h > texels) return;
    noted[HEAD + at.y * w + at.x] = halves(reflected[at.xy]);
}

// A geometric mean: a bright door that fills a quarter of a dim room's view about doubles it,
// where it makes the plain mean many times more.
[RootSignature(RS)]
[numthreads(1, 1, 1)]
void settle() {
    if (cells[CELLS].a == 0.0) return;
    float logs = 0, lit = 0;
    float3 tint = 0;
    for (uint i = 0; i < CELLS; i++) {
        float3 c = cells[i].rgb;
        float luma = dot(c, LUMA);
        if (bad(c) || !(luma > 0.0)) continue;
        logs += log(max(luma, 1e-5));
        tint += c / luma;
        lit += 1.0;
    }
    if (lit == 0.0) return;
    float4 now = float4(exp(logs / lit) * tint / lit, saturate(air));
    if (noted[2].y == 1) {
        float4 was = float4(asfloat(noted[0]), asfloat(noted[1]));
        now = lerp(was, now, 0.06);
    }
    noted[0] = asuint(now.xy);
    noted[1] = asuint(now.zw);
    noted[2] = uint2(0, 1);
}

[RootSignature(RS)]
[numthreads(8, 8, 1)]
void shade(uint3 at : SV_DispatchThreadID) {
    uint w, h;
    reflected.GetDimensions(w, h);
    if (at.x >= w || at.y >= h || w * h > texels) return;
    float4 c = reflected[at.xy];
    // Not written by the miss program: not glass that saw the sky.
    if (all(halves(c) == noted[HEAD + at.y * w + at.x])) return;
    float4 room = cells[CELLS];
    if (room.a == 0.0 || noted[2].y != 1 || bad(c.rgb)) return;
    float4 state = float4(asfloat(noted[0]), asfloat(noted[1]));
    float3 around = room.rgb;
    if (points[POINTS_READY].x > 0.0) {
        float2 g = (float2(at.xy) + 0.5) / float2(w, h) * float2(PX, PY) - 0.5;
        int2 g0 = int2(floor(g));
        float2 f = g - float2(g0);
        around = 0;
        for (int k = 0; k < 4; k++) {
            int2 q = clamp(g0 + int2(k & 1, k >> 1), int2(0, 0), int2(PX, PY) - 1);
            float2 b = float2(k & 1 ? f.x : 1 - f.x, k >> 1 ? f.y : 1 - f.y);
            uint at0 = (q.y * PX + q.x) * 3;
            around += b.x * b.y * float3(points[at0].w, points[at0 + 1].w, points[at0 + 2].w);
        }
        around = lerp(around, room.rgb, 0.2);
    }
    if (bad(around)) return;
    around = max(around, 0.0);
    float open = saturate(state.w);
    // Of two lights in a room the lesser: a lamp close to the glass, or a dark corner.
    float3 inside = dot(state.rgb, LUMA) < dot(around, LUMA) ? state.rgb : around;
    around = lerp(inside, around, open);
    float3 was = max(c.rgb, 0.0);
    float has = dot(was, LUMA);
    if (has <= 1e-6) return;
    // Above the bound it still rises slowly, so the sky's gradient in a window stays.
    float cap = max(dot(around, LUMA) * share, 1e-6);
    float kept = has <= cap ? has : cap * (1.0 + 0.35 * log(has / cap));
    // In a street some of the sky is always seen.
    kept = max(min(kept, has), 0.1 * open * has);
    // Indoors the sky is hidden: the colour of what is around.
    float hidden = 0.8 * (1.0 - open) * saturate(1.0 - kept / has);
    float3 tint = around / max(dot(around, LUMA), 1e-6);
    float3 now = lerp(was * (kept / has), tint * kept, hidden);
    // A little less always: were the image kept from frame to frame, the sky written again
    // next frame must differ from what is left here.
    reflected[at.xy] = float4(now * 0.97, c.a);
}
"#;

const HEAD: u64 = 3;

struct Pass {
    root: ID3D12RootSignature,
    note: ID3D12PipelineState,
    settle: ID3D12PipelineState,
    shade: ID3D12PipelineState,
}
// SAFETY: D3D12 objects are free-threaded.
unsafe impl Send for Pass {}
// SAFETY: as above.
unsafe impl Sync for Pass {}

fn make(device: &ID3D12Device) -> windows::core::Result<Pass> {
    let mut root: Option<ID3D12RootSignature> = None;
    let mut pipeline = |entry| -> windows::core::Result<ID3D12PipelineState> {
        let code = crate::host::compile(SOURCE, entry, s!("cs_5_1"))?;
        // SAFETY: the root signature is inside the shader; the code lives through creation.
        unsafe {
            if root.is_none() {
                root = Some(device.CreateRootSignature(0, &code)?);
            }
            device.CreateComputePipelineState(&D3D12_COMPUTE_PIPELINE_STATE_DESC {
                pRootSignature: std::mem::transmute_copy(&root),
                CS: D3D12_SHADER_BYTECODE { pShaderBytecode: code.as_ptr().cast(), BytecodeLength: code.len() },
                ..Default::default()
            })
        }
    };
    let (note, settle, shade) = (pipeline(s!("note"))?, pipeline(s!("settle"))?, pipeline(s!("shade"))?);
    Ok(Pass { root: root.ok_or_else(windows::core::Error::empty)?, note, settle, shade })
}

fn pass() -> Option<&'static Pass> {
    static PASS: OnceLock<Option<Pass>> = OnceLock::new();
    PASS.get_or_init(|| {
        make(&host()?.device)
            .inspect_err(|error| tracing::warn!(%error, "the sky in glass stays as it is (LARP_GLASS_SHADE)"))
            .ok()
    })
    .as_ref()
}

/// The noted texels' buffer, and how many it holds.
#[derive(Clone)]
struct Noted(ID3D12Resource, u32);
// SAFETY: D3D12 objects are free-threaded.
unsafe impl Send for Noted {}

/// One buffer, made anew only for a larger image (1.9 MB at 1281x721).
fn noted(texels: u32) -> Option<Noted> {
    static MADE: Mutex<Option<Noted>> = Mutex::new(None);
    let mut made = MADE.lock().unwrap_or_else(|e| e.into_inner());
    if made.as_ref().is_none_or(|n| n.1 < texels) {
        let buffer = host()?.uav_buffer(crate::hostmem::Pool::Bind, (HEAD + u64::from(texels)) * 8)?;
        *made = Some(Noted(buffer, texels));
    }
    made.clone()
}

/// The rays' image of a dispatch: its view in the heap `list` has set, and its size.
#[derive(Clone, Copy)]
pub(crate) struct Image {
    pub(crate) view: D3D12_GPU_DESCRIPTOR_HANDLE,
    pub(crate) size: [u32; 2],
}

/// What [`before`] noted, for [`after`].
pub(crate) struct Before {
    image: Image,
    noted: Noted,
}

fn uav_barrier(l: &ID3D12GraphicsCommandList) {
    let barrier = D3D12_RESOURCE_BARRIER { Type: D3D12_RESOURCE_BARRIER_TYPE_UAV, ..Default::default() };
    // SAFETY: an open list; the barrier names no resource.
    unsafe { l.ResourceBarrier(&[barrier]) };
}

/// Sets the passes' root arguments. The caller's list has the heap of `view` set.
fn set(l: &ID3D12GraphicsCommandList, pass: &Pass, to: &Before, buffers: [&ID3D12Resource; 2], share: f32, open: f32) {
    let words = [share.to_bits(), open.to_bits(), to.noted.1, 0];
    // SAFETY: an open list and live objects the caller keeps.
    unsafe {
        l.SetComputeRootSignature(&pass.root);
        l.SetComputeRoot32BitConstants(0, 4, words.as_ptr().cast(), 0);
        l.SetComputeRootDescriptorTable(1, to.image.view);
        l.SetComputeRootUnorderedAccessView(2, buffers[0].GetGPUVirtualAddress());
        l.SetComputeRootUnorderedAccessView(3, buffers[1].GetGPUVirtualAddress());
        l.SetComputeRootUnorderedAccessView(4, to.noted.0.GetGPUVirtualAddress());
    }
}

fn run(l: &ID3D12GraphicsCommandList, pso: &ID3D12PipelineState, [x, y]: [u32; 2]) {
    // SAFETY: an open list with the passes' root arguments set.
    unsafe {
        l.SetPipelineState(pso);
        l.Dispatch(x, y, 1);
    }
}

fn groups(image: &Image) -> [u32; 2] {
    image.size.map(|n| n.div_ceil(8))
}

/// Right before the miss program runs on `image`, with everything bound for it (so the image
/// is in the layout of an unordered access view): notes the image. Replaces the list's compute
/// root signature and pipeline if it gives something.
pub(crate) fn before(list: &HostList, image: Image) -> Option<Before> {
    let share = share()?;
    let (cells, points, ..) = crate::ambient::around()?;
    let pass = pass()?;
    let to = Before { image, noted: noted(image.size[0].checked_mul(image.size[1])?)? };
    for kept in [cells, points, &to.noted.0] {
        list.keep(kept);
    }
    let open = crate::rtproxy::outdoors().unwrap_or(1.0);
    let l = &list.list;
    uav_barrier(l);
    set(l, pass, &to, [cells, points], share, open);
    run(l, &pass.note, groups(&image));
    run(l, &pass.settle, [1, 1]);
    uav_barrier(l);
    said(open, image.size);
    Some(to)
}

/// Right after it, in the same list: dims the texels it wrote. Replaces the list's compute
/// root signature and pipeline.
pub(crate) fn after(list: &HostList, to: &Before) {
    let (Some(share), Some((cells, points, ..)), Some(pass)) = (share(), crate::ambient::around(), pass()) else { return };
    let l = &list.list;
    uav_barrier(l);
    set(l, pass, to, [cells, points], share, 0.0);
    run(l, &pass.shade, groups(&to.image));
    uav_barrier(l);
}

/// A line every ten seconds, so a run shows that it ran.
fn said(open: f32, size: [u32; 2]) {
    static RAN: AtomicU64 = AtomicU64::new(0);
    static LAST: Mutex<Option<std::time::Instant>> = Mutex::new(None);
    RAN.fetch_add(1, Ordering::Relaxed);
    let mut last = LAST.lock().unwrap_or_else(|e| e.into_inner());
    if last.is_none_or(|t| t.elapsed().as_secs() >= 10) {
        *last = Some(std::time::Instant::now());
        tracing::info!(passes = RAN.swap(0, Ordering::Relaxed), open, ?size, "the sky in glass only, dimmed in the shade (LARP_GLASS_SHADE)");
    }
}

#[cfg(test)]
#[path = "glass/tests.rs"]
pub(crate) mod tests;
