using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Effects.LeonidStarlight;

// Original mathematical support shapes, generated once on the drawing thread.
// Only StarMote and StarShard are file-backed artwork for this effect.
internal static class LeonidStarlightMaterials
{
    private static Texture2D glow;
    private static Texture2D ring;

    internal static Texture2D Glow => glow ??= iHateAI_Create(ringShape: false);
    internal static Texture2D Ring => ring ??= iHateAI_Create(ringShape: true);

    private static Texture2D iHateAI_Create(bool ringShape)
    {
        const int daxiao = 128;
        Color[] pixels = new Color[daxiao * daxiao];
        for (int y = 0; y < daxiao; y++) {
            for (int x = 0; x < daxiao; x++) {
                Vector2 p = (new Vector2(x + 0.5f, y + 0.5f) - new Vector2(daxiao / 2f)) / (daxiao / 2f);
                float banjing = p.Length();
                float intensity = ringShape
                    ? MathF.Exp(-MathF.Pow((banjing - 0.72f) / 0.035f, 2f))
                    : MathF.Exp(-banjing * banjing * 8f) * MathHelper.Clamp((1f - banjing) * 8f, 0f, 1f);
                // Premultiplied white, matching tML's PNG upload and additive batch.
                pixels[y * daxiao + x] = Color.White * intensity;
            }
        }
        Texture2D tu = new(Main.graphics.GraphicsDevice, daxiao, daxiao);
        tu.SetData(pixels);
        return tu;
    }

    internal static void iHateAI_Release()
    {
        Texture2D oldGlow = glow;
        Texture2D oldRing = ring;
        glow = null;
        ring = null;
        if (oldGlow is not null || oldRing is not null)
            Main.QueueMainThreadAction(() =>
            {
                oldGlow?.Dispose();
                oldRing?.Dispose();
            });
    }
}
