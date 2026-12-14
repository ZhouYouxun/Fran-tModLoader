using System;
using System.Collections.Generic;
using FranMod.Content.Players;
using FranMod.Content.Systems;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

/// <summary>星图弹幕标记：鉴定加成、生命吸收、击杀延长只统计 Fran 系弹幕。</summary>
public interface IFranStarProjectile { }

internal static class FranStarFx
{
    internal static void iHateAI_ScreenTint(Color color, float alpha)
    {
        if (alpha <= .005f || Main.dedServ) return;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(-400, -400, Main.screenWidth + 800, Main.screenHeight + 800), color * alpha);
    }

    internal static float iHateAI_GroundBelow(Vector2 point, float maxDepth = 520f)
    {
        for (float y = 0f; y < maxDepth; y += 16f)
            if (Collision.SolidCollision(new Vector2(point.X - 8f, point.Y + y), 16, 16))
                return point.Y + y;
        return point.Y + 40f;
    }

    internal static bool iHateAI_Owns(Projectile projectile) => projectile.owner == Main.myPlayer && !Main.dedServ;
}

public abstract class FranStarCutBase : ModProjectile, IFranStarProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    protected float Radius => Math.Clamp(Projectile.ai[0], 20f, 240f);
    protected Vector2 Forward => Projectile.ai[1].ToRotationVector2();
    protected float Age => Projectile.localAI[0];
    protected abstract int Life { get; }
    protected virtual int VisualLife => Life;
    protected virtual float Drift => .35f;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.friendly = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.timeLeft = VisualLife + 1;
            if (!Main.dedServ) iHateAI_OnStart();
        }
        Projectile.localAI[0]++;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .1f, .26f, .42f);
    }

    protected virtual void iHateAI_OnStart() { }
    public override bool? CanDamage() => Age >= 1f && Age <= Life - 1 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 qian = Forward;
        Vector2 p = Projectile.Center + qian * (Radius * Drift * Age / Math.Max(1f, Life));
        Vector2 n = new(-qian.Y, qian.X);
        Vector2 qi = p - n * Radius - qian * (.48f * Radius);
        Vector2 end = p + n * Radius - qian * (.48f * Radius);
        float dian = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), qi, p, 25f, ref dian)
            || Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p, end, 25f, ref dian);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target)) modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ) SoundEngine.PlaySound(FlightSounds.Hit with { Volume = .32f }, target.Center);
    }
}

