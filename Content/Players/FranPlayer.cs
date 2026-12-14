using System;
using System.Collections.Generic;
using System.Reflection;
using FranMod.Content.Buffs;
using FranMod.Content.Companions;
using FranMod.Content.Config;
using FranMod.Content.Items;
using FranMod.Content.Projectiles;
using FranMod.Content.Projectiles.BlackHole;
using FranMod.Content.UI;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FranMod.Content.Players;

public sealed class FranPlayer : ModPlayer
{
    public static int DashDuration =>
        FranBalance.iHateAI_GetInt(nameof(FranBalance.DashDurationFrames), FranBalance.DashDurationFrames);
    public static int UltimateChargeDuration =>
        FranBalance.iHateAI_GetInt(nameof(FranBalance.UltimateChargeDurationFrames), FranBalance.UltimateChargeDurationFrames);
    // 存档与联机协议仍保留四格技术容量；实际可用格数完全由 FranBalance 的槽位表决定。
    public static int MaximumTacticSlots => FranBalance.TacticStorageCapacity;
    public static readonly Vector2 DefaultUltimateGaugeAnchor = new(0.5f, 0f);

    public bool FranMode { get; private set; }
    private readonly FranSkill[] equippedTactics = new FranSkill[FranBalance.TacticStorageCapacity];
    private FranSkill leftTactic = FranSkill.None;
    private FranSkill rightTactic = FranSkill.None;
    private bool companionCombat;
    internal static bool TacticCombinationsAllowed => false;
    internal bool UsesStackedTactics => TacticCombinationsAllowed || companionCombat;
    public int UltimateChargeTicks;
    public const int PotentialDuration = 600;
    public int PotentialTicks { get; private set; }
    public bool PotentialActive => PotentialTicks > 0 && FranMode && UltimateUnlocked && !Player.dead;
    internal bool Empowered => PotentialActive && HoldingShiFu;

    private void iHateAI_SetPotential(int ticks) {
        bool starting = PotentialTicks == 0 && ticks >= PotentialDuration - 2;
        PotentialTicks = Math.Clamp(ticks, 0, FranStarPlayer.PotentialLength + FranStarPlayer.ExtensionCap);
        if (starting && !Main.dedServ)
        {
            SoundEngine.PlaySound(FlightSounds.Release, Player.Center);
            iHateAI_ShakeScreen(Player.Center, 4.5f);
            FlightEffects.iHateAI_Burst(Player.Center, Vector2.UnitX, 1.3f, 4, true);
        }
    }

    /// <summary>觉醒·黑雷：鉴定目标击杀延长时间（上限由 FranStarPlayer 统计）。</summary>
    internal void iHateAI_ExtendPotential(int ticks)
    {
        if (PotentialTicks > 0 && ticks > 0)
            PotentialTicks = Math.Min(PotentialTicks + ticks, FranStarPlayer.PotentialLength + FranStarPlayer.ExtensionCap);
    }

    public override void UpdateDead() => PotentialTicks = 0;
    public FranUltimateKind SelectedUltimate { get; private set; }
    public Vector2 UltimateGaugeAnchor = DefaultUltimateGaugeAnchor;
    public int DashTimer;
    public int DashCooldown;
    public Vector2 DashVelocity;
    public int ComboIndex;
    public int ComboReset;
    public int BlueResonanceTimer;
    public int StolenSkillTimer;
    public int StolenContactDamage;
    public int StolenContactDamageTimer;
    public int HammerComboRounds;
    private int telekineticPlanetFinisherRounds;
    public readonly int[] SkillCooldowns = new int[FranSkillInfo.Count];
    public readonly int[] SkillCooldownMaximums = new int[FranSkillInfo.Count];
    public bool TelekineticFlightEnabled { get; private set; }
    public bool TelekineticFlightVisualActive { get; private set; }

    private readonly HashSet<int> dashHitNpcs = new();
    private static readonly Dictionary<Type, PropertyInfo> ExternalDashIdProperties = new();
    private bool introShown;
    private bool receivedStartingShiFu;
    private bool wasFranMode;
    private bool networkFranMode;
    private bool shiFuBonded;
    private int restoreShiFuAfterRespawnCount;
    private bool dashStartedThisTick;
    private float screenShakePower;
    private Vector2 ultimateCameraFocus;
    private int ultimateCameraLockTime;
    private int ultimateChargeSyncTimer;
    private bool ultimateReadyAnnounced;
    private bool telekineticFlightSession;
    private bool hasWorldProgressContext;
    private string worldProgressContext;

