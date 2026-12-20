//! Card memory the CPU maps on a PC with no GPU upload heap (Windows 10,
//! no resizable BAR), through NVAPI (`LARP_CVV=1`, off by default).
//!
//! `NvAPI_D3D12_CreateHeap2` with `NV_D3D12_HEAP_FLAG_CPUVISIBLE_VIDMEM`
//! makes a custom write-combined heap whose pages are in the card's memory,
//! behind the 256 MiB aperture (BAR1) a card without resizable BAR has. A
//! buffer placed in it is read by shaders at the card's speed and written
//! by the CPU over the bus, as a `GPU_UPLOAD` buffer is: the lists' scratch
//! memory, the directory of title memory by address and the descriptor
//! tables are such buffers ([`crate::host::Host::card_mapped_buffer`]). Without it
//! every read of them crosses the bus. The function numbers and the heap
//! parameters are those of NVIDIA's `nvapi_interface.h`.
//!
//! The aperture is small and shared with the driver: a buffer is made only
//! while [`RESERVE`] bytes stay free by the driver's own count, and a
//! refusal leaves the caller its upload buffer in the PC's memory.

use std::ffi::c_void;
use std::sync::OnceLock;
use std::sync::atomic::{AtomicU64, Ordering};

use windows::Win32::Graphics::Direct3D12::*;
use windows::core::{GUID, Interface};

const QUERY_CPU_VISIBLE_VIDMEM: u32 = 0x2632_2BC3;
const CREATE_HEAP2: u32 = 0x924B_E9D6;
const HEAP_PARAMS_VERSION: u32 = 8 | (1 << 16);
const HEAP_FLAG_CPUVISIBLE_VIDMEM: u32 = 1;

/// Bytes of the aperture left to the driver and others by default.
const RESERVE: u64 = 24 << 20;

/// `NVAPI_D3D12_HEAP_PARAMS`.
#[repr(C)]
struct HeapParams {
    version: u32,
    flags: u32,
}

type QueryFn = unsafe extern "C" fn(*mut c_void, *mut u64, *mut u64) -> i32;
type CreateHeapFn =
    unsafe extern "C" fn(*mut c_void, *const D3D12_HEAP_DESC, *const HeapParams, *const GUID, *mut *mut c_void) -> i32;

struct Api {
    query: QueryFn,
    create: CreateHeapFn,
}

/// Keeps the heap alive with the buffer placed in it.
const HEAP_KEY: GUID = GUID::from_u128(0x4f781c83_9b0a_4d62_a3f1_28e96c0d5a12);

static MADE: [AtomicU64; 3] = [const { AtomicU64::new(0) }; 3];

pub(crate) fn enabled() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        std::env::var("LARP_CVV").is_ok_and(|v| matches!(v.trim().to_ascii_lowercase().as_str(), "1" | "on" | "true" | "yes"))
    })
}

fn api() -> Option<&'static Api> {
    static API: OnceLock<Option<Api>> = OnceLock::new();
    API.get_or_init(|| {
        if !enabled() {
            return None;
        }
        let query = match crate::reflex::interface() {
            Ok(query) => query,
            Err(e) => {
                tracing::warn!(error = %e, "card memory the CPU maps (LARP_CVV): NVAPI is not there");
                return None;
            }
        };
        // SAFETY: NVAPI's own table of functions, by number.
        let (q, c) = unsafe { (query(QUERY_CPU_VISIBLE_VIDMEM), query(CREATE_HEAP2)) };
        if q.is_null() || c.is_null() {
            tracing::warn!("card memory the CPU maps (LARP_CVV): this driver has no CPU-visible video memory functions");
            return None;
        }
        // SAFETY: the numbers are of functions of these signatures.
        Some(Api { query: unsafe { std::mem::transmute(q) }, create: unsafe { std::mem::transmute(c) } })
    })
    .as_ref()
}