/// <summary>念动射出：Cast 远端补斩（半径 ×0.7，10 帧）与 Recall 回身斩（半径 ×0.55，8 帧）。ai2 = 寿命。</summary>
public sealed class FranStarTelekineticCut : FranStarCutBase
{
    protected override int Life => Projectile.ai[2] > 0f ? Math.Clamp((int)Projectile.ai[2], 6, 14) : 10;
    protected override void iHateAI_OnStart()
    {
        SoundEngine.PlaySound(FlightSounds.Release with { Volume = .6f * .6f }, Projectile.Center);
        for (int i = 0; i < 2; i++)
            FranLightingBoltsSystem.iHateAI_SpawnBlueFlightLight(Projectile.Center, Forward.RotatedBy((i - .5f) * .9f) * 3f,
                FranStarPalette.TeleAccent, .8f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FranStarVfx.iHateAI_TelekineticCut(Projectile.Center, Forward, Radius, Age, Life);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>短距离转移落地斩：半径 150，8 帧，0.5 X。velocity 存起点 - 落点（不移动）。</summary>
public sealed class FranStarBlinkSlash : FranStarCutBase
{
    protected override int Life => 8;
    protected override int VisualLife => 14;
    protected override float Drift => .25f;
    protected override void iHateAI_OnStart()
    {
        FranLightingBoltsSystem.iHateAI_SpawnConvergingMagic(Projectile.Center, FranStarPalette.BlinkAccent, 64f, 8, .9f);
        for (int i = 0; i < 6; i++)
            FranParticleSystem.iHateAI_Spawn(new FranStarMoteParticle(Projectile.Center + Main.rand.NextVector2Circular(30f, 30f),
                Main.rand.NextVector2Circular(2.4f, 2.4f), FranStarPalette.BlinkPale, FranStarPalette.BlinkAccent,
                Main.rand.NextFloat(.5f, .8f), Main.rand.Next(16, 26)));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FranStarVfx.iHateAI_BlinkSlash(Projectile.Center, Forward, Projectile.Center + Projectile.velocity, Radius, Age);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>雷鸣魔术 I：一道短青白雷，只直击预先标记的目标（约 5% X）。</summary>
public sealed class FranStarThunderStrike : ModProjectile, IFranStarProjectile
{
    private FranHitArc arc;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private int TargetIndex => (int)Projectile.ai[0];
    private float Age => Projectile.localAI[0];
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 13;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age == 4f ? null : false;
    public override bool? CanHitNPC(NPC target) => target.whoAmI == TargetIndex ? null : false;
    public override void AI()
    {
        if (Projectile.localAI[0] == 0f && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item93 with { Volume = .33f, Pitch = .25f }, Projectile.Center);
        Projectile.localAI[0]++;
        if (Age <= 4f && Main.npc.IndexInRange(TargetIndex) && Main.npc[TargetIndex].active)
            Projectile.Center = Main.npc[TargetIndex].Center;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .2f, .4f, .6f);
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.dedServ) return;
        FranLightingBoltsSystem.iHateAI_SpawnThunderImpact(target.Center, FranStarPalette.ThunderAccent, .5f);
        for (int i = 0; i < 2; i++) {
            Dust dust = Dust.NewDustPerfect(target.Center, DustID.Electric, Main.rand.NextVector2Circular(3f, 3f), 0, default, .7f);
            dust.noGravity = true;
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        arc ??= new FranHitArc(Projectile.Center, ImpactThunder.Wave, Projectile.identity * 31 + 7, true);
        FranStarVfx.iHateAI_ThunderStrike(arc, Age);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>神威（被动）：18 帧前摇后在目标处落黑雷，主击 0.55 X + 两段余波各 0.12 X，没有硬直。</summary>
public sealed class FranDivineWrathStrike : ModProjectile, IFranStarProjectile
{
    private const int Windup = 18;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private int TargetIndex => (int)Projectile.ai[0];
    private float Age => Projectile.localAI[0];
    private float groundY;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Windup + 50;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age is Windup + 1 or Windup + 2 or Windup + 11 or Windup + 21 ? null : false;
    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age <= Windup && Main.npc.IndexInRange(TargetIndex) && Main.npc[TargetIndex].active && !Main.npc[TargetIndex].friendly)
            Projectile.Center = Main.npc[TargetIndex].Center;
        if (Age == 1f && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item8 with { Volume = .45f, Pitch = -.35f }, Projectile.Center);
        if (Age == Windup)
        {
            groundY = FranStarFx.iHateAI_GroundBelow(Projectile.Center);
            Projectile.localAI[1] = groundY;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = .7f, Pitch = -.25f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Thunder with { Volume = .45f }, Projectile.Center);
                Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 7f);
                FranLightingBoltsSystem.iHateAI_SpawnThunderImpact(new Vector2(Projectile.Center.X, groundY), FranStarPalette.BlackEdge, 1f);
                for (int i = 0; i < 10; i++)
                    FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(new Vector2(Projectile.Center.X, groundY - 8f),
                        new Vector2(Main.rand.NextFloat(-7f, 7f), Main.rand.NextFloat(-9f, -2f)),
                        i % 3 == 0 ? FranStarPalette.BlackGold : FranStarPalette.BlackEdge, Main.rand.NextFloat(.6f, 1.1f), Main.rand.Next(18, 30), .18f, true));
                for (int i = 0; i < 4; i++)
                    FranParticleSystem.iHateAI_Spawn(new FranHeavySmokeParticle(new Vector2(Projectile.Center.X + Main.rand.NextFloat(-40f, 40f), groundY - 10f),
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), -Main.rand.NextFloat(.4f, 1.4f)), new Color(28, 20, 48),
                        Main.rand.NextFloat(.8f, 1.2f), Main.rand.Next(34, 48), .55f));
            }
        }
        if (Age is Windup + 10 or Windup + 20) Array.Clear(Projectile.localNPCImmunity);
        if (!Main.dedServ && Age >= Windup) Lighting.AddLight(Projectile.Center, .35f, .2f, .6f);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float di = Projectile.localAI[1] > 0f ? Projectile.localAI[1] : Projectile.Center.Y + 40f;
        Rectangle area = Age <= Windup + 3
            ? new Rectangle((int)Projectile.Center.X - 60, (int)(Projectile.Center.Y - 420f), 120, (int)(di - Projectile.Center.Y + 440f))
            : new Rectangle((int)Projectile.Center.X - 110, (int)di - 70, 220, 90);
        return area.Intersects(targetHitbox);
    }
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Age > Windup + 3) modifiers.SourceDamage *= FranStarBudget.DivineAftershock / FranStarBudget.DivineMain;
        modifiers.Knockback *= 0f;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float di = Projectile.localAI[1] > 0f ? Projectile.localAI[1] : FranStarFx.iHateAI_GroundBelow(Projectile.Center);
        float t = Age - Windup;
        if (t >= 0f && t < 3f) FranStarFx.iHateAI_ScreenTint(Color.White, .22f * (1f - t / 3f));
        FranStarVfx.iHateAI_DivineWrath(Projectile.Center, di, Age, Projectile.identity * 17 + 5, Main.GlobalTimeWrappedHourly);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>黑雷追击：先飞 8 帧再锁敌（被鉴定的优先），速度 22；黑雷姬最多跳 2 次。</summary>
