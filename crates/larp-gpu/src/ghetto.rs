//! "Ghetto redux" cuts (`LARP_GHETTO`, off by default): drop whole passes before any work is
//! recorded, so the CPU and the GPU both save. Nothing here runs unless `LARP_GHETTO=1`.
//!
//! * `LARP_GHETTO_FILE=<path>`: a list of shader hashes (any stage of a pipeline), one per line,
//!   `<16 hex digits> [category]`, `#` starts a comment. Read once; it is data, so the list can
//!   change without a rebuild. A pipeline with a listed shader is not drawn / dispatched.
//! * `LARP_GHETTO_SKIP=<hash[:category],...>`: the same, inline.
//! * `LARP_GHETTO_SHADOWS=1`: every draw into a depth-only target with a square viewport (the
//!   sun's cascades and lamp shadow maps; the main depth prepass is never square) is dropped.
//!   The title still clears the maps, so everything is lit.
//! * `LARP_GHETTO_TINY=N`: depth-only draws with fewer than N vertices/indices are dropped.
//!
//! Counts per category are logged every frame line (`ghetto: ...`).

use std::collections::HashMap;
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::OnceLock;

pub(crate) const SHADOWS: usize = 0;
pub(crate) const TINY: usize = 1;
/// Categories 2.. are those the list names (`hash`, no name: "listed").
const FIXED: usize = 2;

struct Config {
    on: bool,
    shadows: bool,
    tiny: u32,
    by_hash: HashMap<String, usize>,
    names: Vec<String>,
}

const MAX_CATS: usize = 64;
static COUNTS: [AtomicU64; MAX_CATS] = [const { AtomicU64::new(0) }; MAX_CATS];

/// Parses list lines (file text or inline, separated by newlines or commas) into hash -> category index.
fn parse(text: &str) -> (HashMap<String, usize>, Vec<String>) {
    let mut names = vec!["shadow".to_string(), "tiny".to_string()];
    let mut map = HashMap::new();
    for raw in text.lines().flat_map(|l| l.split(',')) {
        let line = raw.split('#').next().unwrap_or("").trim();
        let mut it = line.split(|c: char| c.is_whitespace() || c == ':').filter(|s| !s.is_empty());
        let Some(hash) = it.next() else { continue };
        if hash.len() != 16 || !hash.bytes().all(|b| b.is_ascii_hexdigit()) {
            continue;
        }
        let cat = it.next().unwrap_or("listed").to_ascii_lowercase();
        let idx = match names.iter().position(|n| *n == cat) {
            Some(i) => i,
            None if names.len() < MAX_CATS => {
                names.push(cat);
                names.len() - 1
            }
            None => FIXED,
        };
        map.insert(hash.to_ascii_lowercase(), idx);
    }
    (map, names)
}

fn config() -> &'static Config {
    static C: OnceLock<Config> = OnceLock::new();
    C.get_or_init(|| {
        let flag = |k: &str| std::env::var(k).is_ok_and(|v| v.trim() == "1");
        let on = flag("LARP_GHETTO");
        if !on {
            return Config { on, shadows: false, tiny: 0, by_hash: HashMap::new(), names: Vec::new() };
        }
        let mut text = std::env::var("LARP_GHETTO_SKIP").unwrap_or_default();
        if let Ok(path) = std::env::var("LARP_GHETTO_FILE") {
            match std::fs::read_to_string(&path) {
                Ok(t) => {
                    text.push('\n');
                    text.push_str(&t);
                }
                Err(e) => tracing::warn!(%path, %e, "ghetto: list file not read"),
            }
        }
        let (by_hash, names) = parse(&text);
        let shadows = flag("LARP_GHETTO_SHADOWS");
        let tiny = std::env::var("LARP_GHETTO_TINY").ok().and_then(|v| v.trim().parse().ok()).unwrap_or(0);
        tracing::info!(
            programs = by_hash.len(),
            categories = names.len() - FIXED,
            shadows,
            tiny,
            "ghetto: cuts live (LARP_GHETTO=1); skipped draws and dispatches are counted in the frame line"
        );
        Config { on, shadows, tiny, by_hash, names }
    })
}

#[inline]
pub(crate) fn enabled() -> bool {
    config().on
}

pub(crate) fn shadows_on() -> bool {
    config().shadows
}

/// Counts one skipped draw or dispatch in category `cat`.
pub(crate) fn note(cat: usize) {
    COUNTS[cat.min(MAX_CATS - 1)].fetch_add(1, Ordering::Relaxed);
}

/// Category of a listed shader among `hashes`, if any. No allocation: the list was lower-cased at load, shader
/// hashes are lower-case hex, and a variant's suffix (`<hash>-quad-mask`) is cut to its first 16 digits.
pub(crate) fn listed<'a>(hashes: impl Iterator<Item = &'a str>) -> Option<usize> {
    let c = config();
    if c.by_hash.is_empty() {
        return None;
    }
    hashes.into_iter().find_map(|h| c.by_hash.get(h.get(..16).unwrap_or(h)).copied())
}

/// Whether a depth-only draw of `count` vertices/indices is a tiny one to drop.
pub(crate) fn tiny(count: u32) -> bool {
    let t = config().tiny;
    t != 0 && count < t
}

/// The frame line's part: skips per frame by category.
pub(crate) fn frame_line(frames: f64) {
    let c = config();
    if !c.on || frames <= 0.0 {
        return;
    }
    let mut parts = Vec::new();
    for (i, name) in c.names.iter().enumerate() {
        let n = COUNTS[i].swap(0, Ordering::Relaxed);
        if n != 0 {
            parts.push(format!("{name}={:.0}", n as f64 / frames));
        }
    }
    if parts.is_empty() {
        tracing::info!("ghetto: nothing skipped in this interval (list empty or no matching draws)");
    } else {
        tracing::info!("ghetto: skipped per frame: {}", parts.join(" "));
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn list_reads_hashes_categories_and_comments() {
        let (m, names) = parse("# c\n3592426e3e9142d8 gi\nABCDEF0123456789:fog # x\nbad line\n3592426e3e9142d8,0000000000000001");
        assert_eq!(m.len(), 3);
        assert_eq!(names[m["abcdef0123456789"]], "fog");
        assert_eq!(names[m["0000000000000001"]], "listed");
        assert_eq!(names[m["3592426e3e9142d8"]], "listed", "last line wins");
    }

    #[test]
    fn short_or_non_hex_entries_are_ignored() {
        let (m, _) = parse("abc\nzzzzzzzzzzzzzzzz");
        assert!(m.is_empty());
    }

    #[test]
    fn off_by_default() {
        assert!(!enabled());
        assert!(!tiny(1));
        assert_eq!(listed(["3592426e3e9142d8"].into_iter()), None);
        assert_eq!(listed(["3592426e3e9142d8-quad-mask"].into_iter()), None);
    }
}
