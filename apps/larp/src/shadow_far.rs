//! `LARP_SHADOW_FAR=<1.75|2|3>`: the sun's last shadow cascade reaches that many times farther.
//!
//! The title splits its four cascades at 0.05, 3.5, 11, 40 and 159 m. In one mode of the
//! camera only, it multiplies the last split alone by a value of its visual settings (1.75).
//! Here that is done always, with a constant of the image in the value's place: the check of
//! the mode jumps no further and the multiplication reads the constant. The nearer splits,
//! and so the detail of near shadows, stay; the title makes the last cascade's box, its
//! culling and its fade from the split.
//!
//! `LARP_SHADOW_NEAR=<0.9|0.85|0.8>`, with it: the nearer splits move away from the camera too.
//! Each is a mix of even steps and of steps that grow by a ratio; the share of the latter is
//! 0.96 on foot (3.5, 11 and 40 m: the first edge lies a step ahead of the player) and 0.9 in a
//! car (6.2, 17 and 50 m). The share is capped at the value: 0.85 gives 7.7, 19 and 49 m on foot.
//! The first cascades' texels grow with them.

/// From the check of the mode to the multiplication:
/// `cmp byte [rip+mode], 1; jne past; vmovss xmm0, [r12+rax*4+1180h]; vmulss xmm0, xmm0, [rip+value]`.
pub(super) const SITE: u32 = 0x0146_E077;
pub(super) const LEN: usize = 27;
const SHIPPED: [u8; LEN] = [
    0x80, 0x3D, 0x12, 0xFD, 0x06, 0x07, 0x01, 0x75, 0x24, 0xC4, 0xC1, 0x7A, 0x10, 0x84, 0x84, 0x80, 0x11, 0x00, 0x00, 0xC5,
    0xFA, 0x59, 0x05, 0x02, 0xFD, 0x06, 0x07,
];
/// The jump's distance, and the multiplication's displacement (the last four bytes).
const JUMP: usize = 8;
const DISP: usize = LEN - 4;
/// Constants the image holds already: (factor, rva).
const FACTORS: [(f32, u32); 3] = [(1.75, 0x0615_B994), (2.0, 0x0615_9BD4), (3.0, 0x0614_F808)];

/// The factor asked for and where the image holds it.
pub(super) fn wanted(value: &str) -> Option<(f32, u32)> {
    let value: f32 = value.trim().parse().ok()?;
    FACTORS.into_iter().find(|(factor, _)| *factor == value)
}

/// Multiplies by `constant` in every mode; false, and nothing changed, if the code is not the
/// one expected.
pub(super) fn point(site: &mut [u8], constant: u32) -> bool {
    if site != SHIPPED {
        return false;
    }
    site[JUMP] = 0;
    site[DISP..].copy_from_slice(&constant.wrapping_sub(SITE + LEN as u32).to_le_bytes());
    true
}

/// From the share of the growing steps to the end of the loop [`SITE`] is in:
/// `vmovaps xmm0, xmm6; call splits; movsxd rax, [rip+count]; cmp rax, 4; jg end; SITE...;
/// vmovss [r12+rax*4+1180h], xmm0; inc rax; cmp eax, 5; jne loop`. Nothing outside jumps into it.
pub(super) const WHOLE: u32 = 0x0146_E061;
pub(super) const WHOLE_LEN: usize = 67;
const HEAD: usize = (SITE - WHOLE) as usize;
const SHIPPED_HEAD: [u8; HEAD] = [
    0xC5, 0xF8, 0x28, 0xC6, 0xE8, 0x26, 0x36, 0x85, 0xFF, 0x48, 0x63, 0x05, 0x6F, 0xFB, 0x06, 0x07, 0x48, 0x83, 0xF8, 0x04,
    0x7F, 0x2D,
];
const TAIL: [u8; WHOLE_LEN - HEAD - LEN] = [
    0xC4, 0xC1, 0x7A, 0x11, 0x84, 0x84, 0x80, 0x11, 0x00, 0x00, 0x48, 0xFF, 0xC0, 0x83, 0xF8, 0x05, 0x75, 0xDC,
];
/// `cmp byte [rip+mode], 1; jne`: without a use once [`point`] has been there.
const CHECK: usize = 9;
/// What `vminss xmm0, xmm6, [rip+cap]` is longer than `vmovaps xmm0, xmm6`.
const MORE: usize = 4;
/// Constants the image holds already: (cap, rva).
const CAPS: [(f32, u32); 3] = [(0.9, 0x0615_A390), (0.85, 0x0615_A404), (0.8, 0x0615_A38C)];

/// The cap asked for and where the image holds it.
pub(super) fn near_wanted(value: &str) -> Option<(f32, u32)> {
    let value: f32 = value.trim().parse().ok()?;
    CAPS.into_iter().find(|(cap, _)| *cap == value)
}

