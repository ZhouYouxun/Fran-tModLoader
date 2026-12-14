using System;
using System.Collections.Generic;
using System.Linq;
using FranMod.Content.Players;
using FranMod.Content.Projectiles;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FranMod.Content.Systems;

public sealed class FranEvolutionBossSystem : ModSystem
{
    private const string WorldBossClaimsSaveKey = "FranEvolutionWorldBossesV1";

    private sealed class AnalysisProgress
    {
        public int ExpectedCombo;
        public int LastSwingIdentity = int.MinValue;
        public ulong WindowUntil;
        public ulong AnalyzedUntil;
    }

    private sealed class EncounterState
    {
        public readonly HashSet<int> Participants = new();
        public readonly Dictionary<int, AnalysisProgress> AnalysisByPlayer = new();
        public ulong LastSeenTick;
        public Vector2 LastPosition;
        public bool CompletionQueuedAsNew;
    }

    private static readonly Dictionary<string, EncounterState> Encounters = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Vector2> PendingAwards = new(StringComparer.Ordinal);
    private static readonly HashSet<string> StoredModBosses = new(StringComparer.Ordinal);
    private static readonly HashSet<string> CurrentWorldBosses = new(StringComparer.Ordinal);

    public static int CurrentWorldEarnedPoints => iHateAI_CalculateEarnedPoints(CurrentWorldBosses);

    public override void OnWorldLoad()
    {
        Encounters.Clear();
        PendingAwards.Clear();
        StoredModBosses.Clear();
        CurrentWorldBosses.Clear();
        iHateAI_RefreshCurrentWorldProgress();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (StoredModBosses.Count > 0)
            tag[WorldBossClaimsSaveKey] = StoredModBosses.OrderBy(key => key, StringComparer.Ordinal).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        StoredModBosses.Clear();
        if (tag.ContainsKey(WorldBossClaimsSaveKey))
        {
            foreach (string key in tag.GetList<string>(WorldBossClaimsSaveKey)) {
                if (StoredModBosses.Count >= FranEvolutionInfo.MaximumClaimedBosses)
                    break;
                if (iHateAI_IsValidBossKey(key) && !iHateAI_IsVanillaProgressKey(key))
                    StoredModBosses.Add(key);
            }
        }
        iHateAI_RefreshCurrentWorldProgress();
    }

    public override void OnWorldUnload()
    {
        Encounters.Clear();
        PendingAwards.Clear();
        StoredModBosses.Clear();
        CurrentWorldBosses.Clear();
    }

    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        ulong now = Main.GameUpdateCount;
        if (now % 30 == 0 && iHateAI_RefreshCurrentWorldProgress())
            iHateAI_SynchronizePlayersWithWorldProgress();

        if (now % 30 == 0)
            iHateAI_RecordNearbyParticipants(now);

        if (PendingAwards.Count > 0)
        {
            foreach ((string key, Vector2 deathPosition) in PendingAwards.ToArray())
            {
                if (iHateAI_HasActiveEncounterNpc(key))
                    continue;
                iHateAI_AwardEncounter(key, deathPosition);
                PendingAwards.Remove(key);
            }
        }