public sealed class FranBlackThunderChaser : ModProjectile, IFranStarProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private float Age => Projectile.localAI[0];
    private bool Princess => Projectile.ai[2] > 0f;
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 9;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 75;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool? CanDamage() => Age >= 4f ? null : false;
    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age < 8f)
            Projectile.velocity = Projectile.velocity.RotatedBy(.05f * Math.Sign(Projectile.velocity.X + .01f)) * .97f;
        else if ((int)Age % 3 == 0 || Age == 8f)
        {
            NPC mubiao = iHateAI_FindTarget(-1, 760f);
            if (mubiao is not null)
            {
                Vector2 yao = (mubiao.Center - Projectile.Center).SafeNormalize(Projectile.velocity) * 22f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, yao, .34f).SafeNormalize(yao) * 22f;
            }
        }
        if (Age >= 8f && Projectile.velocity.LengthSquared() < 400f)
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * 22f;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .28f, .16f, .5f);
    }

    private NPC iHateAI_FindTarget(int excluded, float distance)
    {
        int preferred = (int)Projectile.ai[0] - 1;
        if (preferred >= 0 && preferred != excluded && Main.npc.IndexInRange(preferred) && Main.npc[preferred].CanBeChasedBy(Projectile) &&
            Projectile.localNPCImmunity[preferred] == 0 && Vector2.DistanceSquared(Main.npc[preferred].Center, Projectile.Center) < distance * distance)
            return Main.npc[preferred];
        NPC zuijia = null;
        float zuijin = distance * distance;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (npc.whoAmI == excluded || !npc.CanBeChasedBy(Projectile) || Projectile.localNPCImmunity[npc.whoAmI] != 0) continue;
            float d = Vector2.DistanceSquared(npc.Center, Projectile.Center);
            if (d < zuijin) { zuijin = d; zuijia = npc; }
        }
        return zuijia;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target)) modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
        if (Projectile.localAI[1] == 0f && FranStarWorld.iHateAI_Has(FranStarId.HeavenEye) &&
            Main.player[Projectile.owner].GetModPlayer<FranStarPlayer>().AppraisalTarget == target.whoAmI)
        {
            Projectile.localAI[1] = 1f;
            modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            FranStarEffects.iHateAI_AddBlackBurst(target.Center, Projectile.velocity.ToRotation(), .9f, Princess);
            SoundEngine.PlaySound(FlightSounds.Hit with { Volume = .3f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = .18f, Pitch = .4f }, target.Center);
            FranParticleSystem.iHateAI_Spawn(new FranHeavySmokeParticle(target.Center, -Projectile.velocity * .04f, new Color(30, 22, 52), .6f, 30, .45f));
        }
        if (Projectile.ai[1] > 0f)
        {
            NPC xia = iHateAI_FindTarget(target.whoAmI, 420f);
            if (xia is not null)
            {
                Projectile.ai[1]--;
                Projectile.Center = target.Center;
                Projectile.velocity = (xia.Center - target.Center).SafeNormalize(Vector2.UnitX) * 22f;
                Projectile.damage = Math.Max(1, (int)(Projectile.damage * .85f));
                Projectile.localAI[0] = 8f;
                Projectile.netUpdate = true;
                return;
            }
        }
        Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Span<Vector2> history = stackalloc Vector2[10];
        int shu = 0;
        for (int i = Projectile.oldPos.Length - 1; i >= 0 && shu < 9; i--) {
            if (Projectile.oldPos[i] == Vector2.Zero) continue;
            history[shu++] = Projectile.oldPos[i] + Projectile.Size * .5f;
        }
        history[shu++] = Projectile.Center;
        float a1 = Math.Min(1f, Projectile.timeLeft / 6f) * Math.Min(1f, Age / 2f);
        FranStarVfx.iHateAI_Chaser(history[..shu], Projectile.identity * 13 + (int)Age / 2, a1, Princess);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>黑虎雷咆：觉醒自然结束才放。觉醒版约 1.0 X 一次；黑雷姬版每 8 帧一次、最多 4 次，共约 1.5 X。</summary>
