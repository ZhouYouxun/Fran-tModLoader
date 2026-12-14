using System;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FranMod.Core.Graphics;

// Adapted from SussurroVisuals: procedural wings, veins, blue glow and a pale core.
// Uses AlphaBlend with zero alpha for glow, without changing SpriteBatch state.
internal static class FranResonanceVisuals
{
    internal static readonly Color Blue = new(80, 205, 255);
    internal static readonly Color Cyan = new(135, 235, 255);
    internal static readonly Color Pale = new(235, 250, 255);
    private static Texture2D Glow => FranParticleAssets.iHateAI_Get("FranResonanceGlow");

    internal static bool iHateAI_Visible(Vector2 position) => !Main.dedServ
        && Math.Abs(position.X - Main.screenPosition.X - Main.screenWidth * .5f) < Main.screenWidth * .5f + 160f
        && Math.Abs(position.Y - Main.screenPosition.Y - Main.screenHeight * .5f) < Main.screenHeight * .5f + 160f;

    private static Color iHateAI_Light(Color color, float opacity) {
        color *= MathHelper.Clamp(opacity, 0f, 1f);
        color.A = 0;
        return color;
    }

    internal static void iHateAI_Soft(Vector2 center, Vector2 size, Color color, float opacity, float rotation = 0f)
    {
        Texture2D tu = Glow;
        Main.spriteBatch.Draw(tu, center - Main.screenPosition, null, iHateAI_Light(color, opacity), rotation,
            tu.Size() * .5f, size / tu.Size(), SpriteEffects.None, 0f);
    }

    internal static void iHateAI_Line(Vector2 start, Vector2 end, Color color, float width, float opacity, float pigment = 0f)
    {
        Vector2 cha = end - start;
        float chang = cha.Length();
        if (!float.IsFinite(chang) || chang < .01f)
            return;
        Color colur = iHateAI_Light(color, opacity);
        colur.A = (byte)(MathHelper.Clamp(pigment, 0f, 1f) * 255f);
        // MagicPixel 是纹理图集，必须限定为一个源像素，不能把整张纹理当作线条拉伸。
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), colur, cha.ToRotation(), new Vector2(0f, .5f),
            new Vector2(chang, Math.Max(.1f, width)), SpriteEffects.None, 0f);
    }

    internal static void iHateAI_Ring(Vector2 center, Vector2 radius, float rotation, float phase, Color color,
        float opacity, float width = 1f, float petals = 0f)
    {
        int segments = petals == 0f ? 64 : 112;
        Vector2 shang = Vector2.Zero;
        for (int i = 0; i <= segments; i++) {
            float jiao = i * MathHelper.TwoPi / segments;
            float lang = petals == 0f ? 1f : .76f + .24f * MathF.Cos(jiao * petals + phase);
            Vector2 dangqian = center + (jiao.ToRotationVector2() * radius * lang).RotatedBy(rotation);
            if (i > 0)
                iHateAI_Line(shang, dangqian, color, width, opacity * (.65f + .35f * MathF.Sin(jiao * 3f + phase)));
            shang = dangqian;
        }
    }

    internal static void iHateAI_Star(Vector2 center, float radius, float rotation, float opacity, Color color)
    {
        iHateAI_Soft(center, new Vector2(radius * 4f), Blue, opacity * .35f);
        iHateAI_Soft(center, new Vector2(radius * 2f, radius * .32f), color, opacity, rotation);
        iHateAI_Soft(center, new Vector2(radius * .32f, radius * 2.6f), color, opacity, rotation);
    }

    internal static void iHateAI_DrawButterfly(Vector2 center, float rotation, float age, float size, float opacity)
    {
        float unfold = MathHelper.SmoothStep(.18f, 1f, MathHelper.Clamp(age / 7f, 0f, 1f));
        float flutter = unfold * (.42f + .58f * Math.Abs(MathF.Sin(age * .22f)));
        iHateAI_Soft(center, new Vector2(74f, 54f) * size, Blue, opacity * .4f, rotation);
        for (int side = -1; side <= 1; side += 2) {
            Vector2 upper = new Vector2(side * 11f * flutter, -6f) * size;
            Vector2 lower = new Vector2(side * 8f * flutter, 7f) * size;
            iHateAI_Soft(center + upper.RotatedBy(rotation), new Vector2(25f * flutter, 29f) * size,
                Cyan, opacity * .9f, rotation + side * .55f);
            iHateAI_Soft(center + lower.RotatedBy(rotation), new Vector2(20f * flutter, 20f) * size,
                Blue, opacity, rotation - side * .55f);
            // 闭合的蝶翼外轮廓与三条叶脉，在亮背景上仍能辨认扑翼。
            Vector2 last = center;
            for (int i = 0; i <= 24; i++) {
                float t = i / 24f * MathF.PI;
                float waist = .38f + .62f * MathF.Sqrt(Math.Abs(MathF.Cos(t)));
                Vector2 wing = new(side * MathF.Sin(t) * (16f + 6f * MathF.Cos(t)) * flutter * waist,
                    -MathF.Sin(t * 2f) * 17f);
                Vector2 xia = center + (wing * size).RotatedBy(rotation);
                if (i > 0)
                    iHateAI_Line(last, xia, Cyan, 1.1f * size, opacity * .85f);
                last = xia;
            }
            for (int vein = 0; vein < 3; vein++) {
                Vector2 tip = new Vector2(side * (15f - vein * 2f) * flutter, -12f + vein * 10f) * size;
                iHateAI_Line(center, center + tip.RotatedBy(rotation), Pale, .75f * size, opacity * .6f);
            }
        }
        iHateAI_Soft(center, new Vector2(5f, 29f) * size, Pale, opacity, rotation);
        for (int side = -1; side <= 1; side += 2)
            iHateAI_Line(center + new Vector2(0f, -8f * size).RotatedBy(rotation),
                center + new Vector2(side * 4f, -15f).RotatedBy(rotation) * size, Cyan, .7f * size, opacity * .7f);
        iHateAI_Star(center + new Vector2(0f, -8f * size).RotatedBy(rotation), 4f * size, rotation, opacity, Pale);
    }

    internal static void iHateAI_DrawHealSeal(Vector2 center, float age, float size)
    {
        float p = MathHelper.Clamp(age / 40f, 0f, 1f);
        float dan = MathF.Sin(MathF.PI * p) * (1f - p * .45f);
        float banjing = (24f + 38f * (1f - MathF.Pow(1f - p, 3f))) * size;
        iHateAI_Soft(center, new Vector2(banjing * 3f), Blue, dan * .23f);
        iHateAI_Ring(center, new Vector2(banjing, banjing * .85f), -.2f, age * .05f, Blue, dan * .8f, 1.6f);
        iHateAI_Ring(center, new Vector2(banjing * .82f), .2f, -age * .07f, Cyan, dan * .8f, 1.1f, 6f);
        for (int i = 0; i < 6; i++) {
            float jiao = i * MathHelper.TwoPi / 6f + age * .018f;
            iHateAI_Star(center + jiao.ToRotationVector2() * banjing * .83f, (3.5f + 2f * dan) * size,
                jiao, dan * .8f, Cyan);
        }
    }
}
