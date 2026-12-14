using System;
using System.IO;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles.BlackHole;

public sealed class FranSingularityUltimate : ModProjectile
{
    public override bool IsLoadingEnabled(Mod mod) => FranUltimateInfo.iHateAI_IsSelectable(FranUltimateKind.Singularity);
    internal enum HolePhase : byte { Charging, Flight, Collapse, Aftermath }
    internal HolePhase Phase { get; private set; }
    internal int PhaseAge { get; private set; }
    private Vector2 aim;
    private Vector2 swordDirection = -Vector2.UnitY;
    private bool initialized;
    private bool detonateRequested;
    private bool previousRight;
    private bool burstShown;
    private bool launchedSound;
    private int inputTimer;
    private int panelDamage;
    private int armorPenetration;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private Player Owner => Main.player[Projectile.owner];
    private int Slot => (int)Projectile.ai[2];
    public bool WeaponLocked => Phase == HolePhase.Charging || Phase == HolePhase.Flight &&
        !FranSingularityRules.iHateAI_CanDetonate(PhaseAge);
    internal bool BodyVisible => Phase != HolePhase.Aftermath;
    internal float VisualStrength => Phase switch
    {
        HolePhase.Charging => MathHelper.SmoothStep(0f, 0.7f, PhaseAge / (float)FranSingularityRules.ChargeFrames),
        HolePhase.Flight => MathHelper.SmoothStep(0.7f, 1f, Math.Min(1f, PhaseAge / 120f)),
        HolePhase.Collapse => 1f,
        _ => MathHelper.Clamp(1f - PhaseAge / 24f, 0f, 1f)
    };

