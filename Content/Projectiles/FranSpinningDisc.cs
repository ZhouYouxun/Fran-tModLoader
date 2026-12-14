using System;
using System.Collections.Generic;
using System.IO;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Content.Systems;
using FranMod.Content.UI;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Enums;
using Terraria.ID;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

// Cursor-controlled right-click template. Each beat shares the left chain's timing,
// damage weight and skill budget; visual rotation never grants extra hit events.
public sealed class FranSpinningDisc : ModProjectile, IShiFuAttack
{
    private Player Owner => Main.player[Projectile.owner];
    private readonly FranSkill[] tactics = new FranSkill[4];
    private readonly Vector2[] tipHistory = new Vector2[128];
    private readonly Vector2[] tipTrailHistory = new Vector2[128];
    private readonly float[] tipAngles = new float[128];
    private readonly FranDiscSkillFlow skillFlow = new();
    private readonly HashSet<int> hitTargets = new();
    private readonly HashSet<int> skillTakerHitTargets = new();
    private readonly HashSet<int> blueResonanceHitTargets = new();
    private int baseDamage;
    private int skillBaseDamage;
    private int beatAge;
    private int beatDuration;
    private int beat;
    private int wisps;
    private int age;
    private int trailCount;
    private int fullAirburstTimer;
    private bool started;
    private bool registeredEvolution;
    private bool thunderHitTriggered;
    private bool orbitingBladesSpawned;
    private float previousAngle;
    private float damageRatio;
    private Vector2 previousCenter;
    private Vector2 cursor;
    private int returnAge;
    private int beatSerial;
    private float rotationSoundTravel;
    private int resumeInputGrace;
    private int lastImpactAge = -4;
    private float previousRadius;
    internal void iHateAI_NotifyPaused() => resumeInputGrace = 2;
    private bool Returning => Projectile.ai[0] > 0f;
    internal bool IsReturning => Returning;
    private float Opacity => Math.Min(1f, age / 10f) * (Returning ? Math.Max(0f, 1f - returnAge / 24f) : 1f);
    private float BladeRadius => FranShiFuVisuals.BladeLengthFromGripPixels * 1.05f * FranShiFuVisuals.TextureScale;
    internal float Radius => BladeRadius;
    internal Color DiscAccent => Accent;
    internal float DiscOpacity => Opacity;
    internal int iHateAI_SkillDamageForBeat(int combo) => Math.Max(1,
        (int)(baseDamage * FranBalance.iHateAI_GetComboDamageMultiplier(combo)));
    internal int SkillCycle => Math.Max(0, (beatSerial - 1) / 4);
    internal int OrbitingBladeCount => Math.Clamp(iHateAI_Layers(FranSkill.MultipleBodyCreation),
        0, FranPlayer.MaximumTacticSlots);
    internal float OrbitingBladeDamageMultiplier =>
        0.3f + 0.1f * Math.Clamp(iHateAI_Layers(FranSkill.MultipleBodyCreation), 1, FranPlayer.MaximumTacticSlots);
    private FranSkill AccentSkill
    {
        get { foreach (FranSkill skill in tactics) if (FranSkillInfo.iHateAI_IsRealSkill(skill)) return skill; return FranSkill.None; }
    }
    private Color Accent => AccentSkill == FranSkill.None ? Color.White : FranSkillInfo.iHateAI_Color(AccentSkill);
    public override string Texture => FranShiFuVisuals.TexturePath;
    int IShiFuAttack.SkillBaseDamage => skillBaseDamage;

    public void iHateAI_InitializeAttack(int damage, ReadOnlySpan<FranSkill> snapshot)
    {
        baseDamage = damage;
        Array.Fill(tactics, FranSkill.None);
        for (int i = 0; i < Math.Min(snapshot.Length, tactics.Length); i++) tactics[i] = snapshot[i];
    }

