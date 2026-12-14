using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Core.Graphics;

// Opaque cel bands and split tips need alpha blending even on bright backgrounds.
// A single untextured triangle batch per blade keeps the glints sharp at any zoom.
internal static class FlyingBladeRenderer
{
    private static readonly Color Ink = new(10, 17, 41), Snow = new(249, 255, 255);
    private static readonly Color Gold = new(255, 161, 49);
    // 石巨人后「潜在能力解放」改造成觉醒·黑雷：Charged 的金色换成黑雷紫边。离线渲染与旧世界保持 false。
    internal static bool BlackThunderPalette;
    private static readonly Color Violet = new(140, 92, 255), VioletDark = new(40, 18, 96);
    private static Color ChargedTint => BlackThunderPalette ? Violet : Gold;

    internal static void iHateAI_Unload()
    {
        FranCelMesh.iHateAI_Unload();
    }

    internal static Color iHateAI_Tint(FlightMotion m) => m.Charged ? ChargedTint : m.Element switch
    {
        1 => new(25, 244, 186), 2 => new(255, 108, 40), 3 => new(147, 111, 255), _ => new(1, 188, 255)
    };
    private static float iHateAI_Sat(float x) => Math.Clamp(x, 0, 1);
    private static float iHateAI_Noise(int i) {
        uint x = unchecked((uint)i * 747796405u + 2891336453u);
        x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
        return ((x >> 22) ^ x) % 65536 / 65536f;
    }
    private static Vector2 iHateAI_Perp(Vector2 a) => new(-a.Y, a.X);

    internal static void iHateAI_Draw(FlightMotion m, BladePose pose, float t, Vector2 hand,
        Texture2D texture, Texture2D glow)
    {
        float chang = pose.Edge.Length();
        if (!float.IsFinite(chang) || chang < 2f || chang > 640) return;
        Color liang = iHateAI_Tint(m);
        if (m.Slash) iHateAI_Slash(m, pose, t, liang);
        else if (m.Beat != FlightBeat.Rest) iHateAI_Launch(m, pose, t, hand, liang);
        Vector2 dir = pose.Edge / chang;
        float a1 = m.Beat == FlightBeat.Rest ? iHateAI_Sat(1 - t / 6f) : 1f;
        if (m.Element != 0 || m.Charged)
        {
            Vector2 n = iHateAI_Perp(dir);
            for (int i = -1; i <= 1; i += 2) {
                FranCelMesh.iHateAI_Needle(pose.Grip + pose.Edge * .62f + n * (i * chang * .043f), dir, chang * .55f,
                    chang * .024f, liang * (.88f * a1), .9f);
                FranCelMesh.iHateAI_Needle(pose.Grip + pose.Edge * .7f + n * (i * chang * .049f), dir, chang * .4f,
                    chang * .009f, Snow * a1, 1.1f);
            }
        }
        FranCelMesh.iHateAI_FlushHeld();
        float rot = dir.ToRotation() + MathHelper.PiOver4;
        Vector2 yuan = new(.1f, .9f);
        Vector2 p = pose.Grip - Main.screenPosition;
        float bei = chang / (texture.Size().Length() * .90f);
        // 大剑原图是斜的，转轴在金护手附近。小剑可别照抄。
        for (int i = 0; i < 4; i++)
            Main.spriteBatch.Draw(texture, p + (i * MathHelper.PiOver2).ToRotationVector2() * 1.35f, null,
                Ink * a1, rot, texture.Size() * yuan, bei, SpriteEffects.None, 0);
        Main.spriteBatch.Draw(texture, p, null, Color.White * a1, rot, texture.Size() * yuan, bei, SpriteEffects.None, 0);
        Main.spriteBatch.Draw(glow, p, null, Color.Lerp(liang, Snow, .66f) * (a1 * .78f), rot,
            glow.Size() * yuan, bei * texture.Size().Length() / glow.Size().Length(), SpriteEffects.None, 0);
    }

