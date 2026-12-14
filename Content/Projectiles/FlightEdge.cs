using System;
using System.IO;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

// ai[2] packs charge in bit 0, shape in bits 1–2 and the meteor order above them.
internal enum EdgeKind { Wave = 1, Meteor, Bolt }

public sealed class FlightEdge : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private int Element => (int)Projectile.ai[0];
    internal int PanelDamage { get; set; }
    internal EdgeKind Kind => (EdgeKind)(((int)Projectile.ai[2] >> 1) & 3);
    internal const float WaveSpeed = 60f;
    private const int WaveFade = 35;
    private const int WaveEnd = 37;
    internal const int RiseTicks = 16;
    internal const int MeteorLife = 180;
    private int launchTick;
    private Vector2 origin, high, landing;
    private int Order => Math.Clamp((int)Projectile.ai[2] >> 3, 0, 4);
    internal int Phase => (int)Projectile.localAI[0] - launchTick;
    internal const int Dive = 5;
    internal Vector2 DiveDirection => (landing - high).SafeNormalize(Vector2.UnitY);
    private bool Wave => Kind == EdgeKind.Wave;
    private bool Meteor => Kind == EdgeKind.Meteor;
    private bool Charged => ((int)Projectile.ai[2] & 1) != 0;
    private bool Bolt => Kind == EdgeKind.Bolt;
    private float Radius => Math.Clamp(Projectile.ai[1], 20, 184);
    private Vector2 Forward => Projectile.velocity.SafeNormalize(Vector2.UnitX);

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
        Projectile.timeLeft = 14;
    }

    public override void AI()
    {
        if (Wave)
        {
            // 节拍跟泰拉刃走，月牙还是咱家的。
            float age = ++Projectile.localAI[0];
            if (age == 1f) Projectile.timeLeft = WaveEnd;
            if (age >= WaveEnd) { Projectile.Kill(); return; }
            if (Projectile.velocity.LengthSquared() > 64f) Projectile.velocity *= .94f;
            if (age >= WaveFade) Projectile.velocity *= .76f;
            else if (FranStarWorld.iHateAI_Has(FranStarId.Telekinesis)) iHateAI_GuideWave();
        }
        else if (Bolt)
        {
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 4);
            if (Projectile.localAI[0]++ == 0 && !Main.dedServ)
                FlightEffects.iHateAI_Burst(Projectile.Center, Vector2.UnitX, .48f, 3, Charged, ImpactThunder.Wave);
        }
        else if (Meteor)
            iHateAI_UpdateMeteor();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, Element == 2 ? new Vector3(.45f,.14f,.03f) : new Vector3(.08f,.25f,.36f));
    }

    public override bool ShouldUpdatePosition() => !Meteor;

    // Стартуем из взрыва по очереди. А то первая уже всё убила, куда лететь остальным?
    private void iHateAI_UpdateMeteor()
    {
        int age = (int)++Projectile.localAI[0];
        if (age == 1)
        {
            Projectile.timeLeft = MeteorLife;
            origin = landing = Projectile.Center;
            high = origin + Projectile.velocity * RiseTicks;
            launchTick = Math.Clamp(FranBalance.iHateAI_GetInt(nameof(FranBalance.MeteorChargeTicks), FranBalance.MeteorChargeTicks), 18, 90)
                + Order * Math.Clamp(FranBalance.iHateAI_GetInt(nameof(FranBalance.MeteorIntervalTicks), FranBalance.MeteorIntervalTicks), 1, 15);
        }
        if (Phase < 0)
        {
            float u = Math.Clamp(age / (float)RiseTicks, 0, 1);
            Projectile.Center = Vector2.Lerp(origin, high, 1 - (1-u)*(1-u));
            return;
        }
        if (Phase == 0 && Projectile.owner == Main.myPlayer)
        {
            float range = FranBalance.iHateAI_GetFloat(nameof(FranBalance.MeteorSeekRange), FranBalance.MeteorSeekRange);
            float best = range * range;
            foreach (NPC npc in Main.ActiveNPCs) {
                if (!npc.CanBeChasedBy(Projectile)) continue;
                float dist = Vector2.DistanceSquared(npc.Center, origin);
                if (dist >= best) continue;
                best = dist;
                landing = npc.Center + npc.velocity * Dive;
            }
            Projectile.netUpdate = true;
        }
        float t = Math.Clamp(Phase / (float)Dive, 0, 1);
        Projectile.Center = Vector2.Lerp(high, landing, t * (.55f + .45f * t));
        if (Phase == Dive && !Main.dedServ)
            Terraria.Audio.SoundEngine.PlaySound(FlightSounds.Slam with { Volume = .32f, Pitch = .18f }, landing);
        if (Phase >= Dive + 12) Projectile.Kill();
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        if (!Meteor) return;
        writer.Write((byte)Projectile.localAI[0]);
        writer.Write((byte)launchTick);
        writer.WriteVector2(high);
        writer.WriteVector2(landing);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        if (!Meteor) return;
        Projectile.localAI[0] = reader.ReadByte();
        launchTick = reader.ReadByte();
        high = reader.ReadVector2();
        landing = reader.ReadVector2();
    }

    private void iHateAI_GuideWave()
    {
        int age = (int)Projectile.localAI[1]++;
        if (age < 5 || age % 3 != 0 || Projectile.owner != Main.myPlayer || Projectile.velocity == Vector2.Zero) return;
        NPC zuijia = null;
        float zuijin = 260f * 260f;
        for (int i = 0; i < Main.maxNPCs; i++) {
            NPC npc = Main.npc[i];
            if (!npc.CanBeChasedBy(Projectile)) continue;
            float juli = Vector2.DistanceSquared(npc.Center, Projectile.Center);
            if (juli < zuijin) { zuijin = juli; zuijia = npc; }
        }
        if (zuijia is null) return;
        float dangqian = Projectile.velocity.ToRotation();
        float wanted = (zuijia.Center - Projectile.Center).ToRotation();
        float guai = MathHelper.Clamp(MathHelper.WrapAngle(wanted - dangqian), -MathHelper.ToRadians(6f), MathHelper.ToRadians(6f));
        Projectile.velocity = Projectile.velocity.RotatedBy(guai);
        Projectile.netUpdate = true;
    }

    public override bool? CanDamage() => Meteor ? (Phase == Dive ? null : false) :
        Wave && Projectile.localAI[0] >= WaveFade ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 p = Projectile.Center;
        Vector2 n = Bolt ? Vector2.UnitY : new Vector2(-Forward.Y, Forward.X);
        Vector2 qi = Bolt ? p - n * 180 : p - n * Radius - Forward * (.48f * Radius);
        Vector2 end = Bolt ? p + n * 19 : p + n * Radius - Forward * (.48f * Radius);
        float dian = 0;
        if (Meteor) return targetHitbox.Distance(p) <= 80f;
        if (Bolt) return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(),targetHitbox.Size(),
            qi, end, 27f, ref dian);
        // At launch the wave moves farther than its thickness. Sweep the crescent
        // across the last step so even narrow targets between frames register.
        int bu1 = Wave ? Math.Clamp((int)MathF.Ceiling(Projectile.velocity.Length() / 16f), 1, 4) : 1;
        for (int i = 0; i <= bu1; i++) {
            Vector2 back = Projectile.velocity * (i / (float)bu1);
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), qi - back, p - back, 25f, ref dian)
                || Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p - back, end - back, 25f, ref dian))
                return true;
            if (!Wave) break;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target)) modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Element == 2) target.AddBuff(BuffID.OnFire3, 120);
        if (FranStarFx.iHateAI_Owns(Projectile)) iHateAI_TryStrikeWaveLightning(target);
    }

    internal void iHateAI_TryStrikeWaveLightning(NPC target)
    {
        // 第一下才叫雷。雷要是也能叫雷，嗯……先放过显卡吧。
        if (!Wave || Element != 3 || Projectile.localAI[2] != 0f) return;
        Projectile.localAI[2] = 1f;
        float weight = FranBalance.iHateAI_GetFloat(nameof(FranBalance.WaveLightningWeight), FranBalance.WaveLightningWeight);
        int slot = Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Hitbox.ClosestPointInRect(Projectile.Center),
            Vector2.Zero, Type, FranStarBudget.iHateAI_Scale(PanelDamage, weight),
            Projectile.knockBack, Projectile.owner, Element, Radius, (int)EdgeKind.Bolt * 2 + (Charged ? 1 : 0));
        if (Main.projectile.IndexInRange(slot)) Main.projectile[slot].CritChance = Projectile.CritChance;
    }

    internal static float iHateAI_WaveOpacity(float age)
    {
        // Two ticks of overtime for the fade. Hurtbox went home already.
        float fadeAge = age + 3f * Math.Max(0f, age - WaveFade);
        return Math.Clamp(age / 9f, 0f, 1f) * Math.Clamp((43f - fadeAge) / 12f, 0f, 1f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Meteor)
        {
            FranStarVfx.iHateAI_Meteor(Projectile.Center, DiveDirection, (int)Projectile.localAI[0], Phase, Order);
            FranCelMesh.iHateAI_Flush(true);
        }
        else if (Wave)
        {
            FranStarVfx.iHateAI_Shockwave(Projectile.Center, Forward, Radius, Element, Charged,
                Projectile.localAI[0], iHateAI_WaveOpacity(Projectile.localAI[0]));
            FranCelMesh.iHateAI_Flush(true);
        }
        return false;
    }
}