        if (now % 120 == 0)
        {
            foreach (string key in Encounters.Where(pair => now - pair.Value.LastSeenTick > 600 &&
                         !PendingAwards.ContainsKey(pair.Key) && !iHateAI_HasActiveEncounterNpc(pair.Key))
                     .Select(pair => pair.Key).ToArray())
                Encounters.Remove(key);
        }
    }

    internal static void iHateAI_MarkParticipant(NPC npc, int playerIndex)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.player.IndexInRange(playerIndex) ||
            !Main.player[playerIndex].active || !iHateAI_TryGetBossKey(npc, out string key))
            return;

        EncounterState state = iHateAI_GetOrCreate(key);
        state.Participants.Add(playerIndex);
        state.LastSeenTick = Main.GameUpdateCount;
        state.LastPosition = npc.Center;
    }

    internal static void iHateAI_QueueBossCompletion(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !iHateAI_IsCompletionNpc(npc) ||
            !iHateAI_TryGetBossKey(npc, out string key))
            return;

        EncounterState state = iHateAI_GetOrCreate(key);
        state.LastSeenTick = Main.GameUpdateCount;
        state.LastPosition = npc.Center;
        state.CompletionQueuedAsNew |= !CurrentWorldBosses.Contains(key);
        PendingAwards[key] = npc.Center;
    }

    public static void iHateAI_RegisterAnalysisHit(NPC npc, Player player, int combo, int swingIdentity)
    {
        if (npc is null || player is null || !player.active || combo is < 0 or > 3 ||
            !player.GetModPlayer<FranEvolutionPlayer>().iHateAI_HasNode(FranEvolutionNode.MagicStoneAnalysis) ||
            !iHateAI_TryGetBossKey(npc, out string key))
            return;

        EncounterState state = iHateAI_GetOrCreate(key);
        if (!state.AnalysisByPlayer.TryGetValue(player.whoAmI, out AnalysisProgress progress))
        {
            progress = new AnalysisProgress();
            state.AnalysisByPlayer[player.whoAmI] = progress;
        }

        // One wide sword swing may touch several worm segments or both members of a grouped boss.
        // Treat that as one combo stage instead of letting duplicate OnHit callbacks break the sequence.
        if (progress.LastSwingIdentity == swingIdentity)
            return;
        progress.LastSwingIdentity = swingIdentity;

        ulong now = Main.GameUpdateCount;
        if (combo == 0)
        {
            progress.ExpectedCombo = 1;
            progress.WindowUntil = now + 6 * 60;
            return;
        }

        if (progress.WindowUntil < now || combo != progress.ExpectedCombo)
        {
            progress.ExpectedCombo = 0;
            progress.WindowUntil = 0;
            return;
        }

        if (combo == 3)
        {
            progress.ExpectedCombo = 0;
            progress.WindowUntil = 0;
            progress.AnalyzedUntil = now + 8 * 60;
        }
        else
            progress.ExpectedCombo = combo + 1;
    }

    public static bool iHateAI_IsAnalyzedFor(NPC npc, int playerIndex)
    {
        if (!iHateAI_TryGetBossKey(npc, out string key) || !Encounters.TryGetValue(key, out EncounterState state) ||
            !state.AnalysisByPlayer.TryGetValue(playerIndex, out AnalysisProgress progress))
            return false;
        return progress.AnalyzedUntil >= Main.GameUpdateCount;
    }

    public static bool iHateAI_IsValidBossKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > FranEvolutionInfo.MaximumBossKeyLength)
            return false;
        foreach (char character in key)
            if (character > 127 || !char.IsLetterOrDigit(character) &&
                character is not '/' and not '_' and not '-' and not '.')
                return false;
        return key.Contains('/');
    }

    public static int iHateAI_GetPointReward(string key) => key switch
    {
        "Terraria/KingSlime" or "Terraria/EyeOfCthulhu" or "Terraria/WorldEvil" or
            "Terraria/QueenBee" or "Terraria/Deerclops" or "Terraria/Skeletron" => 2,
        "Terraria/WallOfFlesh" or "Terraria/QueenSlime" or "Terraria/Destroyer" or
            "Terraria/Twins" or "Terraria/SkeletronPrime" => 3,
        "Terraria/Plantera" or "Terraria/Golem" or "Terraria/DukeFishron" or
            "Terraria/EmpressOfLight" or "Terraria/LunaticCultist" or "Terraria/Betsy" => 4,
        "Terraria/MoonLord" => 5,
        _ => 3
    };

    public static int iHateAI_CalculateEarnedPoints(IEnumerable<string> bossKeys)
    {
        int points = 0;
        foreach (string key in bossKeys)
            if (iHateAI_IsValidBossKey(key))
                points += iHateAI_GetPointReward(key);
        return Math.Clamp(points, 0, ushort.MaxValue);
    }

    internal static void iHateAI_RefreshPlayerFromCurrentWorld(FranEvolutionPlayer evolution)
    {
        if (evolution is null || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        iHateAI_RefreshCurrentWorldProgress();
        evolution.iHateAI_ApplyWorldProgress(CurrentWorldBosses);
    }

    private static bool iHateAI_RefreshCurrentWorldProgress()
    {
        HashSet<string> refreshed = new(StoredModBosses, StringComparer.Ordinal);
        iHateAI_AddVanillaBossProgress(refreshed);
        if (CurrentWorldBosses.SetEquals(refreshed))
            return false;

        CurrentWorldBosses.Clear();
        CurrentWorldBosses.UnionWith(refreshed);
        return true;
    }

    private static bool iHateAI_TryRegisterWorldBossCompletion(string key)
    {
        if (!iHateAI_IsValidBossKey(key))
            return false;

        bool wasCompleted = CurrentWorldBosses.Contains(key);
        if (!iHateAI_IsVanillaProgressKey(key) && StoredModBosses.Count < FranEvolutionInfo.MaximumClaimedBosses)
            StoredModBosses.Add(key);

        bool gai = iHateAI_RefreshCurrentWorldProgress();
        if (gai)
            iHateAI_SynchronizePlayersWithWorldProgress();
        return !wasCompleted && CurrentWorldBosses.Contains(key);
    }

    private static void iHateAI_SynchronizePlayersWithWorldProgress() {
        foreach (Player player in Main.ActivePlayers) {
            FranEvolutionPlayer evolution = player.GetModPlayer<FranEvolutionPlayer>();
            if (!evolution.iHateAI_ApplyWorldProgress(CurrentWorldBosses) || Main.netMode != NetmodeID.Server)
                continue;
            FranModMain.iHateAI_BroadcastEvolutionState(player);
        }
    }

    private static void iHateAI_AddVanillaBossProgress(HashSet<string> bosses)
    {
        iHateAI_AddIfDowned(bosses, "Terraria/KingSlime", NPC.downedSlimeKing);
        iHateAI_AddIfDowned(bosses, "Terraria/EyeOfCthulhu", NPC.downedBoss1);
        iHateAI_AddIfDowned(bosses, "Terraria/WorldEvil", NPC.downedBoss2);
        iHateAI_AddIfDowned(bosses, "Terraria/QueenBee", NPC.downedQueenBee);
        iHateAI_AddIfDowned(bosses, "Terraria/Deerclops", NPC.downedDeerclops);
        iHateAI_AddIfDowned(bosses, "Terraria/Skeletron", NPC.downedBoss3);
        iHateAI_AddIfDowned(bosses, "Terraria/WallOfFlesh", Main.hardMode);
        iHateAI_AddIfDowned(bosses, "Terraria/QueenSlime", NPC.downedQueenSlime);
        iHateAI_AddIfDowned(bosses, "Terraria/Destroyer", NPC.downedMechBoss1);
        iHateAI_AddIfDowned(bosses, "Terraria/Twins", NPC.downedMechBoss2);
        iHateAI_AddIfDowned(bosses, "Terraria/SkeletronPrime", NPC.downedMechBoss3);
        iHateAI_AddIfDowned(bosses, "Terraria/Plantera", NPC.downedPlantBoss);
        iHateAI_AddIfDowned(bosses, "Terraria/Golem", NPC.downedGolemBoss);
        iHateAI_AddIfDowned(bosses, "Terraria/DukeFishron", NPC.downedFishron);
        iHateAI_AddIfDowned(bosses, "Terraria/EmpressOfLight", NPC.downedEmpressOfLight);
        iHateAI_AddIfDowned(bosses, "Terraria/LunaticCultist", NPC.downedAncientCultist);
        iHateAI_AddIfDowned(bosses, "Terraria/Betsy", DD2Event.DownedInvasionT3);
        iHateAI_AddIfDowned(bosses, "Terraria/MoonLord", NPC.downedMoonlord);
    }

    private static void iHateAI_AddIfDowned(HashSet<string> bosses, string key, bool downed) {
        if (downed)
            bosses.Add(key);
    }

    private static bool iHateAI_IsVanillaProgressKey(string key) => key.StartsWith("Terraria/", StringComparison.Ordinal);

    internal static bool iHateAI_TryGetBossKey(NPC npc, out string key)
    {
        if (npc.realLife >= 0 && Main.npc.IndexInRange(npc.realLife))
        {
            NPC root = Main.npc[npc.realLife];
            if (root.active && root.ModNPC is not null && root.boss && iHateAI_IsValidBossKey(root.ModNPC.FullName))
            {
                key = root.ModNPC.FullName;
                return true;
            }
        }

        key = npc.type switch
        {
            NPCID.KingSlime => "Terraria/KingSlime",
            NPCID.EyeofCthulhu => "Terraria/EyeOfCthulhu",
            NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail or
                NPCID.BrainofCthulhu or NPCID.Creeper => "Terraria/WorldEvil",
            NPCID.QueenBee => "Terraria/QueenBee",
            NPCID.Deerclops => "Terraria/Deerclops",
            NPCID.SkeletronHead or NPCID.SkeletronHand => "Terraria/Skeletron",
            NPCID.WallofFlesh => "Terraria/WallOfFlesh",
            NPCID.QueenSlimeBoss => "Terraria/QueenSlime",
            NPCID.TheDestroyer or NPCID.TheDestroyerBody or NPCID.TheDestroyerTail or NPCID.Probe =>
                "Terraria/Destroyer",
            NPCID.Retinazer or NPCID.Spazmatism => "Terraria/Twins",
            NPCID.SkeletronPrime or NPCID.PrimeCannon or NPCID.PrimeLaser or NPCID.PrimeSaw or NPCID.PrimeVice =>
                "Terraria/SkeletronPrime",
            NPCID.Plantera or NPCID.PlanterasHook or NPCID.PlanterasTentacle => "Terraria/Plantera",
            NPCID.Golem or NPCID.GolemHead or NPCID.GolemHeadFree or NPCID.GolemFistLeft or NPCID.GolemFistRight =>
                "Terraria/Golem",
            NPCID.DukeFishron => "Terraria/DukeFishron",
            NPCID.HallowBoss => "Terraria/EmpressOfLight",
            NPCID.CultistBoss => "Terraria/LunaticCultist",
            NPCID.MoonLordCore or NPCID.MoonLordHead or NPCID.MoonLordHand or NPCID.MoonLordFreeEye =>
                "Terraria/MoonLord",
            NPCID.DD2Betsy => "Terraria/Betsy",
            _ => null
        };

        if (key is not null)
            return true;
        if (!npc.boss || npc.ModNPC is null)
            return false;
        key = npc.ModNPC.FullName;
        return iHateAI_IsValidBossKey(key);
    }

    private static bool iHateAI_IsCompletionNpc(NPC npc) {
        if (npc.ModNPC is not null)
            return npc.boss;
        return npc.type is NPCID.KingSlime or NPCID.EyeofCthulhu or NPCID.EaterofWorldsHead or
            NPCID.BrainofCthulhu or NPCID.QueenBee or NPCID.Deerclops or NPCID.SkeletronHead or
            NPCID.WallofFlesh or NPCID.QueenSlimeBoss or NPCID.TheDestroyer or NPCID.Retinazer or
            NPCID.Spazmatism or NPCID.SkeletronPrime or NPCID.Plantera or NPCID.Golem or NPCID.DukeFishron or
            NPCID.HallowBoss or NPCID.CultistBoss or NPCID.MoonLordCore or NPCID.DD2Betsy;
    }

    private static EncounterState iHateAI_GetOrCreate(string key) {
        if (!Encounters.TryGetValue(key, out EncounterState state))
        {
            state = new EncounterState();
            Encounters[key] = state;
        }
        return state;
    }

    private static void iHateAI_RecordNearbyParticipants(ulong now) {
        const float participationRadiusSquared = 2400f * 2400f;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!iHateAI_TryGetBossKey(npc, out string key))
                continue;
            EncounterState state = iHateAI_GetOrCreate(key);
            state.LastSeenTick = now;
            state.LastPosition = npc.Center;
            foreach (Player player in Main.ActivePlayers)
                if (!player.dead && Vector2.DistanceSquared(player.Center, npc.Center) <= participationRadiusSquared)
                    state.Participants.Add(player.whoAmI);
        }
    }

    private static bool iHateAI_HasActiveEncounterNpc(string key) {
        foreach (NPC npc in Main.ActiveNPCs)
            if (iHateAI_TryGetBossKey(npc, out string activeKey) && string.Equals(activeKey, key, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static void iHateAI_AwardEncounter(string key, Vector2 deathPosition)
    {
        if (!Encounters.TryGetValue(key, out EncounterState state))
            return;

        bool showFirstCompletionVfx = state.CompletionQueuedAsNew;
        bool newlyCompleted = iHateAI_TryRegisterWorldBossCompletion(key);
        if (!showFirstCompletionVfx && !newlyCompleted)
        {
            Encounters.Remove(key);
            return;
        }

        int pointReward = iHateAI_GetPointReward(key);

        foreach (int playerIndex in state.Participants) {
            if (!Main.player.IndexInRange(playerIndex))
                continue;
            Player ren = Main.player[playerIndex];
            FranPlayer fran = ren.GetModPlayer<FranPlayer>();
            if (!ren.active || (!fran.FranMode && !fran.HasShiFu))
                continue;

            int projectileIndex = Projectile.NewProjectile(new EntitySource_Misc("FranBossMagicStone"),
                deathPosition, Vector2.Zero, ModContent.ProjectileType<FranMagicStoneAbsorptionVfx>(),
                0, 0f, playerIndex, playerIndex, pointReward);
            if (Main.projectile.IndexInRange(projectileIndex))
                Main.projectile[projectileIndex].netUpdate = true;
        }

        Encounters.Remove(key);
    }
}

public sealed class FranEvolutionBossGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private int fullQuickdrawOwner = -1;
    private int fullQuickdrawKillCreditTimer;
    private bool fullQuickdrawCreditFromAttack;

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        FranEvolutionBossSystem.iHateAI_MarkParticipant(npc, player.whoAmI);
        iHateAI_MarkFullQuickdrawKillCredit(player);
    }

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (projectile.ModProjectile is FranEvolutionEchoSlash)
            return;
        if (Main.player.IndexInRange(projectile.owner))
        {
            FranEvolutionBossSystem.iHateAI_MarkParticipant(npc, projectile.owner);
            iHateAI_MarkFullQuickdrawKillCredit(Main.player[projectile.owner], projectile);
        }
    }

    public override void OnHitPlayer(NPC npc, Player target, Player.HurtInfo hurtInfo) =>
        FranEvolutionBossSystem.iHateAI_MarkParticipant(npc, target.whoAmI);

    public override void PostAI(NPC npc)
    {
        if (fullQuickdrawKillCreditTimer > 0)
            fullQuickdrawKillCreditTimer--;
    }

    public override void OnKill(NPC npc)
    {
        FranEvolutionBossSystem.iHateAI_QueueBossCompletion(npc);
        iHateAI_TryApplyFullQuickdrawKillHealing(npc);
    }

    private void iHateAI_MarkFullQuickdrawKillCredit(Player player, Projectile projectile = null)
    {
        if (player is null || !player.active)
            return;

        FranPlayer fran = player.GetModPlayer<FranPlayer>();
        bool isolated = !fran.UsesStackedTactics;
        bool isFullQuickdrawHit = projectile?.ModProjectile switch
        {
            FranQuickdrawDiscHoldout => true,
            FranCompressionAirburst burst => burst.FullLoadoutLifetime,
            FranSpinningDisc disc => disc.iHateAI_HasFullTactic(FranSkill.PressurizedQuickdraw),
            ShiFuSwingRebuild swing => swing.iHateAI_HasFullTactic(FranSkill.PressurizedQuickdraw),
            _ => false
        };
        if (isolated ? !isFullQuickdrawHit : !fran.iHateAI_IsFullTacticLoadout(FranSkill.PressurizedQuickdraw))
        {
            if (isolated)
                fullQuickdrawKillCreditTimer = 0;
            return;
        }

        fullQuickdrawCreditFromAttack = isolated;
        fullQuickdrawOwner = player.whoAmI;
        fullQuickdrawKillCreditTimer = 300;
    }

    private void iHateAI_TryApplyFullQuickdrawKillHealing(NPC npc)
    {
        if (fullQuickdrawKillCreditTimer <= 0 || fullQuickdrawOwner < 0 || npc.boss || npc.friendly ||
            npc.SpawnedFromStatue || NPCID.Sets.CountsAsCritter[npc.type])
            return;
        if (!Main.player.IndexInRange(fullQuickdrawOwner))
            return;

        Player player = Main.player[fullQuickdrawOwner];
        if (!player.active || player.dead)
            return;

        FranPlayer fran = player.GetModPlayer<FranPlayer>();
        if (!fullQuickdrawCreditFromAttack && !fran.iHateAI_IsFullTacticLoadout(FranSkill.PressurizedQuickdraw))
            return;

        int minimum = FranBalance.iHateAI_GetInt(nameof(FranBalance.QuickdrawFullLoadoutKillHealMinimum),
            FranBalance.QuickdrawFullLoadoutKillHealMinimum);
        int maximum = Math.Max(minimum, FranBalance.iHateAI_GetInt(nameof(FranBalance.QuickdrawFullLoadoutKillHealMaximum),
            FranBalance.QuickdrawFullLoadoutKillHealMaximum));
        fran.iHateAI_ApplyResonanceHealing(Main.rand.Next(minimum, maximum + 1));
    }
}
