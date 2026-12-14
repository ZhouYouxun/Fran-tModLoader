using System;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

internal enum FranFlatLightningPalette
{
    ThunderChain,
    ThorsHammer
}

// Shared visual-only discharge: frozen pixel fractures plus original single-frame after-arcs.
internal static class FranFlatLightningEffects
{
    private const int UpdatesPerTick = 11;
    private const float GoldenAngle = 2.39996323f;

    public static Color iHateAI_BodyColor(FranFlatLightningPalette palette) =>
        palette == FranFlatLightningPalette.ThorsHammer ? new Color(92, 196, 255) : new Color(150, 112, 255);

    public static Color iHateAI_EdgeColor(FranFlatLightningPalette palette) =>
        palette == FranFlatLightningPalette.ThorsHammer ? new Color(194, 242, 255) : new Color(112, 213, 255);

    public static void iHateAI_Fracture(Vector2 start, Vector2 end, float intensity,
        FranFlatLightningPalette palette, int seed, float growthFrames = 3f, int lifetime = 16)
    {
        if (Main.dedServ || Main.gameMenu || !iHateAI_Visible(start, end) || FranParticleSystem.FreeSlots < 12)
            return;
        float juli = Vector2.Distance(start, end);
        if (!float.IsFinite(juli) || juli < 7f || juli > 2400f)
            return;
        FranParticleSystem.iHateAI_Spawn(new FranFissionArcParticle(start, end, iHateAI_BodyColor(palette),
            MathHelper.Clamp(2.5f * intensity, 0.8f, 6.5f), seed, lifetime, growthFrames));
    }

    public static void iHateAI_Burst(Vector2 center, float intensity, FranFlatLightningPalette palette,
        int count, float radius, bool ground = false, float innerRadius = 7f)
    {
        if (Main.dedServ || !iHateAI_Visible(center, center))
            return;
        float pai = Main.rand.NextFloat(MathHelper.TwoPi);
        for (int i = 0; i < Math.Clamp(count, 1, 9); i++) {
            float jiao = pai + MathHelper.TwoPi * i / count + Main.rand.NextFloat(-0.22f, 0.22f);
            Vector2 fang = jiao.ToRotationVector2();
            Vector2 gou = fang * radius * Main.rand.NextFloat(0.65f, 1.12f);
            if (ground)
                gou.Y *= 0.28f;
            Vector2 qi = center + gou.SafeNormalize(Vector2.UnitX) * Math.Max(0f, innerRadius);
            iHateAI_Fracture(qi, center + gou, intensity, palette, Main.rand.Next(), 2.5f, 14);
            iHateAI_EmitPoint(center + gou * 0.55f, gou, intensity, palette, i * 2);
        }
    }

