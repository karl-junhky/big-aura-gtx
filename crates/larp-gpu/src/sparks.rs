//! `LARP_REFLECT_SPARKS=<times>` (off by default): lone bright texels in the reflections of
//! opaque surfaces (asphalt, puddles, floors), bounded by what is around them.
//!
//! At night the screen-space march sends a few rays a texel off a rough road, and a rare one
//! meets a lamp many hundred times brighter than the rest. Without rays the old ambient
//! (`crate::ambient_rdna1`) bounded the whole image by the light around; under
//! `LARP_LIGHT_GRID=1` the miss program of opaque surfaces is left out
//! (`State::sky_miss_left_out`) and nothing did: the lamp's hits stayed as white and coloured
//! grain that the title's denoiser cannot smooth.
//!
//! Here, in place of that program, a texel brighter than `times` the third brightest of the 24
//! around it plus their mean is dimmed to that, keeping its colour. A reflection of two texels
//! by two or a line one texel wide has its equals near and stays, as does all the rest, bit
//! for bit (but for the very end of such a line: with two equals near it is as a pair of sparks). Two passes over a noted copy, so no texel depends on the order of the others.

use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Mutex, OnceLock};

use windows::Win32::Graphics::Direct3D12::*;
use windows::core::s;

use crate::glass::Image;
use crate::host::{HostList, host};

/// How many times the third brightest neighbour a texel may be.
pub(crate) fn times() -> Option<f32> {
    static SET: OnceLock<Option<f32>> = OnceLock::new();
    *SET.get_or_init(|| parse(&std::env::var("LARP_REFLECT_SPARKS").unwrap_or_default()))
}

fn parse(set: &str) -> Option<f32> {
    set.trim().parse::<f32>().ok().filter(|v| v.is_finite() && *v > 0.0).map(|v| v.clamp(1.0, 64.0))
}

const SOURCE: &str = r#"
#define RS "RootConstants(num32BitConstants=2, b0), DescriptorTable(UAV(u0)), UAV(u1)"
cbuffer Set : register(b0) { float times; uint texels; };
RWTexture2D<float4> reflected : register(u0);
RWStructuredBuffer<uint2> noted : register(u1);
static const float3 LUMA = float3(0.2126, 0.7152, 0.0722);
bool bad(float3 c) { return any(isnan(c)) || any(isinf(c)); }
float3 texel(uint at) {
    uint2 h = noted[at];
    return f16tof32(uint3(h.x, h.x >> 16, h.y));
}

[RootSignature(RS)]
[numthreads(8, 8, 1)]
void note(uint3 at : SV_DispatchThreadID) {
    uint w, h;
    reflected.GetDimensions(w, h);
    if (at.x >= w || at.y >= h || w * h > texels) return;
    float4 c = reflected[at.xy];
    noted[at.y * w + at.x] = uint2(f32tof16(c.r) | (f32tof16(c.g) << 16), f32tof16(c.b) | (f32tof16(c.a) << 16));
}

[RootSignature(RS)]
[numthreads(8, 8, 1)]
void calm(uint3 at : SV_DispatchThreadID) {
    uint w, h;
    reflected.GetDimensions(w, h);
    if (at.x >= w || at.y >= h || w * h > texels) return;
    float3 c = texel(at.y * w + at.x);
    bool broken = bad(c);
    float has = broken ? 0.0 : dot(c, LUMA);
    if (!broken && has <= 1e-4) return;
    float3 top = 0;
    float sum = 0, count = 0;
    for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) {
        int2 q = int2(at.xy) + int2(x, y);
        if ((x == 0 && y == 0) || any(q < 0) || q.x >= int(w) || q.y >= int(h)) continue;
        float3 n = texel(q.y * w + q.x);
        float l = bad(n) ? 0.0 : dot(n, LUMA);
        if (l > top.x) top = float3(l, top.xy);
        else if (l > top.y) top = float3(top.x, l, top.y);
        else if (l > top.z) top.z = l;
        sum += l;
        count += 1.0;
    }
    float most = top.z * times + sum / max(count, 1.0);
    if (broken) reflected[at.xy] = float4(most.xxx * 0.5, 0.0);
    else if (has > most) reflected[at.xy] = float4(c * (most / has), f16tof32(noted[at.y * w + at.x].y >> 16));
}
"#;