public sealed class FranBlackRoar : ModProjectile, IFranStarProjectile
{
    private const int Charge = 18;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private bool Princess => Projectile.ai[0] > 0f;
    private int FireEnd => Princess ? 58 : 34;
    private float Age => Projectile.localAI[0];
    private Vector2 Direction => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 Start => Main.player[Projectile.owner].MountedCenter + Direction * 52f;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 90;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age >= Charge + 1 && Age < FireEnd ? null : false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead) { Projectile.Kill(); return; }
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.timeLeft = FireEnd + 17;
            Projectile.localNPCHitCooldown = Princess ? 8 : -1;
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Item15 with { Volume = .5f, Pitch = -.5f }, zhu.Center);
        }
        Projectile.localAI[0]++;
        Projectile.Center = Start;
        if (Age == Charge && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = .9f, Pitch = -.45f }, zhu.Center);
            SoundEngine.PlaySound(SoundID.Roar with { Volume = .35f, Pitch = .35f }, zhu.Center);
            zhu.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(zhu.Center, 8f);
        }
        if (!Main.dedServ && Age > Charge && Age < FireEnd && (int)Age % 4 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(Start + Direction * Main.rand.NextFloat(40f, 700f),
                Main.rand.NextVector2Circular(3f, 3f), Main.rand.NextBool() ? FranStarPalette.BlackEdge : FranStarPalette.BlackGold,
                Main.rand.NextFloat(.6f, 1f), Main.rand.Next(16, 26), .05f, true));
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float dian = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Start, Start + Direction * 720f, 60f, ref dian);
    }
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target)) modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ) FranStarEffects.iHateAI_AddBlackBurst(target.Center, Direction.ToRotation(), 1.15f, Princess);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float t = Age - Charge;
        if (t >= 0f && t < 3f) FranStarFx.iHateAI_ScreenTint(Color.White, .2f * (1f - t / 3f));
        FranStarVfx.iHateAI_Roar(Start, Direction, Age, Princess, Projectile.identity * 7 + 3, Main.GlobalTimeWrappedHourly);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}


