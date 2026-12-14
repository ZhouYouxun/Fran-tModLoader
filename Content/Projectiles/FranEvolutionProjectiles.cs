using System;
using FranMod.Content.Players;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

public sealed class FranMagicStoneAbsorptionVfx : ModProjectile
{
    private bool Arrived
    {
        get => Projectile.localAI[1] > 0f;
        set => Projectile.localAI[1] = value ? 1f : 0f;
    }

    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 16;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.timeLeft = 150;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        int shei = Math.Clamp((int)Projectile.ai[0], 0, Main.maxPlayers - 1);
        Player mubiao = Main.player[shei];
        if (!mubiao.active)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        Vector2 luodian = mubiao.MountedCenter + new Vector2(-mubiao.direction * 15f, -24f);
        Vector2 toTarget = luodian - Projectile.Center;
        float spd = MathHelper.Lerp(5f, 20f, MathHelper.Clamp(Projectile.localAI[0] / 70f, 0f, 1f));
        Vector2 yao = toTarget.SafeNormalize(Vector2.UnitY) * spd;
        Vector2 spiral = yao.RotatedBy(MathHelper.PiOver2) * MathF.Sin(Projectile.localAI[0] * 0.22f) * 0.18f;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, yao + spiral, 0.12f);
        Projectile.rotation += 0.16f + Projectile.velocity.Length() * 0.01f;
        Lighting.AddLight(Projectile.Center, new Vector3(0.30f, 0.16f, 0.44f));

        if (!Main.dedServ && Projectile.localAI[0] % 4f == 0f)
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                -Projectile.velocity * 0.08f + Main.rand.NextVector2Circular(0.8f, 0.8f), 90,
                new Color(170, 120, 255), Main.rand.NextFloat(0.7f, 1.05f));
            dust.noGravity = true;
        }

        if (toTarget.LengthSquared() <= 24f * 24f)
        {
            Arrived = true;
            Projectile.Kill();
        }
    }

    public override void OnKill(int timeLeft)
    {
        int shei = Math.Clamp((int)Projectile.ai[0], 0, Main.maxPlayers - 1);
        if (!Arrived || Main.dedServ || shei != Main.myPlayer)
            return;

        Player mubiao = Main.player[shei];
        SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.72f, Pitch = 0.32f }, mubiao.Center);
        // Keep the absorption visuals, but never advertise points for the disabled evolution UI.
        if (FranEvolutionInfo.SystemEnabled)
        {
            int pointReward = Math.Max(1, (int)Projectile.ai[1]);
            CombatText.NewText(mubiao.Hitbox, new Color(210, 174, 255),
                Language.GetTextValue("Mods.Fran.Evolution.MagicStoneAcquired", pointReward));
        }
        for (int i = 0; i < 18; i++) {
            Vector2 sudu = (MathHelper.TwoPi * i / 18f).ToRotationVector2() * Main.rand.NextFloat(1.8f, 4.6f);
            Dust dust = Dust.NewDustPerfect(mubiao.MountedCenter, i % 4 == 0 ? DustID.GoldFlame : DustID.PurpleTorch,
                sudu, 80, default, Main.rand.NextFloat(0.85f, 1.25f));
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 yuan = new(0.5f);
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--) {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float jin = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 xin = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            Color trail = Color.Lerp(new Color(76, 36, 130), new Color(185, 125, 255), jin) *
                (jin * 0.38f);
            Main.spriteBatch.Draw(pixel, xin, new Rectangle(0, 0, 1, 1), trail,
                Projectile.rotation - i * 0.08f, yuan, new Vector2(7f, 3f) * jin,
                SpriteEffects.None, 0f);
        }

        Vector2 wei = Projectile.Center - Main.screenPosition;
        float boing = 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * 8f) * 0.12f;
        Main.spriteBatch.Draw(pixel, wei, new Rectangle(0, 0, 1, 1), new Color(113, 64, 190) * 0.55f,
            Projectile.rotation, yuan, new Vector2(19f, 19f) * boing, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(pixel, wei, new Rectangle(0, 0, 1, 1), new Color(210, 162, 255),
            Projectile.rotation, yuan, new Vector2(10f, 10f) * boing, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(pixel, wei, new Rectangle(0, 0, 1, 1), Color.White,
            -Projectile.rotation, yuan, new Vector2(4f, 4f), SpriteEffects.None, 0f);
        return false;
    }
}

public sealed class FranEvolutionEchoSlash : ModProjectile
{
    private const int TrailLength = 22;
    private readonly Vector2[] tipHistory = new Vector2[TrailLength];
    private bool initialized;
    private float currentAngle;
    private float currentReach;