struct Pass {
    root: ID3D12RootSignature,
    note: ID3D12PipelineState,
    calm: ID3D12PipelineState,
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
    let (note, calm) = (pipeline(s!("note"))?, pipeline(s!("calm"))?);
    Ok(Pass { root: root.ok_or_else(windows::core::Error::empty)?, note, calm })
}

fn pass() -> Option<&'static Pass> {
    static PASS: OnceLock<Option<Pass>> = OnceLock::new();
    PASS.get_or_init(|| {
        make(&host()?.device)
            .inspect_err(|error| tracing::warn!(%error, "sparks in reflections stay (LARP_REFLECT_SPARKS)"))
            .ok()
    })
    .as_ref()
}

/// The noted texels' buffer, and how many it holds.
#[derive(Clone)]
struct Noted(ID3D12Resource, u32);
// SAFETY: D3D12 objects are free-threaded.
unsafe impl Send for Noted {}

/// One buffer, made anew only for a larger image (1.8 MB at 640x360).
fn noted(texels: u32) -> Option<Noted> {
    static MADE: Mutex<Option<Noted>> = Mutex::new(None);
    let mut made = MADE.lock().unwrap_or_else(|e| e.into_inner());
    if made.as_ref().is_none_or(|n| n.1 < texels) {
        *made = Some(Noted(host()?.uav_buffer(crate::hostmem::Pool::Bind, u64::from(texels) * 8)?, texels));
    }
    made.clone()
}

fn record(l: &ID3D12GraphicsCommandList, pass: &Pass, image: &Image, noted: &Noted, times: f32) {
    let barrier = [D3D12_RESOURCE_BARRIER { Type: D3D12_RESOURCE_BARRIER_TYPE_UAV, ..Default::default() }];
    let [x, y] = image.size.map(|n| n.div_ceil(8));
    let words = [times.to_bits(), noted.1];
    // SAFETY: an open list with the view's heap set, and live objects the caller keeps.
    unsafe {
        l.ResourceBarrier(&barrier);
        l.SetComputeRootSignature(&pass.root);
        l.SetComputeRoot32BitConstants(0, 2, words.as_ptr().cast(), 0);
        l.SetComputeRootDescriptorTable(1, image.view);
        l.SetComputeRootUnorderedAccessView(2, noted.0.GetGPUVirtualAddress());
        for pso in [&pass.note, &pass.calm] {
            l.SetPipelineState(pso);
            l.Dispatch(x, y, 1);
            l.ResourceBarrier(&barrier);
        }
    }
}

/// Calms `image`, which the list holds in the layout of an unordered access view. Replaces the
/// list's compute root signature and pipeline if it says so.
pub(crate) fn calm(list: &HostList, image: &Image) -> bool {
    let (Some(times), Some(pass)) = (times(), pass()) else { return false };
    let Some(noted) = image.size[0].checked_mul(image.size[1]).and_then(noted) else { return false };
    list.keep(&noted.0);
    record(&list.list, pass, image, &noted, times);
    said(times, image.size);
    true
}

/// A line every ten seconds, so a run shows that it ran.
fn said(times: f32, size: [u32; 2]) {
    static RAN: AtomicU64 = AtomicU64::new(0);
    static LAST: Mutex<Option<std::time::Instant>> = Mutex::new(None);
    RAN.fetch_add(1, Ordering::Relaxed);
    let mut last = LAST.lock().unwrap_or_else(|e| e.into_inner());
    if last.is_none_or(|t| t.elapsed().as_secs() >= 10) {
        *last = Some(std::time::Instant::now());
        tracing::info!(passes = RAN.swap(0, Ordering::Relaxed), times, ?size, "lone sparks in reflections calmed (LARP_REFLECT_SPARKS)");
    }
}

#[cfg(test)]
#[path = "sparks/tests.rs"]
mod tests;
