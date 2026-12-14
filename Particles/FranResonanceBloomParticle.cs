using System;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Particles;

// Cosmetic particles only: no projectile slots, targeting or healing side effects.
internal sealed class FranResonanceBloomParticle : FranParticle
{
    public override bool Additive => false;

    internal static void iHateAI_SpawnBurst(Vector2 center, float direction, float size, bool includeHealSeal = true)
    {
        if (!FranResonanceVisuals.iHateAI_Visible(center))
            return;
        if (includeHealSeal)
            FranParticleSystem.iHateAI_Spawn(new FranResonanceBloomParticle
            {
                Position = center, Scale = size, Rotation = direction,
                Color = FranResonanceVisuals.Cyan, Lifetime = 32
            }, spawnSupportingDust: false);
        for (int i = 0; i < 3; i++) {
            float jiao = direction + i * MathHelper.TwoPi / 3f;
            FranParticleSystem.iHateAI_Spawn(new FranResonanceButterflyParticle
            {
                Position = center, Velocity = jiao.ToRotationVector2() * (2.2f + i * .3f),
                Rotation = jiao + MathHelper.PiOver2, Scale = .42f * size,
                Color = FranResonanceVisuals.Cyan, Lifetime = 24
            }, spawnSupportingDust: false);
        }
    }

    public override void iHateAI_Draw(SpriteBatch spriteBatch)
    {
        if (!FranResonanceVisuals.iHateAI_Visible(Position))
            return;
        FranResonanceVisuals.iHateAI_DrawHealSeal(Position, Completion * 40f, Scale);
        float dan = MathF.Pow(1f - Completion, 1.4f);
        float banjing = (12f + 42f * (1f - MathF.Pow(1f - Completion, 3f))) * Scale;
        FranResonanceVisuals.iHateAI_Ring(Position, new Vector2(banjing), Rotation,
            Completion * 3f, FranResonanceVisuals.Cyan, dan * .8f, 1.1f, 7f);
        FranResonanceVisuals.iHateAI_Star(Position, 18f * Scale * (1f - Completion),
            Rotation, dan, FranResonanceVisuals.Pale);
    }
}

internal sealed class FranResonanceButterflyParticle : FranParticle
{
    public override bool Additive => false;

    protected override void iHateAI_Update()
    {
        Velocity *= .94f;
        Velocity.Y -= .015f;
    }

    public override void iHateAI_Draw(SpriteBatch spriteBatch)
    {
        if (FranResonanceVisuals.iHateAI_Visible(Position))
            FranResonanceVisuals.iHateAI_DrawButterfly(Position, Rotation, Time + 8f,
                Scale * (1f - Completion * .3f), 1f - Completion * Completion);
    }
}