    private Player Owner => Main.player[Projectile.owner];
    private int Duration => Math.Max(12, (int)Projectile.ai[0]);
    private float Progress => MathHelper.Clamp(Projectile.localAI[0] / Duration, 0f, 1f);

    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Progress is >= 0.31f and <= 0.60f ? null : false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;
        float aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * Owner.direction).ToRotation();
        float swing = iHateAI_SmoothStep(Progress, 0.18f, 0.68f);
        currentAngle = aim + MathHelper.Lerp(-1.62f, 1.42f, swing) * Owner.direction;
        currentReach = 96f + MathF.Sin(MathHelper.Clamp(Progress, 0f, 1f) * MathHelper.Pi) * 26f;
        Projectile.Center = Owner.MountedCenter + currentAngle.ToRotationVector2() * currentReach * 0.55f;
        Projectile.rotation = currentAngle;

        for (int i = TrailLength - 1; i > 0; i--)
            tipHistory[i] = tipHistory[i - 1];
        tipHistory[0] = Owner.MountedCenter + currentAngle.ToRotationVector2() * currentReach;
        if (!initialized)
        {
            initialized = true;
            for (int i = 1; i < TrailLength; i++)
                tipHistory[i] = tipHistory[0];
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.12f, 0.22f, 0.31f));
        Projectile.localAI[0]++;
        if (Projectile.localAI[0] >= Duration)
            Projectile.Kill();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Owner.MountedCenter,
            Owner.MountedCenter + currentAngle.ToRotationVector2() * currentReach, 25f, ref peng);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.dedServ)
            return;
        Vector2 fang = currentAngle.ToRotationVector2();
        for (int i = 0; i < 8; i++) {
            Dust dust = Dust.NewDustPerfect(target.Center, i % 4 == 0 ? DustID.GoldFlame : DustID.MagicMirror,
                fang.RotatedByRandom(0.7f) * Main.rand.NextFloat(1.4f, 4.5f), 90, default,
                Main.rand.NextFloat(0.75f, 1.1f));
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        for (int i = TrailLength - 2; i >= 0; i--) {
            Vector2 qi = tipHistory[i + 1] - Main.screenPosition;
            Vector2 end = tipHistory[i] - Main.screenPosition;
            float li = 1f - i / (float)TrailLength;
            iHateAI_DrawLine(qi, end, new Color(105, 80, 212) * (li * 0.48f), 12f * li + 1f);
            iHateAI_DrawLine(qi, end, new Color(190, 237, 255) * (li * 0.72f), 3f * li + 0.5f);
        }
        return false;
    }

    private static float iHateAI_SmoothStep(float value, float start, float end) {
        float t = MathHelper.Clamp((value - start) / Math.Max(0.001f, end - start), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static void iHateAI_DrawLine(Vector2 start, Vector2 end, Color color, float width) {
        Vector2 yan = end - start;
        if (yan.LengthSquared() < 0.01f)
            return;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color,
            yan.ToRotation(), new Vector2(0f, 0.5f), new Vector2(yan.Length(), width), SpriteEffects.None, 0f);
    }
}

public sealed class FranEvolutionUnlockSigil : ModProjectile
{
    private Player Owner => Main.player[Projectile.owner];

    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 2;
        Projectile.height = 2;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 42;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = Owner.MountedCenter;
        Projectile.rotation += 0.045f;
        Lighting.AddLight(Projectile.Center, iHateAI_BranchColor().ToVector3() * 0.35f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float jindu = 1f - Projectile.timeLeft / 42f;
        float tou = MathF.Sin(jindu * MathHelper.Pi);
        float banjing = MathHelper.Lerp(18f, 92f, 1f - MathF.Pow(1f - jindu, 3f));
        Vector2 xin = Projectile.Center - Main.screenPosition;
        Color se = iHateAI_BranchColor();
        const int segments = 24;
        for (int i = 0; i < segments; i++) {
            float angleA = MathHelper.TwoPi * i / segments + Projectile.rotation;
            float angleB = MathHelper.TwoPi * (i + 0.65f) / segments + Projectile.rotation;
            iHateAI_DrawLine(xin + angleA.ToRotationVector2() * banjing,
                xin + angleB.ToRotationVector2() * banjing, se * (tou * 0.72f), 2f);
        }
        for (int i = 0; i < 4; i++) {
            Vector2 fang = (Projectile.rotation + MathHelper.PiOver2 * i).ToRotationVector2();
            iHateAI_DrawLine(xin + fang * banjing * 0.20f, xin + fang * banjing * 0.82f,
                Color.White * (tou * 0.45f), 1.2f);
        }
        return false;
    }

    private Color iHateAI_BranchColor() => FranEvolutionInfo.iHateAI_BranchColor((FranEvolutionBranch)Math.Clamp((int)Projectile.ai[0], 0, 2));

    private static void iHateAI_DrawLine(Vector2 start, Vector2 end, Color color, float width) {
        Vector2 yan = end - start;
        if (yan.LengthSquared() < 0.01f)
            return;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color,
            yan.ToRotation(), new Vector2(0f, 0.5f), new Vector2(yan.Length(), width), SpriteEffects.None, 0f);
    }
}