/// Caps the share of the growing steps at `cap`, after [`point`]; false, and nothing changed,
/// if the code is not the one expected.
pub(super) fn near(whole: &mut [u8], cap: u32) -> bool {
    if whole.len() != WHOLE_LEN
        || whole[..HEAD] != SHIPPED_HEAD
        || whole[HEAD..HEAD + JUMP] != SHIPPED[..JUMP]
        || whole[HEAD + JUMP] != 0
        || whole[HEAD + CHECK..HEAD + DISP] != SHIPPED[CHECK..DISP]
        || whole[HEAD + LEN..] != TAIL
    {
        return false;
    }
    // An instruction that moves by `by` reaches the same place with `by` less.
    let moved = |at: usize, by: usize| {
        let disp = i32::from_le_bytes(whole[at..at + 4].try_into().expect("four bytes"));
        disp.wrapping_sub(by as i32).to_le_bytes()
    };
    let mut code = Vec::with_capacity(WHOLE_LEN);
    code.extend([0xC5, 0xCA, 0x5D, 0x05]);
    code.extend(cap.wrapping_sub(WHOLE + 8).to_le_bytes());
    code.push(0xE8);
    code.extend(moved(5, MORE));
    code.extend([0x48, 0x63, 0x05]);
    code.extend(moved(12, MORE));
    // The loop, and the jump past it, keep their lengths: it ends CHECK - MORE bytes earlier.
    code.extend([0x48, 0x83, 0xF8, 0x04, 0x7F, 0x2D - MORE as u8]);
    code.extend_from_slice(&whole[HEAD + CHECK..HEAD + DISP]);
    let disp = i32::from_le_bytes(whole[HEAD + DISP..HEAD + LEN].try_into().expect("four bytes"));
    code.extend(disp.wrapping_add((CHECK - MORE) as i32).to_le_bytes());
    code.extend_from_slice(&TAIL);
    // nop dword [rax+rax+0]
    code.extend([0x0F, 0x1F, 0x44, 0x00, 0x00]);
    debug_assert_eq!(code.len(), WHOLE_LEN);
    whole.copy_from_slice(&code);
    true
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_near_splits_are_capped_in_place() {
        for (cap, rva) in CAPS {
            assert_eq!(near_wanted(&format!("{cap}")), Some((cap, rva)));
            let mut whole = [&SHIPPED_HEAD[..], &SHIPPED[..], &TAIL[..]].concat();
            let old = whole.clone();
            assert!(!near(&mut whole, rva), "only after the far split's change");
            assert_eq!(whole, old);
            assert!(point(&mut whole[HEAD..HEAD + LEN], FACTORS[1].1));
            assert!(near(&mut whole, rva));
            assert_eq!(whole.len(), WHOLE_LEN);
            // What each instruction reaches: (displacement's offset, the next one's, place).
            let reach = |at: usize| {
                let disp = i32::from_le_bytes(whole[at..at + 4].try_into().unwrap());
                (WHOLE + at as u32 + 4).wrapping_add_signed(disp)
            };
            assert_eq!(reach(4), rva);
            assert_eq!(reach(9), 0x00CC_1690);
            assert_eq!(reach(16), 0x084D_DBE0);
            assert_eq!(reach(40), FACTORS[1].1);
            // Both short jumps: past the loop, and back to its load.
            assert_eq!((whole[24], 26 + whole[25] as usize), (0x7F, WHOLE_LEN));
            assert_eq!(whole[26..31], [0xC4, 0xC1, 0x7A, 0x10, 0x84]);
            assert_eq!((whole[60], 62 + whole[61] as i8 as isize), (0x75, 26));
        }
        assert!(near_wanted("0.96").is_none() && near_wanted("").is_none());
    }

    #[test]
    fn the_displacement_reaches_the_constant() {
        for (factor, rva) in FACTORS {
            let mut site = SHIPPED;
            assert_eq!(wanted(&format!(" {factor} ")), Some((factor, rva)));
            assert!(point(&mut site, rva));
            assert_eq!((site[JUMP - 1], site[JUMP]), (0x75, 0));
            assert_eq!(site[..JUMP], SHIPPED[..JUMP]);
            assert_eq!(site[JUMP + 1..DISP], SHIPPED[JUMP + 1..DISP]);
            let disp = i32::from_le_bytes(site[DISP..].try_into().unwrap());
            assert_eq!(i64::from(SITE) + LEN as i64 + i64::from(disp), i64::from(rva));
        }
    }

    #[test]
    fn other_code_and_other_factors_are_left() {
        let mut site = SHIPPED;
        site[3] = 0x0D;
        let old = site;
        assert!(!point(&mut site, FACTORS[0].1));
        assert_eq!(site, old);
        assert!(wanted("2.5").is_none() && wanted("").is_none() && wanted("1").is_none());
    }
}
