using System;
using System.Collections.Generic;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FranDashTrail : ModProjectile
{
    private const int HistoryLength = 10;
    private const int FadeDuration = 11;
    private readonly Vector2[] centerHistory = new Vector2[HistoryLength];
    private int historyCount;
    private int visualAge;
    private int fadeAge;
    private bool initialized;
    private bool ending;
    private Vector2 dashOrigin;
    private Vector2 dashEnd;
    private Vector2 dashDirection;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetDefaults()
    {
        Projectile.width = 2;
        Projectile.height = 2;
        Projectile.timeLeft = DashDurationWithFade;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
    }

    private int DashDurationWithFade => FranPlayer.DashDuration + FadeDuration + 2;

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!initialized)
        {
            initialized = true;
            dashOrigin = Projectile.Center;
            dashEnd = zhu.Center;
            dashDirection = Projectile.velocity.SafeNormalize(Vector2.UnitX * zhu.direction);
            Projectile.timeLeft = DashDurationWithFade;
            for (int i = 0; i < centerHistory.Length; i++)
                centerHistory[i] = dashOrigin;
            historyCount = 1;
        }

        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        if (!ending && fran.DashTimer > 0)
        {
            visualAge++;
            Vector2 motion = zhu.velocity.LengthSquared() > 1f ? zhu.velocity : Projectile.velocity;
            dashDirection = Vector2.Lerp(dashDirection, motion.SafeNormalize(dashDirection), 0.42f)
                .SafeNormalize(dashDirection);
            dashEnd = zhu.Center;
            iHateAI_PushHistory(dashEnd);
            Projectile.Center = dashEnd;
            Lighting.AddLight(zhu.Center, 0.14f, 0.06f, 0.23f);
            return;
        }

        if (!ending)
        {
            ending = true;
            fadeAge = 0;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, FadeDuration + 1);
        }

        fadeAge++;
        Projectile.Center = dashEnd;
        Lighting.AddLight(dashEnd, 0.08f, 0.03f, 0.13f);
    }

    private void iHateAI_PushHistory(Vector2 center) {
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y))
            return;
        for (int i = centerHistory.Length - 1; i > 0; i--)
            centerHistory[i] = centerHistory[i - 1];
        centerHistory[0] = center;
        historyCount = Math.Min(historyCount + 1, centerHistory.Length);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float dan = ending ? MathHelper.Clamp(1f - fadeAge / (float)FadeDuration, 0f, 1f) : 1f;
        Color se = Main.player[Projectile.owner].GetModPlayer<FranPlayer>().Empowered
            ? new Color(255, 183, 68) : new Color(124, 219, 255);
        Vector2 fa = new(-dashDirection.Y, dashDirection.X);
        for (int i = 1; i < historyCount; i++) {
            float t = 1f - i / (float)historyCount;
            for (int j = -1; j <= 1; j++) {
                Vector2 n = fa * (j * 7f);
                FranVfx.iHateAI_DrawVertical("TraceSoft", centerHistory[i] + n, centerHistory[i - 1] + n,
                    se * (t * dan * 0.52f), (j == 0 ? 9f : 3f) * t);
            }
        }
        return false;
    }
}