    public override string Texture => "Fran/Assets/Textures/BlackHole/TransparentPixel";
    public static FranSingularityUltimate iHateAI_Find(int owner)
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == owner && projectile.ModProjectile is FranSingularityUltimate hole)
                return hole;
        return null;
    }
    public static FranSingularityUltimate iHateAI_FindAny()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is FranSingularityUltimate hole)
                return hole;
        return null;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.timeLeft = 2;
        Projectile.scale = 0f;
    }
    // Hits are resolved once per real tick on the authority, including after the owner dies.
    // This avoids client/server double hits, shared NPC immunity, and extraUpdates changing DPS.
    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)Phase);
        writer.Write(PhaseAge);
        writer.Write(aim.X); writer.Write(aim.Y);
        writer.Write(swordDirection.X); writer.Write(swordDirection.Y);
        writer.Write(panelDamage);
        writer.Write(armorPenetration);
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        HolePhase pai = (HolePhase)reader.ReadByte();
        int age = reader.ReadInt32();
        Vector2 mubiao = new(reader.ReadSingle(), reader.ReadSingle());
        Vector2 fang = new(reader.ReadSingle(), reader.ReadSingle());
        int kuang = reader.ReadInt32();
        int penetration = reader.ReadInt32();
        // Only the server advances the clock/phase or sets the damage snapshot.
        if (Authority)
            return;
        Phase = pai; PhaseAge = age; aim = mubiao; swordDirection = fang;
        panelDamage = kuang; armorPenetration = penetration;
        if (!initialized && !Main.dedServ)
            previousRight = Mouse.GetState().RightButton == ButtonState.Pressed;
        initialized = true;
    }

    internal void iHateAI_ReceiveInput(Vector2 target, bool detonate)
    {
        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y) || Owner.dead)
            return;
        aim = SustainedBlackHole.iHateAI_ClampDestination(Owner, target);
        if (Phase == HolePhase.Flight && FranSingularityRules.iHateAI_CanDetonate(PhaseAge) && detonate)
            detonateRequested = true;
    }

    public override void AI()
    {
        Projectile.timeLeft = 2;
        if (!Main.player.IndexInRange(Projectile.owner) || !Owner.active)
        {
            if (Authority) Projectile.Kill();
            return;
        }
        if (!initialized)
        {
            if (!Authority) return;
            initialized = true;
            panelDamage = Math.Max(1, Projectile.damage);
            armorPenetration = Owner.GetWeaponArmorPenetration(Owner.HeldItem);
            aim = SustainedBlackHole.iHateAI_ClampDestination(Owner, new Vector2(Projectile.ai[0], Projectile.ai[1]));
            swordDirection = new Vector2(Owner.direction * 0.12f, -Owner.gravDir).SafeNormalize(-Vector2.UnitY);
            if (!Main.dedServ)
                previousRight = Mouse.GetState().RightButton == ButtonState.Pressed;
        }

        iHateAI_ReadLocalInput();
        if (Authority)
            iHateAI_TickAuthoritative();
        else
            iHateAI_TickClientPresentation();
        if (!Projectile.active) return;

        iHateAI_UpdateScaleAndPose();
        iHateAI_UpdatePresentation();
        if (Authority && PhaseAge % 6 == 0)
            Projectile.netUpdate = true;
    }

    private void iHateAI_ReadLocalInput()
    {
        if (Main.dedServ || Projectile.owner != Main.myPlayer) return;
        bool right = Mouse.GetState().RightButton == ButtonState.Pressed;
        bool request = right && !previousRight && Main.hasFocus && !Main.playerInventory &&
            !Main.ingameOptionsWindow && Phase == HolePhase.Flight && FranSingularityRules.iHateAI_CanDetonate(PhaseAge);
        previousRight = right;
        if (Owner.dead || !Main.hasFocus) return;
        if (Authority)
            iHateAI_ReceiveInput(Main.MouseWorld, request);
        else if (++inputTimer >= 3 || request)
        {
            inputTimer = 0;
            FranModMain.iHateAI_SendSingularityInput(Projectile.identity, Main.MouseWorld, request);
        }
    }

    private void iHateAI_TickClientPresentation() {
        // Predict only motion and appearance, never phase transitions or hits.
        PhaseAge++;
        if (Phase == HolePhase.Charging && !Owner.dead)
        {
            Vector2 yao = (aim - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction);
            swordDirection = Vector2.Lerp(swordDirection, yao, 0.12f).SafeNormalize(yao);
            Projectile.Center = iHateAI_SwordTip();
        }
        else if (Phase == HolePhase.Flight)
            iHateAI_MoveInFlight();
    }

    private void iHateAI_MoveInFlight()
    {
        if (Owner.dead) { Projectile.velocity = Vector2.Zero; return; }
        Vector2 pian = aim - Projectile.Center;
        Vector2 desiredVelocity = pian.SafeNormalize(Vector2.Zero) * Math.Min(9f, pian.Length() * 0.045f);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVelocity, 0.055f);
        Projectile.Center += Projectile.velocity;
    }

    private void iHateAI_TickAuthoritative() {
        switch (Phase)
        {
            case HolePhase.Charging:
                if (Owner.dead)
                {
                    Projectile.Kill(); // No launched hole exists yet.
                    return;
                }
                PhaseAge++;
                Vector2 yao = (aim - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction);
                swordDirection = Vector2.Lerp(swordDirection, yao, 0.12f).SafeNormalize(yao);
                Projectile.Center = iHateAI_SwordTip();
                if (PhaseAge >= FranSingularityRules.ChargeFrames)
                {
                    Projectile.velocity = swordDirection * 18f;
                    iHateAI_EnterPhase(HolePhase.Flight);
                }
                break;
            case HolePhase.Flight:
                // Check before incrementing: 300 complete damage ticks are compulsory,
                // and the automatic collapse follows exactly 900 damaging flight ticks.
                bool gai = Owner.selectedItem != Slot || Owner.HeldItem.type != ModContent.ItemType<ShiFu>();
                if (FranSingularityRules.iHateAI_ShouldDetonate(PhaseAge, detonateRequested, Owner.dead, gai))
                {
                    iHateAI_EnterPhase(HolePhase.Collapse);
                    break;
                }
                iHateAI_MoveInFlight();
                iHateAI_PullEnemies();
                iHateAI_DamageEnemies(FranSingularityRules.DamageRadius, FranSingularityRules.iHateAI_TickDamage(panelDamage, PhaseAge));
                PhaseAge++;
                break;
            case HolePhase.Collapse:
                Projectile.velocity *= 0.65f;
                if (++PhaseAge >= FranSingularityRules.CollapseFrames)
                {
                    iHateAI_DamageEnemies(FranSingularityRules.ExplosionRadius, FranSingularityRules.iHateAI_ExplosionDamage(panelDamage));
                    iHateAI_EnterPhase(HolePhase.Aftermath);
                }
                break;
            case HolePhase.Aftermath:
                if (++PhaseAge >= FranSingularityRules.AftermathFrames)
                    Projectile.Kill();
                break;
        }
    }

    private void iHateAI_EnterPhase(HolePhase phase) {
        Phase = phase;
        PhaseAge = 0;
        Projectile.netUpdate = true;
        if (phase == HolePhase.Collapse)
            iHateAI_ReleasePose();
    }

    internal void iHateAI_PullEnemies()
    {
        if (!Authority) return;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!npc.CanBeChasedBy() || npc.boss || npc.knockBackResist <= 0f ||
                npc.realLife >= 0 && Main.npc.IndexInRange(npc.realLife) && Main.npc[npc.realLife].boss)
                continue;
            Vector2 pian = Projectile.Center - npc.Center;
            float juli = pian.Length();
            if (juli > FranSingularityRules.PullRadius || juli < 2f) continue;
            float resistance = MathHelper.Clamp(npc.knockBackResist, 0f, 1f);
            Vector2 yao = pian / juli * Math.Min(12f, juli * 0.14f);
            npc.velocity = Vector2.Lerp(npc.velocity, yao, 0.16f * resistance);
            if (PhaseAge % 6 == 0) npc.netUpdate = true;
        }
    }

    private void iHateAI_DamageEnemies(float radius, int damage) {
        if (!Authority || damage <= 0) return;
        foreach (NPC npc in Main.ActiveNPCs) {
            Vector2 nearest = Vector2.Clamp(Projectile.Center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            if (!npc.CanBeChasedBy() || Vector2.DistanceSquared(nearest, Projectile.Center) > radius * radius ||
                CombinedHooks.CanHitNPCWithProj(Projectile, npc) == false)
                continue;
            int fang = npc.Center.X >= Projectile.Center.X ? 1 : -1;
            NPC.HitModifiers modifiers = npc.GetIncomingStrikeModifiers(DamageClass.Melee, fang);
            modifiers.ArmorPenetration += armorPenetration;
            CombinedHooks.ModifyHitNPCWithProj(Projectile, npc, ref modifiers);
            NPC.HitInfo hit = modifiers.ToHitInfo(damage, false, 0f, false);
            npc.lastInteraction = Projectile.owner;
            npc.playerInteraction[Projectile.owner] = true;
            if (npc.realLife >= 0 && Main.npc.IndexInRange(npc.realLife))
            {
                Main.npc[npc.realLife].lastInteraction = Projectile.owner;
                Main.npc[npc.realLife].playerInteraction[Projectile.owner] = true;
            }
            int dealt = npc.StrikeNPC(hit, noPlayerInteraction: true);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(npc, hit);
            CombinedHooks.OnHitNPCWithProj(Projectile, npc, hit, dealt);
            Owner.addDPS(dealt);
        }
    }

    internal void iHateAI_LockHeldWeapon(Player owner)
    {
        if (!WeaponLocked || owner.dead || Slot < 0 || Slot >= owner.inventory.Length ||
            owner.inventory[Slot].type != ModContent.ItemType<ShiFu>()) return;
        owner.selectedItem = Slot;
        owner.changeItem = -1;
        owner.itemAnimation = Math.Max(owner.itemAnimation, 2);
        owner.itemTime = Math.Max(owner.itemTime, 2);
    }

    private Vector2 iHateAI_SwordGrip() => Owner.MountedCenter + new Vector2(0f, -10f * Owner.gravDir) + swordDirection * 12f;
    internal Vector2 iHateAI_SwordTip() => iHateAI_SwordGrip() + swordDirection *
        (FranShiFuVisuals.BladeLengthFromGripPixels * FranShiFuVisuals.TextureScale * 1.05f);

    private void iHateAI_UpdateScaleAndPose()
    {
        Projectile.scale = Phase switch
        {
            HolePhase.Charging => MathHelper.Lerp(0.025f, FranSingularityRules.MaximumScale,
                MathHelper.SmoothStep(0f, 1f, PhaseAge / (float)FranSingularityRules.ChargeFrames)),
            HolePhase.Flight => FranSingularityRules.MaximumScale,
            HolePhase.Collapse => FranSingularityRules.MaximumScale * MathF.Pow(
                MathHelper.Clamp(1f - PhaseAge / (float)FranSingularityRules.CollapseFrames, 0f, 1f), 1.8f),
            _ => 0f
        };
        Projectile.rotation = MathHelper.Lerp(Projectile.rotation, Projectile.velocity.X * 0.008f, 0.08f);
        if (Owner.dead || Phase >= HolePhase.Collapse) return;
        iHateAI_LockHeldWeapon(Owner);
        if (Phase == HolePhase.Flight && PhaseAge > 0)
            swordDirection = (Projectile.Center - Owner.MountedCenter).SafeNormalize(swordDirection);
        Owner.ChangeDir(swordDirection.X < 0f ? -1 : 1);
        Owner.heldProj = Projectile.whoAmI;
        Owner.itemRotation = swordDirection.ToRotation() + (Owner.direction < 0 ? MathHelper.Pi : 0f);
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, swordDirection.ToRotation() - MathHelper.PiOver2);
        // Let itemAnimation reach zero after the mandatory period, otherwise vanilla rejects
        // hotbar switches even though our own lock has been released.
    }

    private void iHateAI_UpdatePresentation()
    {
        if (Main.dedServ) return;
        if (Phase >= HolePhase.Flight && !launchedSound)
        {
            launchedSound = true;
            SoundEngine.PlaySound(SoundID.Item117 with { Volume = 0.65f, Pitch = -0.55f }, Projectile.Center);
        }
        if (Phase == HolePhase.Aftermath && !burstShown)
        {
            burstShown = true;
            FranSingularityBurstVisual.iHateAI_Spawn(Projectile);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.95f, Pitch = -0.75f }, Projectile.Center);
            Main.LocalPlayer.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 13f, 2200f);
        }
        if (Phase < HolePhase.Aftermath && PhaseAge % 5 == 0)
            Main.LocalPlayer.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center,
                VisualStrength * (Phase == HolePhase.Collapse ? 9f : 4.5f), 1600f);
        if (Phase >= HolePhase.Collapse) return;
        float li = VisualStrength;
        if (Main.rand.NextFloat() < li)
        {
            float jiao = Main.rand.NextFloat(MathHelper.TwoPi);
            float banjing = Projectile.scale * 420f;
            Vector2 fang = jiao.ToRotationVector2();
            Dust dust = Dust.NewDustPerfect(Projectile.Center + fang * banjing, DustID.Shadowflame,
                -fang * (3f + li * 7f), 160, new Color(24, 5, 35), 0.8f + li);
            dust.noGravity = true;
        }
        Lighting.AddLight(Projectile.Center, new Vector3(0.28f, 0.075f, 0.035f) * li);
    }

    private void iHateAI_ReleasePose() {
        if (Owner.heldProj == Projectile.whoAmI) Owner.heldProj = -1;
        if (Owner.selectedItem == Slot)
        {
            Owner.itemTime = 0;
            Owner.itemAnimation = 0;
        }
    }
    public override void OnKill(int timeLeft) { if (Main.player.IndexInRange(Projectile.owner)) iHateAI_ReleasePose(); }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!initialized || Owner.dead || Phase >= HolePhase.Collapse) return false;
        Texture2D sword = FranShiFuVisuals.Texture;
        Texture2D guang = FranShiFuVisuals.GlowTexture;
        bool flipped = swordDirection.X < 0f;
        SpriteEffects effects = flipped ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float zhuan = swordDirection.ToRotation() + MathHelper.PiOver4 + (flipped ? MathHelper.PiOver2 : 0f);
        Vector2 wei = iHateAI_SwordGrip() - swordDirection * FranShiFuVisuals.GripInset - Main.screenPosition;
        Main.EntitySpriteDraw(sword, wei, null, Color.Lerp(lightColor, Color.White, 0.25f), zhuan,
            new Vector2(flipped ? sword.Width : 0, sword.Height), 1.05f * FranShiFuVisuals.TextureScale, effects);
        Main.EntitySpriteDraw(guang, wei, null, Color.White * (0.3f + VisualStrength * 0.6f), zhuan,
            new Vector2(flipped ? guang.Width : 0, guang.Height), 1.05f * FranShiFuVisuals.iHateAI_TextureScaleFor(guang), effects);
        return false;
    }
}
