using System;
using FranMod.Content.Buffs;
using FranMod.Content.Items;
using FranMod.Content.NPCs;
using FranMod.Content.Projectiles;
using FranMod.Content.UI;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FranMod.Content.Players;

/// <summary>技能夺取者星图的玩家侧逻辑：被动、唯一主动（短距离转移）、觉醒·黑雷的代价与收尾。
/// 星点是否点亮只看世界进度（FranStarWorld），这里只保存瞬移冷却（新键 FranStarBlinkCooldownV1）。</summary>
public sealed class FranStarPlayer : ModPlayer
{
    public const int BlinkCooldownMax = 360, CloneCooldownMax = 600, DivineCooldownMax = 720;
    // 蓄力激光：放射后 40 秒冷却；蓄满后超时未发射只进 5 秒短冷却。
    public const int LaserCooldownMax = 2400, LaserCancelCooldown = 300;
    public int LaserCooldown { get; private set; }
    public int LaserReadyFlash { get; private set; }
    public int LaserCooldownTotal { get; private set; } = LaserCooldownMax;
    public const float BlinkRange = 420f;
    public const int BlinkTeleportStyle = TeleportationStyleID.DebugTeleport;
    public int BlinkCooldown { get; private set; }
    public int BlinkReadyFlash { get; private set; }
    public int CloneCooldown { get; private set; }
    public int DivineCooldown { get; private set; }
    public int BarrierCooldown { get; private set; }
    public int AppraisalTarget { get; private set; } = -1;
    public int AppraisalAge { get; private set; }
    // 下一刀谁说了算？握剑的那位。其他人等同步。
    internal bool NextSlashIsLift;
    internal float ThrowTickRemainder;
    private int cloneSide = 1;
    private int lifeStealCooldown, drainTimer, extensionTicks, lastPotential;
    private int previousPotionDelay, rapidRegenLife;
    private uint knownMask;
    private bool maskReady;
    private readonly uint[] thunderLock = new uint[Main.maxNPCs];