/// A buffer of `size` bytes placed in a heap of CPU-visible video memory,
/// mapped, in the common state; `uav`: shaders may write it too. `None`
/// where off, where NVAPI has none, or where the aperture is used up.
pub(crate) fn buffer(device: &ID3D12Device, size: u64, uav: bool) -> Option<(ID3D12Resource, *mut u8)> {
    let api = api()?;
    let bytes = size.max(1).next_multiple_of(64 << 10);
    let (mut total, mut free) = (0u64, 0u64);
    // SAFETY: a live device and two words.
    let status = unsafe { (api.query)(device.as_raw(), &raw mut total, &raw mut free) };
    static SAID: std::sync::Once = std::sync::Once::new();
    SAID.call_once(|| {
        tracing::info!(status, total_mb = total >> 20, free_mb = free >> 20, "card memory the CPU maps (LARP_CVV): QueryCpuVisibleVidmem");
    });
    if status != 0 || total == 0 {
        MADE[2].fetch_add(1, Ordering::Relaxed);
        return None;
    }
    if free < bytes + RESERVE {
        MADE[2].fetch_add(1, Ordering::Relaxed);
        return None;
    }
    let desc = D3D12_HEAP_DESC {
        SizeInBytes: bytes,
        Properties: D3D12_HEAP_PROPERTIES {
            Type: D3D12_HEAP_TYPE_CUSTOM,
            CPUPageProperty: D3D12_CPU_PAGE_PROPERTY_WRITE_COMBINE,
            MemoryPoolPreference: D3D12_MEMORY_POOL_L0,
            ..Default::default()
        },
        Alignment: u64::from(D3D12_DEFAULT_RESOURCE_PLACEMENT_ALIGNMENT),
        Flags: D3D12_HEAP_FLAG_ALLOW_ONLY_BUFFERS,
    };
    let params = HeapParams { version: HEAP_PARAMS_VERSION, flags: HEAP_FLAG_CPUVISIBLE_VIDMEM };
    let mut raw: *mut c_void = std::ptr::null_mut();
    // SAFETY: a live device, a heap description and parameters of their layouts.
    let status = unsafe { (api.create)(device.as_raw(), &desc, &params, &ID3D12Heap::IID, &mut raw) };
    if status != 0 || raw.is_null() {
        MADE[2].fetch_add(1, Ordering::Relaxed);
        tracing::debug!(status, bytes, "card memory the CPU maps (LARP_CVV): no heap");
        return None;
    }
    // SAFETY: NVAPI returned a counted ID3D12Heap.
    let heap = unsafe { ID3D12Heap::from_raw(raw) };
    let resource = D3D12_RESOURCE_DESC {
        Dimension: D3D12_RESOURCE_DIMENSION_BUFFER,
        Width: size.max(1),
        Height: 1,
        DepthOrArraySize: 1,
        MipLevels: 1,
        SampleDesc: windows::Win32::Graphics::Dxgi::Common::DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
        Layout: D3D12_TEXTURE_LAYOUT_ROW_MAJOR,
        Flags: if uav { D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS } else { D3D12_RESOURCE_FLAG_NONE },
        ..Default::default()
    };
    let mut buffer: Option<ID3D12Resource> = None;
    let mut data = std::ptr::null_mut();
    // SAFETY: a buffer placed at the start of a heap of its size, then mapped.
    let made = unsafe {
        device
            .CreatePlacedResource(&heap, 0, &resource, D3D12_RESOURCE_STATE_COMMON, None, &mut buffer)
            .and_then(|()| {
                let b = buffer.as_ref().ok_or_else(windows::core::Error::empty)?;
                b.SetPrivateDataInterface(&HEAP_KEY, &heap)?;
                b.Map(0, None, Some(&mut data))
            })
    };
    match made {
        Ok(()) if !data.is_null() => {
            MADE[0].fetch_add(1, Ordering::Relaxed);
            MADE[1].fetch_add(bytes, Ordering::Relaxed);
            Some((buffer?, data.cast()))
        }
        other => {
            MADE[2].fetch_add(1, Ordering::Relaxed);
            tracing::debug!(error = ?other.err(), bytes, "card memory the CPU maps (LARP_CVV): no buffer in the heap");
            None
        }
    }
}

/// The frame line's part for CPU-visible video memory, if on.
pub(crate) fn line() {
    if !enabled() {
        return;
    }
    tracing::info!(
        "CPU-visible card memory (LARP_CVV): {} buffers made, {} MB; {} refused",
        MADE[0].load(Ordering::Relaxed),
        MADE[1].load(Ordering::Relaxed) >> 20,
        MADE[2].load(Ordering::Relaxed),
    );
}
