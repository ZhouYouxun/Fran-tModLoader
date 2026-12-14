using System;
using System.Collections.Generic;
using System.IO;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Companions;

public sealed class FranCompanionSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => FranReleaseContent.CompanionsEnabled;
    internal const byte PacketType = 12;
    internal enum Command : byte { Summon, Dismiss, Tactic }
    private static readonly Dictionary<int, FranCompanion> CompanionCache = new();

    public override void Load()
    {
        On_Projectile.Update += iHateAI_UpdateOwnedProjectile;
        On_Projectile.Kill += iHateAI_KillOwnedProjectile;
        if (!Main.dedServ) On_Main.DrawProj += iHateAI_DrawOwnedProjectile;
    }

    public override void Unload()
    {
        On_Projectile.Update -= iHateAI_UpdateOwnedProjectile;
        On_Projectile.Kill -= iHateAI_KillOwnedProjectile;
        if (!Main.dedServ) On_Main.DrawProj -= iHateAI_DrawOwnedProjectile;
        CompanionCache.Clear();
    }

    public override void OnWorldLoad()
    {
        CompanionCache.Clear();
    }

    public override void OnWorldUnload()
    {
        CompanionCache.Clear();
        FranCompanionUI.iHateAI_Close();
    }

    internal static FranCompanion iHateAI_Find(int id)
    {
        if (id <= 0) return null;
        if (CompanionCache.TryGetValue(id, out FranCompanion cached))
        {
            if (cached.Projectile.active && !cached.Retiring && cached.SummonId == id &&
                ReferenceEquals(cached.Projectile.ModProjectile, cached)) return cached;
            CompanionCache.Remove(id);
        }
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is FranCompanion companion && companion.SummonId == id && !companion.Retiring)
            {
                CompanionCache[id] = companion;
                return companion;
            }
        return null;
    }

    internal static FranCompanion iHateAI_FindOwned(int owner)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is FranCompanion companion && companion.PlayerOwner == owner && !companion.Retiring)
                return companion;
        return null;
    }

    internal static FranCompanion iHateAI_Resolve(Projectile p)
    {
        // Main calls Update even for empty slots, before SetDefaults installs globals.
        // These hooks also see other mods' projectiles: never require our per-entity tag.
        if (!p.active || p.owner != FranCompanionContext.VirtualSlot ||
            !p.TryGetGlobalProjectile(out FranCompanionProjectile tag) || !tag.Linked) return null;
        return iHateAI_Find(tag.SummonId);
    }

    private static void iHateAI_UpdateOwnedProjectile(On_Projectile.orig_Update orig, Projectile projectile, int index) {
        FranCompanion companion = iHateAI_Resolve(projectile);
        if (companion is null) { orig(projectile, index); return; }
        using var scope = new FranCompanionContext.Scope(companion, simulation: true);
        orig(projectile, index);
    }

    private static void iHateAI_KillOwnedProjectile(On_Projectile.orig_Kill orig, Projectile projectile) {
        FranCompanion companion = iHateAI_Resolve(projectile);
        if (companion is null) { orig(projectile); return; }
        using var scope = new FranCompanionContext.Scope(companion, simulation: true);
        orig(projectile);
    }

    private static void iHateAI_DrawOwnedProjectile(On_Main.orig_DrawProj orig, Main self, int index) {
        FranCompanion companion = iHateAI_Resolve(Main.projectile[index]);
        if (companion is null) { orig(self, index); return; }
        using var scope = new FranCompanionContext.Scope(companion, simulation: false);
        orig(self, index);
    }

    internal static void iHateAI_RemoveChildren(int id)
    {
        if (id <= 0) return;
        foreach (Projectile child in Main.ActiveProjectiles) {
            if (!child.TryGetGlobalProjectile(out FranCompanionProjectile tag) || tag.SummonId != id) continue;
            // Dismissal must not detonate OnKill chains or spawn fresh projectiles.
            child.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, child.identity, child.owner);
        }
    }

    internal static void iHateAI_Request(Command command, int summonId = 0, FranSkill tactic = FranSkill.None)
    {
        int ren = Main.myPlayer;
        if (ren < 0 || ren >= Main.maxPlayers) return;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            iHateAI_Execute(command, ren, summonId, tactic);
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(PacketType); packet.Write((byte)command); packet.Write(summonId); packet.Write((byte)tactic);
        packet.Send();
    }

    internal static void iHateAI_HandlePacket(BinaryReader reader, int sender)
    {
        if (!FranReleaseContent.CompanionsEnabled) return;
        Command command = (Command)reader.ReadByte();
        int id = reader.ReadInt32(); FranSkill tactic = (FranSkill)reader.ReadByte();
        if (Main.netMode == NetmodeID.Server) iHateAI_Execute(command, sender, id, tactic);
    }

    internal static void iHateAI_Execute(Command command, int playerIndex, int id, FranSkill tactic)
    {
        if (!FranReleaseContent.CompanionsEnabled) return;
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers) return;
        Player ren = Main.player[playerIndex];
        if (!ren.active || ren.dead || ren.CCed) return;
        FranCompanion existing = iHateAI_FindOwned(playerIndex);
        switch (command)
        {
            case Command.Dismiss when existing is not null:
                if (existing.SummonId == id && existing.iHateAI_CanInteract(playerIndex)) existing.iHateAI_Dismiss();
                break;
            case Command.Tactic when existing is not null && existing.SummonId == id && existing.iHateAI_CanInteract(playerIndex):
                if (tactic == FranSkill.None || FranSkillInfo.iHateAI_IsRealSkill(tactic) && FranSkillInfo.iHateAI_IsUnlocked(tactic))
                    existing.iHateAI_SetManual(tactic);
                break;
        }
    }
}
