using System;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

/// <summary>血肉墙「蓄力激光」：按一次激光键 → 师父握在手中震颤并吸入能量（至少 60 帧）→ 按左键放出约 8 格粗、
/// 一直延伸到屏幕外的直线剑光，持续 60 帧（与 SHPC 大招超级激光的 LaserTime 相同），不被物块阻挡（同 SHPC）。
/// 蓄满后 5 秒内不按左键则自动收招（只进入 5 秒短冷却）。ai[0] = 阶段（0 蓄力/待发，1 放射，2 收招），ai[1] = 阶段计时。</summary>
public sealed class FranChargedLaser : ModProjectile, IFranStarProjectile
{
    public const int ChargeTime = 60, ReadyTimeout = 300, FireTime = 60, RecoverTime = 16;
    public const float BeamWidth = 128f, BeamLength = 3200f;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private int State { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }
    private int Timer { get => (int)Projectile.ai[1]; set => Projectile.ai[1] = value; }
    private bool fireQueued, previousMouse = true;
    private SlotId chargeSound;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 6;
        Projectile.hide = false;
    }

    public override bool? CanDamage() => State == 1 && Timer >= 3 && Timer < FireTime - 6 ? null : false;
    public override bool ShouldUpdatePosition() => false;
    internal bool Ready => State == 0 && Timer >= ChargeTime;
    internal float Charge => State == 0 ? Math.Clamp(Timer / (float)ChargeTime, 0f, 1f) : 1f;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float dian = 0f;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center,
            Projectile.Center + dir * BeamLength, BeamWidth, ref dian);
    }

    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead || zhu.HeldItem.ModItem is not ShiFu || zhu.CCed || zhu.noItems)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;
        // 蓄力随便瞄，开炮以后每帧最多拧 0.035 弧度。悠着点。
        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 aim = (Main.MouseWorld - zhu.MountedCenter).SafeNormalize(Vector2.UnitX * zhu.direction);
            Vector2 dangqian = Projectile.velocity.SafeNormalize(aim);
            float guai = State == 1 ? .035f : .35f;
            float cha = MathHelper.WrapAngle(aim.ToRotation() - dangqian.ToRotation());
            Vector2 xia = (dangqian.ToRotation() + Math.Clamp(cha, -guai, guai)).ToRotationVector2();
            if (Vector2.DistanceSquared(xia, dangqian) > .0004f || Main.GameUpdateCount % 20 == 0) Projectile.netUpdate = true;
            Projectile.velocity = xia;
        }
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        zhu.ChangeDir(dir.X >= 0f ? 1 : -1);
        zhu.heldProj = Projectile.whoAmI;
        zhu.itemTime = zhu.itemAnimation = 2;
        zhu.itemRotation = MathF.Atan2(dir.Y * zhu.direction, dir.X * zhu.direction);
        zhu.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dir.ToRotation() - MathHelper.PiOver2);
        Projectile.Center = zhu.RotatedRelativePoint(zhu.MountedCenter) + dir * 30f;
        Timer++;

        if (State == 0)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                bool shu_biao = Main.mouseLeft && !Main.LocalPlayer.mouseInterface;
                // Click now, fire when ready. No need to mash it.
                if (shu_biao && !previousMouse) fireQueued = true;
                previousMouse = shu_biao;
            }
            if (!Main.dedServ && Timer == 1)
                chargeSound = SoundEngine.PlaySound(SoundID.Item15 with { Volume = .5f, Pitch = -.35f }, Projectile.Center);
            if (!Main.dedServ && Timer == ChargeTime)
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = .55f, Pitch = .45f }, Projectile.Center);
            if (Timer >= ChargeTime && fireQueued && Projectile.owner == Main.myPlayer)
            {
                State = 1; Timer = 0; Projectile.netUpdate = true;
            }
            else if (Timer >= ChargeTime + ReadyTimeout && Projectile.owner == Main.myPlayer)
            {
                zhu.GetModPlayer<FranStarPlayer>().iHateAI_OnLaserCancelled();
                State = 2; Timer = 0; Projectile.netUpdate = true;
            }
            return;
        }
        if (State == 1)
        {
            if (Timer == 1)
            {
                if (!Main.dedServ && SoundEngine.TryGetActiveSound(chargeSound, out ActiveSound s)) s.Stop();
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Volume = .8f, Pitch = -.1f }, Projectile.Center);
                    SoundEngine.PlaySound(SoundID.Zombie104 with { Volume = .45f, Pitch = .25f }, Projectile.Center);
                }
                if (Projectile.owner == Main.myPlayer) zhu.GetModPlayer<FranStarPlayer>().iHateAI_OnLaserFired();
            }
            zhu.velocity *= .9f;
            if (Projectile.owner == Main.myPlayer && Timer % 4 == 0)
                iHateAI_FranScreenShake(Timer < 8 ? 5f : 2f);
            if (!Main.dedServ)
                Lighting.AddLight(Projectile.Center + dir * 200f, .4f, .8f, 1.1f);
            if (Timer >= FireTime) { State = 2; Timer = 0; }
            return;
        }
        if (Timer >= RecoverTime) Projectile.Kill();
    }

    private static void iHateAI_FranScreenShake(float power) {
        if (Main.dedServ) return;
        PunchCameraModifier shake = new(Main.LocalPlayer.Center, Main.rand.NextVector2Unit(), power, 6f, 8, 600f, "FranChargedLaser");
        Main.instance.CameraModifiers.Add(shake);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) => modifiers.Knockback *= .15f;

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ && SoundEngine.TryGetActiveSound(chargeSound, out ActiveSound s)) s.Stop();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player zhu = Main.player[Projectile.owner];
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 grip = zhu.RotatedRelativePoint(zhu.MountedCenter) + dir * 6f;
        FranStarVfx.iHateAI_HeldLaser(FranShiFuVisuals.Texture, grip, dir, State, Timer, Main.GlobalTimeWrappedHourly, Projectile.identity);
        return false;
    }
}