    public bool HasShiFu
    {
        get
        {
            int type = ModContent.ItemType<ShiFu>();
            return Player.HasItem(type);
        }
    }
    public int AvailableTacticSlots => FranBalance.iHateAI_GetAvailableTacticSlots();
    public FranSkill SelectedSkill
    {
        get
        {
            if (UsesStackedTactics) return iHateAI_GetEquippedTactic(0);
            FranSkill left = iHateAI_GetSingleTactic(false);
            return left != FranSkill.None ? left : iHateAI_GetSingleTactic(true);
        }
    }
    public bool HasSelectedSkill => SelectedSkill != FranSkill.None;
    // dashDelay is runtime state, not proof that another dash is equipped. Some external
    // dash frameworks may touch it before Fran reads input this frame.
    public bool HasExternalDash => Player.dashType != 0 || iHateAI_HasNamedExternalDash();
    public bool HasExternalWings => Player.wingsLogic > 0 &&
        !FranTelekineticFlightSystem.iHateAI_IsTelekineticWingSlot(Player.wingsLogic);
    public bool UltimateUnlocked => FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh);
    public int SelectedUltimateChargeDuration => UltimateChargeDuration;
    public bool VigilActive => FranUltimateInfo.iHateAI_IsSelectable(FranUltimateKind.Vigil) &&
        Player.GetModPlayer<FranVigilPlayer>().Active;
    public bool UltimateReady => UltimateUnlocked && UltimateChargeTicks >= SelectedUltimateChargeDuration;
    public bool ExecutionUltimateActive => Player.ownedProjectileCounts[ModContent.ProjectileType<FranUltimateController>()] > 0;
    internal FranSingularityUltimate ActiveSingularity => FranUltimateInfo.iHateAI_IsSelectable(FranUltimateKind.Singularity)
        ? FranSingularityUltimate.iHateAI_Find(Player.whoAmI) : null;
    public bool BlockingUltimateActive => ExecutionUltimateActive || ActiveSingularity is not null;
    public bool UltimateActive => BlockingUltimateActive || VigilActive;
    public bool HoldingShiFu => Player.HeldItem.type == ModContent.ItemType<ShiFu>();

    private bool iHateAI_HasNamedExternalDash() {
        // Some dash frameworks expose their selected dash as DashID while keeping Player.dashType
        // at zero. Read that convention without taking a hard dependency.
        foreach (ModPlayer modPlayer in Player.ModPlayers) {
            if (ReferenceEquals(modPlayer, this))
                continue;
            Type lei = modPlayer.GetType();
            if (!ExternalDashIdProperties.TryGetValue(lei, out PropertyInfo property))
            {
                property = lei.GetProperty("DashID", BindingFlags.Instance | BindingFlags.Public);
                ExternalDashIdProperties[lei] = property;
            }
            if (property?.PropertyType != typeof(string))
                continue;
            try
            {
                if (property.GetValue(modPlayer) is string id && !string.IsNullOrWhiteSpace(id) &&
                    !iHateAI_IsNonBlockingFrameworkDefaultDash(lei, id))
                    return true;
            }
            catch
            {
                // A third-party compatibility probe must never break Fran's own movement update.
            }
        }
        return false;
    }

    private static bool iHateAI_IsNonBlockingFrameworkDefaultDash(Type modPlayerType, string dashId) {
        // One common fallback dash can be reported even when no dash accessory is equipped.
        // Fran replaces only this fallback while Fran mode is active; real accessory dashes
        // still win through their distinct DashID or Player.dashType.
        return modPlayerType.FullName == "CalamityMod.CalPlayer.CalamityPlayer" &&
            dashId.EndsWith("/DefaultDash", StringComparison.OrdinalIgnoreCase);
    }

    public override void Initialize()
    {
        iHateAI_ClearTacticArray();
    }

    public override void SaveData(TagCompound tag)
    {
        List<int> savedTactics = new(MaximumTacticSlots);
        for (int i = 0; i < MaximumTacticSlots; i++)
            savedTactics.Add(FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[i]) ? (int)equippedTactics[i] : -1);
        tag["EquippedTacticsV1"] = savedTactics;
        tag["LeftTacticV1"] = (int)leftTactic;
        tag["RightTacticV1"] = (int)rightTactic;
        tag["SelectedUltimateV1"] = (int)SelectedUltimate;
        if (UltimateChargeTicks > 0)
            tag["UltimateChargeTicks"] = Math.Clamp(UltimateChargeTicks, 0, SelectedUltimateChargeDuration);
        if (Vector2.DistanceSquared(UltimateGaugeAnchor, DefaultUltimateGaugeAnchor) > 0.000001f)
        {
            tag["UltimateGaugeX"] = UltimateGaugeAnchor.X;
            tag["UltimateGaugeY"] = UltimateGaugeAnchor.Y;
        }
        if (introShown)
            tag["IntroShown"] = true;
        if (shiFuBonded)
            tag["ShiFuBonded"] = true;
        if (restoreShiFuAfterRespawnCount > 0)
            tag["ShiFuRespawnCount"] = restoreShiFuAfterRespawnCount;
        if (receivedStartingShiFu)
            tag["ReceivedStartingShiFu"] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        iHateAI_ClearTacticArray();
        if (tag.ContainsKey("EquippedTacticsV1"))
        {
            IList<int> saved = tag.GetList<int>("EquippedTacticsV1");
            for (int i = 0; i < Math.Min(MaximumTacticSlots, saved.Count); i++)
                equippedTactics[i] = saved[i] >= 0 && saved[i] < FranSkillInfo.Count && FranSkillInfo.iHateAI_IsRealSkill((FranSkill)saved[i])
                    ? FranSkillInfo.iHateAI_NormalizeSelection((FranSkill)saved[i])
                    : FranSkill.None;
        }
        else {
            int value;
            if (tag.ContainsKey("SelectedSkillV2"))
                value = tag.GetInt("SelectedSkillV2");
            else {
                int legacy = tag.ContainsKey("SelectedSkill") ? tag.GetInt("SelectedSkill") : -1;
                value = legacy switch
                {
                    5 => -1,
                    6 => (int)FranSkill.ThunderChain,
                    7 => (int)FranSkill.PressurizedQuickdraw,
                    8 => (int)FranSkill.ThorsHammer,
                    _ => legacy
                };
            }
            if (value >= 0 && value < FranSkillInfo.Count && FranSkillInfo.iHateAI_IsRealSkill((FranSkill)value))
                equippedTactics[0] = FranSkillInfo.iHateAI_NormalizeSelection((FranSkill)value);
        }
        // Keep the combination loadout intact. Migrate the first legacy choice
        // to both hands only if a hand has never been saved (None is a choice).
        FranSkill legacyFirst = FranSkill.None;
        foreach (FranSkill skill in equippedTactics)
            if (FranSkillInfo.iHateAI_IsRealSkill(skill))
            {
                legacyFirst = skill;
                break;
            }
        leftTactic = tag.ContainsKey("LeftTacticV1") ? iHateAI_SanitizeTactic((FranSkill)tag.GetInt("LeftTacticV1")) : legacyFirst;
        rightTactic = tag.ContainsKey("RightTacticV1") ? iHateAI_SanitizeTactic((FranSkill)tag.GetInt("RightTacticV1")) : legacyFirst;
        UltimateChargeTicks = Math.Clamp(tag.GetInt("UltimateChargeTicks"), 0, UltimateChargeDuration);
        iHateAI_ReceiveUltimateSelection((FranUltimateKind)tag.GetInt("SelectedUltimateV1"));
        UltimateChargeTicks = Math.Min(UltimateChargeTicks, SelectedUltimateChargeDuration);
        float gaugeX = tag.ContainsKey("UltimateGaugeX") ? tag.GetFloat("UltimateGaugeX") : DefaultUltimateGaugeAnchor.X;
        float gaugeY = tag.ContainsKey("UltimateGaugeY") ? tag.GetFloat("UltimateGaugeY") : DefaultUltimateGaugeAnchor.Y;
        UltimateGaugeAnchor = new Vector2(MathHelper.Clamp(gaugeX, 0f, 1f),
            MathHelper.Clamp(gaugeY, 0f, 1f));
        ultimateReadyAnnounced = UltimateReady;
        introShown = tag.GetBool("IntroShown");
        shiFuBonded = tag.GetBool("ShiFuBonded");
        restoreShiFuAfterRespawnCount = Math.Clamp(tag.GetInt("ShiFuRespawnCount"), 0, 59);
        receivedStartingShiFu = tag.GetBool("ReceivedStartingShiFu");
    }

    public override void OnEnterWorld()
    {
        telekineticPlanetFinisherRounds = 0;
        if (Player.whoAmI != Main.myPlayer || receivedStartingShiFu)
            return;

        receivedStartingShiFu = true;
        Player.QuickSpawnItem(Player.GetSource_Misc("FranStartingShiFu"), ModContent.ItemType<ShiFu>());
    }

    public override void ResetEffects()
    {
        TelekineticFlightEnabled = false;
        bool localAuthority = Main.netMode == NetmodeID.SinglePlayer || Player.whoAmI == Main.myPlayer;
        // ShiFu in the inventory is the sole activation route; remote players use synced state.
        FranMode = localAuthority ? HasShiFu : networkFranMode;
        if (!FranMode)
            return;

        Player.AddBuff(ModContent.BuffType<BlackCatWarriorBuff>(), 2);
    }

    internal static readonly bool LegacyTelekineticFlight = false;

    public override void PostUpdateEquips()
    {
        if (!FranMode)
            return;

        if (Empowered)
        {
            Player.moveSpeed += 0.20f;
            Player.maxRunSpeed *= 1.2f;
            Player.accRunSpeed *= 1.2f;
        }

        // v5.4：有限飞行（血肉墙给的隐形念动翅膀）已取消；代码保留但不再接线。
        // 光之女皇的「无限飞行」改在 FranStarPlayer.PostUpdateEquips 里只作用于玩家自带的火箭靴/多段跳。
        if (!LegacyTelekineticFlight || !FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh) ||
            Player.mount.Active || HasExternalWings)
            return;

        int wingSlot = FranTelekineticFlightSystem.iHateAI_GetCurrentWingSlot();
        if (wingSlot <= 0)
            return;

        WingStats stats = FranTelekineticFlightSystem.iHateAI_GetCurrentWingStats();
        Player.wingsLogic = wingSlot;
        Player.wingTimeMax = Math.Max(Player.wingTimeMax, stats.FlyTime);
        TelekineticFlightEnabled = true;

        // Empress of Light is the final mastery breakpoint. Refilling before movement makes the
        // built-in wing logic infinite without granting that benefit to an equipped external wing.
        if (FranTelekineticFlightSystem.HasInfiniteFlight)
            Player.wingTime = Math.Max(Player.wingTime, Player.wingTimeMax);
    }

    public override void FrameEffects() => iHateAI_ApplyFranAppearance();

    internal void iHateAI_ApplyFranAppearance()
    {
        if (FranCompanionContext.iHateAI_IsActor(Player))
        {
            FranCompanionAppearance.iHateAI_Apply(Player);
            return;
        }
        if (!AutomaticFranAppearance)
            return;

        FranCompanionAppearance.iHateAI_ApplyPlayerAppearance(Player);
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (FranCompanionContext.iHateAI_IsActor(Player))
            return;
        if (!AutomaticFranAppearance)
            return;

        // Tint only while the optional automatic appearance is active.
        Color environmentLight = Lighting.GetColor((int)(Player.Center.X / 16f), (int)(Player.Center.Y / 16f));
        Color skin = iHateAI_LitColor(new Color(244, 215, 198), environmentLight);
        drawInfo.colorHair = iHateAI_LitColor(new Color(36, 34, 49), environmentLight);
        drawInfo.colorEyes = Empowered ? new Color(255, 226, 95) : iHateAI_LitColor(new Color(246, 202, 74), environmentLight);
        drawInfo.colorHead = skin;
        drawInfo.colorBodySkin = skin;
        drawInfo.colorLegs = skin;
        drawInfo.colorShirt = iHateAI_LitColor(new Color(42, 43, 58), environmentLight);
        drawInfo.colorUnderShirt = iHateAI_LitColor(new Color(98, 78, 122), environmentLight);
        drawInfo.colorPants = iHateAI_LitColor(new Color(30, 31, 43), environmentLight);
        drawInfo.colorShoes = iHateAI_LitColor(new Color(22, 22, 30), environmentLight);
    }

    // Remote inventories are not fully synchronized; reuse the owner's synchronized activation state.
    internal bool AutomaticFranAppearance =>
        (Main.netMode == NetmodeID.SinglePlayer || Player.whoAmI == Main.myPlayer ? HasShiFu : networkFranMode) &&
        (FranClientConfig.Instance?.EnablePlayerTextureReplacement ?? true);

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        // During the execution sequence the target owns the composition.  The player is
        // deliberately allowed to cross the frame instead of dragging the camera with every dash.
        if (ultimateCameraLockTime > 0)
        {
            Main.screenPosition = ultimateCameraFocus - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
            ultimateCameraLockTime--;
        }

        if (screenShakePower > 0.05f)
        {
            Main.screenPosition += Main.rand.NextVector2Circular(screenShakePower, screenShakePower);
            screenShakePower *= 0.82f;
        }
        else
            screenShakePower = 0f;

        Main.screenPosition.X = MathHelper.Clamp(Main.screenPosition.X, 0f,
            Math.Max(0f, Main.maxTilesX * 16f - Main.screenWidth));
        Main.screenPosition.Y = MathHelper.Clamp(Main.screenPosition.Y, 0f,
            Math.Max(0f, Main.maxTilesY * 16f - Main.screenHeight));
    }

    public override void CopyClientState(ModPlayer targetCopy)
    {
        FranPlayer copy = (FranPlayer)targetCopy;
        copy.FranMode = FranMode;
        copy.SelectedUltimate = SelectedUltimate;
        Array.Copy(equippedTactics, copy.equippedTactics, MaximumTacticSlots);
        copy.leftTactic = leftTactic;
        copy.rightTactic = rightTactic;
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        FranPlayer copy = (FranPlayer)clientPlayer;
        if (copy.FranMode != FranMode)
            FranModMain.iHateAI_SendFranMode(Player.whoAmI, FranMode);
        if (copy.SelectedUltimate != SelectedUltimate)
            FranModMain.iHateAI_SendUltimateSelection(Player.whoAmI, SelectedUltimate);
        if (!iHateAI_TacticLoadoutEquals(copy.equippedTactics) || copy.leftTactic != leftTactic || copy.rightTactic != rightTactic)
            FranModMain.iHateAI_SendTacticLoadout(Player.whoAmI, this);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        FranModMain.iHateAI_SendFranMode(Player.whoAmI, FranMode, toWho, fromWho);
        FranModMain.iHateAI_SendCombatState(Player.whoAmI, DashTimer, DashVelocity, toWho, fromWho);
        FranModMain.iHateAI_SendTacticLoadout(Player.whoAmI, this, toWho, fromWho);
        FranModMain.iHateAI_SendUltimateSelection(Player.whoAmI, SelectedUltimate, toWho, fromWho);
        if (Main.netMode == NetmodeID.Server)
            FranModMain.iHateAI_SendUltimateCharge(Player.whoAmI, UltimateChargeTicks, toWho, fromWho);
    }

    internal void iHateAI_ReceiveNetworkMode(bool active) => networkFranMode = active;

    internal void iHateAI_ReceiveUltimateSelection(FranUltimateKind kind)
    {
        SelectedUltimate = FranUltimateInfo.iHateAI_IsSelectable(kind) ? kind : FranUltimateKind.BlackHeavenlyTiger;
        // Preserve elapsed charge, never convert a five-second charge into a full execution.
        UltimateChargeTicks = Math.Min(UltimateChargeTicks, SelectedUltimateChargeDuration);
        ultimateReadyAnnounced = UltimateReady;
    }

    internal bool iHateAI_TrySelectUltimate(FranUltimateKind kind)
    {
        if (!UltimateUnlocked || UltimateActive || !FranUltimateInfo.iHateAI_IsSelectable(kind) || SelectedUltimate == kind)
            return false;
        iHateAI_ReceiveUltimateSelection(kind);
        FranModMain.iHateAI_SendUltimateSelection(Player.whoAmI, kind);
        return true;
    }

    internal void iHateAI_ReceiveNetworkCombatState(int dashTimer, Vector2 dashVelocity)
    {
        DashTimer = dashTimer;
        DashVelocity = dashVelocity;
        dashStartedThisTick = dashTimer > 0;
        dashHitNpcs.Clear();
    }

    internal void iHateAI_ReceiveUltimateCharge(int chargeTicks, int potential = 0)
    {
        iHateAI_SetPotential(potential);
        bool wasReady = UltimateReady;
        UltimateChargeTicks = UltimateUnlocked ? Math.Clamp(chargeTicks, 0, SelectedUltimateChargeDuration) : 0;
        if (!wasReady && UltimateReady && Player.whoAmI == Main.myPlayer)
            SoundEngine.PlaySound(FranCombatSounds.大招蓄势完成, Player.Center);
        ultimateReadyAnnounced = UltimateReady;
    }

    internal void iHateAI_ReceiveTacticLoadout(ReadOnlySpan<FranSkill> tactics)
    {
        iHateAI_ClearTacticArray();
        int shu = Math.Min(MaximumTacticSlots, tactics.Length);
        for (int i = 0; i < shu; i++) {
            FranSkill skill = FranSkillInfo.iHateAI_NormalizeSelection(tactics[i]);
            if (FranSkillInfo.iHateAI_IsUnlocked(skill))
                equippedTactics[i] = skill;
        }
    }

    public override void PreUpdate() => iHateAI_MaintainUltimateHeldItem();

    private void iHateAI_MaintainUltimateHeldItem() {
        ActiveSingularity?.iHateAI_LockHeldWeapon(Player);
        if (!UltimateActive)
            return;
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == Player.whoAmI && projectile.ModProjectile is FranUltimateController controller)
            {
                controller.iHateAI_LockHeldWeapon(Player);
                break;
            }
    }

    // Detached companion actors deliberately skip PostUpdate (input, tool grants, camera,
    // evolution and player packets). Only their independent combat clock/loadout is advanced.
    internal void iHateAI_TickCompanionCombat(FranSkill tactic, bool tickTimers = true)
    {
        companionCombat = true;
        FranMode = true;
        int shu = Math.Min(AvailableTacticSlots, MaximumTacticSlots);
        bool unlocked = FranSkillInfo.iHateAI_IsRealSkill(tactic) && FranSkillInfo.iHateAI_IsUnlocked(tactic);
        for (int i = 0; i < equippedTactics.Length; i++)
            equippedTactics[i] = unlocked && i < shu ? tactic : FranSkill.None;
        if (tickTimers)
            iHateAI_UpdateTimers();
    }

    public override void PostUpdate()
    {
        iHateAI_RefreshWorldProgressContext();
        iHateAI_UpdatePotentialClock();

        if (Player.dead)
        {
            TelekineticFlightVisualActive = false;
            telekineticFlightSession = false;
            Player.fullRotation = 0f;
            return;
        }

        if (HasShiFu)
            shiFuBonded = true;
        iHateAI_RemoveRetiredShiFuExcavationTools();

        if (!FranMode)
        {
            wasFranMode = false;
            TelekineticFlightVisualActive = false;
            telekineticFlightSession = false;
            if (DashTimer > 0 || DashVelocity != Vector2.Zero)
                iHateAI_EndDash(sync: Player.whoAmI == Main.myPlayer);
            if (HasShiFu)
            {
                iHateAI_UpdateTimers();
                iHateAI_EnsureFloatingShiFu();
            }
            return;
        }

        if (!wasFranMode)
        {
            wasFranMode = true;
            iHateAI_ShowIntroduction();
        }

        iHateAI_UpdateTimers();
        iHateAI_UpdateUltimateCharge();
        iHateAI_UpdateInputs();
        iHateAI_UpdateDash();
        iHateAI_UpdateTelekineticFlightVisual();
        iHateAI_EnsureFloatingShiFu();
    }

    private void iHateAI_RefreshWorldProgressContext()
    {
        // All progression reads use the live world flags. Only character-owned transient state
        // needs explicit cleanup when the player changes worlds.
        string currentContext = Main.ActiveWorldFileData?.Path ?? $"{Main.worldID}:{Main.worldName}";
        if (!hasWorldProgressContext)
        {
            hasWorldProgressContext = true;
            worldProgressContext = currentContext;
            return;
        }
        if (string.Equals(worldProgressContext, currentContext, StringComparison.Ordinal))
            return;

        worldProgressContext = currentContext;
        PotentialTicks = 0;
        UltimateChargeTicks = 0;
        ultimateChargeSyncTimer = 0;
        ultimateReadyAnnounced = false;
        HammerComboRounds = 0;
        telekineticPlanetFinisherRounds = 0;
    }

    public override void PreUpdateMovement()
    {
        if (!FranMode || DashTimer <= 0 && !ExecutionUltimateActive)
            return;

        // Fran's dash is an impulse rather than a forced movement rail. Aerial Hunt may provide
        // an eight-direction impulse; without that evolution the original horizontal behavior remains.
        Player.immune = true;
        Player.immuneTime = Math.Max(Player.immuneTime, 2);
        for (int i = 0; i < Player.hurtCooldowns.Length; i++)
            Player.hurtCooldowns[i] = Math.Max(Player.hurtCooldowns[i], 2);
    }

    public override void SetControls()
    {
        if (ActiveSingularity is { } singularity)
        {
            Player.controlUseItem = false;
            Player.controlUseTile = false;
            if (singularity.WeaponLocked)
            {
                Player.controlThrow = false;
                Player.controlInv = false;
                singularity.iHateAI_LockHeldWeapon(Player);
            }
            return;
        }
        if (!BlockingUltimateActive)
            return;
        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;
        Player.controlJump = false;
        Player.controlUseItem = false;
        Player.controlUseTile = false;
        Player.controlHook = false;
        Player.controlMount = false;
        Player.controlThrow = false;
        Player.controlInv = false;
        iHateAI_MaintainUltimateHeldItem();
    }

    public override bool CanUseItem(Item item) => !BlockingUltimateActive;

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!FranMode)
            return;
        int barrierLayers = iHateAI_GetEquippedMagicBarrierLayers();
        if (barrierLayers > 0)
        {
            float damageReduction = FranBalance.iHateAI_GetFloat(nameof(FranBalance.MagicBarrierBaseDamageReduction),
                FranBalance.MagicBarrierBaseDamageReduction) +
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.MagicBarrierExtraLayerDamageReduction),
                    FranBalance.MagicBarrierExtraLayerDamageReduction) * (barrierLayers - 1);
            modifiers.SourceDamage *= 1f - MathHelper.Clamp(damageReduction, 0f, 0.95f);
        }
    }

    public override void ModifyHitByNPC(NPC npc, ref Player.HurtModifiers modifiers)
    {
        int barrierLayers = iHateAI_GetActiveMagicBarrierLayers();
        if (barrierLayers > 0 && iHateAI_IsFullTacticLoadout(FranSkill.MagicBarrier))
            modifiers.FinalDamage *= FranBalance.iHateAI_GetFloat(
                nameof(FranBalance.MagicBarrierFullLoadoutContactDamageMultiplier),
                FranBalance.MagicBarrierFullLoadoutContactDamageMultiplier);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!FranMode || iHateAI_GetSkillStacks(FranSkill.MagicBarrier) <= 0)
            return;
        FranAutoBarrierProjectile.iHateAI_HandlePlayerHit(Player, info.Damage);
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore,
        ref PlayerDeathReason damageSource)
    {
        if (Player.whoAmI == Main.myPlayer && Player.difficulty == PlayerDifficultyID.MediumCore && shiFuBonded && HasShiFu)
        {
            int shiFuType = ModContent.ItemType<ShiFu>();
            for (int i = 0; i < Player.inventory.Length; i++) {
                if (Player.inventory[i].type != shiFuType)
                    continue;
                restoreShiFuAfterRespawnCount += Player.inventory[i].stack;
                Player.inventory[i].TurnToAir();
            }
            if (Main.mouseItem.type == shiFuType)
            {
                restoreShiFuAfterRespawnCount += Main.mouseItem.stack;
                Main.mouseItem.TurnToAir();
            }
        }

        if (!FranMode)
            return true;

        playSound = false;
        genGore = false;
        if (Player.whoAmI == Main.myPlayer)
            Projectile.NewProjectile(Player.GetSource_FromThis(), Player.Center, Vector2.Zero,
                ModContent.ProjectileType<FranDeathVisual>(), 0, 0f, Player.whoAmI);

        // The controller above owns the readable 25-frame collapse and detonation.
        // Keep only a restrained smoke underlay here so it does not bury the textured death effect.
        for (int i = 0; i < 12; i++) {
            Dust dust = Dust.NewDustPerfect(Player.Center, i % 4 == 0 ? DustID.PurpleTorch : DustID.Smoke,
                Main.rand.NextVector2Circular(3.4f, 3.4f), 145, default, Main.rand.NextFloat(0.75f, 1.25f));
            dust.noGravity = true;
        }
        return true;
    }

    public override void OnRespawn()
    {
        DashTimer = 0;
        DashCooldown = 0;
        DashVelocity = Vector2.Zero;
        dashStartedThisTick = false;
        TelekineticFlightVisualActive = false;
        telekineticFlightSession = false;
        Player.fullRotation = 0f;
        ComboIndex = 0;
        ComboReset = 0;
        BlueResonanceTimer = 0;
        StolenSkillTimer = 0;
        StolenContactDamage = 0;
        StolenContactDamageTimer = 0;
        HammerComboRounds = 0;
        screenShakePower = 0f;
        dashHitNpcs.Clear();
        Array.Clear(SkillCooldowns);
        Array.Clear(SkillCooldownMaximums);

        if (Player.whoAmI == Main.myPlayer)
        {
            FranModMain.iHateAI_SendCombatState(Player.whoAmI, 0, Vector2.Zero);
            if (restoreShiFuAfterRespawnCount > 0)
            {
                int shu = restoreShiFuAfterRespawnCount;
                restoreShiFuAfterRespawnCount = 0;
                for (int i = 0; i < shu; i++)
                    Player.QuickSpawnItem(Player.GetSource_Misc("FranShiFuRespawn"), ModContent.ItemType<ShiFu>());
            }
        }
    }

    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        FranCompanionContext.iHateAI_IsActor(Player) || FranMode && (DashTimer > 0 || ExecutionUltimateActive);

    public int iHateAI_ConsumeNextCombo()
    {
        int dangqian = ComboIndex;
        ComboIndex = (ComboIndex + 1) % 4;
        ComboReset = Player.GetModPlayer<FranEvolutionPlayer>().ComboResetDuration;
        return dangqian;
    }

    public bool iHateAI_AdvanceTelekineticPlanetFinisher()
    {
        int interval = Math.Max(1, FranBalance.iHateAI_GetInt(
            nameof(FranBalance.TelekineticFinisherPlanetCycleInterval),
            FranBalance.TelekineticFinisherPlanetCycleInterval));
        telekineticPlanetFinisherRounds++;
        return telekineticPlanetFinisherRounds % interval == 0;
    }

    public FranSkill iHateAI_GetEquippedTactic(int slot)
    {
        if (VigilActive || slot < 0 || slot >= Math.Min(AvailableTacticSlots, MaximumTacticSlots))
            return FranSkill.None;
        return FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[slot]) ? equippedTactics[slot] : FranSkill.None;
    }

    public int iHateAI_GetActiveTacticCount()
    {
        if (VigilActive) return 0;
        if (!UsesStackedTactics)
            return (iHateAI_GetSingleTactic(false) != FranSkill.None ? 1 : 0) +
                (iHateAI_GetSingleTactic(true) != FranSkill.None ? 1 : 0);
        int shu = 0;
        for (int i = 0; i < Math.Min(AvailableTacticSlots, MaximumTacticSlots); i++)
            if (FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[i]))
                shu++;
        return shu;
    }

    public int iHateAI_GetSkillStacks(FranSkill skill)
    {
        // Passive effects are global, but two bindings never add their stacks.
        return UsesStackedTactics ? iHateAI_CountStackedTactic(skill) :
            Math.Max(iHateAI_GetAttackSkillStacks(skill, false), iHateAI_GetAttackSkillStacks(skill, true));
    }

    internal int iHateAI_GetAttackSkillStacks(FranSkill skill, bool rightClick) =>
        UsesStackedTactics ? iHateAI_CountStackedTactic(skill) :
        FranSkillInfo.iHateAI_IsRealSkill(skill) && iHateAI_GetSingleTactic(rightClick) == skill ? MaximumTacticSlots : 0;

    private int iHateAI_CountStackedTactic(FranSkill skill) {
        if (VigilActive || !FranSkillInfo.iHateAI_IsRealSkill(skill))
            return 0;
        int shu = 0;
        for (int i = 0; i < Math.Min(AvailableTacticSlots, MaximumTacticSlots); i++)
            if (equippedTactics[i] == skill)
                shu++;
        return shu;
    }

    public bool iHateAI_IsFullTacticLoadout(FranSkill skill)
    {
        return iHateAI_IsFullAttackTactic(skill, false) || (!UsesStackedTactics && iHateAI_IsFullAttackTactic(skill, true));
    }

    internal bool iHateAI_IsFullAttackTactic(FranSkill skill, bool rightClick) =>
        iHateAI_IsFullAttackStack(iHateAI_GetAttackSkillStacks(skill, rightClick));

    internal static bool iHateAI_IsFullAttackStack(int stacks) =>
        stacks > 0 && stacks >= FranBalance.iHateAI_GetAvailableTacticSlots();

    internal static int iHateAI_AttackBudgetSlots(int stacks) =>
        Math.Max(FranBalance.iHateAI_GetAvailableTacticSlots(), stacks);

    private static FranSkill iHateAI_SanitizeTactic(FranSkill skill) =>
        FranSkillInfo.iHateAI_NormalizeSelection(skill);

    internal FranSkill iHateAI_GetRawSingleTactic(bool rightClick) => rightClick ? rightTactic : leftTactic;

    internal void iHateAI_ReceiveSingleTactics(FranSkill left, FranSkill right)
    {
        leftTactic = iHateAI_SanitizeTactic(left);
        rightTactic = iHateAI_SanitizeTactic(right);
    }

    public FranSkill iHateAI_GetSingleTactic(bool rightClick)
    {
        // Retain old loadouts on disk without applying them to the flying sword.
        if (!companionCombat) return FranSkill.None;
        FranSkill skill = iHateAI_GetRawSingleTactic(rightClick);
        return !VigilActive && FranSkillInfo.iHateAI_IsRealSkill(skill) && FranSkillInfo.iHateAI_IsUnlocked(skill)
            ? skill : FranSkill.None;
    }

    public bool iHateAI_TrySetSingleTactic(FranSkill skill, bool rightClick)
    {
        if (UsesStackedTactics || VigilActive || (skill != FranSkill.None &&
            (!FranSkillInfo.iHateAI_IsRealSkill(skill) || !FranSkillInfo.iHateAI_IsUnlocked(skill))) || iHateAI_GetRawSingleTactic(rightClick) == skill)
            return false;

        if (rightClick) rightTactic = skill;
        else leftTactic = skill;
        return true;
    }

    private int iHateAI_GetActiveMagicBarrierLayers() => FranAutoBarrierProjectile.iHateAI_IsActive(Player)
        ? iHateAI_GetEquippedMagicBarrierLayers() : 0;

    private int iHateAI_GetEquippedMagicBarrierLayers() {
        if (!FranMode)
            return 0;

        return iHateAI_GetSkillStacks(FranSkill.MagicBarrier);
    }

    public FranSkill[] iHateAI_GetActiveTacticSnapshot(bool rightClick = false)
    {
        FranSkill[] result = new FranSkill[MaximumTacticSlots];
        if (!UsesStackedTactics)
        {
            Array.Fill(result, iHateAI_GetSingleTactic(rightClick));
            return result;
        }
        Array.Fill(result, FranSkill.None);
        for (int i = 0; i < Math.Min(AvailableTacticSlots, MaximumTacticSlots); i++)
            result[i] = iHateAI_GetEquippedTactic(i);
        return result;
    }

    internal FranSkill iHateAI_GetRawTactic(int slot) => slot >= 0 && slot < MaximumTacticSlots
        ? equippedTactics[slot]
        : FranSkill.None;

    public bool iHateAI_TryEquipTactic(FranSkill skill)
    {
        if (!FranSkillInfo.iHateAI_IsRealSkill(skill) || !FranSkillInfo.iHateAI_IsUnlocked(skill))
            return false;
        int slotCount = Math.Min(AvailableTacticSlots, MaximumTacticSlots);
        for (int i = 0; i < slotCount; i++) {
            if (FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[i]))
                continue;
            equippedTactics[i] = skill;
            iHateAI_AnnounceTacticChange(skill, equipped: true);
            return true;
        }

        FranSkill removed = equippedTactics[0];
        for (int i = 1; i < slotCount; i++)
            equippedTactics[i - 1] = equippedTactics[i];
        equippedTactics[slotCount - 1] = skill;
        if (removed == FranSkill.ThorsHammer && iHateAI_GetSkillStacks(FranSkill.ThorsHammer) == 0)
            HammerComboRounds = 0;
        iHateAI_AnnounceTacticChange(skill, equipped: true);
        return true;
    }

    public bool iHateAI_TryUnequipTactic(int slot)
    {
        if (slot < 0 || slot >= Math.Min(AvailableTacticSlots, MaximumTacticSlots) ||
            !FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[slot]))
            return false;
        FranSkill removed = equippedTactics[slot];
        for (int i = slot; i < MaximumTacticSlots - 1; i++)
            equippedTactics[i] = equippedTactics[i + 1];
        equippedTactics[^1] = FranSkill.None;
        if (removed == FranSkill.ThorsHammer && iHateAI_GetSkillStacks(FranSkill.ThorsHammer) == 0)
            HammerComboRounds = 0;
        iHateAI_AnnounceTacticChange(removed, equipped: false);
        return true;
    }

    // Kept for old callers and old saves: selecting now means starting a one-tactic loadout.
    public void iHateAI_SelectSkill(FranSkill skill)
    {
        if (!UsesStackedTactics)
        {
            iHateAI_TrySetSingleTactic(skill, false);
            return;
        }
        iHateAI_ClearTacticArray();
        if (FranSkillInfo.iHateAI_IsRealSkill(skill) && FranSkillInfo.iHateAI_IsUnlocked(skill))
            equippedTactics[0] = skill;
        iHateAI_AnnounceTacticChange(skill, FranSkillInfo.iHateAI_IsRealSkill(skill));
    }

    private void iHateAI_AnnounceTacticChange(FranSkill skill, bool equipped)
    {
        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.2f, Volume = 0.65f }, Player.Center);
        if (Main.myPlayer != Player.whoAmI)
            return;
        Color se = FranSkillInfo.iHateAI_IsRealSkill(skill) ? FranSkillInfo.iHateAI_Color(skill) : new Color(190, 205, 215);
        string text = FranSkillInfo.iHateAI_IsRealSkill(skill)
            ? Language.GetTextValue(equipped ? "Mods.Fran.UI.TacticEquipped" : "Mods.Fran.UI.TacticUnequipped",
                FranSkillInfo.iHateAI_Name(skill), iHateAI_GetSkillStacks(skill))
            : Language.GetTextValue("Mods.Fran.UI.PureSwordsmanship");
        CombatText.NewText(Player.Hitbox, se, text);
    }

    private void iHateAI_ClearTacticArray() => Array.Fill(equippedTactics, FranSkill.None);

    private bool iHateAI_TacticLoadoutEquals(FranSkill[] other) {
        if (other is null || other.Length < MaximumTacticSlots)
            return false;
        for (int i = 0; i < MaximumTacticSlots; i++)
            if (equippedTactics[i] != other[i])
                return false;
        return true;
    }

    private void iHateAI_RemoveLockedTactics() {
        bool removedHammer = false;
        for (int i = 0; i < MaximumTacticSlots; i++) {
            FranSkill skill = equippedTactics[i];
            if (!FranSkillInfo.iHateAI_IsRealSkill(skill) || FranSkillInfo.iHateAI_IsUnlocked(skill))
                continue;
            removedHammer |= skill == FranSkill.ThorsHammer;
            equippedTactics[i] = FranSkill.None;
        }
        iHateAI_CompactTactics();
        if (removedHammer && iHateAI_GetSkillStacks(FranSkill.ThorsHammer) == 0)
            HammerComboRounds = 0;
    }

    private void iHateAI_CompactTactics() {
        int write = 0;
        for (int read = 0; read < MaximumTacticSlots; read++) {
            if (!FranSkillInfo.iHateAI_IsRealSkill(equippedTactics[read]))
                continue;
            equippedTactics[write++] = equippedTactics[read];
        }
        while (write < MaximumTacticSlots)
            equippedTactics[write++] = FranSkill.None;
    }

    public bool iHateAI_IsImprintReady(FranSkill skill) => FranSkillInfo.iHateAI_IsRealSkill(skill) &&
        SkillCooldowns[(int)skill] <= 0;

    public void iHateAI_StartImprintCooldown(FranSkill skill, int ticks = -1)
    {
        if (!FranSkillInfo.iHateAI_IsRealSkill(skill))
            return;
        int cooldown = ticks >= 0 ? ticks : FranSkillInfo.iHateAI_Cooldown(skill);
        SkillCooldowns[(int)skill] = Math.Max(SkillCooldowns[(int)skill], cooldown);
        SkillCooldownMaximums[(int)skill] = Math.Max(SkillCooldownMaximums[(int)skill], cooldown);
    }

    public bool iHateAI_AdvanceHammerRound(int tacticLayers)
    {
        tacticLayers = Math.Clamp(tacticLayers, 1, MaximumTacticSlots);
        bool fullHammerLoadout = iHateAI_IsFullAttackStack(tacticLayers);
        int requiredRounds = fullHammerLoadout ? 1 : FranBalance.iHateAI_GetInt(
            nameof(FranBalance.ThorsHammerRequiredComboRounds), FranBalance.ThorsHammerRequiredComboRounds);
        HammerComboRounds++;
        if (HammerComboRounds < Math.Max(1, requiredRounds))
            return false;
        HammerComboRounds = 0;
        return true;
    }

    public bool iHateAI_ApplyResonanceHealing(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0 ||
            Player.statLife >= Player.statLifeMax2)
            return false;
        int healed = Math.Min(amount, Player.statLifeMax2 - Player.statLife);
        Player.statLife += healed;
        Player.HealEffect(healed, true);
        return true;
    }

    private float discResonanceHealingRemainder;

    public bool iHateAI_ApplyDiscResonanceHealing(int amount)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || amount <= 0 ||
            Player.statLife >= Player.statLifeMax2)
            return false;
        float scaled = amount * 0.8f + discResonanceHealingRemainder;
        int healing = (int)(scaled + 0.0001f);
        discResonanceHealingRemainder = scaled - healing;
        return iHateAI_ApplyResonanceHealing(healing);
    }

    public void iHateAI_ShakeScreen(Vector2 source, float power, float maxDistance = 1400f)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || power <= 0f)
            return;

        float falloff = 1f - MathHelper.Clamp(Vector2.Distance(Player.Center, source) / maxDistance, 0f, 1f);
        screenShakePower = Math.Max(screenShakePower, power * falloff);
    }

    internal void iHateAI_LockUltimateCamera(Vector2 focus)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer ||
            !float.IsFinite(focus.X) || !float.IsFinite(focus.Y))
            return;

        ultimateCameraFocus = focus;
        // The controller refreshes this every update.  Two ticks cover normal network jitter
        // without letting a stale lock survive after the ultimate ends.
        ultimateCameraLockTime = 2;
    }

    internal void iHateAI_ClearUltimateCamera()
    {
        if (Player.whoAmI == Main.myPlayer)
            ultimateCameraLockTime = 0;
    }

    private void iHateAI_UpdateTimers()
    {
        if (DashCooldown > 0)
            DashCooldown--;
        if (ComboReset > 0)
        {
            bool pauseForCatStep = DashTimer > 0 &&
                Player.GetModPlayer<FranEvolutionPlayer>().iHateAI_HasNode(FranEvolutionNode.CatStep);
            if (!pauseForCatStep && --ComboReset == 0)
                ComboIndex = 0;
        }
        if (BlueResonanceTimer > 0)
            BlueResonanceTimer--;
        if (StolenSkillTimer > 0)
            StolenSkillTimer--;
        if (StolenContactDamageTimer > 0 && --StolenContactDamageTimer == 0)
            StolenContactDamage = 0;
        for (int i = 0; i < SkillCooldowns.Length; i++)
            if (SkillCooldowns[i] > 0)
            {
                SkillCooldowns[i]--;
                if (SkillCooldowns[i] == 0)
                    SkillCooldownMaximums[i] = 0;
            }
    }

    private void iHateAI_MaintainSelectedImprint() {
        if (Player.whoAmI != Main.myPlayer || Player.dead || iHateAI_GetSkillStacks(FranSkill.MagicBarrier) <= 0 ||
            !iHateAI_IsImprintReady(FranSkill.MagicBarrier))
            return;
        int barrierType = ModContent.ProjectileType<FranAutoBarrierProjectile>();
        if (Player.ownedProjectileCounts[barrierType] <= 0)
            Projectile.NewProjectile(Player.GetSource_Misc("FranBarrierImprint"), Player.MountedCenter,
                Vector2.Zero, barrierType, Math.Max(1, (int)(Player.GetWeaponDamage(Player.HeldItem) *
                    FranBalance.iHateAI_GetFloat(nameof(FranBalance.MagicBarrierWeaponDamageMultiplier),
                        FranBalance.MagicBarrierWeaponDamageMultiplier))), 3f,
                Player.whoAmI);
    }

    public void iHateAI_OnBarrierBroken()
    {
        iHateAI_StartImprintCooldown(FranSkill.MagicBarrier);
    }

    public void iHateAI_GrantStolenSkill() => StolenSkillTimer = Math.Max(StolenSkillTimer, 6 * 60);

    public void iHateAI_AddStolenContactDamage(int contactDamage)
    {
        if (contactDamage <= 0)
            return;

        int weaponDamage = Math.Max(1, Player.GetWeaponDamage(Player.HeldItem));
        int cap = Math.Max(1, (int)MathF.Floor(weaponDamage * FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.SkillTakerStolenContactDamageWeaponCapRatio),
            FranBalance.SkillTakerStolenContactDamageWeaponCapRatio)));
        StolenContactDamage = Math.Min(cap, StolenContactDamage + contactDamage);
        StolenContactDamageTimer = Math.Max(1, FranBalance.iHateAI_GetInt(
            nameof(FranBalance.SkillTakerStolenContactDamageDurationFrames),
            FranBalance.SkillTakerStolenContactDamageDurationFrames));
    }

    public int iHateAI_GetStolenContactDamage(int weaponDamage)
    {
        if (StolenContactDamageTimer <= 0)
            return 0;

        int cap = Math.Max(1, (int)MathF.Floor(Math.Max(1, weaponDamage) * FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.SkillTakerStolenContactDamageWeaponCapRatio),
            FranBalance.SkillTakerStolenContactDamageWeaponCapRatio)));
        return Math.Min(StolenContactDamage, cap);
    }

    public bool iHateAI_ConsumeStolenSkillBoost()
    {
        if (StolenSkillTimer <= 0)
            return false;
        StolenSkillTimer = 0;
        return true;
    }

    internal void iHateAI_UpdatePotentialClock()
    {
        if (!FranMode || Player.dead || !UltimateUnlocked)
        {
            if (PotentialTicks > 0)
                Player.GetModPlayer<FranStarPlayer>().iHateAI_OnPotentialEnded(false);
            PotentialTicks = 0;
        }
        else if (PotentialTicks > 0)
        {
            PotentialTicks--;
            if (PotentialTicks == 0)
                Player.GetModPlayer<FranStarPlayer>().iHateAI_OnPotentialEnded(true);
            if (!Main.dedServ && Empowered)
                FlightEffects.iHateAI_Aura(Player, PotentialTicks);
        }
        if (!UltimateUnlocked)
        {
            UltimateChargeTicks = 0;
            ultimateChargeSyncTimer = 0;
            ultimateReadyAnnounced = false;
        }
    }

    internal void iHateAI_UpdateUltimateCharge()
    {
        if (!UltimateUnlocked || Main.netMode == NetmodeID.MultiplayerClient || UltimateActive || UltimateReady)
            return;
        // 觉醒中与余韵期间不充能（设计 §4.3）。
        if (PotentialActive && FranStarWorld.iHateAI_Has(FranStarId.Awakening) || Player.HasBuff(ModContent.BuffType<FranAfterglowDebuff>()))
            return;

        FranEvolutionPlayer evolution = Player.GetModPlayer<FranEvolutionPlayer>();
        int pulseInterval = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionUltimateChargePulseInterval),
            FranBalance.EvolutionUltimateChargePulseInterval));
        int chargeGain = SelectedUltimate != FranUltimateKind.Vigil && evolution.AcceleratedUltimateCharge && Main.GameUpdateCount % (ulong)pulseInterval == 0
            ? Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionUltimateChargePulseAmount),
                FranBalance.EvolutionUltimateChargePulseAmount))
            : 1;
        UltimateChargeTicks += chargeGain;
        if (UltimateChargeTicks >= SelectedUltimateChargeDuration)
        {
            UltimateChargeTicks = SelectedUltimateChargeDuration;
            iHateAI_AnnounceUltimateReady();
            if (Main.netMode == NetmodeID.Server)
                FranModMain.iHateAI_SendUltimateCharge(Player.whoAmI, UltimateChargeTicks);
            return;
        }

        if (Main.netMode == NetmodeID.Server && ++ultimateChargeSyncTimer >= 60)
        {
            ultimateChargeSyncTimer = 0;
            FranModMain.iHateAI_SendUltimateCharge(Player.whoAmI, UltimateChargeTicks);
        }
    }

    private void iHateAI_UpdateInputs()
    {
        if (Player.whoAmI != Main.myPlayer || Main.playerInventory || Player.mouseInterface || FranStarMapUISystem.Blocking)
            return;

        if (FranModMain.UltimateKey.JustPressed && HoldingShiFu && UltimateReady && !UltimateActive)
        {
            Vector2 focusPoint = Main.MouseWorld;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                FranModMain.iHateAI_SendUltimateRequest(focusPoint);
            else
                iHateAI_TryStartUltimate(focusPoint);
            return;
        }

        bool canDash = iHateAI_CanStartFranDash();
        bool dashKeyBound = iHateAI_IsDashKeyBound();
        if (dashKeyBound)
        {
            if (canDash && FranModMain.DashKey.JustPressed)
                iHateAI_StartDash(iHateAI_ResolveManualDashDirection());

            // Once a manual dash key is assigned, vanilla
            // left/right double taps are not a secondary trigger.
            return;
        }

        if (!canDash)
            return;

        if (Player.controlLeft && Player.releaseLeft && Player.doubleTapCardinalTimer[3] < 15)
            iHateAI_StartDash(-Vector2.UnitX);
        else if (Player.controlRight && Player.releaseRight && Player.doubleTapCardinalTimer[2] < 15)
            iHateAI_StartDash(Vector2.UnitX);
    }

    private static bool iHateAI_IsDashKeyBound() {
        if (Main.dedServ || FranModMain.DashKey is null)
            return false;

        try
        {
            foreach (string key in FranModMain.DashKey.GetAssignedKeys()) {
                if (!string.IsNullOrWhiteSpace(key) && !key.Equals("None", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch
        {
            // Input profiles can be rebuilt while the controls menu is applying changes.
            // Falling back to the double-tap route is safe for that one frame.
        }
        return false;
    }

    private bool iHateAI_CanStartFranDash() =>
        FranStarWorld.iHateAI_Has(FranStarId.Dash) && !BlockingUltimateActive && !HasExternalDash && DashCooldown <= 0 && !Player.mount.Active && !Player.pulley &&
        Player.grappling[0] == -1 && !Player.tongued;

    private Vector2 iHateAI_ResolveManualDashDirection()
    {
        FranEvolutionPlayer evolution = Player.GetModPlayer<FranEvolutionPlayer>();
        if (evolution.iHateAI_HasNode(FranEvolutionNode.AerialHunt))
        {
            Vector2 input = new((Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f),
                (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f));
            Vector2 yao = input.LengthSquared() > 0.01f
                ? input
                : Main.MouseWorld - Player.Center;
            if (yao.LengthSquared() > 0.01f)
            {
                float snappedAngle = MathF.Round(yao.ToRotation() / MathHelper.PiOver4) * MathHelper.PiOver4;
                return snappedAngle.ToRotationVector2();
            }
        }

        // Original horizontal priority: held direction, current momentum, then facing direction.
        if (Player.controlRight && !Player.controlLeft)
            return Vector2.UnitX;
        if (Player.controlLeft && !Player.controlRight)
            return -Vector2.UnitX;
        if (Math.Abs(Player.velocity.X) > 0.01f)
            return Vector2.UnitX * Math.Sign(Player.velocity.X);
        return Vector2.UnitX * (Player.direction == 0 ? 1 : Player.direction);
    }

    private void iHateAI_StartDash(Vector2 direction)
    {
        direction = direction.SafeNormalize(Vector2.UnitX * (Player.direction == 0 ? 1 : Player.direction));
        FranEvolutionPlayer evolution = Player.GetModPlayer<FranEvolutionPlayer>();
        float dashSpeed = FranBalance.iHateAI_GetFloat(nameof(FranBalance.DashBaseSpeed), FranBalance.DashBaseSpeed) *
            evolution.DashSpeedMultiplier * FranBalance.iHateAI_GetDashProgressionSpeedMultiplier();
        // 双子魔眼强化：冲刺动能 ×1.3（距离同比变长），并改为贯穿式冲撞。
        bool piercing = FranStarWorld.iHateAI_Upgraded(FranStarId.Dash);
        if (piercing) dashSpeed *= 1.3f;
        DashTimer = DashDuration;
        DashCooldown = Empowered ? (int)MathF.Round(evolution.DashCooldownTicks * 0.6f) : evolution.DashCooldownTicks;
        DashVelocity = direction * dashSpeed;
        // Horizontal Black Tiger dashes preserve jump/fall momentum. Omnidirectional
        // dashes keep their authored vertical impulse.
        Player.velocity = Math.Abs(direction.Y) <= 0.05f
            ? new Vector2(DashVelocity.X, Player.velocity.Y)
            : DashVelocity;
        // Cancel a fallback framework dash that may have reacted to the same double tap earlier
        // in the update order. Equipped external dashes never reach StartDash in the first place.
        Player.dashDelay = 0;
        if (Math.Abs(direction.X) > 0.05f)
            Player.ChangeDir(Math.Sign(direction.X));
        dashStartedThisTick = true;
        dashHitNpcs.Clear();
        Player.fullRotation = 0f;
        FranModMain.iHateAI_SendCombatState(Player.whoAmI, DashTimer, DashVelocity);
        // 克眼阶段（撞击弹开）只在撞上时给短暂无敌；双子强化后整段冲刺免疫碰撞伤害（参考灾厄神圣/阿斯加德之盾的 ShieldSlam）。
        if (piercing)
            Player.GiveImmuneTimeForCollisionAttack(DashDuration + 2 + evolution.DashImmunityBonus);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.18f, Volume = 0.65f }, Player.Center);
        if (Empowered) iHateAI_ShakeScreen(Player.Center, 1.2f);
        if (Player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(Player.GetSource_Misc("FranDashVisual"), Player.Center, DashVelocity,
                ModContent.ProjectileType<FranStarDashFx>(), 0, 0f, Player.whoAmI, piercing ? 1f : 0f);
        }
    }

    private void iHateAI_UpdateDash()
    {
        if (DashTimer <= 0)
            return;

        bool justStarted = dashStartedThisTick;
        dashStartedThisTick = false;

        bool collisionChangedVelocity = false;
        if (!justStarted && Player.velocity.LengthSquared() < 1.25f * 1.25f)
        {
            DashTimer = 0;
            collisionChangedVelocity = true;
        }

        Lighting.AddLight(Player.Center, 0.10f, 0.04f, 0.16f);
        if (!Main.dedServ && Main.GameUpdateCount % 2 == 0)
        {
            Vector2 dashMotion = Player.velocity;
            Dust dust = Dust.NewDustPerfect(Player.Center - dashMotion * 0.45f, DustID.Shadowflame,
                -dashMotion * 0.12f + Main.rand.NextVector2Circular(1.2f, 1.2f), 110,
                new Color(154, 94, 218), 1.20f);
            dust.noGravity = true;
        }

        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            Rectangle hitArea = Player.Hitbox;
            hitArea.Offset((int)(Player.velocity.X * 0.5f), (int)(Player.velocity.Y * 0.5f));
            hitArea.Inflate(6, 6);
            foreach (NPC npc in Main.ActiveNPCs) {
                if (!npc.CanBeChasedBy() || dashHitNpcs.Contains(npc.whoAmI) || !hitArea.Intersects(npc.Hitbox) ||
                    (!npc.noTileCollide && !Collision.CanHit(Player.position, Player.width, Player.height,
                        npc.position, npc.width, npc.height)))
                    continue;
                dashHitNpcs.Add(npc.whoAmI);
                FranEvolutionPlayer evolution = Player.GetModPlayer<FranEvolutionPlayer>();
                bool piercing = FranStarWorld.iHateAI_Upgraded(FranStarId.Dash);
                Vector2 dashDir = (DashVelocity == Vector2.Zero ? Player.velocity : DashVelocity).SafeNormalize(Vector2.UnitX * Player.direction);
                // 克眼：单次高额撞击伤害后弹开（类似克苏鲁之盾）；双子：每个敌人一次碰撞伤害，直接穿过。
                int shang = Math.Max(1, (int)(FranBalance.iHateAI_GetDashDamage() *
                    evolution.DashImpactDamageMultiplier * (piercing ? 1.25f : 1.8f)));
                FranBurst.iHateAI_Spawn(Player.GetSource_Misc("FranDash"), npc.Center, Player.whoAmI,
                    FranBurstStyle.DashImpact, 1f, shang, 6f, dashDir.ToRotation());
                Player.GetModPlayer<FranEvolutionPlayer>().iHateAI_ApplyDashHit(npc);
                Projectile.NewProjectile(Player.GetSource_Misc("FranDashImpact"), npc.Hitbox.ClosestPointInRect(Player.Center), Vector2.Zero,
                    ModContent.ProjectileType<FranStarDashImpact>(), 0, 0f, Player.whoAmI, piercing ? 1f : 0f, dashDir.ToRotation());
                iHateAI_ShakeScreen(npc.Center, piercing ? 2.4f : 4f);
                if (!piercing)
                {
                    Player.GiveImmuneTimeForCollisionAttack(12);
                    Player.velocity = new Vector2(-dashDir.X * 9f, Math.Min(-dashDir.Y * 6f, -4f));
                    SoundEngine.PlaySound(SoundID.Item70 with { Volume = .6f, Pitch = .2f }, npc.Center);
                    iHateAI_EndDash(sync: true);
                    break;
                }
            }
        }

        if (!justStarted && DashTimer > 0)
            DashTimer--;

        if (DashTimer <= 0)
            iHateAI_EndDash(sync: Player.whoAmI == Main.myPlayer);
        else {
            // The Black Heavenly Tiger dash is a direct body-check, not a somersault. Holding the
            // rotation at zero also prevents another visual system from leaving a partial roll behind.
            Player.fullRotation = 0f;
            if (collisionChangedVelocity && Player.whoAmI == Main.myPlayer)
                FranModMain.iHateAI_SendCombatState(Player.whoAmI, DashTimer, DashVelocity);
        }
    }

    private void iHateAI_UpdateTelekineticFlightVisual()
    {
        // Zero vertical speed is not proof of landing: horizontal flight and down-hover can both
        // hold Y at zero. Vanilla restores wingTime only after actual ground contact, so require
        // both a stationary vertical axis and a fully restored timer before ending the flight VFX.
        bool landed = Math.Abs(Player.velocity.Y) <= 0.01f && Player.wingTime >= Player.wingTimeMax;
        if (!TelekineticFlightEnabled || Player.mount.Active || landed)
            telekineticFlightSession = false;
        else if (Player.controlJump && Player.wingTime > 0f)
            telekineticFlightSession = true;

        TelekineticFlightVisualActive = TelekineticFlightEnabled && telekineticFlightSession;
        if (!TelekineticFlightVisualActive || Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        int visualType = ModContent.ProjectileType<FranTelekineticFlightVisual>();
        if (Player.ownedProjectileCounts[visualType] <= 0)
            Projectile.NewProjectile(Player.GetSource_Misc("FranTelekineticFlight"), Player.Center,
                Vector2.Zero, visualType, 0, 0f, Player.whoAmI);
    }

    private void iHateAI_EndDash(bool sync)
    {
        DashTimer = 0;
        DashVelocity = Vector2.Zero;
        dashStartedThisTick = false;
        dashHitNpcs.Clear();
        Player.fullRotation = 0f;
        if (sync)
            FranModMain.iHateAI_SendCombatState(Player.whoAmI, 0, Vector2.Zero);
    }

    // Keep the retired item registered just long enough to remove it safely from existing character saves.
    // Removing its type outright would turn already-owned copies into Terraria's visible Unloaded Item placeholder.
    private void iHateAI_RemoveRetiredShiFuExcavationTools()
    {
        int toolType = ModContent.ItemType<ShiFuExcavationTool>();
        int guideType = ModContent.ItemType<StrategyGuideBook>();
        iHateAI_RemoveFromStorage(Player.inventory, toolType);
        iHateAI_RemoveFromStorage(Player.inventory, guideType);
        iHateAI_RemoveFromStorage(Player.bank.item, toolType);
        iHateAI_RemoveFromStorage(Player.bank.item, guideType);
        iHateAI_RemoveFromStorage(Player.bank2.item, toolType);
        iHateAI_RemoveFromStorage(Player.bank2.item, guideType);
        iHateAI_RemoveFromStorage(Player.bank3.item, toolType);
        iHateAI_RemoveFromStorage(Player.bank3.item, guideType);
        iHateAI_RemoveFromStorage(Player.bank4.item, toolType);
        iHateAI_RemoveFromStorage(Player.bank4.item, guideType);

        if (Player.trashItem.type is var trashType && (trashType == toolType || trashType == guideType))
            Player.trashItem.TurnToAir();
        if (Player.whoAmI == Main.myPlayer && Main.mouseItem.type is var mouseType &&
            (mouseType == toolType || mouseType == guideType))
            Main.mouseItem.TurnToAir();
    }

    private static void iHateAI_RemoveFromStorage(Item[] storage, int retiredType) {
        foreach (Item item in storage)
            if (item.type == retiredType)
                item.TurnToAir();
    }

    private void iHateAI_EnsureFloatingShiFu()
    {
        if (!ModContent.GetInstance<FranClientConfig>().AlwaysFloatShiFu)
            return;

        int flightVisualType = ModContent.ProjectileType<FranTelekineticFlightVisual>();
        if (!HasShiFu || Player.dead || TelekineticFlightVisualActive ||
            Player.ownedProjectileCounts[flightVisualType] > 0)
            return;

        if (Player.HeldItem.type == ModContent.ItemType<ShiFu>())
            return;

        int lei = ModContent.ProjectileType<FloatingShiFuVisual>();
        if (Player.ownedProjectileCounts[lei] == 0 && Player.whoAmI == Main.myPlayer)
            Projectile.NewProjectile(Player.GetSource_Misc("FloatingShiFu"), Player.Center, Vector2.Zero, lei, 0, 0f, Player.whoAmI);
    }

    private static Color iHateAI_LitColor(Color baseColor, Color environmentLight) =>
        new(baseColor.ToVector3() * environmentLight.ToVector3());

    private void iHateAI_ShowIntroduction()
    {
        if (introShown || Player.whoAmI != Main.myPlayer)
            return;
        introShown = true;
        Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroTitle"), new Color(145, 225, 255));
        Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroCombat"), Color.White);
        Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroSkills"), new Color(185, 215, 255));
        if (FranEvolutionInfo.SystemEnabled)
            Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroEvolution"), new Color(205, 178, 245));
        Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroDash"), new Color(185, 215, 255));
        Main.NewText(Language.GetTextValue("Mods.Fran.Notices.IntroPotential", ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.UltimateKey)), new Color(225, 235, 255));
    }

    internal bool iHateAI_TryStartUltimate(Vector2 requestedFocus)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !FranMode || !UltimateReady ||
            Player.dead || Player.CCed || Player.noItems || !HoldingShiFu || UltimateActive || PotentialActive ||
            Player.HasBuff(ModContent.BuffType<FranAfterglowDebuff>()))
            return false;

        UltimateChargeTicks = ultimateChargeSyncTimer = 0;
        ultimateReadyAnnounced = false;
        iHateAI_SetPotential(FranStarPlayer.PotentialLength);
        if (Main.netMode == NetmodeID.Server)
            FranModMain.iHateAI_SendUltimateCharge(Player.whoAmI, 0);
        return true;
    }

    internal int iHateAI_GetUltimateStrikeDamage()
    {
        // 黑天虎仍以师父为伤害来源；切到其他物品不会借用其他武器的面板。
        int shiFuType = ModContent.ItemType<ShiFu>();
        Item shiFu = Player.HeldItem.type == shiFuType ? Player.HeldItem : null;
        if (shiFu is null)
            for (int i = 0; i < Player.inventory.Length; i++)
                if (Player.inventory[i].type == shiFuType)
                {
                    shiFu = Player.inventory[i];
                    break;
                }
        int shiFuDamage = shiFu is null
            ? Math.Max(1, (int)Player.GetDamage(DamageClass.Melee).ApplyTo(FranBalance.iHateAI_GetBaseDamage(Player)))
            : Math.Max(1, Player.GetWeaponDamage(shiFu));
        return Math.Max(1, (int)(shiFuDamage *
            FranBalance.iHateAI_GetFloat(nameof(FranBalance.UltimateStrikeDamageMultiplier),
                FranBalance.UltimateStrikeDamageMultiplier)));
    }

    private void iHateAI_AnnounceUltimateReady() {
        if (!UltimateUnlocked || ultimateReadyAnnounced)
            return;
        ultimateReadyAnnounced = true;
        if (!Main.dedServ)
            SoundEngine.PlaySound(FranCombatSounds.大招蓄势完成, Player.Center);

    }

    public void iHateAI_SetUltimateGaugeAnchor(Vector2 normalizedAnchor) =>
        UltimateGaugeAnchor = new Vector2(MathHelper.Clamp(normalizedAnchor.X, 0f, 1f),
            MathHelper.Clamp(normalizedAnchor.Y, 0f, 1f));
}
