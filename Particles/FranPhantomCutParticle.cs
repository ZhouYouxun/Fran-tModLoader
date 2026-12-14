using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FranMod.Particles;

// 复用共享斩痕纹理：一次短促的切开与碎裂，没有周期闪烁或大面积白光。
internal sealed class FranPhantomCutParticle : FranParticle
{
    public override bool Important => true;

    public FranPhantomCutParticle(Vector2 center, float rotation, float scale)
    {
        Position = center;
        Rotation = rotation;
        Scale = scale;
        Lifetime = 10;
    }

    public override void iHateAI_Draw(SpriteBatch spriteBatch)
    {
        float dan = MathF.Pow(1f - Completion, 1.8f) * FranMod.Core.Graphics.FranPhantomVisuals.ImpactIntensity;
        float zhang = 1f - MathF.Pow(1f - Completion, 3f);
        Vector2 daxiao = new Vector2(70f + zhang * 42f, 30f + zhang * 12f) * Scale;
        FranParticleAssets.iHateAI_DrawPixels(spriteBatch, "SlashSmear", Position,
            new Color(105, 180, 220) * (0.66f * dan), Rotation - 0.65f, daxiao);
        FranParticleAssets.iHateAI_DrawPixels(spriteBatch, "SlashSmear", Position,
            new Color(200, 230, 245) * (0.48f * dan), Rotation + 1.1f, daxiao * new Vector2(0.72f, 0.45f));
        FranParticleAssets.iHateAI_DrawPixels(spriteBatch, "VerticalSmearRagged", Position,
            new Color(115, 175, 205) * (0.28f * dan), Rotation,
            new Vector2(32f + zhang * 46f, 22f + zhang * 28f) * Scale);
    }
}
