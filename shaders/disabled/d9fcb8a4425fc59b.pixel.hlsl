// d9fcb8a4425fc59b, pixel: opaque / alpha-tested material G-buffer pass (drawn with mesh df4b2c7798c14c90).
// Replacement of the translator's 750-instruction program by a plain-HLSL form of the same computation.
//
// What it computes
// - Stochastic alpha test: interleaved-gradient noise (frame index from the frame constants, 64 steps) is
//   compared against (a) alpha^2 packed in TEXCOORD0.y (high half), (b) an optional distance fade, (c) the
//   texture alpha times two material scales, either as a stochastic test (texture LOD <= 0) or against a fixed
//   threshold from the material (LOD > 0). The quad stays alive while any real lane of it passes (the
//   translation's quad-OR), so derivatives and CalculateLOD are valid.
// - Normal: octahedral vertex normal (TEXCOORD0.z halves) blended by a saturate()d factor toward the
//   tangent-space map normal (rg of texture 3, z by the console's integer sqrt trick, kept bit for bit),
//   re-normalised. Front-face flips the tangent frame's normal axis (TEXCOORD1.xyz).
// - Albedo (texture 1, sampler heap 82) tinted by f16 colours from TEXCOORD0.x / .y, either lerp(1, tint, k) or,
//   for a material with the flag, lerp(albedo, luma*16*w*tint, k). Texture 2 (sampler 67): r = AO, g and b
//   feed roughness / metalness-like terms.
// - Fresnel^10 term + specular-AA (quad-flat derivative of the normal, lane 0's) -> SV_Target0.a;
//   octahedral normal + (1 - ao) -> SV_Target1; motion vector (jitter 0.5*row - (pos - prev)) -> SV_Target2.xy.
//
// Interface (matches the translation 1:1): b0 space0 UserData 20 dwords (ud[2] = tables A, B, C = dwords 8..10,
// ud[3].z = material offset); t252 / t253 space1; samplers by heap index 82 and 67; textures and raw buffers by
// heap slot. The translation also reads dword 17 (ud[4].y = USER_ZERO, always 0): it is not read here, the row
// zero is made from SV_Position.w, below.
//
// Reads: A: +220 (frame constants), +344 (material buffer: texture indices at ud[3].z + 0/4/8), +316, +200;
// B: +16 (2 floats at 68 -> jitter), +40 (3 floats at 192 -> view-vector bias); C: +0 (material constants at
// 44, 176..191, 200, 256). Everything is read where the translation reads it.
//
// The zero row: SV_Position.w is 1/w_clip, > 0 for every rasterised pixel, so (pos.w < 0) is 0 at runtime but
// the compiler cannot know: ud[] rows are 2 + zr and 3 + zr like the translation's (USER_ZERO, LarpCity #2811).
//
// Float: all 32-bit. The translation's "legacy" zero-guarded products are kept where a zero or infinite
// operand can occur (the blended normal, the view vector, the motion divide) and dropped where the operand
// cannot be zero (the octahedral vertex normal; the octahedral encode, whose NaN case is the same either way);
// the integer square-root approximation is kept exactly.

cbuffer UserData : register(b0, space0)
{
    uint4 ud[5];
};

ByteAddressBuffer t_tables : register(t252, space1);
ByteAddressBuffer t_shifts : register(t253, space1);

static const uint HEAP_VIEW_SLOT = 606783u;
static const uint NULL_VIEW_SLOT = 999999u;
static const uint TEX_MAX_SLOT   = 606782u;
static const uint SHIFT_MAX_SLOT = 2097151u;
static const uint RAW_MAX_OFFSET = 2147483584u;

// The word of table `tab` at list dword `k` (the translation: ((tab >> 5) << 2) + k).
uint tab_word(uint tab, uint k) { return t_tables.Load(((tab >> 5u) << 2u) + k); }

uint view_slot(uint w) { return min((w >> 31u) != 0u ? HEAP_VIEW_SLOT : w, NULL_VIEW_SLOT); }

// Byte shift of the raw view: the listed word << 4 for a constant view in the heap, else t253's.
uint view_base(uint w)
{
    return (w >> 31u) != 0u ? (w << 4u) : t_shifts.Load(min(w, SHIFT_MAX_SLOT) << 2u);
}

