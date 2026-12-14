using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Laser = FranMod.Content.Projectiles.FranChargedLaser;

namespace FranMod.Core.Graphics;

// 星图技能的 cel 世界特效（与左右键挥刀同一套 FranCelMesh 平涂语言）。
// 只依赖 FranCelMesh / XNA / Main.screenPosition，离线渲染工程直接编译本文件逐帧验证。
// 网格只入队，调用方负责 FranCelMesh.Flush。所有形状都有自己的轮廓：月牙、折线、针、晶面、裂线，
// 圆形只作局部点缀；爆发 = 闪光 → 长短交替星爆针 → 碎针 → 方向性弧，不用单个扩散圆环。
internal enum ImpactThunder { None, Wave, Blade, Heavy }

internal static class FranStarVfx
{
    private static readonly Color Ink = FranStarPalette.Ink, Snow = FranStarPalette.Snow;
    private static readonly Color Body = FranStarPalette.BlackBody, Edge = FranStarPalette.BlackEdge,
        Gold = FranStarPalette.BlackGold, PrincessEdge = FranStarPalette.PrincessEdge;

    internal static float iHateAI_Sat(float x) => Math.Clamp(x, 0f, 1f);
    internal static float iHateAI_Ease(float t) { t = iHateAI_Sat(t); return t * t * (3f - 2f * t); }
    internal static float iHateAI_EaseOut(float t) { t = iHateAI_Sat(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
    internal static float iHateAI_Noise(int i)
    {
        uint x = unchecked((uint)i * 747796405u + 2891336453u);
        x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
        return ((x >> 22) ^ x) % 65536 / 65536f;
    }
    private static Vector2 iHateAI_Perp(Vector2 a) => new(-a.Y, a.X);

    // ---------- primitives ----------
    internal static void iHateAI_Strip(ReadOnlySpan<Vector2> p, float width, Color color, float taper = 1f, float headWidth = -1f)
    {
        int n = p.Length;
        if (n < 2 || width <= .05f || color.A == 0) return;
        Vector2 prevL = default, prevR = default;
        for (int i = 0; i < n; i++) {
            Vector2 dir = i == 0 ? p[1] - p[0] : i == n - 1 ? p[n - 1] - p[n - 2] : p[i + 1] - p[i - 1];
            dir = dir.SafeNormalize(Vector2.UnitX);
            Vector2 fa = iHateAI_Perp(dir);
            float u = i / (float)(n - 1);
            float w = width * MathHelper.Lerp(1f, .22f + .78f * MathF.Sin(MathHelper.Pi * u), taper);
            if (headWidth >= 0f && i == n - 1) w = headWidth;
            Vector2 l = p[i] + fa * (w * .5f), r = p[i] - fa * (w * .5f);
            if (i > 0) FranCelMesh.iHateAI_Quad(prevL, l, r, prevR, color);
            prevL = l;
            prevR = r;
        }
    }

    internal static int iHateAI_Zig(Span<Vector2> output, Vector2 a, Vector2 b, int segments, float jitter, int seed)
    {
        segments = Math.Clamp(segments, 1, output.Length - 1);
        Vector2 fa = iHateAI_Perp((b - a).SafeNormalize(Vector2.UnitY));
        for (int i = 0; i <= segments; i++) {
            float t = i / (float)segments;
            float off = i == 0 || i == segments ? 0f : (iHateAI_Noise(seed + i * 7) - .5f) * 2f * jitter * MathF.Sin(MathHelper.Pi * t) + (i % 2 == 0 ? .35f : -.35f) * jitter;
            output[i] = Vector2.Lerp(a, b, t) + fa * off;
        }
        return segments + 1;
    }

    internal static void iHateAI_Flash4(Vector2 p, float size, Color color, float rotation = 0f, float width = -1f)
    {
        if (size <= .5f) return;
        Vector2 d = rotation.ToRotationVector2();
        float w = width > 0 ? width : size * .16f;
        FranCelMesh.iHateAI_Needle(p, d, size, w, color, 1f);
        FranCelMesh.iHateAI_Needle(p, iHateAI_Perp(d), size * .72f, w, color, 1f);
    }

    internal static void iHateAI_Starburst(Vector2 p, float rotation, float longLength, float shortLength, int count,
        float width, Color edge, Color core, float alpha, bool outline = true)
    {
        if (alpha <= .01f) return;
        for (int i = 0; i < count; i++) {
            Vector2 d = (rotation + MathHelper.TwoPi * i / count + (i % 2) * .09f).ToRotationVector2();
            float l = (i % 2 == 0 ? longLength : shortLength) * (.86f + .28f * iHateAI_Noise(i + 41));
            if (outline) FranCelMesh.iHateAI_Needle(p, d, l * 1.04f, width * 1.45f, Ink * (.9f * alpha), .2f);
            FranCelMesh.iHateAI_Needle(p, d, l, width, edge * alpha, .18f);
            FranCelMesh.iHateAI_Needle(p, d, l * .82f, width * .42f, core * alpha, .16f);
        }
    }

    internal static void iHateAI_Arc(Vector2 center, float radiusX, float radiusY, float rotation, float start, float sweep,
        float thickness, Color color)
    {
        const int bu1 = 20;
        Vector2 prevO = default, prevI = default;
        Vector2 ax = rotation.ToRotationVector2(), ay = iHateAI_Perp(ax);
        for (int i = 0; i <= bu1; i++) {
            float u = i / (float)bu1;
            float a = start + sweep * u;
            Vector2 jing = ax * (MathF.Cos(a) * radiusX) + ay * (MathF.Sin(a) * radiusY);
            Vector2 dir = jing.SafeNormalize(Vector2.UnitX);
            float t = thickness * MathF.Sin(MathHelper.Pi * u);
            Vector2 o = center + jing, inner = o - dir * t;
            if (i > 0) FranCelMesh.iHateAI_Quad(prevO, o, inner, prevI, color);
            prevO = o;
            prevI = inner;
        }
    }

    // ---------- crescent (念动 / 转移 / 雷翼) ----------
    internal static void iHateAI_Crescent(Vector2 c, Vector2 forward, float radius, Color dark, Color accent, Color pale,
        float alpha, float open = 1f, int seed = 0)
    {
        if (alpha <= .01f || radius < 2f) return;
        Vector2 fa = iHateAI_Perp(forward);
        ReadOnlySpan<float> thickness = [.36f, .29f, .22f, .13f, .055f];
        for (int band = 0; band < 5; band++) {
            Color se = (band switch { 0 => Ink * .7f, 1 => dark, 2 => accent, 3 => pale, _ => Snow }) * (.9f * alpha);
            Vector2 shang = default, inner = default;
            for (int i = 0; i <= 28; i++) {
                float t = (i / 14f - 1f) * open;
                float shou = 1f - t * t;
                Vector2 wai = c + fa * (radius * t) - forward * (radius * (.48f * t * t + .02f * band));
                float chip = band == 2 ? .78f + .34f * iHateAI_Noise(i + seed * 13 + 3) : .86f + .2f * iHateAI_Noise(i + band * 31);
                Vector2 xia = wai - forward * (radius * shou * thickness[band] * chip);
                if (i > 0) FranCelMesh.iHateAI_Quad(shang, wai, xia, inner, se);
                shang = wai;
                inner = xia;
            }
        }
        for (int k = 0; k < 5; k++) {
            float t = (iHateAI_Noise(k + 11 + seed) - .5f) * 1.5f * open;
            Vector2 p = c + fa * (radius * t) - forward * (radius * (.48f * t * t + .34f));
            FranCelMesh.iHateAI_Needle(p, -forward, radius * (.22f + .26f * iHateAI_Noise(k + seed * 5)), 1.1f + iHateAI_Noise(k) * 1.2f,
                (k % 2 == 0 ? pale : Snow) * (.8f * alpha), .35f);
        }
    }

    private static Color iHateAI_EdgeHue(int element, bool charged) => charged
        ? (FlyingBladeRenderer.BlackThunderPalette ? PrincessEdge : Gold)
        : element switch { 1 => new(67, 255, 205), 2 => new(255, 119, 51), 3 => new(166, 137, 255), _ => FranStarPalette.TeleAccent };

    // Zero means go. Five is where the punch lands.
    internal static void iHateAI_Meteor(Vector2 p, Vector2 axis, int age, int phase, int order)
    {
        Color orange = new(255, 94, 44), qing = new(49, 244, 230), green = new(165, 255, 78);
        float cycle = (age * .067f + order) % 3f;
        Color hue = cycle < 1 ? Color.Lerp(orange, qing, cycle) :
            cycle < 2 ? Color.Lerp(qing, green, cycle - 1) : Color.Lerp(green, orange, cycle - 2);
        float jiao = order * 2.4f + age * .061f;
        if (phase >= 5)
        {
            float t = iHateAI_Sat((phase - 5) / 12f), a = 1 - t;
            float r = 26 + 90 * iHateAI_EaseOut(t);
            iHateAI_Starburst(p, jiao, r * 1.28f, r * .69f, 12, 14 * a, hue, Snow, a);
            for (int i = 0; i < 3; i++) {
                Color c = i == 0 ? orange : i == 1 ? qing : green;
                iHateAI_Arc(p, r, r, jiao, 2.094f*i, 1.96f, 11*a, c*a);
                iHateAI_Arc(p, r, r, jiao, 2.094f*i, 1.96f, 3*a, Snow*a);
                for (int k = 0; k < 4; k++) {
                    Vector2 d = (i * 2.094f + k * .52f).ToRotationVector2();
                    FranCelMesh.iHateAI_Needle(p + d*r*(.75f + iHateAI_Noise(k+i*7)*.63f), d, 30*a, 4*a, c*a);
                }
            }
            iHateAI_Flash4(p, 108*a*a, Snow*a, .15f, 10*a);
            return;
        }
        float xu = iHateAI_Sat((phase + 22) / 22f);
        if (phase >= 0)
        {
            float chang = 76 + phase * 63;
            FranCelMesh.iHateAI_Needle(p, -axis, chang, 29, hue*.65f);
            FranCelMesh.iHateAI_Needle(p, -axis, chang*.91f, 12, Snow*.94f);
            for (int j = 0; j < 30; j++) {
                float u = j / 30f;
                Vector2 off = iHateAI_Perp(axis) * (MathF.Sin(14*u - age*.9f) * (17 + u*17));
                for (int side = -1; side <= 1; side += 2)
                    iHateAI_Flash4(p - axis * (chang*u) + off * side, 6*(1-u)+2, (side < 0 ? hue : Snow)*(1-u), jiao);
            }
        }
        else {
            float r = 44 - 20*xu;
            for (int k = 0; k < 3; k++)
                iHateAI_Arc(p, r, r*.72f, jiao, k*2.094f, 1.62f, 3+xu, hue*.82f);
            if (age < 16) FranCelMesh.iHateAI_Needle(p, Vector2.UnitY, 75*(1-age/16f), 6, hue*.7f);
        }
        float daxiao = 11+10*xu;
        for (int i = 0; i < 8; i++) {
            Vector2 a = (jiao + MathHelper.PiOver4*i).ToRotationVector2()*daxiao;
            Vector2 b = (jiao + MathHelper.PiOver4*(i+1)).ToRotationVector2()*daxiao;
            FranCelMesh.iHateAI_Quad(p, p+a, p+(a+b)*.54f, p+b, Color.Lerp(Ink,hue,.23f+.65f*iHateAI_Noise(i+3)));
            FranCelMesh.iHateAI_Quad(p+a,p+b,p+b*.83f,p+a*.83f,hue);
        }
        iHateAI_Flash4(p, 16 + 21*xu, Snow, .12f, 3+xu);
    }

    internal static void iHateAI_Shockwave(Vector2 p, Vector2 dir, float r, int element, bool charged, float age, float alpha)
    {
        Color hue = iHateAI_EdgeHue(element, charged);
        float rot = dir.ToRotation();
        Color pale = Color.Lerp(hue, Snow, .62f);
        iHateAI_Crescent(p, dir, r, Color.Lerp(Ink, hue, .36f), hue, pale, alpha, 1f, 31);
        for (int k = -1; k <= 1; k += 2) {
            iHateAI_Arc(p - dir * r * 1.14f, .84f * r, .96f * r, rot, .13f * k, 1.03f * k, 3.8f, pale * alpha);
            iHateAI_Arc(p - dir * r, 1.05f * r, 1.07f * r, rot, .06f * k, 1.14f * k, 1.8f, Snow * alpha);
            for (int j = 0; j < 6; j++) {
                float t = (age * .083f + iHateAI_Noise(j * 13 + k)) % 1f;
                Vector2 tip = p + iHateAI_Perp(dir) * r * k * (.22f + .14f * j) - dir * r * (.2f + t);
                FranCelMesh.iHateAI_Needle(tip, -dir, r * (.4f + t * .48f), 1.65f, (j % 2 == 0 ? hue : pale) * (alpha * (1f - t)));
            }
        }
    }

    internal static void iHateAI_Detonation(Vector2 p, float rotation, float r, float age, int seed, bool charged)
    {
        // Белая вспышка на два кадра, потом уже разлетаются осколки.
        float t = iHateAI_Sat(age / 19f), open = iHateAI_EaseOut(age / 8f), shan = iHateAI_Sat(1f - age / 7f);
        float dan = 1f - iHateAI_Ease((age - 6f) / 13f);
        Color hot = charged ? iHateAI_EdgeHue(3, true) : new Color(255, 100, 44);
        Color rim = charged ? new Color(129, 226, 255) : new Color(255, 220, 97);
        float twist = rotation - .33f;
        if (age < 8f)
        {
            iHateAI_Starburst(p, twist, r * (1.24f + .42f * open), r * .72f, 14, r * (.065f + .08f * shan), hot, rim, shan);
            iHateAI_Flash4(p, r * (1.15f + open), Snow * shan, rotation, r * .07f);
            iHateAI_Flash4(p, r * .93f, Snow * shan, twist + 1f, r * .15f);
        }
        for (int k = 0; k < 5; k++) {
            float a = k * MathHelper.TwoPi / 5f + .8f * t;
            float wai = r * (open * (.83f + .28f * iHateAI_Noise(seed + k)) + .23f * t);
            iHateAI_Arc(p, wai, wai * .88f, twist, a, 1.15f, r * .16f * dan, Ink * dan);
            iHateAI_Arc(p, wai, wai * .88f, twist, a, 1.04f, r * .12f * dan, hot * dan);
            iHateAI_Arc(p, wai, wai * .88f, twist, a, .94f, r * .045f * dan, Snow * dan);
        }
        for (int k = 0; k < 24; k++) {
            float a = twist + k * 2.39996f;
            Vector2 d = a.ToRotationVector2();
            float h = iHateAI_Noise(73 * seed + k);
            Vector2 at = p + d * r * ((.33f + .95f * h) * iHateAI_EaseOut(t) + .52f * t) + Vector2.UnitY * r * .37f * t * t;
            float w = (1f + 3f * h) * dan;
            FranCelMesh.iHateAI_Needle(at, -d, r * (.1f + .44f * h) * dan, w, (k % 2 == 0 ? rim : hot) * dan);
            if (k % 4 == 0) iHateAI_Flash4(at, r * (.08f + .13f * h), Snow * dan, a + t * 3f, w * .6f);
        }
    }

    // ---------- lightning ----------
    internal static void iHateAI_ThunderBolt(ReadOnlySpan<Vector2> p, float width, float alpha)
    {
        iHateAI_Strip(p, width * 1.45f, FranStarPalette.ThunderDark * (.85f * alpha), .6f);
        iHateAI_Strip(p, width, FranStarPalette.ThunderAccent * alpha, .6f);
        iHateAI_Strip(p, width * .48f, FranStarPalette.ThunderPale * alpha, .6f);
        iHateAI_Strip(p, width * .2f, Snow * alpha, .6f);
    }

    internal static void iHateAI_BlackBolt(ReadOnlySpan<Vector2> p, float width, float alpha, bool princess = false, float taper = .55f)
    {
        Color yan = princess ? PrincessEdge : Edge;
        iHateAI_Strip(p, width * 1.34f, yan * (.92f * alpha), taper);
        iHateAI_Strip(p, width, Body * alpha, taper);
        iHateAI_Strip(p, width * .34f, Color.Lerp(Gold, Snow, .55f) * alpha, taper);
        iHateAI_Strip(p, width * .13f, Snow * alpha, taper);
    }

    internal static void iHateAI_BlackBoltLine(Vector2 a, Vector2 b, int segments, float jitter, int seed, float width,
        float alpha, bool princess = false)
    {
        Span<Vector2> pts = stackalloc Vector2[24];
        int n = iHateAI_Zig(pts, a, b, segments, jitter, seed);
        iHateAI_BlackBolt(pts[..n], width, alpha, princess);
    }

    internal static void iHateAI_ThunderBoltLine(Vector2 a, Vector2 b, int segments, float jitter, int seed, float width, float alpha)
    {
        Span<Vector2> pts = stackalloc Vector2[24];
        int n = iHateAI_Zig(pts, a, b, segments, jitter, seed);
        iHateAI_ThunderBolt(pts[..n], width, alpha);
    }

    // ---------- 念动射出补斩 / 转移斩 ----------
    internal static void iHateAI_TelekineticCut(Vector2 center, Vector2 forward, float radius, float age, float life)
    {
        float p = age / Math.Max(1f, life);
        float a1 = iHateAI_Sat((life - age) / 4f);
        float open = .55f + .45f * iHateAI_EaseOut(age / 4f);
        if (age < 6f) iHateAI_Flash4(center + forward * radius * .2f, 26f * (1f - age / 6f) + 6f, Snow * (1f - age / 6f), .2f);
        iHateAI_Crescent(center + forward * (radius * .35f * p), forward, radius, FranStarPalette.TeleDark,
            FranStarPalette.TeleAccent, FranStarPalette.TelePale, a1, open, 3);
    }

    internal static void iHateAI_Portal(Vector2 center, Vector2 axis, float size, float open, Color dark, Color accent, float alpha)
    {
        if (open <= .02f || alpha <= .01f) return;
        Vector2 n = iHateAI_Perp(axis);
        Span<Vector2> upper = stackalloc Vector2[17];
        Span<Vector2> lower = stackalloc Vector2[17];
        for (int i = 0; i <= 16; i++) {
            float t = i / 8f - 1f;
            float half = size * .3f * open * (1f - t * t);
            upper[i] = center + n * (size * t) + axis * half;
            lower[i] = center + n * (size * t) - axis * half;
            if (i > 0) FranCelMesh.iHateAI_Quad(upper[i - 1], upper[i], lower[i], lower[i - 1], dark * (.75f * alpha));
        }
        iHateAI_Strip(upper, 4.2f, Ink * alpha, .8f);
        iHateAI_Strip(lower, 4.2f, Ink * alpha, .8f);
        iHateAI_Strip(upper, 2.4f, accent * alpha, .8f);
        iHateAI_Strip(lower, 2.4f, accent * alpha, .8f);
        FranCelMesh.iHateAI_Needle(center, n, size * 1.05f, 1.1f, Snow * alpha, 1f);
    }

    internal static void iHateAI_Rift(Vector2 a, Vector2 b, float extinguish, float alpha, int seed)
    {
        float lo = extinguish * .5f, hi = 1f - extinguish * .5f;
        if (hi - lo < .02f || alpha <= .01f) return;
        Span<Vector2> pts = stackalloc Vector2[22];
        Vector2 n = iHateAI_Perp((b - a).SafeNormalize(Vector2.UnitX));
        for (int i = 0; i <= 21; i++) {
            float u = MathHelper.Lerp(lo, hi, i / 21f);
            pts[i] = Vector2.Lerp(a, b, u) + n * ((iHateAI_Noise(seed + i * 3) - .5f) * 5f);
        }
        iHateAI_Strip(pts, 11f, Ink * (.85f * alpha), 1f);
        iHateAI_Strip(pts, 8f, FranStarPalette.BlinkDark * alpha, 1f);
        iHateAI_Strip(pts, 5.4f, FranStarPalette.BlinkAccent * alpha, 1f);
        iHateAI_Strip(pts, 3f, FranStarPalette.BlinkPale * alpha, 1f);
        iHateAI_Strip(pts, 1.3f, Snow * alpha, 1f);
        for (int k = 0; k < 6; k++) {
            float u = MathHelper.Lerp(lo, hi, iHateAI_Noise(seed + 50 + k));
            FranCelMesh.iHateAI_Needle(Vector2.Lerp(a, b, u), n * (k % 2 == 0 ? 1 : -1), 9f + iHateAI_Noise(k) * 12f, 1f,
                FranStarPalette.BlinkPale * alpha, .3f);
        }
    }

    internal static void iHateAI_BlinkSlash(Vector2 center, Vector2 forward, Vector2 riftStart, float radius, float age)
    {
        float ming = 8f;
        iHateAI_Rift(riftStart, center, iHateAI_Sat(age / ming), 1f, 71);
        iHateAI_Portal(riftStart, forward, 30f, 1f - iHateAI_Sat(age / 10f), FranStarPalette.BlinkDark, FranStarPalette.BlinkAccent, 1f);
        iHateAI_Portal(center, forward, 34f, iHateAI_EaseOut(age / 3f) * iHateAI_Sat((14f - age) / 6f), FranStarPalette.BlinkDark, FranStarPalette.BlinkAccent, 1f);
        if (age < 5f)
            iHateAI_Starburst(center, forward.ToRotation(), 72f * (1f - age / 6f), 38f * (1f - age / 6f), 8, 5.5f,
                FranStarPalette.BlinkAccent, Snow, 1f - age / 5f);
        iHateAI_Crescent(center + forward * (radius * .25f * iHateAI_Sat(age / ming)), forward, radius, FranStarPalette.BlinkDark,
            FranStarPalette.BlinkAccent, FranStarPalette.BlinkPale, iHateAI_Sat((ming + 2f - age) / 4f), .6f + .4f * iHateAI_EaseOut(age / 3f), 7);
    }

    // 小树杈只管好看。伤害已经算过了，别再收一遍钱。
    internal static void iHateAI_HitLightning(Vector2 p, float age, ImpactThunder kind, int seed)
    {
        if (kind == ImpactThunder.None) return;
        bool lang = kind == ImpactThunder.Wave;
        bool heavy = kind == ImpactThunder.Heavy;
        float ming = lang ? 7f : 10f;
        float a1 = iHateAI_Sat(1f - age / ming);
        if (a1 <= 0) return;
        int flicker = seed + (int)(age * .5f) * 41;
        if (lang)
        {
            for (int i = -1; i <= 1; i++) {
                Vector2 tip = p + new Vector2(i * 46, i == 0 ? -156 : -77 - iHateAI_Noise(seed+i)*42);
                iHateAI_ThunderBoltLine(tip, p, 7, 11, flicker+i*19, i == 0 ? 7 : 4, a1);
            }
            iHateAI_Flash4(p, 34*a1, Snow*a1, .29f);
            return;
        }
        float gao = heavy ? 552 : 384;
        float kuan = (heavy ? 29 : 20) * (.6f + .4f * a1);
        Vector2 top = p - new Vector2((iHateAI_Noise(seed)-.5f)*150, gao);
        Span<Vector2> trunk = stackalloc Vector2[20];
        int n = iHateAI_Zig(trunk, top, p, 17, heavy ? 48 : 33, flicker);
        for (int i = 3; i < n - 2; i += 2) {
            float bian = i % 4 == 1 ? 1 : -1;
            Vector2 fork = trunk[i] + new Vector2(bian * (60 + iHateAI_Noise(seed+i)*90), 55 + iHateAI_Noise(seed-i)*78);
            iHateAI_ThunderBoltLine(trunk[i], fork, 7, 17, flicker+i, kuan*.32f, a1*.87f);
            if (heavy)
                iHateAI_ThunderBoltLine(fork, fork + new Vector2(bian*32,52), 5, 10, flicker-i, 3, a1);
        }
        iHateAI_Strip(trunk[..n],kuan*2.6f,new Color(74,87,255,0)*(.36f*a1),.6f);
        iHateAI_ThunderBolt(trunk[..n],kuan,a1);
        float banjing = (heavy ? 141 : 105)*(1 - .82f*a1*a1);
        for (int side = -1; side <= 1; side+=2) {
            iHateAI_ThunderBoltLine(p, p+new Vector2(side*banjing,-9),7,13,seed+side,7,a1);
            iHateAI_Arc(p,banjing,banjing*.24f,0,side*MathHelper.PiOver2,MathHelper.Pi,6*a1,FranStarPalette.ThunderPale*a1);
        }
        iHateAI_Flash4(p, (heavy ? 126 : 92)*a1, Snow*a1, -.14f, 8*a1);
    }

    // ---------- 雷鸣魔术 I ----------
    internal static void iHateAI_ThunderStrike(Vector2 dest, float age, int seed)
    {
        float grow = iHateAI_EaseOut(age / 4f);
        float a1 = iHateAI_Sat((12f - age) / 6f);
        Vector2 top = dest - new Vector2((iHateAI_Noise(seed) - .5f) * 30f, 112f);
        Span<Vector2> pts = stackalloc Vector2[8];
        int n = iHateAI_Zig(pts, top, Vector2.Lerp(top, dest, grow), 6, 13f, seed);
        iHateAI_ThunderBolt(pts[..n], 9f, a1);
        if (age >= 3f)
        {
            Span<Vector2> br = stackalloc Vector2[5];
            Vector2 from = pts[Math.Min(3, n - 1)];
            int m = iHateAI_Zig(br, from, from + new Vector2(iHateAI_Noise(seed + 9) > .5f ? 34f : -34f, 30f), 4, 6f, seed + 5);
            iHateAI_ThunderBolt(br[..m], 4.5f, a1 * .8f);
        }
        if (age >= 4f && age < 11f)
        {
            float f = 1f - (age - 4f) / 7f;
            iHateAI_Starburst(dest, .3f, 44f * f, 22f * f, 4, 4f, FranStarPalette.ThunderAccent, Snow, f);
            iHateAI_Arc(dest, 26f + (age - 4f) * 5f, 10f + (age - 4f) * 2f, 0f, MathHelper.Pi * 1.08f, MathHelper.Pi * .84f, 3f * f,
                FranStarPalette.ThunderPale * f);
        }
    }

    // ---------- 鉴定 ----------
    internal static void iHateAI_Appraisal(Vector2 center, float size, float age, float time, Color accent)
    {
        float close = iHateAI_EaseOut(age / 10f);
        float san = size * (1.9f - .9f * close);
        float a1 = iHateAI_Sat(age / 4f) * .95f;
        for (int k = 0; k < 4; k++) {
            float sx = k % 2 == 0 ? -1 : 1, sy = k < 2 ? -1 : 1;
            Vector2 corner = center + new Vector2(sx, sy) * san * .5f;
            Vector2 hx = new(-sx, 0), hy = new(0, -sy);
            float len = size * .32f;
            FranCelMesh.iHateAI_Needle(corner, hx, len, 2.6f, Ink * a1, 0f);
            FranCelMesh.iHateAI_Needle(corner, hy, len, 2.6f, Ink * a1, 0f);
            FranCelMesh.iHateAI_Needle(corner, hx, len * .92f, 1.4f, accent * a1, 0f);
            FranCelMesh.iHateAI_Needle(corner, hy, len * .92f, 1.4f, accent * a1, 0f);
        }
        if (age >= 8f)
        {
            float boing = .75f + .25f * MathF.Sin(time * 4f);
            Vector2 xing = center - new Vector2(0, size * .5f + 14f);
            iHateAI_Flash4(xing, 11f * boing, Ink * .8f, 0f, 2.6f);
            iHateAI_Flash4(xing, 9.5f * boing, accent, 0f, 1.6f);
            iHateAI_Flash4(xing, 5f * boing, Snow, 0f, .9f);
        }
    }

    // ---------- 障壁 ----------
    /// <summary>障壁：只画边缘（菲涅尔式的薄边带 + 六角/符文刻度 + 流光扫过），内部几乎透明，绝不盖住玩家。
    /// weak = 障壁 I（史莱姆王，单层六角边）；否则完全障壁（史莱姆皇后，十二角双边 + 旋转符文 + 更亮的流光）。</summary>
    internal static void iHateAI_FacetShield(Vector2 center, float width, float height, float integrity, float flash,
        float rotation, bool weak, float time, float alpha = 1f)
    {
        int sides = weak ? 6 : 12;
        float a = (weak ? .75f : 1f) * alpha;
        Color liang = FranStarPalette.BarrierAccent, pale = FranStarPalette.BarrierPale, dark = FranStarPalette.BarrierDark;
        Span<Vector2> wai = stackalloc Vector2[13];
        Span<Vector2> inner = stackalloc Vector2[13];
        float spin = rotation + (weak ? MathHelper.Pi / 6f : time * .12f);
        for (int i = 0; i <= sides; i++) {
            int k = i % sides;
            float jiao = MathHelper.TwoPi * k / sides + spin;
            Vector2 jing = new(MathF.Cos(jiao) * width * .5f, MathF.Sin(jiao) * height * .5f);
            wai[i] = center + jing;
            inner[i] = center + jing * (weak ? .9f : .87f);
        }
        // 菲涅尔边带：只在外缘一圈，越靠内越透明（两层，内层更淡）。
        for (int i = 0; i < sides; i++) {
            FranCelMesh.iHateAI_Quad(wai[i], wai[i + 1], inner[i + 1], inner[i], liang * ((.16f + flash * .25f) * a));
            Vector2 i2a = Vector2.Lerp(inner[i], center, .06f), i2b = Vector2.Lerp(inner[i + 1], center, .06f);
            FranCelMesh.iHateAI_Quad(inner[i], inner[i + 1], i2b, i2a, pale * (.05f * a));
        }
        // 外缘描线：深蓝勾边 + 亮边；完全障壁再加一圈内细线。
        iHateAI_Strip(wai[..(sides + 1)], weak ? 3.6f : 4.4f, dark * (.55f * a), 0f);
        iHateAI_Strip(wai[..(sides + 1)], weak ? 1.8f : 2.4f, Color.Lerp(liang, Snow, .35f + flash * .5f) * a, 0f);
        if (!weak) iHateAI_Strip(inner[..(sides + 1)], 1f, pale * (.6f * a), 0f);
        // 符文刻度：每个顶点一枚小菱形；完全障壁的刻度沿边缓慢公转、交替明暗。
        for (int i = 0; i < sides; i++) {
            Vector2 p = Vector2.Lerp(wai[i], inner[i], .5f);
            float s = weak ? 3f : 4f;
            float on = weak ? .7f : .55f + .45f * MathF.Sin(time * 3f + i * 1.3f);
            Vector2 r = (p - center).SafeNormalize(Vector2.UnitY);
            Vector2 t = new(-r.Y, r.X);
            FranCelMesh.iHateAI_Quad(p + r * s, p + t * s * .6f, p - r * s, p - t * s * .6f, Snow * (on * a));
        }
        // 流光：一段亮弧沿边扫过（完全障壁两段、更快）。
        for (int sweep = 0; sweep < (weak ? 1 : 2); sweep++) {
            float tou1 = (time * (weak ? .35f : .55f) + sweep * .5f) % 1f * sides;
            int seg = (int)tou1;
            float u = tou1 - seg;
            Vector2 a0 = Vector2.Lerp(wai[seg], wai[seg + 1], Math.Max(0f, u - .45f));
            Vector2 a1 = Vector2.Lerp(wai[seg], wai[seg + 1], u);
            Span<Vector2> guang = [a0, a1];
            iHateAI_Strip(guang, weak ? 3f : 4f, Snow * (.8f * a), 1f);
        }
        // 裂纹：只横穿边带，不伸进内部。
        int cracks = (int)MathF.Round((1f - iHateAI_Sat(integrity)) * (weak ? 3f : 6f));
        Span<Vector2> crack = stackalloc Vector2[4];
        for (int c = 0; c < cracks; c++) {
            int k = (c * 5 + 2) % sides;
            Vector2 from = Vector2.Lerp(wai[k], wai[k + 1], .3f + .4f * iHateAI_Noise(c + 70));
            Vector2 to = Vector2.Lerp(from, center, .16f);
            int n = iHateAI_Zig(crack, from - (to - from) * .2f, to, 3, 3f, c * 19 + 3);
            iHateAI_Strip(crack[..n], 2f, Ink * (.8f * a), .3f);
            iHateAI_Strip(crack[..n], .9f, Snow * a, .3f);
        }
        // 受击闪：边缘整体亮一下 + 顶点四芒。
        if (flash > .05f)
            for (int i = 0; i < sides; i += weak ? 2 : 3)
                iHateAI_Flash4(wai[i], 9f * flash, Snow * (flash * a), time, 1.2f);
        float glint = .5f + .5f * MathF.Sin(time * 1.7f);
        Vector2 hi = Vector2.Lerp(wai[sides * 5 / 8 % sides], wai[(sides * 5 / 8 + 1) % sides], .5f);
        iHateAI_Flash4(hi, (weak ? 7f : 10f) * (.6f + .4f * glint), Snow * (.8f * a), .3f, 1.1f);
    }

    internal static void iHateAI_LifeThread(Vector2 from, Vector2 to, float age)
    {
        float a1 = iHateAI_Sat((14f - age) / 8f) * .9f;
        if (a1 <= 0f) return;
        Span<Vector2> pts = stackalloc Vector2[13];
        Vector2 control = (from + to) * .5f + new Vector2(0, -Math.Min(70f, Vector2.Distance(from, to) * .35f));
        for (int i = 0; i <= 12; i++) {
            float t = i / 12f;
            pts[i] = Vector2.Lerp(Vector2.Lerp(from, control, t), Vector2.Lerp(control, to, t), t);
        }
        iHateAI_Strip(pts, 5f, FranStarPalette.DrainDark * a1, .9f);
        iHateAI_Strip(pts, 2.6f, FranStarPalette.DrainAccent * a1, .9f);
        iHateAI_Strip(pts, 1f, FranStarPalette.DrainPale * a1, .9f);
        for (int k = 0; k < 2; k++) {
            float t = iHateAI_Sat(age / 12f + k * .22f);
            Vector2 p = Vector2.Lerp(Vector2.Lerp(from, control, t), Vector2.Lerp(control, to, t), t);
            iHateAI_Flash4(p, 6f, FranStarPalette.DrainPale * a1, .4f, 1.2f);
        }
    }

    // ---------- 神威 ----------
    internal static void iHateAI_DivineWrath(Vector2 dest, float groundY, float age, int seed, float time)
    {
        const float windup = 18f;
        if (age < windup)
        {
            float p = age / windup;
            float a1 = iHateAI_Ease(age / 5f);
            Vector2 rune = dest - new Vector2(0, 150f);
            float rot = time * 1.4f;
            Span<Vector2> tri = stackalloc Vector2[4];
            for (int i = 0; i <= 3; i++)
                tri[i] = rune + (rot + MathHelper.TwoPi * i / 3f - MathHelper.PiOver2).ToRotationVector2() * (30f - 6f * p);
            iHateAI_Strip(tri, 4.6f, Ink * a1, 0f);
            iHateAI_Strip(tri, 2.6f, Edge * a1, 0f);
            iHateAI_Strip(tri, 1f, Gold * a1, 0f);
            for (int i = 0; i < 3; i++) iHateAI_Flash4(tri[i], 7f, Gold * a1, rot, 1.2f);
            for (int side = -1; side <= 1; side += 2)
                for (float y = dest.Y - 300f; y < groundY; y += 22f) {
                    Vector2 a = new(dest.X + side * 60f, y);
                    FranCelMesh.iHateAI_Needle(a, Vector2.UnitY, 11f, 1.5f, Edge * (.7f * a1), 0f);
                }
            for (int k = 0; k < 4; k++) {
                float ang = MathHelper.PiOver4 + k * MathHelper.PiOver2;
                Vector2 from = rune + ang.ToRotationVector2() * (120f * (1f - p) + 30f);
                iHateAI_BlackBoltLine(from, rune, 4, 6f, seed + k * 11 + (int)(age / 3f), 4f, a1 * .9f);
            }
            return;
        }
        float t = age - windup;
        float main = iHateAI_Sat((26f - t) / 10f);
        if (main > 0f)
        {
            Vector2 top = new(dest.X + (iHateAI_Noise(seed + 2) - .5f) * 60f, dest.Y - 560f);
            Span<Vector2> pts = stackalloc Vector2[14];
            int n = iHateAI_Zig(pts, top, new Vector2(dest.X, groundY), 12, 26f, seed);
            float w = 52f * (t < 3f ? .7f + .1f * t : 1f) * (.55f + .45f * main);
            iHateAI_BlackBolt(pts[..n], w * .62f, main, false, .25f);
            for (int b = 0; b < 2; b++) {
                Vector2 from = pts[3 + b * 4];
                iHateAI_BlackBoltLine(from, from + new Vector2((b == 0 ? -1 : 1) * (70f + iHateAI_Noise(seed + b) * 40f), 110f), 6, 10f,
                    seed + 40 + b, 11f, main * .85f);
            }
        }
        if (t < 12f)
        {
            float f = 1f - t / 12f;
            iHateAI_Starburst(new Vector2(dest.X, groundY - 8f), -MathHelper.PiOver2, 210f * iHateAI_EaseOut(t / 4f + .2f) * f + 20f,
                110f * f + 10f, 12, 9f * f + 1f, Edge, Color.Lerp(Gold, Snow, .5f), f);
        }
        for (int s = 0; s < 2; s++) {
            float deng = s == 0 ? 0f : 10f;
            float g = t - deng;
            if (g < 0f || g > 22f) continue;
            float f = 1f - g / 22f;
            for (int side = -1; side <= 1; side += 2)
                iHateAI_BlackBoltLine(new Vector2(dest.X, groundY - 4f), new Vector2(dest.X + side * (60f + g * 9f + s * 30f), groundY - 6f - s * 4f),
                    6, 7f, seed + 90 + s * 7 + side, 6f - s * 1.5f, f);
        }
        for (int a = 0; a < 2; a++) {
            float g = t - 10f - a * 10f;
            if (g < 0f || g > 12f) continue;
            float f = 1f - g / 12f;
            iHateAI_Starburst(new Vector2(dest.X, groundY - 10f), .2f + a, 90f * f + 10f, 46f * f, 8, 4f * f + .6f, Edge, Snow, f);
            iHateAI_Arc(new Vector2(dest.X, groundY - 6f), 50f + g * 9f, 16f + g * 2.5f, 0f, MathHelper.Pi * 1.05f,
                MathHelper.Pi * .9f, 4f * f, Edge * f);
            iHateAI_Arc(new Vector2(dest.X, groundY - 6f), 34f + g * 6f, 10f + g * 2f, 0f, MathHelper.Pi * 1.15f,
                MathHelper.Pi * .7f, 2.4f * f, Gold * f);
        }
    }

    // ---------- 黑雷追击 ----------
    internal static void iHateAI_Chaser(ReadOnlySpan<Vector2> history, int seed, float alpha, bool princess)
    {
        int n = Math.Min(history.Length, 10);
        if (n < 2) return;
        Span<Vector2> pts = stackalloc Vector2[10];
        for (int i = 0; i < n; i++) {
            Vector2 d = i < n - 1 ? history[i + 1] - history[i] : history[i] - history[i - 1];
            Vector2 nn = iHateAI_Perp(d.SafeNormalize(Vector2.UnitX));
            float off = i == n - 1 ? 0f : (iHateAI_Noise(seed + i * 5) - .5f) * 14f;
            pts[i] = history[i] + nn * off;
        }
        iHateAI_BlackBolt(pts[..n], 9f, alpha, princess, .35f);
        iHateAI_Flash4(history[n - 1], 13f, (princess ? PrincessEdge : Edge) * alpha, seed * .3f, 2.2f);
        iHateAI_Flash4(history[n - 1], 7f, Snow * alpha, seed * .3f, 1.1f);
    }

    internal static void iHateAI_BlackBurst(Vector2 p, float rotation, float size, float age, bool princess)
    {
        float f = 1f - iHateAI_Sat(age / 10f);
        if (f <= 0f) return;
        Color yan = princess ? PrincessEdge : Edge;
        if (age < 3f) iHateAI_Flash4(p, 34f * size, Snow * (1f - age / 3f), rotation, 4f * size);
        iHateAI_Starburst(p, rotation, 64f * size * iHateAI_EaseOut(age / 3f + .3f), 32f * size, 6, 5f * size * f + .5f, yan, Color.Lerp(Gold, Snow, .6f), f);
        for (int i = 0; i < 7; i++) {
            Vector2 d = (iHateAI_Noise(i + 3) * MathHelper.TwoPi).ToRotationVector2();
            float dist = (10f + age * (3f + iHateAI_Noise(i) * 4f)) * size;
            FranCelMesh.iHateAI_Needle(p + d * dist, d, (6f + iHateAI_Noise(i + 9) * 10f) * size * f, 1f, (i % 3 == 0 ? Gold : yan) * f, .3f);
        }
    }

    // ---------- 黑虎雷咆 ----------
    internal static void iHateAI_Roar(Vector2 start, Vector2 dir, float age, bool princess, int seed, float time)
    {
        const float xu = 18f;
        float fireEnd = princess ? 58f : 34f;
        float fadeEnd = fireEnd + 16f;
        Vector2 n = iHateAI_Perp(dir);
        Color yan = princess ? PrincessEdge : Edge;
        if (age < xu + 4f)
        {
            float p = iHateAI_Sat(age / xu);
            float a1 = age < xu ? iHateAI_Ease(age / 4f) : 1f - (age - xu) / 4f;
            float r = 22f + 8f * p;
            Span<Vector2> ring = stackalloc Vector2[9];
            for (int k = 0; k < 8; k++) {
                float rot = time * (k % 2 == 0 ? 2.2f : -1.8f) + k * MathHelper.Pi / 8f;
                for (int i = 0; i <= 8; i++) {
                    float a = i / 8f * MathHelper.Pi * 1.3f;
                    Vector2 ben = new(MathF.Cos(a) * r, MathF.Sin(a) * r * .42f);
                    ring[i] = start + ben.RotatedBy(rot) + n * ((iHateAI_Noise(seed + k * 9 + i) - .5f) * 4f);
                }
                iHateAI_BlackBolt(ring, 3.2f, a1 * .9f, princess, .8f);
            }
            for (int k = 0; k < 4; k++) {
                Vector2 bian = (k < 2 ? n : -n) * (k % 2 == 0 ? 1f : .6f);
                Vector2 from = start + bian * (110f * (1f - p) + 18f) - dir * 20f;
                FranCelMesh.iHateAI_Needle(from, (start - from).SafeNormalize(dir), 46f * (1f - p) + 10f, 2.2f, yan * a1, .2f);
            }
            iHateAI_Flash4(start, 12f + 6f * p, Gold * a1, time, 2f);
            iHateAI_Flash4(start, 6f, Snow * a1, time, 1f);
        }
        if (age < xu || age >= fadeEnd) return;
        float ft = age - xu;
        float fireLen = fireEnd - xu;
        float kuan = ft < 5f ? MathHelper.Lerp(26f, 84f, ft / 5f) : ft < fireLen ? MathHelper.Lerp(84f, 40f, (ft - 5f) / Math.Max(1f, fireLen - 5f)) : 40f;
        float extinguish = age >= fireEnd ? iHateAI_Sat((age - fireEnd) / 16f) : 0f;
        float chang = 720f * iHateAI_EaseOut(ft / 4f);
        iHateAI_Beam(start, dir, chang, kuan, extinguish, yan, seed);
        if (ft < 4f) iHateAI_Starburst(start, dir.ToRotation(), 120f, 60f, 8, 7f, yan, Snow, 1f - ft / 4f);
    }

    internal static void iHateAI_Beam(Vector2 start, Vector2 dir, float length, float width, float extinguish, Color edge, int seed)
    {
        const int bu1 = 26;
        Vector2 n = iHateAI_Perp(dir);
        ReadOnlySpan<float> widths = [1.18f, 1f, .62f, .3f, .12f];
        for (int layer = 0; layer < 5; layer++) {
            Color se = layer switch
            {
                0 => edge * .95f, 1 => Body, 2 => new Color(64, 30, 140), 3 => Color.Lerp(Gold, Snow, .5f), _ => Snow
            };
            Vector2 pl = default, pr = default;
            for (int i = 0; i <= bu1; i++) {
                float u = MathHelper.Lerp(extinguish, 1f, i / (float)bu1);
                float profile = MathF.Pow(iHateAI_Sat(u * 14f), .5f) * (1f - .25f * u);
                float chip = layer <= 1 ? .84f + .3f * iHateAI_Noise(seed + i * 3 + layer * 101 + (int)(u * 40f)) : 1f;
                float half = width * .5f * widths[layer] * profile * chip;
                Vector2 c = start + dir * (length * u) + n * ((iHateAI_Noise(seed + i) - .5f) * 3f);
                Vector2 l = c + n * half, r = c - n * half;
                if (i > 0) FranCelMesh.iHateAI_Quad(pl, l, r, pr, se);
                pl = l;
                pr = r;
            }
        }
        FranCelMesh.iHateAI_Needle(start + dir * length, dir, width * .9f, width * .2f, Snow, .1f);
    }

    // ---------- 觉醒·黑雷：开场 40 帧 + 持续 + 黑雷姬雷翼 ----------
    internal static void iHateAI_Awakening(Vector2 center, float footY, int facing, float age, float fade, bool princess, float time)
    {
        float ming = 1f - iHateAI_Sat(fade);
        Vector2 tou1 = center + new Vector2(facing * 2f, -16f);
        Vector2 tip = center + new Vector2(facing * 10f, -70f);
        if (age < 6f)
        {
            float p = age / 6f;
            for (int k = 0; k < 4; k++) {
                Vector2 d = (MathHelper.PiOver4 + k * MathHelper.PiOver2).ToRotationVector2();
                Vector2 from = tip + d * (90f * (1f - p) + 12f);
                FranCelMesh.iHateAI_Needle(from, -d, 40f * (1f - p) + 8f, 2f, Edge, .2f);
            }
        }
        if (age >= 6f && age < 14f)
        {
            float a = 1f - iHateAI_Sat((age - 10f) / 4f);
            iHateAI_BlackBoltLine(center - new Vector2(-20f, 640f), tou1, 14, 24f, 31 + (int)age, 30f * iHateAI_Sat((age - 5f) / 2f), a);
        }
        if (age >= 10f && age < 28f)
        {
            float rise = iHateAI_EaseOut((age - 10f) / 14f);
            float a = 1f - iHateAI_Sat((age - 22f) / 6f);
            Span<Vector2> helix = stackalloc Vector2[12];
            for (int s = 0; s < 3; s++) {
                for (int i = 0; i < 12; i++) {
                    float u = i / 11f;
                    float ang = u * MathHelper.TwoPi * 1.4f + s * MathHelper.TwoPi / 3f + age * .35f;
                    helix[i] = new Vector2(center.X + MathF.Cos(ang) * 17f, footY - u * 54f * rise - 4f);
                }
                iHateAI_BlackBolt(helix, 4.2f, a, princess, .5f);
            }
        }
        if (age >= 24f && age < 44f)
        {
            float t = (age - 24f) / 16f;
            float a = 1f - iHateAI_Sat((age - 36f) / 8f);
            iHateAI_Starburst(center, -MathHelper.PiOver2 + .2f, 240f * iHateAI_EaseOut(t * 1.6f), 130f * iHateAI_EaseOut(t * 1.6f), 8,
                8f * (1f - t * .6f), princess ? PrincessEdge : Edge, Color.Lerp(Gold, Snow, .5f), a);
            iHateAI_Arc(center, 70f + t * 120f, 26f + t * 36f, 0f, MathHelper.Pi * 1.02f, MathHelper.Pi * .96f, 6f * a, Edge * a);
            iHateAI_Arc(center, 40f + t * 170f, 18f + t * 40f, 0f, MathHelper.Pi * .02f, MathHelper.Pi * .9f, 3.4f * a, Gold * (.8f * a));
            for (int side = -1; side <= 1; side += 2)
                for (int l = 0; l < 2; l++)
                    iHateAI_BlackBoltLine(new Vector2(center.X, footY), new Vector2(center.X + side * (80f + 150f * t + l * 40f), footY - l * 5f),
                        7, 6f, 77 + side * 3 + l * 13 + (int)(age / 2f), 6f - l * 2f, a);
        }
        if (age < 24f) return;
        float on = iHateAI_Sat((age - 24f) / 8f) * ming;
        // 持续：两条缓慢环绕的黑电弧（每 30 帧换一次路径）、脚边浅电弧、金瞳。
        int epoch = (int)(time * 2f);
        Span<Vector2> orbit = stackalloc Vector2[8];
        for (int k = 0; k < 2; k++) {
            for (int i = 0; i < 8; i++) {
                float u = i / 7f;
                float ang = time * (k == 0 ? 1.6f : -1.3f) + k * MathHelper.Pi + u * 2.1f;
                float r = 30f + 6f * iHateAI_Noise(epoch * 17 + k * 7 + i);
                orbit[i] = center + new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r * .7f - 4f);
            }
            iHateAI_BlackBolt(orbit, 3.2f, on * .85f, princess, .9f);
        }
        // 身周向上攀爬的细黑雷（每 5 帧换一次路径）+ 两道淡残影剪影位的竖向电丝。
        int crawl = (int)(time * 12f);
        Span<Vector2> strand = stackalloc Vector2[6];
        for (int s = 0; s < (princess ? 4 : 3); s++) {
            float x0 = center.X + (iHateAI_Noise(crawl * 7 + s * 19) - .5f) * 40f;
            float rise = 30f + 40f * iHateAI_Noise(crawl * 3 + s);
            for (int i = 0; i < 6; i++)
                strand[i] = new Vector2(x0 + (iHateAI_Noise(crawl * 13 + s * 5 + i) - .5f) * 14f, footY - 6f - i / 5f * rise - 8f);
            iHateAI_BlackBolt(strand, 2.4f, on * (.5f + .5f * iHateAI_Noise(crawl + s * 2)), princess, .2f);
        }
        for (int g = 1; g <= 2; g++) {
            Vector2 ghost = center - new Vector2(facing * 14f * g, 0f);
            float ga = on * (.22f / g);
            iHateAI_BlackBoltLine(ghost + new Vector2(0f, -26f), ghost + new Vector2(0f, 22f), 4, 5f, crawl + g * 31, 5f, ga, princess);
        }
        float flick = (time * 6f) % 1f;
        iHateAI_BlackBoltLine(new Vector2(center.X - 22f, footY - 2f), new Vector2(center.X + 24f, footY - 3f), 5, 4f, epoch * 3 + 1, 2.4f, on * (1f - flick) * .7f, princess);
        Vector2 eye = tou1 + new Vector2(facing * 3f, 0f);
        float boing = .8f + .2f * MathF.Sin(time * 7f);
        iHateAI_Flash4(eye, 7f * boing, Gold * on, .0f, 1.3f);
        iHateAI_Flash4(eye + new Vector2(facing * -4f, 0f), 5f * boing, Gold * (.8f * on), .0f, 1f);
        if (princess)
        {
            iHateAI_Flash4(eye + new Vector2(facing * 6f, -5f), 3.2f, Snow * on, .4f, .8f);
            iHateAI_Flash4(eye + new Vector2(facing * -8f, -4f), 3.2f, Snow * on, .4f, .8f);
            float unfold = iHateAI_EaseOut((age - 30f) / 8f) * ming;
            if (unfold > .01f) iHateAI_Wings(center + new Vector2(-facing * 6f, -8f), time, unfold, on);
        }
    }

    internal static void iHateAI_Wings(Vector2 back, float time, float unfold, float alpha)
    {
        for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 3; k++) {
                float sway = MathF.Sin(time * 2.2f + k * .7f) * .06f;
                float jiao = -MathHelper.PiOver2 + side * (.55f + k * .43f + sway) * unfold;
                Vector2 dir = jiao.ToRotationVector2();
                Vector2 c = back + dir * ((22f + k * 13f) * unfold);
                iHateAI_Crescent(c, dir, (26f + k * 9f) * (.4f + .6f * unfold), Body, PrincessEdge, Color.Lerp(PrincessEdge, Snow, .5f),
                    alpha * (.95f - k * .15f), .7f + .3f * unfold, 13 + k + side);
            }
    }


