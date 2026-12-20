use std::mem::ManuallyDrop;

use windows::Win32::Graphics::Dxgi::Common::{DXGI_FORMAT_R11G11B10_FLOAT, DXGI_SAMPLE_DESC};
use windows::core::Interface;

use super::*;

#[test]
fn settings() {
    for off in ["", "0", "-1", "nan", "x"] {
        assert_eq!(parse(off), None, "{off}");
    }
    assert_eq!(parse(" 0.6 "), Some(0.6));
    assert_eq!(parse("99"), Some(8.0));
}

/// The software adapter, so the test asks nothing of the card.
pub(crate) fn warp() -> Option<ID3D12Device> {
    use windows::Win32::Graphics::Direct3D::D3D_FEATURE_LEVEL_11_0;
    use windows::Win32::Graphics::Dxgi::{CreateDXGIFactory1, IDXGIAdapter, IDXGIFactory4};
    let mut device = None;
    // SAFETY: plain creations.
    unsafe {
        let adapter: IDXGIAdapter = CreateDXGIFactory1::<IDXGIFactory4>().ok()?.EnumWarpAdapter().ok()?;
        D3D12CreateDevice(&adapter, D3D_FEATURE_LEVEL_11_0, &mut device).ok()?;
    }
    device
}

pub(crate) const W: usize = 40;
pub(crate) const H: usize = 24;
pub(crate) const PITCH: usize = 256;
/// The columns the miss program writes.
const GLASS: std::ops::Range<usize> = 8..24;
const SKY: u32 = (18 << 6) | ((18 << 6) << 11) | ((18 << 5) << 22);

pub(crate) fn committed(device: &ID3D12Device, kind: D3D12_HEAP_TYPE, desc: &D3D12_RESOURCE_DESC, state: D3D12_RESOURCE_STATES) -> ID3D12Resource {
    let mut made = None;
    let heap = D3D12_HEAP_PROPERTIES { Type: kind, ..Default::default() };
    // SAFETY: a plain creation.
    unsafe { device.CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, desc, state, None, &mut made) }.unwrap();
    made.unwrap()
}

pub(crate) fn buffer_desc(bytes: usize, flags: D3D12_RESOURCE_FLAGS) -> D3D12_RESOURCE_DESC {
    D3D12_RESOURCE_DESC {
        Dimension: D3D12_RESOURCE_DIMENSION_BUFFER,
        Width: bytes as u64,
        Height: 1,
        DepthOrArraySize: 1,
        MipLevels: 1,
        SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
        Layout: D3D12_TEXTURE_LAYOUT_ROW_MAJOR,
        Flags: flags,
        ..Default::default()
    }
}

pub(crate) fn image_desc() -> D3D12_RESOURCE_DESC {
    D3D12_RESOURCE_DESC {
        Dimension: D3D12_RESOURCE_DIMENSION_TEXTURE2D,
        Width: W as u64,
        Height: H as u32,
        DepthOrArraySize: 1,
        MipLevels: 1,
        Format: DXGI_FORMAT_R11G11B10_FLOAT,
        SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
        Flags: D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS,
        ..Default::default()
    }
}

pub(crate) fn upload<T: Copy>(device: &ID3D12Device, data: &[T]) -> ID3D12Resource {
    let bytes = std::mem::size_of_val(data);
    let made = committed(device, D3D12_HEAP_TYPE_UPLOAD, &buffer_desc(bytes, D3D12_RESOURCE_FLAG_NONE), D3D12_RESOURCE_STATE_GENERIC_READ);
    let mut to = std::ptr::null_mut();
    // SAFETY: the mapping holds `bytes`.
    unsafe {
        made.Map(0, None, Some(&mut to)).unwrap();
        std::ptr::copy_nonoverlapping(data.as_ptr().cast::<u8>(), to.cast::<u8>(), bytes);
        made.Unmap(0, None);
    }
    made
}

pub(crate) fn turn(l: &ID3D12GraphicsCommandList, r: &ID3D12Resource, from: D3D12_RESOURCE_STATES, to: D3D12_RESOURCE_STATES) {
    let mut barrier = D3D12_RESOURCE_BARRIER {
        Type: D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        Anonymous: D3D12_RESOURCE_BARRIER_0 {
            Transition: ManuallyDrop::new(D3D12_RESOURCE_TRANSITION_BARRIER {
                pResource: ManuallyDrop::new(Some(r.clone())),
                Subresource: D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
                StateBefore: from,
                StateAfter: to,
            }),
        },
        ..Default::default()
    };
    // SAFETY: an open list and a live resource; the reference is given back once.
    unsafe {
        l.ResourceBarrier(std::slice::from_ref(&barrier));
        let held = &mut *barrier.Anonymous.Transition;
        ManuallyDrop::drop(&mut held.pResource);
    }
}