    // Those chips belong to the strip. No dancing around when the player turns.
    private static readonly Vector2[] Wide = iHateAI_Profile(44), Detail = iHateAI_Profile(10), Fringe = iHateAI_Profile(8);
    private static Vector2[] iHateAI_Profile(int steps) {
        var result = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) {
            float v = i / (float)steps;
            result[i] = new(MathF.Pow(MathF.Sin(v * 2.59f), .85f),
                MathF.Pow(iHateAI_Noise(i + 23), 3f) * MathF.Sin(v * MathHelper.Pi));
        }
        return result;
    }

    private static void iHateAI_Slash(FlightMotion m, BladePose pose, float t, Color accent)
    {
        float power = iHateAI_Sat((t - (m.Heavy ? 4f : 2f)) * .5f) *
            iHateAI_Sat(m.Heavy ? (15f - t) / 4f : (11f - t) / 3f);
        float head = m.iHateAI_Angle(t);
        float tail = m.iHateAI_Angle(t - (m.Heavy ? 5f : 4f));
        if (m.Heavy && t >= 13)
        {
            float glint = iHateAI_Sat(MathF.Sin((t - 13f) * .68f));
            FranCelMesh.iHateAI_Needle(pose.Grip, m.Axis, 44, 1.6f, accent * glint, 1);
            FranCelMesh.iHateAI_Needle(pose.Grip, m.Normal, 24, 2.3f, Snow * glint, 1);
        }
        if (power <= .015f || Math.Abs(tail - head) < .012f) return;
        float width = (m.Heavy ? .38f : .24f) * (m.Charged ? 1.16f : 1);
        Color dark = m.Charged && BlackThunderPalette ? VioletDark : m.Charged || m.Element == 2 ? new(174, 33, 31) :
            m.Element == 1 ? new(9, 106, 160) : new(37, 63, 201);
        Color pale = Color.Lerp(accent, Snow, .55f);
        Vector2 x = m.iHateAI_Arc(0) * m.Reach, y = m.iHateAI_Arc(MathHelper.PiOver2) * m.Reach;
        Vector2 iHateAI_Radial(float u)
        {
            var (sin, cos) = MathF.SinCos(MathHelper.Lerp(tail, head, u));
            return x * cos + y * sin;
        }

        void iHateAI_Band(float lo, float hi, float radius, float thickness, Color color, Vector2[] profile, float rough = 0) =>
            FranCelMesh.iHateAI_Band(pose.Grip, x, y, tail, head, power, lo, hi, radius, thickness, color, profile, rough);
        iHateAI_Band(0, 1, 1.032f, width * 1.32f, Ink * .92f, Wide);
        iHateAI_Band(.026f, 1, 1.019f, width * 1.22f, dark, Wide);
        iHateAI_Band(.03f, 1, 1.01f, width * 1.04f, accent, Wide, .026f);
        iHateAI_Band(.05f, 1, 1.002f, width * .78f, pale, Wide, .04f);
        iHateAI_Band(.09f, 1, .997f, width * .50f, Snow, Wide, .02f);
        for (int i = 0; i < 19; i++) {
            float end = .36f + .64f * iHateAI_Noise(i + 19);
            iHateAI_Band(Math.Max(.015f, end - .13f - iHateAI_Noise(i) * .32f), end, .72f + iHateAI_Noise(i+47) * .24f,
                .005f + iHateAI_Noise(i+9) * .021f, (i % 3 == 1 ? Ink : i % 2 == 1 ? pale : Snow) * .7f, Detail);
        }
        for (int i = 0; i < 8; i++) {
            float end = .20f + .74f * iHateAI_Noise(i);
            iHateAI_Band(end - .24f, end, 1.043f + iHateAI_Noise(i+77) * .076f, .006f + iHateAI_Noise(i+71) * .011f,
                (i % 3 == 0 ? Snow : pale) * .9f, Fringe);
        }
        for (int i = 0; i < 21; i++) {
            float u = iHateAI_Noise(i+21), r = 1.05f + iHateAI_Noise(i)*.17f;
            Vector2 radial = iHateAI_Radial(u);
            Vector2 p = pose.Grip + radial * r;
            FranCelMesh.iHateAI_Needle(p, (iHateAI_Radial(u+.012f) - radial).SafeNormalize(m.Axis),
                (5 + iHateAI_Noise(i+122) * 16f) * m.Radius / 215f, .55f + iHateAI_Noise(i+7), (i % 2 == 0 ? pale : Snow) * power);
        }
        if (m.Heavy && t >= 7 && t < 13)
        {
            float flash = iHateAI_Sat((13 - t) / 6f);
            Vector2 center = m.iHateAI_StrikePoint(pose.Grip);
            FranCelMesh.iHateAI_Needle(center, m.Axis, m.Radius * 1.23f, 5.5f * flash, accent * flash, 1.1f);
            FranCelMesh.iHateAI_Needle(center, m.Axis, m.Radius * 1.18f, 2f * flash, Snow * flash, 1.22f);
        }
    }

    private static void iHateAI_Launch(FlightMotion m, BladePose pose, float t, Vector2 hand, Color accent)
    {
        bool cast = m.Beat == FlightBeat.Cast;
        Vector2 zhou = cast ? m.Axis : (hand - m.From).SafeNormalize(-m.Axis);
        Vector2 fa = iHateAI_Perp(zhou);
        float li = cast ? iHateAI_Sat((t-3)/3) * iHateAI_Sat((14-t)/3) : iHateAI_Sat((9-t)/4);
        float chang = Math.Min(m.Radius * 2.85f, Vector2.Distance(pose.Grip, m.From));
        if (chang > 1 && li > 0)
        {
            for (int i = 0; i < 16; i++) {
                float off = (iHateAI_Noise(i+91)-.5f)*m.Radius*.57f*li;
                Vector2 p = pose.Grip + zhou * (m.Radius * (i % 2 == 0 ? .36f : .6f)) + fa * off;
                FranCelMesh.iHateAI_Needle(p, -zhou, chang * (.42f + iHateAI_Noise(i)*.6f), (.5f + iHateAI_Noise(i)*1.72f) * li,
                    (i%3 == 0 ? Snow : accent) * (.9f*li), .05f);
            }
            FranCelMesh.iHateAI_Needle(pose.Grip, -zhou, chang, 10*li, Color.Lerp(accent, Snow, .55f) * li, .25f);
            FranCelMesh.iHateAI_Needle(pose.Grip, -zhou, chang, 4*li, Snow * li, .28f);
        }
        if (cast && t >= 7 && t < 15)
        {
            float e = (15 - t) / 8f;
            iHateAI_Ring(m.iHateAI_CastGrip(7) + zhou * m.Radius * .42f, zhou, m.Radius * (.72f - e*.36f), e, accent);
        }
        if (cast && t >= 12 || !cast && t < 4)
        {
            Vector2 xin = cast ? m.iHateAI_CastGrip(17) : m.From;
            float u = cast ? iHateAI_Sat((t-12)/5f) : 1f;
            float a = cast ? 1 : iHateAI_Sat(1 - t/4f);
            Vector2 prev = default, inner = default;
            for (int i=0; i<=32; i++) {
                float v=i/32f, jiao = -1.88f+v*u*3.6f;
                Vector2 d=(m.Axis*MathF.Cos(jiao)+m.Normal*.64f*MathF.Sin(jiao))*m.Radius*.81f;
                Vector2 xia = xin+d, bottom=xia-d*(v*.14f);
                if(i>0)FranCelMesh.iHateAI_Quad(prev,xia,bottom,inner,Color.Lerp(accent,Snow,.64f)*a);
                prev=xia;inner=bottom;
            }
        }
    }

    private static void iHateAI_Ring(Vector2 center, Vector2 axis, float radius, float power, Color tint) {
        foreach (int sign in new ReadOnlySpan<int>([-1,1])) {
            Vector2 prev=default, inner=default;
            for (int i=0;i<=36;i++) {
                float a = i*MathHelper.Pi/36;
                Vector2 bian = axis * (sign * MathF.Sin(a) * radius);
                Vector2 xia = center + iHateAI_Perp(axis) * (MathF.Cos(a) * radius) + bian*.34f;
                Vector2 bottom = xia - bian * (.12f*power);
                if(i>0) FranCelMesh.iHateAI_Quad(prev,xia,bottom,inner,(sign>0 ? Snow : tint) * power);
                prev=xia;inner=bottom;
            }
        }
    }

    internal static void iHateAI_Wave(Vector2 center, Vector2 forward, float radius, int element, bool gold, float alpha)
    {
        Vector2 fa = iHateAI_Perp(forward);
        // 元素 0 的念动剑气（骷髅王星）用念动蓝分支，原来会落到橙色。
        Color hue = gold ? ChargedTint : element == 1 ? new Color(58, 255, 208) :
            element == 0 ? new Color(130, 225, 255) : new Color(255, 102, 43);
        for (int band = 0; band < 3; band++) {
            Vector2 shang = default, inner = default;
            for (int i = 0; i <= 28; i++) {
                float t = i / 14f - 1f;
                float shou = 1f - t*t;
                Vector2 wai = center + fa * (radius*t) - forward * (radius*(.48f*t*t + .022f*band));
                float thickness = band == 0 ? .32f : band == 1 ? .21f : .1f;
                Vector2 xia = wai - forward * (radius*shou*thickness*(.81f + .3f*iHateAI_Noise(i+3)));
                if (i > 0) FranCelMesh.iHateAI_Quad(shang,wai,xia,inner,(band==0 ? Ink*.6f : band==1 ? hue : Snow) * (.84f*alpha));
                shang = wai;
                inner = xia;
            }
        }
        iHateAI_Flush(true);
    }

    internal static void iHateAI_Impact(Vector2 p, Vector2 dir, float t, float size, int element, bool charged)
    {
        float a = iHateAI_Sat(1-t/10f), shan = iHateAI_Sat((4.4f-t)/3);
        Color colur = charged ? ChargedTint : element switch { 1 => new(67,255,197), 2 => new(255,128,46),
            3 => new(173,146,255), _ => Gold };
        if (shan>0)
        {
            for(int i=0;i<8;i++) {
                Vector2 d=dir.RotatedBy(i*MathHelper.PiOver4 + (i%2)*.12f);
                float l=(i%4==0?87:i%2==0?48:25+iHateAI_Noise(i)*21)*size*shan;
                FranCelMesh.iHateAI_Needle(p,d,l,7*size*shan,Ink*.9f);
                FranCelMesh.iHateAI_Needle(p,d,l*.94f,4.8f*size*shan,Snow);
            }
            FranCelMesh.iHateAI_Needle(p,dir,108*size*shan,1.4f*size,Snow,1);
        }
        for(int i=0;i<20*size;i++) {
            Vector2 v=(iHateAI_Noise(i+3)*MathHelper.TwoPi).ToRotationVector2();
            float juli = (6+(1-a*a)*iHateAI_Noise(i+88)*93+30*(1-a))*size;
            float l=(7+iHateAI_Noise(i)*30)*size*a;
            Vector2 xin=p+v*juli+Vector2.UnitY*(t*t*.32f);
            FranCelMesh.iHateAI_Needle(xin,v,l,Math.Max(.4f,l*.073f), (i%5==0 ? Snow : colur)*a,.35f);
        }
        if(element==4) iHateAI_Ring(p,Vector2.UnitY,38+10*t,a,ChargedTint);
    }

    internal static void iHateAI_Flush(bool resume) => FranCelMesh.iHateAI_Flush(resume);
}