    // ---------- 觉醒·黑雷：每拍从空中劈下的黑雷（前兆 6 帧 → 主雷柱 → 落地冲击 → 余电） ----------
    internal const int SkyStrikeWarn = 6, SkyStrikeLife = 30;

    internal static void iHateAI_AwakeningSkyStrike(Vector2 dest, float groundY, float age, int seed, bool princess, float time)
    {
        Color yan = princess ? PrincessEdge : Edge;
        float bei = princess ? 1.25f : 1f;
        Vector2 di = new(dest.X, groundY);
        Vector2 sky = new(dest.X + (iHateAI_Noise(seed + 2) - .5f) * 90f, Math.Min(dest.Y - 260f, groundY - 460f));
        if (age < SkyStrikeWarn)
        {
            // 前兆：天空裂纹沿水平方向撕开 + 细光向裂口汇聚；地面只有两排短针标记落点，不画圈。
            float p = age / SkyStrikeWarn;
            float a = iHateAI_Ease(age / 3f);
            for (int side = -1; side <= 1; side += 2)
                iHateAI_BlackBoltLine(sky, sky + new Vector2(side * (40f + 90f * p) * bei, 14f * iHateAI_Noise(seed + side + 5)), 5, 7f,
                    seed + side * 3 + (int)age / 2, 2.2f + 1.6f * p, a, princess);
            for (int k = 0; k < 6; k++) {
                Vector2 d = (MathHelper.TwoPi * k / 6f + seed * .37f).ToRotationVector2();
                FranCelMesh.iHateAI_Needle(sky + d * (110f * (1f - p) + 14f), -d, 26f * (1f - p) + 6f, 1.6f, yan * a, .2f);
            }
            iHateAI_Flash4(sky, (10f + 18f * p) * bei, Color.Lerp(yan, Snow, .4f) * a, time, 1.4f);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 1; i <= 4; i++)
                    FranCelMesh.iHateAI_Needle(di + new Vector2(side * (i * 30f + 8f) * bei * (1.2f - .2f * p), -3f),
                        new Vector2(-side, 0f), 16f, 2.4f, yan * (a * (1f - i * .14f)), 0f);
            // 落点上方：两道自天而降的细引导线 + 目标头顶的小四芒聚光。
            for (int side = -1; side <= 1; side += 2) {
                Vector2 to = Vector2.Lerp(sky, dest, .2f + .75f * p) + new Vector2(side * 6f, 0f);
                float len = Vector2.Distance(Vector2.Lerp(sky, dest, .15f), to);
                FranCelMesh.iHateAI_Needle(to, -Vector2.UnitY, len, 1.6f, Color.Lerp(yan, Snow, .3f) * (a * .8f), .06f);
            }
            iHateAI_Flash4(dest - new Vector2(0f, 40f), (8f + 10f * p) * bei, Gold * a, time * 2f, 1.2f);
            return;
        }
        float t = age - SkyStrikeWarn;
        // 主雷柱：cel 平涂分层（紫边 → 黑芯 → 金白芯）+ 分叉细雷 + 一条错位副雷。
        float main = iHateAI_Sat((12f - t) / 6f);
        if (main > 0f)
        {
            Span<Vector2> pts = stackalloc Vector2[16];
            int n = iHateAI_Zig(pts, sky, di, 13, 24f * bei, seed + (int)(t / 3f));
            float w = 34f * bei * (t < 2f ? .6f + .2f * t : 1f) * (.5f + .5f * main);
            iHateAI_BlackBolt(pts[..n], w, main, princess, .3f);
            for (int b = 0; b < (princess ? 4 : 3); b++) {
                Vector2 from = pts[3 + b * 3];
                float bian = (b % 2 == 0 ? -1f : 1f);
                iHateAI_BlackBoltLine(from, from + new Vector2(bian * (60f + 50f * iHateAI_Noise(seed + b * 7)) * bei, 90f + 40f * iHateAI_Noise(seed + b)),
                    6, 9f, seed + 40 + b, 7f * bei, main * .9f, princess);
            }
            Vector2 pian = new((iHateAI_Noise(seed + 9) - .5f) * 50f, 0f);
            iHateAI_BlackBoltLine(sky + pian * 2f, di + pian, 11, 18f, seed + 77, 9f * bei, main * .6f, princess);
        }
        // 落地冲击：四芒闪 + 放射针 + 地面横向电弧 + 碎光，不用扩散圆环。
        if (t < 9f)
        {
            float k = 1f - t / 9f;
            iHateAI_Flash4(di + new Vector2(0f, -10f), (90f + 60f * iHateAI_EaseOut(t / 3f)) * bei * k, Snow * k, 0f, 7f * k + 1f);
            iHateAI_Starburst(di + new Vector2(0f, -6f), -MathHelper.PiOver2, 230f * bei * iHateAI_EaseOut(t / 3f + .25f) * k + 20f,
                90f * bei * k + 10f, 10, 8f * k + 1f, yan, Color.Lerp(Gold, Snow, .5f), k);
        }
        for (int wave = 0; wave < 2; wave++) {
            float g = t - wave * 4f;
            if (g < 0f || g > 16f) continue;
            float k = 1f - g / 16f;
            for (int side = -1; side <= 1; side += 2)
                iHateAI_BlackBoltLine(di + new Vector2(0f, -3f), di + new Vector2(side * (70f + g * 13f + wave * 30f) * bei, -4f - wave * 6f),
                    7, 9f, seed + 90 + wave * 7 + side + (int)(g / 3f), (9f - wave * 3f) * bei, k, princess);
        }
        if (t < 18f)
        {
            float k = 1f - t / 18f;
            for (int c = 0; c < (princess ? 12 : 9); c++) {
                float ang = -MathHelper.PiOver2 + (iHateAI_Noise(seed + c * 13) - .5f) * 2.6f;
                Vector2 d = ang.ToRotationVector2();
                float dist = (30f + 150f * iHateAI_EaseOut(t / 10f)) * (.5f + .5f * iHateAI_Noise(seed + c * 5)) * bei;
                Vector2 p0 = di + d * dist + new Vector2(0f, t * t * .25f);
                FranCelMesh.iHateAI_Needle(p0, d, 16f * k + 4f, 2.6f * k + .6f, (c % 3 == 0 ? Gold : c % 3 == 1 ? yan : Snow) * k, .3f);
            }
        }
        // 余电：落点附近闪烁的短电弧，逐渐熄灭。
        if (t >= 8f && t < SkyStrikeLife - SkyStrikeWarn)
        {
            float k = 1f - (t - 8f) / (SkyStrikeLife - SkyStrikeWarn - 8f);
            int epoch = (int)(t / 3f);
            for (int r = 0; r < 3; r++) {
                Vector2 c0 = di + new Vector2((iHateAI_Noise(seed + epoch * 11 + r) - .5f) * 160f * bei, -6f - iHateAI_Noise(seed + r + epoch) * 24f);
                iHateAI_BlackBoltLine(c0, c0 + new Vector2((iHateAI_Noise(seed + r * 3 + epoch) - .5f) * 50f, -18f - 20f * iHateAI_Noise(seed + epoch + r * 5)),
                    4, 5f, seed + epoch * 5 + r, 2.4f, k * (epoch % 2 == 0 ? 1f : .55f), princess);
            }
        }
    }

    /// <summary>大招氛围：屏幕四边的冷紫暗角（分层平涂带，不是全屏滤镜）。screen 是屏幕左上角世界坐标。</summary>
    internal static void iHateAI_AwakeningVignette(Vector2 screen, float width, float height, float strength, bool princess, float time)
    {
        if (strength <= .01f) return;
        Color tone = princess ? new Color(26, 14, 52) : new Color(12, 6, 28);
        float boing = .9f + .1f * MathF.Sin(time * 2.4f);
        const int bands = 7;
        for (int i = 0; i < bands; i++) {
            float inset = i * 18f;
            float thick = 18f;
            Color c = tone * (strength * boing * .2f * (1f - i / (float)bands));
            Vector2 tl = screen + new Vector2(inset), tr = screen + new Vector2(width - inset, inset);
            Vector2 bl = screen + new Vector2(inset, height - inset), br = screen + new Vector2(width - inset, height - inset);
            FranCelMesh.iHateAI_Quad(tl, tr, tr + new Vector2(-thick, thick), tl + new Vector2(thick, thick), c);
            FranCelMesh.iHateAI_Quad(bl + new Vector2(thick, -thick), br + new Vector2(-thick, -thick), br, bl, c);
            FranCelMesh.iHateAI_Quad(tl, tl + new Vector2(thick, thick), bl + new Vector2(thick, -thick), bl, c);
            FranCelMesh.iHateAI_Quad(tr + new Vector2(-thick, thick), tr, br, br + new Vector2(-thick, -thick), c);
        }
    }


    // ---------- 冲刺（克眼 / 双子强化）：黑刃残影 + 黑雷拖尾 + 速度线；撞击（弹开）与贯穿斩两种落点 ----------
    internal static void iHateAI_DashStreak(ReadOnlySpan<Vector2> history, Vector2 dir, float alpha, bool upgraded, int seed, float time)
    {
        if (history.Length < 2 || alpha <= .01f) return;
        Color yan = upgraded ? PrincessEdge : Edge;
        Vector2 fa = new(-dir.Y, dir.X);
        // 拖尾主体：墨边 → 紫边 → 白芯，越旧越细（不是一根直棍：沿历史点走、两端收尖）。
        iHateAI_Strip(history, 30f * (upgraded ? 1.25f : 1f), Ink * (.75f * alpha), 1f, 6f);
        iHateAI_Strip(history, 20f * (upgraded ? 1.25f : 1f), yan * (.85f * alpha), 1f, 4f);
        iHateAI_Strip(history, 6f * (upgraded ? 1.3f : 1f), Color.Lerp(Gold, Snow, upgraded ? .3f : .75f) * alpha, 1f, 1.5f);
        // 残影：三帧前倾的身形剪影（平涂平行四边形），越早越淡。
        for (int g = 1; g <= 3; g++) {
            int hao = Math.Max(0, history.Length - 1 - g * 2);
            Vector2 c = history[hao];
            float a = alpha * (.42f - g * .11f);
            Vector2 up = -Vector2.UnitY * 22f, lean = dir * 7f;
            FranCelMesh.iHateAI_Quad(c + up + lean - fa * 0f - dir * 8f, c + up + lean + dir * 4f, c - up + dir * 6f, c - up - dir * 9f,
                Color.Lerp(yan, Ink, .45f) * a);
        }
        // 黑雷：强化后两条沿拖尾爬行的细雷。
        if (upgraded)
            for (int k = 0; k < 2; k++)
                iHateAI_BlackBoltLine(history[0] + fa * (k == 0 ? 10f : -10f), history[^1] + fa * (k == 0 ? 6f : -6f), 6, 7f,
                    seed + k * 13 + (int)(time * 20f), 3f, alpha * .9f, true);
        // 速度线：头部后方 6 根错位细针。
        Vector2 tou1 = history[^1];
        for (int i = 0; i < 6; i++) {
            float off = (iHateAI_Noise(seed + i * 7) - .5f) * 56f;
            float len = 40f + 50f * iHateAI_Noise(seed + i * 3);
            FranCelMesh.iHateAI_Needle(tou1 - dir * (24f + 30f * iHateAI_Noise(seed + i)) + fa * off, -dir, len, 1.4f, Snow * (.5f * alpha), .05f);
        }
        iHateAI_Flash4(tou1 + dir * 10f, 14f * (upgraded ? 1.3f : 1f), Color.Lerp(yan, Snow, .5f) * alpha, time * 3f, 1.6f);
    }

    internal static void iHateAI_DashImpact(Vector2 p, Vector2 dir, float age, bool pierce, int seed)
    {
        float k = 1f - iHateAI_Sat(age / 16f);
        if (k <= 0f) return;
        Vector2 fa = new(-dir.Y, dir.X);
        if (!pierce)
        {
            // 撞击弹开：正面四芒闪 + 偏向冲刺方向的放射针 + 背向月牙 + 碎片。
            iHateAI_Flash4(p, (70f + 30f * iHateAI_EaseOut(age / 3f)) * k, Snow * k, dir.ToRotation(), 5f * k + 1f);
            iHateAI_Starburst(p, dir.ToRotation(), 120f * iHateAI_EaseOut(age / 3f + .2f) * k + 16f, 54f * k + 8f, 8, 6f * k + 1f, Edge, Color.Lerp(Gold, Snow, .5f), k);
            iHateAI_Crescent(p - dir * 10f, -dir, 46f + 30f * iHateAI_EaseOut(age / 6f), Ink, Edge, Snow, k * .9f, .8f, seed);
            for (int c = 0; c < 7; c++) {
                float ang = (-dir).ToRotation() + (iHateAI_Noise(seed + c * 11) - .5f) * 2.2f;
                Vector2 d = ang.ToRotationVector2();
                FranCelMesh.iHateAI_Needle(p + d * (20f + 90f * iHateAI_EaseOut(age / 10f)) * (.6f + .4f * iHateAI_Noise(seed + c)), d, 14f * k + 3f, 2.4f * k + .5f,
                    (c % 2 == 0 ? Edge : Gold) * k, .3f);
            }
            return;
        }
        // 贯穿：沿冲刺方向的长斩线（先成线、再从中间裂开）+ 前方飞散碎光 + 两道短黑雷。
        float open = iHateAI_EaseOut(age / 5f);
        float len = 150f + 60f * open;
        for (int side = -1; side <= 1; side += 2) {
            Vector2 pian = fa * side * 5f * open;
            FranCelMesh.iHateAI_Needle(p + pian, dir, len * .55f, 7f * k, Ink * k, 1f);
            FranCelMesh.iHateAI_Needle(p + pian, dir, len * .52f, 4.4f * k, Edge * k, 1f);
            FranCelMesh.iHateAI_Needle(p + pian, dir, len * .48f, 1.6f * k, Snow * k, 1f);
        }
        iHateAI_Flash4(p, 50f * k, Snow * k, dir.ToRotation(), 3f * k + .8f);
        for (int c = 0; c < 6; c++) {
            float ang = dir.ToRotation() + (iHateAI_Noise(seed + c * 5) - .5f) * 1.4f;
            Vector2 d = ang.ToRotationVector2();
            FranCelMesh.iHateAI_Needle(p + d * (30f + 110f * iHateAI_EaseOut(age / 10f)) * (.5f + .5f * iHateAI_Noise(seed + c * 3)), d, 16f * k + 3f, 2f * k + .5f,
                (c % 2 == 0 ? PrincessEdge : Gold) * k, .3f);
        }
        if (age < 8f)
            for (int s = -1; s <= 1; s += 2)
                iHateAI_BlackBoltLine(p, p + dir * 70f + fa * s * 40f, 4, 6f, seed + s, 3.2f, k, true);
    }

    // ---------- 形态变形残影 / 分体创造本体（精灵，需在 SpriteBatch 进行中调用） ----------
    internal static void iHateAI_BladeSprite(Texture2D texture, Vector2 grip, Vector2 edge, Color tint, float alpha, bool outline)
    {
        float chang = edge.Length();
        if (chang < 2f || alpha <= .01f) return;
        Vector2 dir = edge / chang;
        float rot = dir.ToRotation() + MathHelper.PiOver4;
        Vector2 yuan = texture.Size() * new Vector2(.1f, .9f);
        float bei = chang / (texture.Size().Length() * .90f);
        Vector2 p = grip - Main.screenPosition;
        if (outline)
            for (int i = 0; i < 4; i++)
                Main.spriteBatch.Draw(texture, p + (i * MathHelper.PiOver2).ToRotationVector2() * 1.6f, null, Ink * alpha, rot,
                    yuan, bei, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(texture, p, null, tint * alpha, rot, yuan, bei, SpriteEffects.None, 0f);
    }

    internal const int CloneLaunch = 8;
    internal static float iHateAI_CloneAngle(float age) => -1.1f * (1f - iHateAI_Ease((age - 2f) / (CloneLaunch - 2f)));

    // 小刀原图朝右，护手在四分之一处。再补 45 度它就歪了啊啊啊。
    internal static void iHateAI_MiniBlade(Texture2D blade, Vector2 center, float angle, float alpha)
    {
        if (alpha <= 0) return;
        Main.spriteBatch.Draw(blade, center - Main.screenPosition, null, Color.White * alpha, angle,
            blade.Size() * .5f, 1f, SpriteEffects.None, 0);
    }

    internal static void iHateAI_DrawClone(Texture2D blade, Vector2 center, Vector2 axis, int side, float age)
    {
        // 交棒啦，飞出去那把已经接手了。
        if (age >= CloneLaunch) return;
        float pivot = blade.Width * .25f;
        Vector2 grip = center - axis * pivot;
        for (int i = 2; i >= 0; i--) {
            float t = age - i;
            float jiao = axis.ToRotation() + side * iHateAI_CloneAngle(t);
            float a1 = iHateAI_Sat(t / 5f) * (i == 0 ? .9f : i == 1 ? .16f : .07f);
            iHateAI_MiniBlade(blade, grip + jiao.ToRotationVector2() * pivot, jiao, a1);
        }
    }

    // ---------- 蓄力激光（血肉墙）：剑握在手中震颤吸能 → 左键放出约 8 格粗的直线剑光 ----------
    // 风格对齐左右键剑气：平涂分层（墨边 → 深蓝 → 青 → 淡青 → 白芯）、两端收尖、速度线与月牙，不做渐变光柱与多重光环。
    private static readonly Color LzDark = new(26, 64, 168), LzAccent = new(120, 220, 255), LzPale = new(228, 250, 255);

    // Здесь же гоняем тест D3D. Не рисуем для теста второй лазер.
    internal static void iHateAI_HeldLaser(Texture2D blade, Vector2 grip, Vector2 dir, int state, int timer, float time, int identity)
    {
        float xu = iHateAI_Sat(timer / (float)Laser.ChargeTime);
        bool hao = timer >= Laser.ChargeTime;
        float shake = state == 0 ? (1.2f + 2.4f * xu) : state == 1 ? 1.4f : 0f;
        Vector2 jitter = shake > 0f ? new Vector2(MathF.Sin(time * 91f), MathF.Cos(time * 77f)) * shake : Vector2.Zero;
        float a1 = state == 2 ? 1f - timer / (float)Laser.RecoverTime : 1f;
        iHateAI_BladeSprite(blade, grip + jitter, dir * 92f, Color.White, a1, true);
        Vector2 tip = grip + jitter + dir * 86f;
        if (state == 0)
            iHateAI_LaserCharge(tip, dir, xu, hao, time, identity * 7);
        else {
            float open = state == 1 ? timer / 6f : 1f;
            float dan = state == 1 ? Math.Clamp((Laser.FireTime - timer) / 12f, 0f, 1f) : 0f;
            float chang = iHateAI_DrawLength(tip, dir);
            iHateAI_LaserBeam(tip, dir, chang, Laser.BeamWidth, open, dan, time, identity * 13);
        }
        FranCelMesh.iHateAI_FlushHeld();
    }

    private static float iHateAI_DrawLength(Vector2 start, Vector2 dir)
    {
        // 只画到屏幕外 160px：在屏幕矩形四个角上取沿 dir 的最远投影。
        Vector2 tl = Main.screenPosition - new Vector2(160f), br = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) + new Vector2(160f);
        float zuijia = 200f;
        Span<Vector2> corners = stackalloc Vector2[4] { tl, new(br.X, tl.Y), br, new(tl.X, br.Y) };
        foreach (Vector2 c in corners) zuijia = Math.Max(zuijia, Vector2.Dot(c - start, dir));
        return Math.Min(zuijia, Laser.BeamLength);
    }

    internal static void iHateAI_LaserCharge(Vector2 tip, Vector2 dir, float progress, bool ready, float time, int seed)
    {
        progress = iHateAI_Sat(progress);
        Vector2 n = iHateAI_Perp(dir);
        // 吸入：12 根细针从外圈朝剑尖收拢（每根有自己的相位，收到中心就从外圈重来）。
        for (int i = 0; i < 12; i++) {
            float pai = (time * (1.1f + .9f * progress) + iHateAI_Noise(seed + i * 5)) % 1f;
            float ang = iHateAI_Noise(seed + i * 11) * MathHelper.TwoPi + i * .52f;
            Vector2 d = ang.ToRotationVector2();
            float banjing = MathHelper.Lerp(150f, 14f, iHateAI_EaseOut(pai)) * (.75f + .25f * progress);
            float a = iHateAI_Sat(pai * 4f) * iHateAI_Sat((1f - pai) * 5f) * (.45f + .55f * progress);
            Vector2 p = tip + d * banjing;
            FranCelMesh.iHateAI_Needle(p, -d, 18f + 26f * progress, 1.6f + 1.4f * progress, (i % 3 == 0 ? Snow : LzAccent) * a, .25f);
        }
        // 两道绕剑尖旋转的月牙（左右键剑气的弧形语言）。
        for (int k = 0; k < 2; k++) {
            float rot = time * (5f + 4f * progress) + k * MathHelper.Pi;
            iHateAI_Crescent(tip, rot.ToRotationVector2(), 26f + 18f * progress, Ink, LzAccent, LzPale, (.35f + .5f * progress), .55f, seed + k);
        }
        // 剑尖核心：随蓄力变大；蓄满后改为稳定的四芒呼吸 + 横向细针（提示“可以按左键了”）。
        float boing = .5f + .5f * MathF.Sin(time * (ready ? 9f : 16f));
        iHateAI_Flash4(tip, (16f + 30f * progress) * (ready ? .9f + .2f * boing : 1f), Color.Lerp(LzAccent, Snow, .5f + .5f * progress), time * 2f, 2.4f + 2f * progress);
        iHateAI_Flash4(tip, (8f + 14f * progress), Snow, time * 2f + MathHelper.PiOver4, 1.6f);
        if (ready)
        {
            FranCelMesh.iHateAI_Needle(tip, dir, 70f + 20f * boing, 3f, LzAccent * .8f, .2f);
            FranCelMesh.iHateAI_Needle(tip, n, 26f, 1.6f, Snow * .7f, 1f);
        }
    }

    /// <summary>open 0→1（前 6 帧张开），fade 1→0（最后 12 帧收束成白芯后熄灭）。length 由调用方给到屏幕外即可。</summary>
    internal static void iHateAI_LaserBeam(Vector2 start, Vector2 dir, float length, float width, float open, float fade, float time, int seed)
    {
        if (length < 8f || fade <= .01f) return;
        Vector2 n = iHateAI_Perp(dir);
        float w = width * iHateAI_EaseOut(open) * MathHelper.Lerp(.25f, 1f, iHateAI_Ease(fade));
        int bu1 = Math.Clamp((int)(length / 90f), 6, 48);
        ReadOnlySpan<float> widths = [1.1f, 1f, .74f, .46f, .2f];
        for (int layer = 0; layer < 5; layer++) {
            Color se = layer switch { 0 => Ink * .9f, 1 => LzDark, 2 => LzAccent, 3 => LzPale, _ => Snow };
            if (layer <= 1) se *= iHateAI_Ease(fade);
            Vector2 pl = default, pr = default;
            for (int i = 0; i <= bu1; i++) {
                float u = i / (float)bu1;
                float along = length * u;
                // 起点 70px 内收尖（剑气的尖头感），其后边缘按段做轻微的“切割感”宽度起伏。
                float tou1 = MathF.Sqrt(iHateAI_Sat(along / 70f));
                float chip = layer <= 2 ? 1f + .07f * MathF.Sin(time * 22f + i * 1.7f + layer) + .05f * (iHateAI_Noise(seed + i * 3 + layer * 31) - .5f) : 1f;
                float half = w * .5f * widths[layer] * tou1 * chip;
                Vector2 c = start + dir * along;
                Vector2 l = c + n * half, r = c - n * half;
                if (i > 0) FranCelMesh.iHateAI_Quad(pl, l, r, pr, se);
                pl = l;
                pr = r;
            }
        }
        // 光内速度线：沿光束向前流动的白/淡青细针。
        for (int i = 0; i < 16; i++) {
            float pai = (time * 2.6f + iHateAI_Noise(seed + i * 13)) % 1f;
            float along = pai * length;
            float off = (iHateAI_Noise(seed + i * 7) - .5f) * w * .62f;
            float len = 90f + 140f * iHateAI_Noise(seed + i * 17);
            FranCelMesh.iHateAI_Needle(start + dir * along + n * off, dir, len, 1.6f + 2.2f * iHateAI_Noise(seed + i), (i % 2 == 0 ? Snow : LzPale) * (.7f * fade), .2f);
        }
        // 边缘碎光：两侧外飘的短针。
        for (int i = 0; i < 10; i++) {
            float phase = (time * 1.4f + iHateAI_Noise(seed + i * 23)) % 1f;
            float along = iHateAI_Noise(seed + i * 29) * Math.Min(length, 1400f);
            float bian = i % 2 == 0 ? 1f : -1f;
            Vector2 p = start + dir * along + n * bian * (w * .5f + 10f + 40f * phase);
            FranCelMesh.iHateAI_Needle(p, (dir * .6f + n * bian * .8f).SafeNormalize(dir), 22f * (1f - phase) + 4f, 2f, LzAccent * ((1f - phase) * fade), .3f);
        }
        // 剑尖出口：四芒闪 + 一对朝前张开的月牙（与右键回切同语言）。
        float boing = .5f + .5f * MathF.Sin(time * 30f);
        iHateAI_Flash4(start, (w * .95f + 20f) * (.9f + .1f * boing), Snow * fade, dir.ToRotation(), w * .16f + 3f);
        for (int s = -1; s <= 1; s += 2)
            iHateAI_Crescent(start + dir * 10f, (dir + n * s * .55f).SafeNormalize(dir), w * .62f + 14f, Ink, LzAccent, LzPale, .85f * fade, .7f, seed + s);
    }
}