// Constant view: no t253 read, the shift is 0 unless the word has its top bit.
uint cview_base(uint w) { return (w >> 31u) != 0u ? (w << 4u) : 0u; }

ByteAddressBuffer heap_raw(uint slot) { ByteAddressBuffer r = ResourceDescriptorHeap[slot]; return r; }

float gm(float x, float r) { return (x == 0.0f || r == 0.0f) ? 0.0f : x * r; }

struct PSIn
{
    float                           clip : SV_ClipDistance0;   // unused
    noperspective float4            pos  : SV_Position;
    nointerpolation uint4           tc0  : TEXCOORD0;
    float4                          tc1  : TEXCOORD1;
    float4                          tc2  : TEXCOORD2;
    float2                          tc4  : TEXCOORD4;
    float2                          tc5  : TEXCOORD5;
    float3                          tc6  : TEXCOORD6;
    float                           tc7  : TEXCOORD7;
    nointerpolation bool            front : SV_IsFrontFace;
    float3                          bary : SV_Barycentrics;    // unused
};

struct PSOut
{
    float4 c0 : SV_Target0;
    float3 c1 : SV_Target1;
    float2 c2 : SV_Target2;
};

bool quad_any(bool v)
{
    uint a = (v && !IsHelperLane()) ? 1u : 0u;
    a |= QuadReadAcrossX(a);
    a |= QuadReadAcrossY(a);
    return a != 0u;
}