pub(crate) fn at_buffer(r: &ID3D12Resource) -> D3D12_TEXTURE_COPY_LOCATION {
    D3D12_TEXTURE_COPY_LOCATION {
        pResource: ManuallyDrop::new(Some(r.clone())),
        Type: D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT,
        Anonymous: D3D12_TEXTURE_COPY_LOCATION_0 {
            PlacedFootprint: D3D12_PLACED_SUBRESOURCE_FOOTPRINT {
                Offset: 0,
                Footprint: D3D12_SUBRESOURCE_FOOTPRINT {
                    Format: DXGI_FORMAT_R11G11B10_FLOAT,
                    Width: W as u32,
                    Height: H as u32,
                    Depth: 1,
                    RowPitch: PITCH as u32,
                },
            },
        },
    }
}

pub(crate) fn at_texture(r: &ID3D12Resource) -> D3D12_TEXTURE_COPY_LOCATION {
    D3D12_TEXTURE_COPY_LOCATION {
        pResource: ManuallyDrop::new(Some(r.clone())),
        Type: D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX,
        Anonymous: D3D12_TEXTURE_COPY_LOCATION_0 { SubresourceIndex: 0 },
    }
}

pub(crate) fn copy(l: &ID3D12GraphicsCommandList, to: D3D12_TEXTURE_COPY_LOCATION, from: D3D12_TEXTURE_COPY_LOCATION, columns: std::ops::Range<usize>) {
    let cut = D3D12_BOX { left: columns.start as u32, top: 0, front: 0, right: columns.end as u32, bottom: H as u32, back: 1 };
    // SAFETY: an open list, live resources in copy states.
    unsafe {
        l.CopyTextureRegion(&to, columns.start as u32, 0, 0, &from, Some(&cut));
        drop(ManuallyDrop::into_inner(to.pResource));
        drop(ManuallyDrop::into_inner(from.pResource));
    }
}

/// Noise as the march leaves it: any finite R11G11B10, the sky's very value among them.
fn noise() -> Vec<u32> {
    let mut seed = 0x1234_5678u32;
    (0..PITCH / 4 * H)
        .map(|i| {
            seed = seed.wrapping_mul(1_664_525).wrapping_add(1_013_904_223);
            let bits = seed ^ (seed >> 13);
            // Exponents under 31: no infinity or NaN.
            let (r, g, b) = (bits & 0x7bf, (bits >> 11) & 0x7bf, (bits >> 22) & 0x3df);
            if i % 17 == 0 { SKY } else { r | (g << 11) | (b << 22) }
        })
        .collect()
}