    private FranPlayer Fran => Player.GetModPlayer<FranPlayer>();
    private static bool iHateAI_Has(FranStarId id) => FranStarWorld.iHateAI_Has(id);
    public bool DivineArmed => DivineCooldown <= 0 && iHateAI_Has(FranStarId.DivineWrath);
    public bool AwakeningActive => Fran.PotentialActive && iHateAI_Has(FranStarId.Awakening);
    public bool PrincessActive => AwakeningActive && FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening);
    public static int PotentialLength => FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? 840 : FranPlayer.PotentialDuration;
    public static int ExtensionCap => FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? 240 : 180;

    public override void SaveData(TagCompound tag)
    {
        if (BlinkCooldown > 0) tag["FranStarBlinkCooldownV1"] = BlinkCooldown;
        if (LaserCooldown > 0) tag["FranStarLaserCooldownV1"] = LaserCooldown;
    }

    public override void LoadData(TagCompound tag)
    {
        BlinkCooldown = Math.Clamp(tag.GetInt("FranStarBlinkCooldownV1"), 0, BlinkCooldownMax);
        LaserCooldown = Math.Clamp(tag.GetInt("FranStarLaserCooldownV1"), 0, LaserCooldownMax);
    }

    public override void OnEnterWorld()
    {
        NextSlashIsLift = false;
        knownMask = FranStarWorld.iHateAI_ComputeMask();
        maskReady = true;
        AppraisalTarget = -1;
        Array.Clear(thunderLock);
    }

    public override void SetControls()
    {
        if (Player.whoAmI != Main.myPlayer || !FranStarMapUISystem.Blocking) return;
        // 星图打开期间阻挡玩家操作；镜头过渡结束、星图关闭后自动恢复。
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = false;
        Player.controlJump = Player.controlUseItem = Player.controlUseTile = Player.controlHook = false;
        Player.controlThrow = Player.controlMount = Player.controlQuickHeal = Player.controlQuickMana = false;
        Player.controlSmart = false;
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        FranPlayer fran = Fran;
        if (FranModMain.StarMapKey?.JustPressed == true && (fran.FranMode || fran.HasShiFu))
            FranStarMapUISystem.iHateAI_Toggle();
        if (FranModMain.StarBlinkKey?.JustPressed == true && !FranStarMapUISystem.Blocking)
            iHateAI_TryBlink();
        if (FranModMain.StarLaserKey?.JustPressed == true && !FranStarMapUISystem.Blocking)
            iHateAI_TryStartLaser();
    }

    internal static bool iHateAI_IsFranProjectile(Projectile projectile) =>
        projectile.ModProjectile is ShiFuFlight or FlightEdge or FranReplaySlash or IFranStarProjectile;

    internal int iHateAI_PanelDamage()
    {
        if (Player.HeldItem.ModItem is ShiFu) return Math.Max(1, Player.GetWeaponDamage(Player.HeldItem));
        return Math.Max(1, (int)Player.GetDamage(DamageClass.Melee).ApplyTo(FranBalance.iHateAI_GetBaseDamage(Player)));
    }

    // ---------------- 被动数值 ----------------
    public override void PostUpdateEquips()
    {
        FranPlayer fran = Fran;
        if (!fran.FranMode) return;
        if (iHateAI_Has(FranStarId.Venom))
            foreach (int buff in TormentImmunities)
                Player.buffImmune[buff] = true;
        if (AwakeningActive && iHateAI_Has(FranStarId.Hardening))
        {
            Player.noKnockback = true;
            Player.endurance += .10f;
        }
        if (iHateAI_Has(FranStarId.Flight))
            iHateAI_ApplyGearInfiniteFlight();
    }

    /// <summary>光之女皇「无限飞行」：不是飞升之证式的无限翅膀。只在没装备翅膀时生效，作用于玩家自带的飞行装备——
    /// 火箭靴系列的燃料每帧补满（可一直飞）；气球/瓶子等多段跳全部用完后立即循环刷新，无需落地。什么都没带则没有任何效果。</summary>
    private void iHateAI_ApplyGearInfiniteFlight()
    {
        if (Player.wingsLogic > 0 || Player.mount.Active || Player.dead) return;
        if (Player.rocketBoots > 0)
            Player.rocketTime = Player.rocketTimeMax;
        bool anyEnabled = false, anyLeft = false;
        foreach (ExtraJump jump in ExtraJumpLoader.OrderedJumps) {
            ref ExtraJumpState state = ref Player.GetJumpState(jump);
            if (!state.Enabled) continue;
            anyEnabled = true;
            if (state.Available || state.Active) { anyLeft = true; break; }
        }
        if (anyEnabled && !anyLeft && Player.jump == 0)
            Player.RefreshExtraJumps();
    }

    public override void ModifyWeaponCrit(Item item, ref float crit)
    {
        if (item.ModItem is not ShiFu || !iHateAI_Has(FranStarId.HeavenEye)) return;
        crit += AwakeningActive ? 15f : 3f;
    }

    /// <summary>状态异常耐性（世界吞噬怪 / 克苏鲁之脑）：十字章护盾的全部免疫 + 其余折磨类减益。
    /// 不包括玩家主动选择的药水病、魔力病、醉酒等。</summary>
    private static readonly int[] TormentImmunities =
    [
        BuffID.Bleeding, BuffID.BrokenArmor, BuffID.Confused, BuffID.Cursed, BuffID.Darkness, BuffID.Poisoned,
        BuffID.Silenced, BuffID.Slow, BuffID.Weak, BuffID.Chilled,
        BuffID.Venom, BuffID.Stoned, BuffID.Frozen, BuffID.Webbed, BuffID.Obstructed, BuffID.VortexDebuff,
        BuffID.Suffocation, BuffID.Electrified, BuffID.Ichor, BuffID.CursedInferno, BuffID.Rabies,
        BuffID.WitheredArmor, BuffID.WitheredWeapon, BuffID.Blackout, BuffID.Dazed, BuffID.ShadowCandle
    ];

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (Fran.FranMode && iHateAI_Has(FranStarId.Regen) && healValue > 0)
            healValue = (int)MathF.Round(healValue * 1.2f);
    }

    public override void UpdateLifeRegen()
    {
        if (!Fran.FranMode || !FranStarWorld.iHateAI_Upgraded(FranStarId.Regen)) return;
        Player.lifeRegen += 5;
        if (Player.HasBuff(ModContent.BuffType<FranRapidRegenBuff>()))
            Player.lifeRegen += rapidRegenLife;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (Player.whoAmI != Main.myPlayer || !Fran.FranMode) return;
        FranStarBarrier barrier = FranStarBarrier.iHateAI_Find(Player);
        if (barrier is not null && barrier.CanAbsorb)
            modifiers.FinalDamage *= .5f;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (Player.whoAmI != Main.myPlayer || !Fran.FranMode) return;
        FranStarBarrier.iHateAI_Find(Player)?.iHateAI_TakeHit(Player);
    }

    internal void iHateAI_OnBarrierBroken() => BarrierCooldown = iHateAI_Has(FranStarId.FullBarrier) ? 25 * 60 : 40 * 60;

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || !iHateAI_IsFranProjectile(proj)) return;
        FranPlayer fran = Fran;
        // 生命吸收并入高速自我修复 II（世纪之花）。
        if (FranStarWorld.iHateAI_Upgraded(FranStarId.Regen) && lifeStealCooldown <= 0 && damageDone > 0 && !target.friendly && target.lifeMax > 5 &&
            !target.immortal && target.type != NPCID.TargetDummy && Player.statLife < Player.statLifeMax2)
        {
            int heal = Math.Clamp((int)MathF.Round(damageDone * .03f), 1, 4);
            Player.Heal(heal);
            lifeStealCooldown = 30;
            FranStarEffects.iHateAI_AddLifeThread(target.Center, Player.whoAmI);
        }
        if (AwakeningActive && target.life <= 0 && !target.friendly && target.lifeMax > 5 && !NPCID.Sets.CountsAsCritter[target.type] &&
            extensionTicks < ExtensionCap)
        {
            int gain = Math.Min(30, ExtensionCap - extensionTicks);
            extensionTicks += gain;
            fran.iHateAI_ExtendPotential(gain);
        }
    }

    // ---------------- 每帧 ----------------
    public override void PostUpdate()
    {
        if (Player.dead || Player.HeldItem.ModItem is not ShiFu) NextSlashIsLift = false;
        FranPlayer fran = Fran;
        if (BlinkCooldown > 0 && --BlinkCooldown == 0 && Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            BlinkReadyFlash = 12;
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .35f, Pitch = .6f });
        }
        if (BlinkReadyFlash > 0) BlinkReadyFlash--;
        iHateAI_TickLaserCooldown();
        if (CloneCooldown > 0) CloneCooldown--;
        if (DivineCooldown > 0) DivineCooldown--;
        if (lifeStealCooldown > 0) lifeStealCooldown--;
        int potential = fran.PotentialTicks;
        if (potential > 0 && lastPotential == 0 && iHateAI_Has(FranStarId.Awakening)) iHateAI_OnAwakeningStarted();
        lastPotential = potential;
        iHateAI_UpdateAppraisal();
        if (Player.whoAmI != Main.myPlayer || Player.dead || !fran.FranMode) return;
        iHateAI_UpdateBarrier();
        iHateAI_UpdatePotionCooldown();
        iHateAI_UpdateAwakeningCost();
        iHateAI_AnnounceNewStars();
    }

    private void iHateAI_UpdateBarrier() {
        if (!iHateAI_Has(FranStarId.BarrierI)) return;
        if (BarrierCooldown > 0) { BarrierCooldown--; return; }
        int lei = ModContent.ProjectileType<FranStarBarrier>();
        if (Player.ownedProjectileCounts[lei] <= 0 && FranStarBarrier.iHateAI_Find(Player) is null)
            Projectile.NewProjectile(Player.GetSource_Misc("FranStarBarrier"), Player.MountedCenter, Vector2.Zero, lei, 0, 0f,
                Player.whoAmI, iHateAI_Has(FranStarId.FullBarrier) ? 1f : 0f);
    }

    private static bool iHateAI_ValidAppraisal(NPC npc) => npc.active && !npc.friendly && npc.CanBeChasedBy();

    /// <summary>鉴定（鹿角怪）：持续标记、永不中断。始终锁定 900 像素内最近的一个敌人，范围内有 Boss 时优先 Boss；
    /// 每 12 帧轻量重选一次（按玩家编号错开），目标死亡 / 离开范围时立即换人。所有客户端与服务器各自计算，
    /// 被标记的敌人受到所有来源伤害 ×1.1（FranAppraisalGlobalNPC.ModifyIncomingHit）。</summary>
    private void iHateAI_UpdateAppraisal()
    {
        if (!Fran.FranMode || Player.dead || !iHateAI_Has(FranStarId.Appraisal)) { AppraisalTarget = -1; return; }
        AppraisalAge++;
        bool invalid = AppraisalTarget < 0 || !iHateAI_ValidAppraisal(Main.npc[AppraisalTarget]) ||
            Vector2.DistanceSquared(Main.npc[AppraisalTarget].Center, Player.Center) > AppraisalRange * AppraisalRange;
        if (!invalid && (Main.GameUpdateCount + (ulong)Player.whoAmI) % 12 != 0) return;
        NPC zuijia = null;
        float gaofen = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!iHateAI_ValidAppraisal(npc)) continue;
            float d = Vector2.DistanceSquared(npc.Center, Player.Center);
            if (d > AppraisalRange * AppraisalRange) continue;
            float fen = d - (npc.boss ? 1e8f : 0f);
            if (fen < gaofen) { gaofen = fen; zuijia = npc; }
        }
        int xia = zuijia?.whoAmI ?? -1;
        if (xia == AppraisalTarget) return;
        AppraisalTarget = xia;
        AppraisalAge = 0;
        if (zuijia is not null && Player.whoAmI == Main.myPlayer && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .22f, Pitch = .65f }, zuijia.Center);
    }

    public const float AppraisalRange = 900f;

    /// <summary>该 NPC 是否被任意玩家的鉴定标记（同时被多人标记也只算一次）。</summary>
    internal static bool iHateAI_IsMarked(int npc)
    {
        for (int i = 0; i < Main.maxPlayers; i++) {
            Player ren = Main.player[i];
            if (ren.active && !ren.dead && ren.TryGetModPlayer(out FranStarPlayer star) && star.AppraisalTarget == npc)
                return true;
        }
        return false;
    }

    private void iHateAI_UpdatePotionCooldown() {
        int deng = Player.potionDelay;
        if (iHateAI_Has(FranStarId.Regen) && deng > previousPotionDelay + 600)
        {
            int adjusted = Math.Max(Math.Min(deng, 1800), (int)(deng * .75f));
            Player.potionDelay = adjusted;
            int hao = Player.FindBuffIndex(BuffID.PotionSickness);
            if (hao >= 0) Player.buffTime[hao] = adjusted;
            deng = adjusted;
            iHateAI_OnPotionDrunk();
        }
        previousPotionDelay = deng;
    }

    private void iHateAI_OnPotionDrunk()
    {
        if (!Main.dedServ)
        {
            FranStarEffects.iHateAI_AddRegenNeedle(Player.whoAmI);
            for (int i = 0; i < 3; i++)
                Particles.FranParticleSystem.iHateAI_Spawn(new Particles.FranLightParticle(Player.Center + new Vector2(Main.rand.NextFloat(-8f, 8f), -4f),
                    new Vector2(Main.rand.NextFloat(-.3f, .3f), -1.4f), .5f, FranStarPalette.RegenAccent, 30));
        }
        if (!FranStarWorld.iHateAI_Upgraded(FranStarId.Regen)) return;
        Item potion = Player.itemAnimation > 0 && Player.HeldItem.healLife > 0 ? Player.HeldItem : Player.QuickHeal_GetItemToUse();
        int heal = potion is not null ? Player.GetHealLife(potion, true) : 100;
        float perSecond = Math.Min(heal * .35f / 8f, Player.statLifeMax2 * .045f);
        rapidRegenLife = Math.Max(1, (int)MathF.Round(perSecond * 2f));
        Player.AddBuff(ModContent.BuffType<FranRapidRegenBuff>(), 8 * 60);
    }

    private void iHateAI_OnAwakeningStarted() {
        extensionTicks = 0;
        drainTimer = 0;
        if (Player.whoAmI == Main.myPlayer)
            Projectile.NewProjectile(Player.GetSource_Misc("FranAwakening"), Player.MountedCenter, Vector2.Zero,
                ModContent.ProjectileType<FranAwakeningAura>(), 0, 0f, Player.whoAmI, FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? 1f : 0f);
    }

    private void iHateAI_UpdateAwakeningCost()
    {
        if (!AwakeningActive) { drainTimer = 0; return; }
        if (++drainTimer < 60) return;
        drainTimer = 0;
        int floor = (int)(Player.statLifeMax2 * .2f);
        int amount = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * (PrincessActive ? .012f : .02f)));
        int xia = Math.Max(floor, Player.statLife - amount);
        if (xia >= Player.statLife) return;
        Player.statLife = xia;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
    }

    /// <summary>FranPlayer.UpdatePotentialClock 在潜在能力归零时调用；natural = 自然走完。</summary>
    internal void iHateAI_OnPotentialEnded(bool natural)
    {
        if (!iHateAI_Has(FranStarId.Awakening) || Player.whoAmI != Main.myPlayer) return;
        Player.AddBuff(ModContent.BuffType<FranAfterglowDebuff>(), 180);
        if (!natural || Player.dead || !Fran.HoldingShiFu) return;
        Vector2 fang = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        bool princess = FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening);
        int kuang = iHateAI_PanelDamage();
        Projectile.NewProjectile(Player.GetSource_Misc("FranBlackRoar"), Player.MountedCenter, fang,
            ModContent.ProjectileType<FranBlackRoar>(),
            FranStarBudget.iHateAI_Scale(kuang, princess ? FranStarBudget.RoarPrincessPerHit : FranStarBudget.RoarAwakening), 6f,
            Player.whoAmI, princess ? 1f : 0f);
    }

    private void iHateAI_AnnounceNewStars()
    {
        if (Main.GameUpdateCount % 60 != 0) return;
        uint mask = FranStarWorld.iHateAI_ComputeMask();
        if (!maskReady) { knownMask = mask; maskReady = true; return; }
        uint added = mask & ~knownMask;
        knownMask = mask;
        if (added == 0) return;
        string key = ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.StarMapKey);
        for (int i = 0; i < FranStarInfo.Count + FranStarWorld.UpgradeOrder.Length; i++) {
            if ((added & (1u << i)) == 0) continue;
            FranStarId id = i < FranStarInfo.Count ? (FranStarId)i : FranStarWorld.UpgradeOrder[i - FranStarInfo.Count];
            string name = Language.GetTextValue($"Mods.Fran.StarMap.Stars.{id}.{(i < FranStarInfo.Count ? "DisplayName" : "UpgradeName")}");
            Main.NewText(Language.GetTextValue("Mods.Fran.StarMap.NewStar", name, key), new Color(196, 214, 255));
        }
        if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Item4 with { Volume = .45f, Pitch = .4f });
        FranStarMapUISystem.iHateAI_FlashNewStars(added);
    }

    // ---------------- 蓄力激光（血肉墙） ----------------
    internal bool LaserActive => Player.ownedProjectileCounts[ModContent.ProjectileType<FranChargedLaser>()] > 0;

    internal void iHateAI_TryStartLaser()
    {
        FranPlayer fran = Fran;
        if (!fran.FranMode || !iHateAI_Has(FranStarId.Laser) || LaserCooldown > 0 || Player.dead || Player.CCed || Player.noItems ||
            Player.HeldItem.ModItem is not ShiFu || LaserActive || Player.whoAmI != Main.myPlayer)
            return;
        Vector2 dir = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        int hao = Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem, "FranChargedLaser"), Player.MountedCenter, dir,
            ModContent.ProjectileType<FranChargedLaser>(), FranStarBudget.iHateAI_Scale(iHateAI_PanelDamage(), FranStarBudget.LaserTick), 1f, Player.whoAmI);
        if (!Main.projectile.IndexInRange(hao)) return;
        // Одна рука, один heldProj. Меч и лазер, не деритесь.
        foreach (Projectile q in Main.ActiveProjectiles)
            if (q.owner == Player.whoAmI && q.ModProjectile is ShiFuFlight) q.Kill();
        NextSlashIsLift = false;
    }

    internal void iHateAI_OnLaserFired() { LaserCooldown = LaserCooldownTotal = LaserCooldownMax; }
    internal void iHateAI_OnLaserCancelled() { LaserCooldown = LaserCooldownTotal = LaserCancelCooldown; }

    private void iHateAI_TickLaserCooldown() {
        if (LaserReadyFlash > 0) LaserReadyFlash--;
        if (LaserCooldown <= 0) return;
        if (--LaserCooldown == 0) LaserReadyFlash = 12;
    }

    // 闪到鼠标那儿去。
    private void iHateAI_TryBlink()
    {
        FranPlayer fran = Fran;
        if (!fran.FranMode || !fran.HoldingShiFu || !iHateAI_Has(FranStarId.Blink) || Player.dead || Player.CCed || Player.noItems ||
            fran.BlockingUltimateActive || Player.mount.Active)
            return;
        if (BlinkCooldown > 0)
        {
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = .3f, Pitch = .4f });
            return;
        }
        Vector2 qi = Player.Center;
        Vector2 pian = Main.MouseWorld - qi;
        float chang = Math.Min(pian.Length(), BlinkRange);
        if (chang < 24f) return;
        Vector2 fang = pian / pian.Length();
        Vector2 zuijia = qi;
        bool found = false;
        for (float d = 8f; d <= chang + .1f; d += 8f) {
            Vector2 xin = qi + fang * Math.Min(d, chang);
            Vector2 topLeft = xin - Player.Size * .5f;
            if (topLeft.X < 660f || topLeft.Y < 660f || topLeft.X > Main.maxTilesX * 16f - 660f || topLeft.Y > Main.maxTilesY * 16f - 660f)
                continue;
            if (Collision.SolidCollision(topLeft, Player.width, Player.height)) continue;
            zuijia = xin;
            found = true;
        }
        if (!found || Vector2.DistanceSquared(zuijia, qi) < 24f * 24f)
        {
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = .3f, Pitch = .4f });
            return;
        }
        Vector2 landing = zuijia - Player.Size * .5f;
        Player.Teleport(landing, BlinkTeleportStyle);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI, landing.X, landing.Y, BlinkTeleportStyle);
        Player.velocity *= .25f;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.immune = true;
        Player.immuneNoBlink = false;
        Player.immuneTime = Math.Max(Player.immuneTime, 10);
        for (int i = 0; i < Player.hurtCooldowns.Length; i++)
            Player.hurtCooldowns[i] = Math.Max(Player.hurtCooldowns[i], 10);
        BlinkCooldown = BlinkCooldownMax;
        Projectile.NewProjectile(Player.GetSource_Misc("FranStarBlink"), zuijia, qi - zuijia,
            ModContent.ProjectileType<FranStarBlinkSlash>(), FranStarBudget.iHateAI_Scale(iHateAI_PanelDamage(), FranStarBudget.Blink), 4f,
            Player.whoAmI, 150f, fang.ToRotation());
        SoundEngine.PlaySound(SoundID.Item6 with { Volume = .55f, Pitch = .45f }, zuijia);
        fran.iHateAI_ShakeScreen(zuijia, 2.2f);
    }

    // ---------------- ShiFuFlight 回调（只在本机 owner 调用） ----------------
    internal void iHateAI_OnFlightStrike(Projectile flight, NPC target, Vector2 contact, bool heavy)
    {
        int kuang = iHateAI_PanelDamage();
        IEntitySource source = flight.GetSource_FromThis();
        if (heavy && iHateAI_Has(FranStarId.Thunder) && Main.GameUpdateCount >= thunderLock[target.whoAmI])
        {
            thunderLock[target.whoAmI] = (uint)Main.GameUpdateCount + 30;
            // 雷鸣魔术（毁灭者）一次给全：落雷 + 连锁闪电。
            Projectile.NewProjectile(source, target.Center, Vector2.Zero, ModContent.ProjectileType<FranStarThunderStrike>(),
                FranStarBudget.iHateAI_Scale(kuang, FranStarBudget.ThunderStrike), 0f, Player.whoAmI, target.whoAmI);
            {
                int lei = ModContent.ProjectileType<FranRicochetLightning>();
                if (Player.ownedProjectileCounts[lei] < 3)
                    Projectile.NewProjectile(source, contact, new Vector2(Main.rand.NextFloat(-6f, 6f), -18f), lei,
                        FranStarBudget.iHateAI_Scale(kuang, FranStarBudget.ThunderChainFirstHop), 1f, Player.whoAmI, 0f, 4f);
            }
        }
        if (heavy && DivineArmed && Player.ownedProjectileCounts[ModContent.ProjectileType<FranDivineWrathStrike>()] == 0)
        {
            DivineCooldown = DivineCooldownMax;
            Projectile.NewProjectile(source, target.Center, Vector2.Zero, ModContent.ProjectileType<FranDivineWrathStrike>(),
                FranStarBudget.iHateAI_Scale(kuang, FranStarBudget.DivineMain), 0f, Player.whoAmI, target.whoAmI);
        }
        if (AwakeningActive)
        {
            int type = ModContent.ProjectileType<FranBlackThunderChaser>();
            bool princess = PrincessActive;
            int shu = Math.Min((princess ? 2 : 1) + (heavy ? 1 : 0), 3 - Player.ownedProjectileCounts[type]);
            int preferred = iHateAI_Has(FranStarId.HeavenEye) && AppraisalTarget >= 0 ? AppraisalTarget + 1 : target.whoAmI + 1;
            for (int i = 0; i < shu; i++) {
                Vector2 chu = Player.Center + new Vector2((i - (shu - 1) * .5f) * 26f, -54f);
                Vector2 sudu = new Vector2((i - (shu - 1) * .5f) * 5f + Main.rand.NextFloat(-2f, 2f), -14f);
                Projectile.NewProjectile(source, chu, sudu, type,
                    FranStarBudget.iHateAI_Scale(kuang, princess ? FranStarBudget.ChaserPrincess : FranStarBudget.ChaserAwakening), 1f,
                    Player.whoAmI, preferred, princess ? 2f : 0f, princess ? 1f : 0f);
            }
        }
    }

    /// <summary>觉醒期间每一拍挥刀调用一次（不是每帧）：从空中劈一道黑雷到最近的敌人，没有敌人时落在挥刀前方。</summary>
    internal void iHateAI_OnAwakeningSwing(Projectile flight, Vector2 strikePoint, Vector2 axis)
    {
        if (!AwakeningActive || Player.whoAmI != Main.myPlayer) return;
        bool princess = PrincessActive;
        int lei = ModContent.ProjectileType<FranAwakeningSkyStrike>();
        if (Player.ownedProjectileCounts[lei] >= (princess ? 4 : 3)) return;
        NPC zuijia = null;
        float gaofen = 380f * 380f;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!npc.CanBeChasedBy()) continue;
            float d = Vector2.DistanceSquared(npc.Center, strikePoint) * (npc.whoAmI == AppraisalTarget ? .5f : 1f);
            if (d < gaofen) { gaofen = d; zuijia = npc; }
        }
        Vector2 at = zuijia?.Center ?? Player.MountedCenter + axis * 200f;
        int shang = FranStarBudget.iHateAI_Scale(iHateAI_PanelDamage(), princess ? FranStarBudget.PrincessSkyStrike : FranStarBudget.AwakeningSkyStrike);
        Projectile.NewProjectile(flight.GetSource_FromThis(), at, Vector2.Zero, lei, shang, 1f, Player.whoAmI,
            zuijia is null ? 0f : zuijia.whoAmI + 1f, princess ? 1f : 0f);
        Player.ownedProjectileCounts[lei]++;
    }

    internal void iHateAI_OnImpactHitFrame(Projectile flight, Vector2 axis, int heavyDamage)
    {
        if (!iHateAI_Has(FranStarId.MultipleBody) || CloneCooldown > 0) return;
        CloneCooldown = CloneCooldownMax;
        Vector2 fa = new(-axis.Y, axis.X);
        int shang = Math.Max(1, (int)MathF.Round(heavyDamage * FranStarBudget.CloneShareOfHeavy));
        // 机械骷髅王的削弱版分体创造：每 10 秒 1 把分身剑，左右交替。
        cloneSide = -cloneSide;
        {
            int bian = cloneSide == 0 ? 1 : cloneSide;
            Vector2 at = Player.MountedCenter + fa * (54f * bian) - axis * (bian > 0 ? 14f : 28f);
            Projectile.NewProjectile(flight.GetSource_FromThis(), at, axis, ModContent.ProjectileType<FranStarCloneSword>(), shang,
                flight.knockBack * .4f, Player.whoAmI, bian);
        }
    }
}