    // Spatial sampling keeps fast long links continuous without increasing damaging projectile updates.
    public static void iHateAI_EmitSpan(Vector2 start, Vector2 end, float intensity,
        FranFlatLightningPalette palette, int phase)
    {
        if (Main.dedServ || !iHateAI_Visible(start, end))
            return;
        float chang = Vector2.Distance(start, end);
        if (!float.IsFinite(chang) || chang < 0.5f)
            return;
        int yang = Math.Clamp((int)MathF.Ceiling(chang / 24f), 1, 28);
        Vector2 fang = (end - start).SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < yang; i++)
            iHateAI_EmitPoint(Vector2.Lerp(start, end, (i + 0.5f) / yang), fang,
                intensity, palette, phase + i * 2);
    }

    private static bool iHateAI_Visible(Vector2 start, Vector2 end) =>
        Math.Max(start.X, end.X) >= Main.screenPosition.X - 700f &&
        Math.Min(start.X, end.X) <= Main.screenPosition.X + Main.screenWidth + 700f &&
        Math.Max(start.Y, end.Y) >= Main.screenPosition.Y - 700f &&
        Math.Min(start.Y, end.Y) <= Main.screenPosition.Y + Main.screenHeight + 700f;

    public static void iHateAI_SpawnSegment(IEntitySource source, Vector2 start, Vector2 end, int owner,
        float intensity, FranFlatLightningPalette palette, float travelTicks)
    {
        if (Main.netMode == NetmodeID.Server || owner != Main.myPlayer)
            return;

        Vector2 pian = end - start;
        float juli = pian.Length();
        if (!float.IsFinite(juli) || juli < 2f)
            return;

        float bu = juli / (Math.Max(0.5f, travelTicks) * UpdatesPerTick);
        Projectile.NewProjectile(source, start, pian.SafeNormalize(Vector2.UnitY) * bu,
            ModContent.ProjectileType<FranFlatLightningVisual>(), 0, 0f, owner,
            juli, MathHelper.Clamp(intensity, 0.35f, 2.4f), (float)palette);
    }

    public static void iHateAI_EmitTravel(Vector2 center, Vector2 movement, float intensity,
        FranFlatLightningPalette palette, int sampleCount, int phase)
    {
        if (Main.dedServ || intensity <= 0.05f || !iHateAI_Visible(center, center))
            return;

        Vector2 fang = movement.SafeNormalize(Vector2.UnitX);
        float chang = MathHelper.Clamp(movement.Length(), 2f, 42f);
        int shu = Math.Clamp(sampleCount, 1, 5);
        for (int i = 0; i < shu; i++) {
            float jin = shu == 1 ? 0f : i / (float)(shu - 1);
            Vector2 dian = center - fang * chang * jin;
            iHateAI_EmitPoint(dian, fang, intensity, palette, phase * shu + i);
        }
    }

    public static void iHateAI_EmitPoint(Vector2 center, Vector2 direction, float intensity,
        FranFlatLightningPalette palette, int phase)
    {
        if (Main.dedServ || intensity <= 0.05f || FranParticleSystem.FreeSlots < 8 || !iHateAI_Visible(center, center))
            return;

        direction = direction.SafeNormalize(Vector2.UnitY);
        Vector2 fa = direction.RotatedBy(MathHelper.PiOver2);
        float oscillation = MathF.Sin(phase * GoldenAngle);
        Color shen = iHateAI_BodyColor(palette);
        Color yan = iHateAI_EdgeColor(palette);
        Color se = phase % 5 == 0 ? Color.White : Color.Lerp(shen, yan, 0.5f + oscillation * 0.22f);
        Vector2 pian = fa * oscillation * 7f * intensity;
        Vector2 drift = -direction * (0.28f + intensity * 0.16f) + fa * oscillation * 0.36f;

        if ((phase & 1) == 0)
            FranParticleSystem.iHateAI_Spawn(new FranArcParticle(center + pian, drift,
                direction.RotatedBy(oscillation * 0.22f), se,
                (48f + 18f * MathF.Abs(oscillation)) * intensity,
                (30f + 8f * MathF.Abs(oscillation)) * intensity, 10 + Math.Abs(phase % 4)));

        if (phase % 5 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranLineParticle(center, drift * 1.2f,
                Color.Lerp(se, Color.White, 0.38f), 22f * intensity, 1.1f * intensity, 6, 0.90f));
    }
}

public sealed class FranFlatLightningVisual : ModProjectile
{
    private float PathLength => Math.Max(1f, Projectile.ai[0]);
    private float Intensity => MathHelper.Clamp(Projectile.ai[1], 0.35f, 2.4f);
    private FranFlatLightningPalette Palette => (FranFlatLightningPalette)Math.Clamp((int)Projectile.ai[2], 0, 1);

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetDefaults()
    {
        Projectile.width = 2;
        Projectile.height = 2;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.extraUpdates = 10;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        if (Projectile.localAI[1] == 0f)
        {
            float travelTicks = PathLength / Math.Max(1f, Projectile.velocity.Length()) / 11f;
            FranFlatLightningEffects.iHateAI_Fracture(Projectile.Center, Projectile.Center + fang * PathLength,
                Intensity, Palette, Projectile.identity * 397 ^ Projectile.owner,
                MathHelper.Clamp(travelTicks, 0.8f, 5f));
        }
        float sheng = PathLength - Projectile.localAI[0];
        float bu = Math.Min(Math.Max(1f, Projectile.velocity.Length()), sheng);
        if (sheng <= 0.01f || bu <= 0f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center += fang * bu;
        Projectile.localAI[0] += bu;
        int pai = (int)Projectile.localAI[1]++ + Projectile.identity * 13;
        FranFlatLightningEffects.iHateAI_EmitPoint(Projectile.Center, fang, Intensity, Palette, pai);

        if (Projectile.numUpdates == 0)
        {
            Color light = Palette == FranFlatLightningPalette.ThorsHammer
                ? new Color(80, 190, 255)
                : new Color(125, 120, 255);
            Lighting.AddLight(Projectile.Center, light.ToVector3() * (0.55f * Intensity));
        }

        if (Projectile.localAI[0] >= PathLength - 0.01f)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor) => false;
}