/// <summary>觉醒·黑雷期间每一拍挥刀从空中劈下的黑雷：6 帧前兆后命中一次（雷柱 + 落地横向范围），
/// 每名玩家同屏最多 3 道（黑雷姬 4 道）；伤害走 FranStarBudget.AwakeningSkyStrike。ai0 = 目标+1，ai1 = 黑雷姬。</summary>
public sealed class FranAwakeningSkyStrike : ModProjectile, IFranStarProjectile
{
    private const int Warn = FranStarVfx.SkyStrikeWarn;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private int TargetIndex => (int)Projectile.ai[0] - 1;
    private bool Princess => Projectile.ai[1] > 0f;
    private float Age => Projectile.localAI[0];
    private float Reach => Princess ? 190f : 150f;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = FranStarVfx.SkyStrikeLife;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age is Warn + 1 or Warn + 2 ? null : false;
    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age <= Warn && Main.npc.IndexInRange(TargetIndex) && Main.npc[TargetIndex].active && !Main.npc[TargetIndex].friendly)
            Projectile.Center = Main.npc[TargetIndex].Center;
        if (Age == Warn)
        {
            Projectile.localAI[1] = FranStarFx.iHateAI_GroundBelow(Projectile.Center, 360f);
            if (!Main.dedServ)
            {
                Vector2 di = new(Projectile.Center.X, Projectile.localAI[1]);
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = .5f, Pitch = .1f, MaxInstances = 3 }, di);
                if (Projectile.owner == Main.myPlayer)
                    Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(di, Princess ? 3.4f : 2.6f);
                for (int i = 0; i < (Princess ? 8 : 6); i++)
                    FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(di - new Vector2(0f, 6f),
                        new Vector2(Main.rand.NextFloat(-6f, 6f), Main.rand.NextFloat(-8f, -2f)),
                        i % 3 == 0 ? FranStarPalette.BlackGold : FranStarPalette.BlackEdge, Main.rand.NextFloat(.5f, .9f), Main.rand.Next(16, 26), .18f, true));
            }
        }
        if (!Main.dedServ && Age >= Warn && Age < Warn + 10)
            Lighting.AddLight(Projectile.Center, .32f, .18f, .6f);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float di = Projectile.localAI[1] > 0f ? Projectile.localAI[1] : Projectile.Center.Y + 40f;
        Rectangle column = new((int)Projectile.Center.X - 46, (int)(di - 520f), 92, 530);
        Rectangle splash = new((int)(Projectile.Center.X - Reach), (int)di - 90, (int)(Reach * 2f), 100);
        return column.Intersects(targetHitbox) || splash.Intersects(targetHitbox);
    }
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.Knockback *= .2f;
    public override bool PreDraw(ref Color lightColor)
    {
        float di = Projectile.localAI[1] > 0f ? Projectile.localAI[1] : FranStarFx.iHateAI_GroundBelow(Projectile.Center, 360f);
        float t = Age - Warn;
        if (t >= 0f && t < 2f && Projectile.owner == Main.myPlayer) FranStarFx.iHateAI_ScreenTint(Color.White, .1f * (1f - t / 2f));
        FranStarVfx.iHateAI_AwakeningSkyStrike(Projectile.Center, di, Age, Projectile.identity * 23 + 11, Princess, Main.GlobalTimeWrappedHourly);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>觉醒·黑雷 / 黑雷姬的开场 40 帧分镜与持续外观（不造成伤害）。</summary>
public sealed class FranAwakeningAura : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private float Age => Projectile.localAI[0];
    private bool Princess => Projectile.ai[0] > 0f;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 40;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 30;
        Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead) { Projectile.Kill(); return; }
        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        Projectile.Center = zhu.MountedCenter;
        Projectile.localAI[0]++;
        if (fran.PotentialActive && Projectile.localAI[1] == 0f)
            Projectile.timeLeft = 31;
        else if (Projectile.localAI[1] == 0f)
            Projectile.localAI[1] = 1f;
        if (Projectile.localAI[1] > 0f) Projectile.localAI[1]++;
        if (Main.dedServ) return;
        Lighting.AddLight(zhu.Center, .3f, .16f, .55f);
        if (Age == 6f)
        {
            SoundEngine.PlaySound(SoundID.Thunder with { Volume = .55f }, zhu.Center);
            if (zhu.whoAmI == Main.myPlayer) fran.iHateAI_ShakeScreen(zhu.Center, 8f);
            FranLightingBoltsSystem.iHateAI_SpawnThunderImpact(zhu.Center - new Vector2(0f, 16f), FranStarPalette.BlackEdge, .9f);
        }
        if (Age is >= 10f and < 24f && (int)Age % 5 == 0)
            FranLightingBoltsSystem.iHateAI_SpawnThunderImpact(zhu.Center + Main.rand.NextVector2Circular(16f, 24f), FranStarPalette.BlackEdge, .35f);
        if (Age == 24f)
        {
            for (int i = 0; i < 12; i++)
                FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(zhu.Center, Main.rand.NextVector2Unit() * Main.rand.NextFloat(3f, 9f),
                    i % 3 == 0 ? FranStarPalette.BlackGold : FranStarPalette.BlackEdge, Main.rand.NextFloat(.7f, 1.1f), Main.rand.Next(20, 32), .1f, true));
            for (int i = 0; i < 6; i++)
                FranParticleSystem.iHateAI_Spawn(new FranHeavySmokeParticle(zhu.Bottom + new Vector2(Main.rand.NextFloat(-40f, 40f), -6f),
                    new Vector2(Main.rand.NextFloat(-1.6f, 1.6f), -Main.rand.NextFloat(.3f, 1.1f)), new Color(26, 18, 44),
                    Main.rand.NextFloat(.8f, 1.3f), Main.rand.Next(36, 52), .5f));
            FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(zhu.Center, Vector2.Zero, FranStarPalette.BlackEdge,
                new Vector2(.4f, .2f), new Vector2(2.6f, 1.1f), 0f, 22));
        }
        if (Age > 40f && (int)Age % 120 == 0)
            SoundEngine.PlaySound(SoundID.Item93 with { Volume = .16f, Pitch = -.6f }, zhu.Center);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Player zhu = Main.player[Projectile.owner];
        if (Age < 6f) FranStarFx.iHateAI_ScreenTint(Color.Black, .18f * Math.Min(1f, Age / 2f));
        else if (Age < 10f) FranStarFx.iHateAI_ScreenTint(Color.White, .28f * (1f - (Age - 6f) / 4f));
        float dan = Projectile.localAI[1] > 0f ? Projectile.localAI[1] / 30f : 0f;
        if (zhu.whoAmI == Main.myPlayer)
            FranStarVfx.iHateAI_AwakeningVignette(Main.screenPosition, Main.screenWidth, Main.screenHeight,
                FranStarVfx.iHateAI_Sat((Age - 20f) / 14f) * (1f - FranStarVfx.iHateAI_Sat(dan)), Princess, Main.GlobalTimeWrappedHourly);
        FranStarVfx.iHateAI_Awakening(zhu.MountedCenter + new Vector2(0f, zhu.gfxOffY), zhu.Bottom.Y, zhu.direction, Age, dan,
            Princess, Main.GlobalTimeWrappedHourly);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>分体创造：重击命中帧召唤的分身剑，与重击同步一斩，并沿同一轴线放一道现有的 FranReplaySlash。</summary>