    int IShiFuAttack.iHateAI_ReserveSkillTakerWisps(int requested)
    {
        int shu = Math.Clamp(requested, 0, Math.Max(0, FranBalance.SkillTakerMaximumWispsPerSwing - wisps));
        wisps += shu;
        return shu;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 32;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.netImportant = true;
        Projectile.timeLeft = 2;
    }
    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(baseDamage);
        writer.Write(cursor.X); writer.Write(cursor.Y);
        writer.Write(beat); writer.Write(beatAge); writer.Write(beatDuration);
        writer.Write(beatSerial);
        foreach (FranSkill skill in tactics) writer.Write((byte)skill);
    }
    public override void ReceiveExtraAI(BinaryReader reader)
    {
        baseDamage = Math.Max(1, reader.ReadInt32());
        Vector2 mubiao = new(reader.ReadSingle(), reader.ReadSingle());
        if (float.IsFinite(mubiao.X) && float.IsFinite(mubiao.Y)) cursor = mubiao;
        beat = Math.Clamp(reader.ReadInt32(), 0, 3);
        beatAge = Math.Max(0, reader.ReadInt32());
        beatDuration = Math.Max(12, reader.ReadInt32());
        int serial = reader.ReadInt32();
        if (serial != beatSerial)
        {
            beatSerial = serial;
            iHateAI_ResetBeatBudget();
        }
        for (int i = 0; i < tactics.Length; i++) {
            FranSkill skill = (FranSkill)reader.ReadByte();
            tactics[i] = FranSkillInfo.iHateAI_IsRealSkill(skill) ? skill : FranSkill.None;
        }
    }

    public override void AI()
    {
        // UI input can be cleared while autopause is active. Do not turn that into
        // an irreversible return, and allow input to refresh on resuming the world.
        if (Main.myPlayer == Projectile.owner && Main.netMode == NetmodeID.SinglePlayer &&
            (Main.gamePaused || Main.autoPause && Main.playerInventory))
        {
            Projectile.timeLeft = 2;
            iHateAI_NotifyPaused();
            return;
        }
        if (!Owner.active || Owner.dead || Owner.HeldItem.type != ModContent.ItemType<ShiFu>())
        { Projectile.Kill(); return; }
        Projectile.timeLeft = 2;
        FranPlayer fran = Owner.GetModPlayer<FranPlayer>();
        if (!started)
        {
            started = true;
            if (baseDamage <= 0) baseDamage = Projectile.damage;
            if (Main.myPlayer == Projectile.owner)
            {
                cursor = Main.MouseWorld;
                iHateAI_BeginBeat();
            }
            else if (beatDuration <= 0) beatDuration = 21;
            Projectile.rotation = Projectile.velocity.ToRotation();
            previousAngle = Projectile.rotation;
            previousCenter = Projectile.Center;
            previousRadius = BladeRadius;
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.25f, Volume = 0.65f }, Projectile.Center);
        }
        age++;
        if (!orbitingBladesSpawned && Main.myPlayer == Projectile.owner && !Returning)
        {
            orbitingBladesSpawned = true;
            int bladeCount = OrbitingBladeCount;
            for (int slot = 0; slot < bladeCount; slot++)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                    ModContent.ProjectileType<FranOrbitingDiscBlade>(),
                    Math.Max(1, (int)MathF.Round(Projectile.damage * OrbitingBladeDamageMultiplier)),
                    Projectile.knockBack * 0.4f, Projectile.owner, Projectile.whoAmI, slot, Projectile.identity);
        }
        // Mouse state is read only by the owning client. ai[0] synchronizes release to peers.
        bool inputReady = resumeInputGrace <= 0;
        if (resumeInputGrace > 0) resumeInputGrace--;
        if (!Returning && (Owner.CCed || fran.UltimateActive || inputReady && Owner.noItems ||
            (Main.myPlayer == Projectile.owner && inputReady &&
                (!PlayerInput.Triggers.Current.MouseRight || FranUISystem.IsWheelOpen))))
        {
            Projectile.ai[0] = 1f;
            Projectile.netUpdate = true;
        }
        previousCenter = Projectile.Center;
        previousAngle = Projectile.rotation;
        if (Returning)
        {
            returnAge++;
            Projectile.Center = Projectile.Center.MoveTowards(Owner.MountedCenter, Math.Max(28f + returnAge * 2f, Vector2.Distance(Projectile.Center, Owner.MountedCenter) * 0.22f));
            if (returnAge >= 24 || Vector2.DistanceSquared(Projectile.Center, Owner.MountedCenter) < 24f * 24f)
            { Projectile.Kill(); return; }
        }
        else {
            if (Main.myPlayer == Projectile.owner)
            {
                Vector2 cha = Main.MouseWorld - Owner.MountedCenter;
                float gou = FranBalance.iHateAI_GetDiscDistanceLimit();
                Vector2 mubiao = Owner.MountedCenter + cha.SafeNormalize(Vector2.UnitX * Owner.direction) * Math.Min(cha.Length(), gou);
                if (Vector2.DistanceSquared(mubiao, cursor) > 16f * 16f || age % 8 == 0)
                { cursor = mubiao; Projectile.netUpdate = true; }
            }
            Projectile.Center = Vector2.Lerp(Projectile.Center, cursor, 0.12f).MoveTowards(cursor, 10f);
            float leash = FranBalance.iHateAI_GetDiscDistanceLimit();
            Vector2 tether = Projectile.Center - Owner.MountedCenter;
            if (tether.Length() > leash)
                Projectile.Center = Owner.MountedCenter + tether.SafeNormalize(Vector2.UnitX) * leash;
            if (beatAge >= beatDuration && Main.myPlayer == Projectile.owner) iHateAI_BeginBeat();
            beatAge++;
        }
        float spd = Math.Max(0.25f, Owner.GetWeaponAttackSpeed(Owner.HeldItem));
        float angularStep = Math.Min(0.7f, 0.34f * spd) * 1.75f;
        Projectile.rotation += angularStep;
        rotationSoundTravel += angularStep;
        if (rotationSoundTravel >= MathHelper.TwoPi)
        {
            rotationSoundTravel %= MathHelper.TwoPi;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item1, Projectile.Center);
        }
        Vector2 dao = Projectile.rotation.ToRotationVector2();
        // Sample the actual circular motion, not straight chords between frame endpoints.
        // At the fastest spin this still keeps each segment below 2.3 degrees.
        int added = Math.Clamp((int)MathF.Ceiling(angularStep / 0.04f), 1, tipHistory.Length - 1);
        Array.Copy(tipHistory, 0, tipHistory, added, tipHistory.Length - added);
        Array.Copy(tipTrailHistory, 0, tipTrailHistory, added, tipTrailHistory.Length - added);
        Array.Copy(tipAngles, 0, tipAngles, added, tipAngles.Length - added);
        for (int i = 0; i < added; i++) {
            float t = 1f - i / (float)added;
            float jiao = MathHelper.Lerp(previousAngle, Projectile.rotation, t);
            Vector2 xin = Vector2.Lerp(previousCenter, Projectile.Center, t);
            Vector2 jing = jiao.ToRotationVector2();
            float banjing = MathHelper.Lerp(previousRadius, BladeRadius, t);
            tipAngles[i] = jiao;
            tipHistory[i] = xin + jing * banjing;
            // The shader's arc sits inside the physical blade tip. Collision and
            // blade-edge particles continue to use the actual tip history above.
            tipTrailHistory[i] = xin + jing * Math.Max(0f, banjing - 30f);
        }
        previousRadius = BladeRadius;
        trailCount = Math.Min(tipHistory.Length, trailCount + added);
        if (!Returning && Main.myPlayer == Projectile.owner)
        {
            skillFlow.iHateAI_Update(Owner, this, beat + Math.Min(1f, beatAge / (float)beatDuration));
            iHateAI_EmitAirbursts();
        }
        Vector2 handAim = (Projectile.Center - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction);
        Owner.ChangeDir(handAim.X < 0 ? -1 : 1);
        Owner.heldProj = Projectile.whoAmI;
        Owner.itemTime = Owner.itemAnimation = 2;
        Owner.itemRotation = handAim.ToRotation() + (Owner.direction < 0 ? MathHelper.Pi : 0);
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, handAim.ToRotation() - MathHelper.PiOver2);
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, Accent.ToVector3() * 0.45f * Opacity);
            if (!Returning && age % 2 == 0)
                FranShiFuSwingEffects.iHateAI_Swing(Projectile.Center, tipHistory[0], dao.RotatedBy(MathHelper.PiOver2),
                    Accent, 1, age / 2, Opacity, 10, AccentSkill == FranSkill.BlueResonance);
        }
    }

    internal bool iHateAI_HasFullTactic(FranSkill skill) => FranPlayer.iHateAI_IsFullAttackStack(iHateAI_Layers(skill));

    private int iHateAI_Layers(FranSkill skill) { int shu = 0; foreach (FranSkill value in tactics) if (value == skill) shu++; return shu; }

    private void iHateAI_BeginBeat()
    {
        FranPlayer fran = Owner.GetModPlayer<FranPlayer>();
        beat = Main.myPlayer == Projectile.owner ? fran.iHateAI_ConsumeNextCombo() : (beat + 1) % 4;
        beatDuration = FranSwordTiming.iHateAI_ConsumeBeatDuration(Owner, beat);
        Owner.GetModPlayer<FranDiscPlayer>().AttackRecoveryUntil = Main.GameUpdateCount + (ulong)beatDuration;
        beatAge = 0;
        beatSerial++;
        iHateAI_ResetBeatBudget();
        skillFlow.iHateAI_BeginBeat(Owner, tactics, beat, SkillCycle);
        if (Main.myPlayer == Projectile.owner) Projectile.netUpdate = true;
    }

    private void iHateAI_ResetBeatBudget()
    {
        damageRatio = FranBalance.iHateAI_GetDiscDamageMultiplier();
        skillBaseDamage = Math.Max(1, baseDamage);
        Projectile.damage = Math.Max(1, (int)(baseDamage * FranBalance.iHateAI_GetComboDamageMultiplier(beat) * damageRatio));
        Projectile.CritChance = Owner.GetWeaponCrit(Owner.HeldItem);
        wisps = 0;
        hitTargets.Clear();
        registeredEvolution = false;
        thunderHitTriggered = false;
        skillTakerHitTargets.Clear();
        blueResonanceHitTargets.Clear();
        // Keep existing per-NPC timers across beat boundaries; resetting them here
        // would allow two hits on adjacent frames when a new beat starts.
        Projectile.localNPCHitCooldown = Math.Max(1, (beatDuration + 1) / 2);
    }

    // A continuous cutter only winds up once, rather than becoming harmless every virtual stroke.
    public override bool? CanDamage() => !Returning && damageRatio > 0f && age >= 3 ? null : false;

    public override bool? CanCutTiles() => !Returning && damageRatio > 0f && age >= 3;

    public override void CutTiles()
    {
        // Pots and other cuttable tiles do not use Colliding's NPC sweep. Give them
        // the same physical blade path without changing the enemy hit detection.
        DelegateMethods.tilecut_0 = TileCuttingContext.AttackProjectile;
        float kuan = 24f * FranBalance.iHateAI_GetCoreSizeMultiplier();
        float fei = MathF.Abs(Projectile.rotation - previousAngle) * BladeRadius +
            Vector2.Distance(previousCenter, Projectile.Center);
        int yang = Math.Clamp((int)MathF.Ceiling(fei / Math.Max(8f, kuan * 0.6f)), 4, 24);
        for (int i = 0; i <= yang; i++) {
            float t = i / (float)yang;
            Vector2 xin = Vector2.Lerp(previousCenter, Projectile.Center, t);
            Vector2 dao = MathHelper.Lerp(previousAngle, Projectile.rotation, t).ToRotationVector2();
            Utils.PlotTileLine(xin, xin + dao * BladeRadius, kuan, DelegateMethods.CutTiles);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // Sweep the physical blade between frames; the decorative chain has no hitbox.
        float kuan = 24f * FranBalance.iHateAI_GetCoreSizeMultiplier();
        float fei = MathF.Abs(Projectile.rotation - previousAngle) * BladeRadius +
            Vector2.Distance(previousCenter, Projectile.Center);
        int yang = Math.Clamp((int)MathF.Ceiling(fei / Math.Max(8f, kuan * 0.6f)), 4, 24);
        for (int i = 0; i <= yang; i++) {
            float t = i / (float)yang;
            Vector2 xin = Vector2.Lerp(previousCenter, Projectile.Center, t);
            Vector2 dao = MathHelper.Lerp(previousAngle, Projectile.rotation, t).ToRotationVector2();
            float collision = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), xin,
                xin + dao * BladeRadius, kuan, ref collision)) return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // The mark boosts the sword itself, so keep only 80% of that bonus on
        // the disc while leaving the unmarked cutter's contact damage intact.
        float mark = target.GetGlobalNPC<FranImprintTargetGlobalNPC>().SkillTakerDamageMultiplier;
        if (mark > 1f)
            modifiers.FinalDamage *= (1f + 0.8f * (mark - 1f)) / mark;
        if (FranBalance.iHateAI_IsWormBossSegment(target))
            modifiers.FinalDamage *= FranBalance.iHateAI_GetFloat(nameof(FranBalance.SwingWormBossDamageMultiplier), FranBalance.SwingWormBossDamageMultiplier);
        bool bossFight = false;
        if (!FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh))
        {
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]) { bossFight = true; break; }
            int targetCount = hitTargets.Count + (hitTargets.Contains(target.whoAmI) ? 0 : 1);
            modifiers.FinalDamage *= FranBalance.iHateAI_GetSwingCrowdDamageMultiplier(targetCount, bossFight, false);
        }
        modifiers.FinalDamage *= Owner.GetModPlayer<FranEvolutionPlayer>().iHateAI_DirectSwordDamageMultiplier(beat);
        FranPlayer fran = Owner.GetModPlayer<FranPlayer>();
        int stolenContactDamage = fran.UsesStackedTactics ? fran.iHateAI_GetStolenContactDamage(Owner.GetWeaponDamage(Owner.HeldItem)) :
            iHateAI_Layers(FranSkill.SkillTaker) > 0 ? fran.iHateAI_GetStolenContactDamage(baseDamage) : 0;
        modifiers.FlatBonusDamage += stolenContactDamage * damageRatio * 0.8f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        hitTargets.Add(target.whoAmI);
        if (FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh) &&
            iHateAI_Layers(FranSkill.TelekineticCatapult) > 0 &&
            Main.myPlayer == Projectile.owner)
            iHateAI_SpawnTelekineticHitLaser(target);
        if (!registeredEvolution)
        { registeredEvolution = true; Owner.GetModPlayer<FranEvolutionPlayer>().iHateAI_RegisterDirectSwordHit(beat); }
        FranEvolutionBossSystem.iHateAI_RegisterAnalysisHit(target, Owner, beat, Projectile.identity);
        Owner.GetModPlayer<FranEvolutionPlayer>().iHateAI_ApplyResonantPull(target, tipHistory[0]);
        Vector2 lai = Projectile.rotation.ToRotationVector2().RotatedBy(MathHelper.PiOver2);
        Vector2 contact = iHateAI_ContactPoint(target);
        if (age - lastImpactAge >= 4)
        {
            lastImpactAge = age;
            FranVanillaDustEffects.iHateAI_Impact(contact, lai, AccentSkill, Accent, 3, 0.62f);
        }
        int thunderLayers = iHateAI_Layers(FranSkill.ThunderChain);
        if (thunderLayers > 0 && !thunderHitTriggered && Main.myPlayer == Projectile.owner)
        {
            // One actual cutter hit unlocks this beat's full left-click circuit stage.
            // Further contacts during the beat may not duplicate the lightning budget.
            thunderHitTriggered = true;
            Vector2 fang = (target.Center - Projectile.Center).SafeNormalize(
                Projectile.rotation.ToRotationVector2());
            ShiFuImprintCombat.iHateAI_TriggerSwing(Owner, Projectile, beat, FranSkill.ThunderChain,
                thunderLayers, fang, BladeRadius, target);
        }
        for (int i = 0; i < FranSkillInfo.Count; i++) {
            FranSkill skill = (FranSkill)i;
            int ceng = iHateAI_Layers(skill);
            if (ceng <= 0) continue;
            bool firstSkillHit = skill switch
            {
                FranSkill.SkillTaker => skillTakerHitTargets.Add(target.whoAmI),
                FranSkill.BlueResonance => blueResonanceHitTargets.Add(target.whoAmI),
                _ => true
            };
            ShiFuImprintCombat.iHateAI_OnSwordHit(Owner, Projectile, target, beat, skill, ceng,
                lai, damageDone, firstSkillHit);
        }
    }

    private void iHateAI_SpawnTelekineticHitLaser(NPC target) {
        // 先继承本次切割的时期倍率和四段倍率，再乘激光自身倍率。
        float laserMultiplier = Math.Max(0f, FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.TelekineticDiscHitLaserDamageMultiplier),
            FranBalance.TelekineticDiscHitLaserDamageMultiplier));
        if (laserMultiplier <= 0f)
            return;
        int totalDamage = Math.Max(1, (int)(Projectile.damage * laserMultiplier));
        // Elysian Arrow's paired rain: split the former single laser budget between both strikes.
        Telekinetic_Flash.iHateAI_SpawnElysianRain(Projectile.GetSource_OnHit(target), Projectile,
            target, Math.Max(1, (int)MathF.Round(totalDamage * 0.5f)));
    }

    internal Vector2 iHateAI_ContactPoint(NPC target)
    {
        // Large enemies may have their center well outside the rotating blade.
        Vector2 jing = (target.Center - Projectile.Center).SafeNormalize(Projectile.rotation.ToRotationVector2());
        Vector2 yan = Projectile.Center + jing * Math.Min(BladeRadius, Vector2.Distance(target.Center, Projectile.Center));
        return Vector2.Clamp(yan, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
    }

    private void iHateAI_EmitAirbursts()
    {
        int layers = iHateAI_Layers(FranSkill.PressurizedQuickdraw);
        if (layers <= 0 || Main.myPlayer != Projectile.owner) return;
        bool full = FranPlayer.iHateAI_IsFullAttackStack(layers);
        if (!full) return; // Partial loadouts use the continuous cycle scheduler.
        // The full left-click loadout is itself a continuous whirlwind, with one burst
        // per configured interval. Match that cadence, not the partial-loadout four-beat counts.
        int leftInterval = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.QuickdrawFullDiscAirburstInterval),
            FranBalance.QuickdrawFullDiscAirburstInterval));
        int interval = Math.Max(1, (int)MathF.Round(leftInterval / 0.8f));
        if (++fullAirburstTimer < interval) return;
        fullAirburstTimer = 0;
        int totalDamage = Math.Max(1, (int)(baseDamage * FranTacticOutputBudget.iHateAI_DiscAirburstMultiplier(Owner, layers)));
        iHateAI_EmitOrbitingAirbursts(totalDamage, 0.7f, fullLoadout: true);
    }

    internal void iHateAI_EmitOrbitingAirbursts(int totalDamage, float scale, bool fullLoadout)
    {
        int shang = Math.Max(1, totalDamage / 2);
        for (int side = 0; side < 2; side++) {
            float jiao = Projectile.rotation * 2f + side * MathHelper.Pi;
            Vector2 fang = jiao.ToRotationVector2();
            float banjing = BladeRadius * (0.58f + 0.15f *
                MathF.Sin((float)Main.GameUpdateCount * 0.11f + side * MathHelper.Pi));
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + fang * banjing,
                fang, ModContent.ProjectileType<FranCompressionAirburst>(), shang, Projectile.knockBack * 0.35f,
                Owner.whoAmI, FranCompressionAirburst.iHateAI_EncodeDelay(fullLoadout ? 4f : 3f,
                    fullLoadout, fullDiscVisual: fullLoadout),
                FranCompressionAirburst.iHateAI_EncodeOrbitScale(scale),
                FranCompressionAirburst.iHateAI_EncodeOrbit(Projectile.whoAmI, side));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FranDiscVisuals.iHateAI_DrawConnection(Owner.MountedCenter, Projectile.Center, Accent, Opacity, Projectile.identity);
        FranDiscVisuals.iHateAI_DrawDisc(Projectile.Center, BladeRadius, Projectile.rotation, Accent, Opacity);
        Texture2D sword = FranShiFuVisuals.Texture;
        Texture2D ghost = FranShiFuVisuals.GhostTexture;
        Texture2D guang = FranShiFuVisuals.GlowTexture;
        Vector2 wei = Projectile.Center - Projectile.rotation.ToRotationVector2() * FranShiFuVisuals.GripInset;
        Vector2 drawPosition = wei - Main.screenPosition;
        float zhuan = Projectile.rotation + MathHelper.PiOver4;
        float swordScale = 1.05f * FranShiFuVisuals.TextureScale;
        float ghostScale = 1.05f * FranShiFuVisuals.iHateAI_TextureScaleFor(ghost);
        float glowScale = 1.05f * FranShiFuVisuals.iHateAI_TextureScaleFor(guang);
        // One complete breath per 60 world ticks. Use the same phase for the body
        // silhouette and the real glow map, so the light belongs to the sword.
        float boing = 0.5f - 0.5f * MathF.Cos(age * MathHelper.TwoPi / 60f);
        Color outline = AccentSkill == FranSkill.None ? new Color(145, 220, 255) : Accent;
        // Match the left swing's 20-copy ghost aura at 80% of its 0.15 strength.
        Color ghostTint = new(outline.R, outline.G, outline.B, 0);
        float ghostRadius = 5.5f * Opacity;
        for (int i = 0; i < 20; i++) {
            Vector2 pian = (MathHelper.TwoPi * i / 20f).ToRotationVector2() * ghostRadius;
            Main.EntitySpriteDraw(ghost, drawPosition + pian, null, ghostTint * (0.12f * Opacity),
                zhuan, new Vector2(0, ghost.Height), ghostScale, SpriteEffects.None);
        }
        float outlineRadius = (1.25f + 1.3f * boing) * FranBalance.iHateAI_GetCoreSizeMultiplier();
        float outlineOpacity = (0.12f + 0.08f * boing) * Opacity;
        for (int i = 0; i < 8; i++) {
            Vector2 offset = (MathHelper.TwoPi * i / 8f).ToRotationVector2() * outlineRadius;
            Main.EntitySpriteDraw(sword, drawPosition + offset, null, outline * outlineOpacity,
                zhuan, new Vector2(0, sword.Height), swordScale, SpriteEffects.None);
        }
        Main.EntitySpriteDraw(sword, wei - Main.screenPosition, null, lightColor * Opacity,
            zhuan, new Vector2(0, sword.Height), swordScale, SpriteEffects.None);
        FranVfx.iHateAI_BeginAdditive();
        try
        {
            float haloOpacity = (0.08f + 0.09f * boing) * Opacity;
            for (int i = 0; i < 4; i++) {
                Vector2 offset = (MathHelper.PiOver2 * i).ToRotationVector2() * outlineRadius;
                Main.EntitySpriteDraw(guang, drawPosition + offset, null, outline * haloOpacity,
                    zhuan, new Vector2(0, guang.Height), glowScale, SpriteEffects.None);
            }
            Main.EntitySpriteDraw(guang, drawPosition, null, outline * ((0.25f + 0.55f * boing) * Opacity),
                zhuan, new Vector2(0, guang.Height), glowScale, SpriteEffects.None);
        }
        finally { FranVfx.iHateAI_EndAdditive(); }
        FranDiscVisuals.iHateAI_DrawPhantomSpin(Projectile.Center, Projectile.rotation, Accent, Opacity, 1f);
        int arcSamples = 0;
        while (arcSamples < trailCount && Projectile.rotation - tipAngles[arcSamples] <= 4.5f) arcSamples++;
        FranDiscVisuals.iHateAI_DrawTipTrail(tipTrailHistory, Math.Min(trailCount, arcSamples), Accent, Opacity, FranBalance.iHateAI_GetCoreSizeMultiplier());
        return false;
    }
}