PSOut main(PSIn inp)
{
    PSOut o;
    o.c0 = float4(0.0f, 0.0f, 0.0f, 0.0f);
    o.c1 = float3(0.0f, 0.0f, 0.0f);
    o.c2 = float2(0.0f, 0.0f);

    const uint zr = (uint)(inp.pos.w < 0.0f);          // 0 at runtime, unknown to the compiler
    const uint4 r2 = ud[2 + zr];
    const uint tabA = r2.x, tabB = r2.y, tabC = r2.z;
    const uint matOff = ud[3 + zr].z;

    // ---- frame constants (A +220): frame index -> noise
    const uint wA = tab_word(tabA, 220u);
    const uint baseA = view_base(wA);
    ByteAddressBuffer bufA = heap_raw(view_slot(wA));
    const uint frameIdx = bufA.Load(1520u + baseA);
    const float seed = (float)((frameIdx + 9u) & 63u);
    const float sx = mad(5.588238f, seed, inp.pos.x);
    const float sy = mad(5.588238f, seed, inp.pos.y);
    const float n0 = min(frac(mad(0.06711056f, sx, 0.005837150f * sy)), 0.99999994f);
    const float ign = min(frac(52.982918f * n0), 0.99999994f);

    const float a2 = f16tof32(inp.tc0.y >> 16u);
    const bool pass56 = !(ign > a2 * a2);
    // one exit for both quad tests: the translation writes nothing on them (no target store before the discard)
    [loop] do {
    if (!quad_any(pass56))
    {
        discard;
        break;
    }

    // ---- vertex normal (octahedral)
    const float oa = mad(f16tof32(inp.tc0.z), 2.0f, -1.0f);
    const float ob = mad(f16tof32(inp.tc0.z >> 16u), 2.0f, -1.0f);
    const float oz = 1.0f - abs(oa) - abs(ob);
    const float ot = saturate(-oz);
    const float ny0 = (ob >= 0.0f ? -ot : ot) + ob;
    const float nx0 = (oa >= 0.0f ? -ot : ot) + oa;
    const float orsq = rsqrt(mad(oz, oz, mad(nx0, nx0, ny0 * ny0)));
    const float3 vn = float3(nx0, ny0, oz) * orsq;   // length > 0 (octahedral): the guard cannot matter

    // ---- material buffer: three texture indices at A+344 + matOff
    const uint wM = tab_word(tabA, 344u);
    const uint baseM = view_base(wM);
    ByteAddressBuffer bufM = heap_raw(view_slot(wM));
    const uint3 tix = bufM.Load3(min(max(matOff, matOff + baseM), RAW_MAX_OFFSET));
    Texture2D<float4> texAlb = ResourceDescriptorHeap[min(tix.x & 0x7FFFFFFu, TEX_MAX_SLOT)];
    Texture2D<float4> texMsk = ResourceDescriptorHeap[min(tix.y & 0x7FFFFFFu, TEX_MAX_SLOT)];
    Texture2D<float4> texNrm = ResourceDescriptorHeap[min(tix.z & 0x7FFFFFFu, TEX_MAX_SLOT)];
    SamplerState sAlb = SamplerDescriptorHeap[82];
    SamplerState sMsk = SamplerDescriptorHeap[67];

    // ---- B +16: jitter terms; B +40: view-vector bias
    const uint wBj = tab_word(tabB, 16u);
    const float2 jit = asfloat(heap_raw(view_slot(wBj)).Load2(68u + view_base(wBj)));

    // ---- C +0: material constants
    const uint wC = tab_word(tabC, 0u);
    const uint baseC = cview_base(wC);
    ByteAddressBuffer bufC = heap_raw(view_slot(wC));
    const float  cScale = asfloat(bufC.Load(44u + baseC));
    const uint   cFlag  = bufC.Load(200u + baseC);

    // ---- distance fade
    float fade = 1.0f;
    if (cFlag != 0u)
    {
        const float2 fd = asfloat(bufA.Load2(1512u + baseA));
        fade = saturate(fd.y * (inp.pos.w - fd.x));
    }
    const bool pass258 = pass56 && !(ign > min(1.0f, fade));
    if (!quad_any(pass258))
    {
        discard;
        break;
    }

    const float lod = texAlb.CalculateLevelOfDetail(sAlb, inp.tc5);

    // ---- tangent frame, map normal
    const float3 T = inp.tc1.xyz;
    const float3 B = inp.tc2.xyz;
    const float hs = f16tof32(inp.tc0.w >> 16u);
    const float3 cr = hs * float3(T.z * B.y - T.y * B.z,
                                  T.x * B.z - T.z * B.x,
                                  T.y * B.x - T.x * B.y);

    const float2 nm = texNrm.Sample(sMsk, inp.tc5).xy * 2.0f - 1.0f;
    const float3 msk = texMsk.Sample(sMsk, inp.tc5).xyz;
    const float4 alb = texAlb.Sample(sAlb, inp.tc5);

    const float nzsq = max(9.99999975e-05f, mad(-nm.x, nm.x, mad(-nm.y, nm.y, 1.0f)));
    // the console's integer square root, as the translation has it
    const float nz = asfloat(532487669 + (asint(nzsq) >> 1));

    const float3 sT = inp.front ? T : -T;
    const float3 kc = cScale * cr;
    const float3 kb = cScale * B;
    const float3 W = float3(mad(nz, sT.x, mad(kb.x, nm.x, kc.x * nm.y)),
                            mad(nz, sT.y, mad(kb.y, nm.x, kc.y * nm.y)),
                            mad(nz, sT.z, mad(kb.z, nm.x, kc.z * nm.y)));

    // ---- C constants used by blend / roughness
    const uint wF = tab_word(tabA, 316u);
    const uint baseF = view_base(wF);
    ByteAddressBuffer bufF = heap_raw(view_slot(wF));
    const float  fK    = asfloat(bufF.Load(24u + baseF));
    const uint   fBits = bufF.Load(baseF);

    const float4 c176 = asfloat(bufC.Load4(176u + baseC));      // x, z, w used
    const float  blendK = (fK >= 0.0f) ? fK : c176.x;
    const float  bs = saturate(inp.tc1.w + blendK);
    const float3 dn = vn - W;
    const float3 Lv = float3(mad(bs, dn.x, W.x), mad(bs, dn.y, W.y), mad(bs, dn.z, W.z));
    const float lrs = rsqrt(mad(Lv.z, Lv.z, mad(Lv.x, Lv.x, Lv.y * Lv.y)));
    const float3 N = float3(gm(Lv.x, lrs), gm(Lv.y, lrs), gm(Lv.z, lrs));

    const bool matBit = (fBits & 1u) != 0u;
    const bool tinted = (asuint(c176.w) != 0u) && matBit;
    const float kSel = tinted ? msk.z : c176.w;       // (bit && w != 0) ? mask.b : w

    // ---- view vector -> fresnel
    const uint wE = tab_word(tabB, 40u);
    const float3 vb = asfloat(heap_raw(view_slot(wE)).Load3(192u + cview_base(wE)));
    const float3 Vr = vb + inp.tc6;
    const float vrs = rsqrt(mad(Vr.z, Vr.z, mad(Vr.x, Vr.x, Vr.y * Vr.y)));
    const float3 V = float3(gm(Vr.x, vrs), gm(Vr.y, vrs), gm(Vr.z, vrs));
    const float negdot = mad(-N.z, V.z, mad(-N.x, V.x, -(N.y * V.y)));   // -(N . V)
    const float fr = saturate(1.0f - negdot);                              // saturate(1 + N.V)
    const float fr2 = fr * fr, fr4 = fr2 * fr2, fr8 = fr4 * fr4;
    const float fr10 = fr8 * fr2;
    const float cR = saturate(inp.tc2.w + msk.y);
    const float spec = mad(fr10, mad(asfloat(bufC.Load(256u + baseC)) + 1.0f, cR, -cR), cR);

    // ---- albedo
    const float3 tint = float3(f16tof32(inp.tc0.x), f16tof32(inp.tc0.x >> 16u), f16tof32(inp.tc0.y));
    float3 col;
    if (tinted)
    {
        const float m = saturate(16.0f * c176.w *
                                 mad(0.0722f, alb.z, mad(0.2125f, alb.x, 0.7154f * alb.y)));
        col = float3(mad(mad(m, tint.x, -alb.x), kSel, alb.x),
                     mad(mad(m, tint.y, -alb.y), kSel, alb.y),
                     mad(mad(m, tint.z, -alb.z), kSel, alb.z));
    }
    else
    {
        col = mad(kSel, tint - 1.0f, 1.0f) * alb.xyz;
    }

    // ---- alpha
    const uint wG = tab_word(tabA, 200u);
    const uint baseG = view_base(wG);
    ByteAddressBuffer bufG = heap_raw(view_slot(wG));
    const float alpha = saturate(c176.z * alb.w * asfloat(bufG.Load(628u + baseG)));
    bool pass;
    if (lod <= 0.0f)
    {
        pass = pass258 && !(ign > alpha * 2.0f);
    }
    else
    {
        pass = pass258;
        if (pass258)
            pass = !(asfloat(bufG.Load(12u + baseG)) > alpha);
    }

    // ---- specular antialiasing: lane 0's flat derivative of the normal
    const float3 q0 = float3(QuadReadLaneAt(N.x, 0), QuadReadLaneAt(N.y, 0), QuadReadLaneAt(N.z, 0));
    const float3 q1 = float3(QuadReadLaneAt(N.x, 1), QuadReadLaneAt(N.y, 1), QuadReadLaneAt(N.z, 1));
    const float3 q2 = float3(QuadReadLaneAt(N.x, 2), QuadReadLaneAt(N.y, 2), QuadReadLaneAt(N.z, 2));
    const float3 dx = q1 - q0, dy = q2 - q0;
    const float dsum = mad(dy.z, dy.z, mad(dy.x, dy.x, dy.y * dy.y)) +
                       mad(dx.z, dx.z, mad(dx.x, dx.x, dx.y * dx.y));
    const float aaStrength = asfloat(bufA.Load(1568u + baseA));
    const float aa = sqrt(min(0.18f, 0.15915494f * dsum * (aaStrength + 1.0f)));

    // ---- octahedral normal
    const float inv = 1.0f / (abs(N.y) + abs(N.x) + abs(N.z));
    // unguarded: a zero N gives NaN in ex/ey through the fma either way, and 0 * finite is a zero
    const float px = N.x * inv;
    const float py = N.y * inv;
    const float ot2 = saturate(-N.z * inv);
    const float ex = mad(N.x, inv, (px >= 0.0f) ? ot2 : -ot2);
    const float ey = mad(N.y, inv, (py >= 0.0f) ? ot2 : -ot2);

    // ---- motion
    const float rw = 1.0f / inp.tc7;
    const float mx = gm(inp.tc4.x, rw);
    const float my = gm(inp.tc4.y, rw);

    if (!pass)
        discard;

    o.c0 = float4(col, saturate(1.0f - (spec + aa)));
    o.c1 = float3(mad(ex, 0.5f, 0.5f), mad(ey, 0.5f, 0.5f), 1.0f - msk.x);
    o.c2 = float2(mad(jit.x, 0.5f, mx - inp.pos.x), mad(jit.y, 0.5f, my - inp.pos.y));
    } while (false);
    return o;
}
