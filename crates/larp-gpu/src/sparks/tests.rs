use windows::core::Interface;

use super::*;
use crate::glass::tests::{H, PITCH, W, at_buffer, at_texture, buffer_desc, committed, copy, image_desc, red, turn, upload, warp};

#[test]
fn settings() {
    for off in ["", "0", "-1", "nan", "x"] {
        assert_eq!(parse(off), None, "{off}");
    }
    assert_eq!(parse(" 1.5 "), Some(1.5));
    assert_eq!(parse("0.2"), Some(1.0));
}

/// A grey R11G11B10 of 2 to the power of `e`.
const fn grey(e: i32) -> u32 {
    let e = (e + 15) as u32;
    (e << 6) | ((e << 6) << 11) | ((e << 5) << 22)
}
const ROAD: u32 = grey(-6);
const LAMP: u32 = grey(6);
const NAN: u32 = 0x7ff;

fn play(first: &[u32]) -> Option<Vec<u32>> {
    let device = warp()?;
    let pass = make(&device).expect("the passes compile");
    let uav = D3D12_RESOURCE_STATE_UNORDERED_ACCESS;
    let (copy_to, copy_from) = (D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_COPY_SOURCE);
    // SAFETY: every object lives through the wait at the end.
    unsafe {
        let kind = D3D12_COMMAND_LIST_TYPE_DIRECT;
        let queue: ID3D12CommandQueue = device.CreateCommandQueue(&D3D12_COMMAND_QUEUE_DESC { Type: kind, ..Default::default() }).unwrap();
        let fence: ID3D12Fence = device.CreateFence(0, D3D12_FENCE_FLAG_NONE).unwrap();
        let allocator: ID3D12CommandAllocator = device.CreateCommandAllocator(kind).unwrap();
        let l: ID3D12GraphicsCommandList = device.CreateCommandList(0, kind, &allocator, None).unwrap();
        let image = committed(&device, D3D12_HEAP_TYPE_DEFAULT, &image_desc(), copy_to);
        let heap: ID3D12DescriptorHeap = device
            .CreateDescriptorHeap(&D3D12_DESCRIPTOR_HEAP_DESC {
                Type: D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV,
                NumDescriptors: 1,
                Flags: D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE,
                NodeMask: 0,
            })
            .unwrap();
        device.CreateUnorderedAccessView(&image, None, None, heap.GetCPUDescriptorHandleForHeapStart());
        let bytes = buffer_desc(W * H * 8, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS);
        let noted = Noted(committed(&device, D3D12_HEAP_TYPE_DEFAULT, &bytes, D3D12_RESOURCE_STATE_COMMON), (W * H) as u32);
        let from = upload(&device, first);
        let read = committed(&device, D3D12_HEAP_TYPE_READBACK, &buffer_desc(PITCH * H, D3D12_RESOURCE_FLAG_NONE), copy_to);
        copy(&l, at_texture(&image), at_buffer(&from), 0..W);
        turn(&l, &image, copy_to, uav);
        l.SetDescriptorHeaps(&[Some(heap.clone())]);
        let of = Image { view: heap.GetGPUDescriptorHandleForHeapStart(), size: [W as u32, H as u32] };
        record(&l, &pass, &of, &noted, 1.5);
        turn(&l, &image, uav, copy_from);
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
        Some(last)
    }
}

#[test]
fn lone_sparks_go_and_shapes_stay() {
    let row = PITCH / 4;
    let mut first = vec![ROAD; row * H];
    let sparks = [(5, 5), (20, 4), (0, 0), (W - 1, H - 1)];
    for (x, y) in sparks {
        first[y * row + x] = LAMP;
    }
    first[12 * row + 5] = NAN;
    // A small lamp, a thin line and a wide one, mirrored in a puddle.
    for (x, y) in [(30, 4), (31, 4), (30, 5), (31, 5)] {
        first[y * row + x] = LAMP;
    }
    for x in 12..34 {
        first[12 * row + x] = LAMP;
        first[18 * row + x] = LAMP;
        first[19 * row + x] = LAMP;
    }
    let Some(last) = play(&first) else {
        eprintln!("no software adapter: not run");
        return;
    };
    for y in 0..H {
        for x in 0..W {
            let (was, now) = (first[y * row + x], last[y * row + x]);
            if sparks.contains(&(x, y)) || was == NAN {
                // 64 over a road of 1/64.
                assert!(red(now) < 0.05, "{x},{y}: {} stays", red(now));
            } else if y == 12 && (x == 12 || x == 33) {
                // The end of a line one texel wide has two equals only: dimmed, not gone.
                assert!((1.0..64.0).contains(&red(now)), "{x},{y}: {}", red(now));
            } else {
                assert_eq!(was, now, "{x},{y} is no spark");
            }
        }
    }
}