public sealed class FranStarCloneSword : ModProjectile, IFranStarProjectile
{
    public override string Texture => FranShiFuVisuals.MiniBladePath;
    private float Age => Projectile.localAI[0];
    private int Side => Projectile.ai[0] >= 0f ? 1 : -1;
    private Vector2 Axis => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 30;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 30;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Age == FranStarVfx.CloneLaunch && Projectile.owner == Main.myPlayer)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Axis * 4f,
                ModContent.ProjectileType<FranReplaySlash>(), Projectile.damage, Projectile.knockBack * .3f, Projectile.owner,
                2f, Side > 0 ? 1f : 0f);
        if (Age == 6f && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .28f, Pitch = .3f }, Projectile.Center);
        if (Age == 22f && !Main.dedServ)
            for (int i = 0; i < 4; i++)
                FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(Projectile.Center + Axis * Main.rand.NextFloat(0f, 60f),
                    Main.rand.NextVector2Circular(2.5f, 2.5f), FranStarPalette.CloneAccent, Main.rand.NextFloat(.5f, .8f), Main.rand.Next(14, 22)));
    }
    public override bool PreDraw(ref Color lightColor)
    {
        FranStarVfx.iHateAI_DrawClone(TextureAssets.Projectile[Type].Value, Projectile.Center, Axis, Side, Age);
        return false;
    }
}

/// <summary>障壁 I（弱档 2 层）/ 完全障壁（5 层）：蓝白 cel 晶面护盾，层数与周期由星图决定，不带反击斩。</summary>
public sealed class FranStarBarrier : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    internal bool Full => Projectile.ai[0] > 0f;
    internal int MaxIntegrity => Full ? Math.Max(1, FranBalance.MagicBarrierMaximumIntegrity) : Math.Max(1, (int)MathF.Round(FranBalance.MagicBarrierMaximumIntegrity * .4f));
    private float visual;
    private ulong nextHit;
    public override void SetDefaults()
    {
        Projectile.width = 104; Projectile.height = 136; Projectile.timeLeft = 3600;
        Projectile.tileCollide = false; Projectile.penetrate = -1; Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        if (!zhu.active || zhu.dead || !fran.FranMode || !FranStarWorld.iHateAI_Has(FranStarId.BarrierI)) { Projectile.localAI[2] = 2f; Projectile.Kill(); return; }
        if (Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            if (Projectile.ai[1] <= 0f) Projectile.ai[1] = MaxIntegrity;
            visual = Projectile.ai[1];
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = .32f, Pitch = .32f }, zhu.Center);
                const int shards = 8;
                for (int i = 0; i < shards; i++) {
                    Vector2 d = (MathHelper.TwoPi * i / shards).ToRotationVector2();
                    FranParticleSystem.iHateAI_Spawn(new FranBarrierShardParticle(zhu.Center + d * 64f, -d * 3.2f, FranStarPalette.BarrierAccent,
                        new Vector2(16f, 5f), 18));
                }
            }
        }
        if (Full != FranStarWorld.iHateAI_Has(FranStarId.FullBarrier) && zhu.whoAmI == Main.myPlayer)
        {
            Projectile.ai[0] = FranStarWorld.iHateAI_Has(FranStarId.FullBarrier) ? 1f : 0f;
            Projectile.ai[1] = MaxIntegrity;
            Projectile.netUpdate = true;
        }
        Projectile.Center = zhu.MountedCenter + new Vector2(0f, zhu.gfxOffY);
        Projectile.timeLeft = 2;
        Projectile.rotation += .006f;
        Projectile.ai[2] = Math.Max(0f, Projectile.ai[2] - .075f);
        visual = MathHelper.Lerp(visual, Projectile.ai[1], .16f);
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .08f, .2f, .36f);
    }

    internal static FranStarBarrier iHateAI_Find(Player owner)
    {
        int lei = ModContent.ProjectileType<FranStarBarrier>();
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == owner.whoAmI && projectile.type == lei && projectile.ai[1] > 0f)
                return (FranStarBarrier)projectile.ModProjectile;
        return null;
    }

    internal bool CanAbsorb => Main.GameUpdateCount >= nextHit;

    internal void iHateAI_TakeHit(Player owner)
    {
        if (!CanAbsorb) return;
        nextHit = Main.GameUpdateCount + 18;
        Projectile.ai[1] -= 1f;
        Projectile.ai[2] = 1f;
        Projectile.netUpdate = true;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit53 with { Volume = .4f, Pitch = .24f }, owner.Center);
            for (int i = 0; i < 5; i++)
                FranParticleSystem.iHateAI_Spawn(new FranBarrierShardParticle(owner.Center, Main.rand.NextVector2Circular(5f, 5f),
                    FranStarPalette.BarrierPale, new Vector2(Main.rand.NextFloat(8f, 16f), 3f), Main.rand.Next(12, 20)));
        }
        if (Projectile.ai[1] <= 0f)
        {
            Projectile.localAI[2] = 1f;
            owner.GetModPlayer<FranStarPlayer>().iHateAI_OnBarrierBroken();
            Projectile.Kill();
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || Projectile.localAI[2] != 1f) return;
        SoundEngine.PlaySound(SoundID.Item27 with { Volume = .6f, Pitch = -.12f }, Projectile.Center);
        const int shards = 18;
        for (int i = 0; i < shards; i++)
            FranParticleSystem.iHateAI_Spawn(new FranBarrierShardParticle(Projectile.Center, Main.rand.NextVector2Unit() * Main.rand.NextFloat(2.5f, 8f),
                i % 3 == 0 ? Color.White : FranStarPalette.BarrierAccent,
                new Vector2(Main.rand.NextFloat(10f, 22f), Main.rand.NextFloat(3f, 7f)), Main.rand.Next(16, 26)));
        FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(Projectile.Center, Vector2.Zero, FranStarPalette.BarrierAccent,
            new Vector2(.5f, .6f), new Vector2(2.2f, 2.6f), 0f, 20));
        FranStarEffects.iHateAI_AddBarrierBreak(Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // 与原版魔力屏障（战术 MagicBarrier）同一套着色器外观；障壁 I 与完全障壁只在机制上不同，视觉一致。
        float integrity = MathHelper.Clamp(visual / MaxIntegrity, 0f, 1f);
        FranBarrierRenderer.iHateAI_TryDraw(Projectile.Center, integrity, MathHelper.Clamp(Projectile.ai[2], 0f, 1f), Projectile.rotation);
        return false;
    }
}