/// The image after `frames` frames in which the miss program writes the sky into [`GLASS`] of
/// an image kept from frame to frame, with light 0.1 all around.
fn play(open: f32, frames: usize) -> Option<(Vec<u32>, Vec<u32>)> {
    let device = warp()?;
    let pass = make(&device).expect("the passes compile");
    let uav = D3D12_RESOURCE_STATE_UNORDERED_ACCESS;
    let (copy_to, copy_from) = (D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_COPY_SOURCE);
    let storage = D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS;
    let first = noise();
    let light = [0.1f32, 0.1, 0.1, 1.0];
    let mut points = vec![light.map(|_| 0.1f32); 160 * 90 * 3];
    points.push([1.0, 0.0, 0.0, 0.0]);
    let cells = vec![light; 64 * 36 + 1];
    // SAFETY: every object lives through the wait at the end.
    unsafe {
        let kind = D3D12_COMMAND_LIST_TYPE_DIRECT;
        let queue: ID3D12CommandQueue = device.CreateCommandQueue(&D3D12_COMMAND_QUEUE_DESC { Type: kind, ..Default::default() }).unwrap();
        let fence: ID3D12Fence = device.CreateFence(0, D3D12_FENCE_FLAG_NONE).unwrap();
        let allocator: ID3D12CommandAllocator = device.CreateCommandAllocator(kind).unwrap();
        let l: ID3D12GraphicsCommandList = device.CreateCommandList(0, kind, &allocator, None).unwrap();
        let image = committed(
            &device,
            D3D12_HEAP_TYPE_DEFAULT,
            &image_desc(),
            copy_to,
        );
        let heap: ID3D12DescriptorHeap = device
            .CreateDescriptorHeap(&D3D12_DESCRIPTOR_HEAP_DESC {
                Type: D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV,
                NumDescriptors: 1,
                Flags: D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE,
                NodeMask: 0,
            })
            .unwrap();
        device.CreateUnorderedAccessView(&image, None, None, heap.GetCPUDescriptorHandleForHeapStart());
        let made = |bytes| committed(&device, D3D12_HEAP_TYPE_DEFAULT, &buffer_desc(bytes, storage), D3D12_RESOURCE_STATE_COMMON);
        let mut held = Vec::new();
        let mut filled = |data: &[[f32; 4]]| {
            let (from, to) = (upload(&device, data), made(std::mem::size_of_val(data)));
            l.CopyResource(&to, &from);
            turn(&l, &to, copy_to, uav);
            held.push(from);
            to
        };
        let (cells, points) = (filled(&cells), filled(&points));
        let texels = (W * H) as u32;
        let to = Before {
            image: Image { view: heap.GetGPUDescriptorHandleForHeapStart(), size: [W as u32, H as u32] },
            noted: Noted(made((HEAD as usize + W * H) * 8), texels),
        };
        let (noisy, sky) = (upload(&device, &first), upload(&device, &vec![SKY; PITCH / 4 * H]));
        let read = committed(&device, D3D12_HEAP_TYPE_READBACK, &buffer_desc(PITCH * H, D3D12_RESOURCE_FLAG_NONE), copy_to);
        copy(&l, at_texture(&image), at_buffer(&noisy), 0..W);
        l.SetDescriptorHeaps(&[Some(heap.clone())]);
        for _ in 0..frames {
            turn(&l, &image, copy_to, uav);
            uav_barrier(&l);
            set(&l, &pass, &to, [&cells, &points], 0.6, open);
            run(&l, &pass.note, groups(&to.image));
            run(&l, &pass.settle, [1, 1]);
            uav_barrier(&l);
            turn(&l, &image, uav, copy_to);
            copy(&l, at_texture(&image), at_buffer(&sky), GLASS);
            turn(&l, &image, copy_to, uav);
            set(&l, &pass, &to, [&cells, &points], 0.6, 0.0);
            run(&l, &pass.shade, groups(&to.image));
            uav_barrier(&l);
            turn(&l, &image, uav, copy_to);
        }
        turn(&l, &image, copy_to, copy_from);
        copy(&l, at_buffer(&read), at_texture(&image), 0..W);
        l.Close().unwrap();
        queue.ExecuteCommandLists(&[Some(l.cast().unwrap())]);
        queue.Signal(&fence, 1).unwrap();
        fence.SetEventOnCompletion(1, Default::default()).unwrap();
        assert_eq!(fence.GetCompletedValue(), 1, "{:?}", device.GetDeviceRemovedReason());
        let mut at = std::ptr::null_mut();
        read.Map(0, None, Some(&mut at)).unwrap();
        let last = std::slice::from_raw_parts(at.cast::<u32>(), PITCH / 4 * H).to_vec();
        read.Unmap(0, None);
        Some((first, last))
    }
}

/// Red of an R11G11B10.
pub(crate) fn red(texel: u32) -> f32 {
    let (exponent, mantissa) = ((texel >> 6) & 31, texel & 63);
    (1.0 + mantissa as f32 / 64.0) * 2f32.powi(exponent as i32 - 15)
}

#[test]
fn only_glass_changes_and_it_stays_dimmed() {
    assert_eq!(red(SKY), 8.0);
    // (How far outdoors, the light expected: a tenth of the sky in a street; in a room
    // 0.06 * (1 + 0.35 * ln(8 / 0.06)).)
    for (open, expected) in [(1.0, 0.8), (0.0, 0.1627)] {
        for frames in [1, 2, 5] {
            let Some((first, last)) = play(open, frames) else {
                eprintln!("no software adapter: not run");
                return;
            };
            for y in 0..H {
                for x in 0..W {
                    let (was, now) = (first[y * PITCH / 4 + x], last[y * PITCH / 4 + x]);
                    if !GLASS.contains(&x) {
                        assert_eq!(was, now, "{x},{y} is not glass");
                    } else if was != SKY {
                        let found = red(now) / (expected * 0.97);
                        assert!((0.95..1.05).contains(&found), "{x},{y}: {} for {expected}", red(now));
                    }
                }
            }
        }
    }
}