/// <summary>本机短命特效队列（命中星爆、生命吸收光丝、鉴定标记、障壁破碎白闪），画在弹幕层之后。</summary>
public sealed class FranStarEffects : ModSystem
{
    private enum Kind : byte { BlackBurst, BlackBurstPrincess, LifeThread, BarrierBreak, RegenNeedle }
    private readonly record struct Fx(Kind Kind, Vector2 A, Vector2 B, float Value, int Owner, ulong Tick);
    private static readonly List<Fx> Items = new(48);
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void Load() => On_Main.DrawProjectiles += iHateAI_Draw;
    public override void Unload() { On_Main.DrawProjectiles -= iHateAI_Draw; Items.Clear(); }
    public override void OnWorldUnload() => Items.Clear();

    private static void iHateAI_Add(Fx fx) {
        if (Main.dedServ) return;
        if (Items.Count >= 48) Items.RemoveAt(0);
        Items.Add(fx);
    }
    internal static void iHateAI_AddBlackBurst(Vector2 point, float rotation, float size, bool princess) =>
        iHateAI_Add(new(princess ? Kind.BlackBurstPrincess : Kind.BlackBurst, point, new Vector2(rotation, size), 0, -1, Main.GameUpdateCount));
    internal static void iHateAI_AddLifeThread(Vector2 from, int owner) => iHateAI_Add(new(Kind.LifeThread, from, Vector2.Zero, 0, owner, Main.GameUpdateCount));
    internal static void iHateAI_AddBarrierBreak(Vector2 center) => iHateAI_Add(new(Kind.BarrierBreak, center, Vector2.Zero, 0, -1, Main.GameUpdateCount));
    internal static void iHateAI_AddRegenNeedle(int owner) => iHateAI_Add(new(Kind.RegenNeedle, Vector2.Zero, Vector2.Zero, 0, owner, Main.GameUpdateCount));

    private static void iHateAI_Draw(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (Main.gameMenu) return;
        for (int i = Items.Count - 1; i >= 0; i--) {
            Fx fx = Items[i];
            float age = Main.GameUpdateCount - fx.Tick;
            switch (fx.Kind)
            {
                case Kind.BlackBurst:
                case Kind.BlackBurstPrincess:
                    if (age >= 10) { Items.RemoveAt(i); continue; }
                    FranStarVfx.iHateAI_BlackBurst(fx.A, fx.B.X, fx.B.Y, age, fx.Kind == Kind.BlackBurstPrincess);
                    break;
                case Kind.LifeThread:
                    if (age >= 14 || !Main.player.IndexInRange(fx.Owner)) { Items.RemoveAt(i); continue; }
                    FranStarVfx.iHateAI_LifeThread(fx.A, Main.player[fx.Owner].Center - new Vector2(0f, 6f), age);
                    break;
                case Kind.BarrierBreak:
                    if (age >= 4) { Items.RemoveAt(i); continue; }
                    FranStarVfx.iHateAI_Starburst(fx.A, .3f, 90f * (1f - age / 4f), 46f, 8, 5f, FranStarPalette.BarrierAccent, Color.White, 1f - age / 4f);
                    break;
                case Kind.RegenNeedle:
                    if (age >= 20 || !Main.player.IndexInRange(fx.Owner)) { Items.RemoveAt(i); continue; }
                    Player p = Main.player[fx.Owner];
                    float a = FranStarVfx.iHateAI_Sat((20f - age) / 10f);
                    FranCelMesh.iHateAI_Needle(p.Center + new Vector2(-6f, -age * 1.6f), -Vector2.UnitY, 22f, 1.6f, FranStarPalette.RegenAccent * a, .3f);
                    FranCelMesh.iHateAI_Needle(p.Center + new Vector2(8f, 4f - age * 1.3f), -Vector2.UnitY, 14f, 1.1f, FranStarPalette.RegenPale * a, .3f);
                    break;
            }
        }
        Player ben = Main.LocalPlayer;
        if (ben is not null && ben.active)
        {
            FranStarPlayer xing = ben.GetModPlayer<FranStarPlayer>();
            int mubiao = xing.AppraisalTarget;
            if (mubiao >= 0 && Main.npc.IndexInRange(mubiao) && Main.npc[mubiao].active)
            {
                NPC npc = Main.npc[mubiao];
                float daxiao = Math.Clamp(Math.Max(npc.width, npc.height) * 1.1f, 40f, 180f);
                FranStarVfx.iHateAI_Appraisal(npc.Center, daxiao, xing.AppraisalAge, Main.GlobalTimeWrappedHourly, FranStarPalette.EyeAccent);
            }
        }
        FranCelMesh.iHateAI_Flush(false);
    }
}

/// <summary>弗兰冲刺的视觉（克眼：撞击弹开 / 双子：贯穿）。只做画面，跟随所有者，冲刺结束后 10 帧淡出。ai0 = 已强化。</summary>
public sealed class FranStarDashFx : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private readonly Vector2[] history = new Vector2[12];
    private int count;
    private bool Upgraded => Projectile.ai[0] > 0f;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead) { Projectile.Kill(); return; }
        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        if (fran.DashTimer > 0)
        {
            Projectile.timeLeft = Math.Max(Projectile.timeLeft, 11);
            if (zhu.velocity.LengthSquared() > 1f) Projectile.velocity = zhu.velocity;
            Projectile.Center = zhu.Center;
            if (count < history.Length) history[count++] = zhu.Center;
            else { Array.Copy(history, 1, history, 0, history.Length - 1); history[^1] = zhu.Center; }
        }
        else if (Projectile.timeLeft > 10) Projectile.timeLeft = 10;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, .2f, .1f, .35f);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (count < 2) return false;
        float a1 = Math.Min(1f, Projectile.timeLeft / 10f);
        FranStarVfx.iHateAI_DashStreak(history.AsSpan(0, count), Projectile.velocity.SafeNormalize(Vector2.UnitX), a1, Upgraded,
            Projectile.identity * 7, Main.GlobalTimeWrappedHourly);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}

/// <summary>冲刺落点画面：ai0 = 1 贯穿 / 0 撞击弹开，ai1 = 冲刺方向角。</summary>
public sealed class FranStarDashImpact : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 16;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f && !Main.dedServ)
        {
            Vector2 dir = Projectile.ai[1].ToRotationVector2();
            for (int i = 0; i < 6; i++)
                FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(Projectile.Center,
                    (Projectile.ai[0] > 0f ? dir : -dir).RotatedByRandom(.9f) * Main.rand.NextFloat(3f, 8f),
                    i % 2 == 0 ? FranStarPalette.BlackEdge : FranStarPalette.BlackGold, Main.rand.NextFloat(.5f, .9f), Main.rand.Next(14, 22), .12f, true));
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        FranStarVfx.iHateAI_DashImpact(Projectile.Center, Projectile.ai[1].ToRotationVector2(), Projectile.localAI[0], Projectile.ai[0] > 0f, Projectile.identity * 5);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}
