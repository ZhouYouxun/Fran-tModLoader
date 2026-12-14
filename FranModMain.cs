using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FranMod.Content.Companions;
using FranMod.Content.Players;
using FranMod.Content.Projectiles;
using FranMod.Content.Projectiles.BlackHole;
using FranMod.Content.Systems;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod;

public sealed class FranModMain : Mod
{
    private const byte SyncFranModeMessage = 0;
    private const byte SyncCombatStateMessage = 1;
    private const byte SyncSkillTakerMarkMessage = 2;
    private const byte RequestUltimateMessage = 3;
    private const byte SyncUltimateChargeMessage = 4;
    private const byte RequestEvolutionUnlockMessage = 5;
    private const byte RequestEvolutionResetMessage = 6;
    private const byte SyncEvolutionStateMessage = 7;
    private const byte SubmitEvolutionProfileMessage = 8;
    private const byte RequestBossProgressChangeMessage = 9;
    private const byte SyncTacticLoadoutMessage = 10;
    internal const byte ShiFuArrivalMessage = 11;
    private const byte SyncUltimateSelectionMessage = 13;
    private const byte SyncVigilStateMessage = 15;
    private const byte SingularityInputMessage = 14;
    public static ModKeybind UltimateKey { get; private set; }
    public static ModKeybind DashKey { get; private set; }
    public static ModKeybind EvolutionKey { get; private set; }
    public static ModKeybind StarMapKey { get; private set; }
    public static ModKeybind StarBlinkKey { get; private set; }
    public static ModKeybind StarLaserKey { get; private set; }
    internal static Asset<Effect> SlashEffect { get; private set; }
    internal static bool SlashShaderAvailable { get; private set; }

    public override void Load()
    {
        UltimateKey = KeybindLoader.RegisterKeybind(this, "FlightPotential", "CapsLock");
        DashKey = KeybindLoader.RegisterKeybind(this, "FranDash", "None");
        StarMapKey = KeybindLoader.RegisterKeybind(this, "StarMap", "K");
        StarBlinkKey = KeybindLoader.RegisterKeybind(this, "StarBlink", "OemTilde");
        // 蓄力激光与大招是两个独立按键（玩家可以绑到同一个键上，但仍是两个动作）。
        StarLaserKey = KeybindLoader.RegisterKeybind(this, "StarLaser", "F");
        EvolutionKey = FranEvolutionInfo.SystemEnabled
            ? KeybindLoader.RegisterKeybind(this, "MagicStoneCorridor", "J")
            : null;

        if (!Main.dedServ)
        {
            try
            {
                SlashEffect = ModContent.Request<Effect>("Fran/Effects/FranSlash", AssetRequestMode.ImmediateLoad);
                GameShaders.Misc["Fran:Slash"] = new MiscShaderData(SlashEffect, "GlitchPass");
                SlashShaderAvailable = true;
            }
            catch (Exception exception)
            {
                // A visual-only asset must never prevent the entire character mod from loading.
                // ShiFuSwingRebuild  keeps its layered additive ribbons and weapon afterimages as a fallback.
                SlashEffect = null;
                SlashShaderAvailable = false;
                Logger.Warn($"Fran slash shader could not be loaded. Falling back to additive drawing. {exception}");
            }
        }
    }

    public override void Unload()
    {
        StarMapKey = null;
        StarBlinkKey = null;
        StarLaserKey = null;
        FranBladeTrailRenderer.iHateAI_Unload();
        FranShiFuSlashRenderer.iHateAI_Unload();
        FranProjectileTrailRenderer.iHateAI_Unload();
        FranSkillTakerOrbitRenderer.iHateAI_Unload();
        FranLightningTrailRenderer.iHateAI_Unload();
        FranBarrierRenderer.iHateAI_Unload();
        FlyingBladeRenderer.iHateAI_Unload();
        UltimateKey = null;
        DashKey = null;
        EvolutionKey = null;
        SlashEffect = null;
        SlashShaderAvailable = false;
    }

    internal static void iHateAI_SendFranMode(int playerIndex, bool active, int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncFranModeMessage);
        packet.Write((byte)playerIndex);
        packet.Write(active);
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendCombatState(int playerIndex, int dashTimer, Vector2 dashVelocity,
        int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncCombatStateMessage);
        packet.Write((byte)playerIndex);
        packet.Write((byte)Math.Clamp(dashTimer, 0, FranPlayer.DashDuration));
        packet.Write(dashVelocity.X);
        packet.Write(dashVelocity.Y);
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendTacticLoadout(int playerIndex, FranPlayer fran,
        int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncTacticLoadoutMessage);
        packet.Write((byte)playerIndex);
        for (int i = 0; i < FranPlayer.MaximumTacticSlots; i++)
            packet.Write((byte)fran.iHateAI_GetRawTactic(i));
        packet.Write((byte)fran.iHateAI_GetRawSingleTactic(false));
        packet.Write((byte)fran.iHateAI_GetRawSingleTactic(true));
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendVigilState(int playerIndex, bool active, int age, int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncVigilStateMessage);
        packet.Write((byte)playerIndex);
        packet.Write(active);
        packet.Write((ushort)Math.Clamp(age, 0, 3600));
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendUltimateRequest(Vector2 focusPoint)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(RequestUltimateMessage);
        packet.Write(focusPoint.X);
        packet.Write(focusPoint.Y);
        packet.Send();
    }

    internal static void iHateAI_SendUltimateSelection(int playerIndex, FranUltimateKind kind, int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncUltimateSelectionMessage);
        packet.Write((byte)playerIndex);
        packet.Write((byte)kind);
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendSingularityInput(int identity, Vector2 target, bool detonate)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SingularityInputMessage);
        packet.Write(identity);
        packet.Write(target.X);
        packet.Write(target.Y);
        packet.Write(detonate);
        packet.Send();
    }

    internal static void iHateAI_SendUltimateCharge(int playerIndex, int chargeTicks,
        int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncUltimateChargeMessage);
        packet.Write((byte)playerIndex);
        packet.Write((ushort)Math.Clamp(chargeTicks, 0, Main.player[playerIndex].GetModPlayer<FranPlayer>().SelectedUltimateChargeDuration));
        packet.Write((ushort)Main.player[playerIndex].GetModPlayer<FranPlayer>().PotentialTicks);
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendSkillTakerMark(int npcIndex, int owner, int duration,
        int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncSkillTakerMarkMessage);
        packet.Write((ushort)npcIndex);
        packet.Write((byte)owner);
        packet.Write((ushort)Math.Clamp(duration, 0, 10 * 60));
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_SendEvolutionUnlockRequest(FranEvolutionNode node)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || !FranEvolutionInfo.iHateAI_IsValid(node))
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(RequestEvolutionUnlockMessage);
        packet.Write((byte)node);
        packet.Send();
    }

    internal static void iHateAI_SendEvolutionResetRequest()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(RequestEvolutionResetMessage);
        packet.Send();
    }

    internal static void iHateAI_SendEvolutionProfile(FranEvolutionPlayer evolution)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || evolution is null)
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SubmitEvolutionProfileMessage);
        packet.Write(evolution.NodeMask);
        // Character-side boss history is never authoritative. The server reconstructs points from its world.
        packet.Write((ushort)0);
        packet.Send();
    }

    internal static void iHateAI_SendEvolutionState(int playerIndex, uint nodeMask, int earnedPoints,
        IReadOnlyCollection<string> claims, int toWho = -1, int ignoreClient = -1)
    {
        if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(playerIndex))
            return;
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(SyncEvolutionStateMessage);
        packet.Write((byte)playerIndex);
        packet.Write(nodeMask);
        packet.Write((ushort)Math.Clamp(earnedPoints, 0, ushort.MaxValue));
        bool includeClaims = claims is not null;
        packet.Write(includeClaims);
        if (includeClaims)
        {
            packet.Write((ushort)Math.Min(claims.Count, FranEvolutionInfo.MaximumClaimedBosses));
            int written = 0;
            foreach (string key in claims) {
                if (written++ >= FranEvolutionInfo.MaximumClaimedBosses)
                    break;
                iHateAI_WriteBossKey(packet, key);
            }
        }
        packet.Send(toWho, ignoreClient);
    }

    internal static void iHateAI_BroadcastEvolutionState(Player player)
    {
        if (Main.netMode != NetmodeID.Server || player is null || !player.active)
            return;
        FranEvolutionPlayer evolution = player.GetModPlayer<FranEvolutionPlayer>();
        iHateAI_SendEvolutionState(player.whoAmI, evolution.NodeMask, evolution.EarnedPoints,
            evolution.iHateAI_GetClaimedBosses(), player.whoAmI);
        iHateAI_SendEvolutionState(player.whoAmI, evolution.NodeMask, evolution.EarnedPoints,
            null, -1, player.whoAmI);
    }

#if FRAN_DEVELOPMENT
    internal static void iHateAI_RequestBossProgressChange(FranBossProgressAction action, int index, bool state)
    {
        if (!Enum.IsDefined(action) ||
            (action == FranBossProgressAction.SetSingle &&
             (index < 0 || index >= FranBossProgressRegistry.Entries.Length)))
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            FranBossProgressRegistry.iHateAI_Apply(action, index, state);
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(RequestBossProgressChangeMessage);
        packet.Write((byte)action);
        packet.Write((byte)Math.Clamp(index, 0, byte.MaxValue));
        packet.Write(state);
        packet.Send();
    }
#endif

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        byte messageType = reader.ReadByte();
        switch (messageType)
        {
            case SyncUltimateSelectionMessage:
            {
                int playerIndex = reader.ReadByte();
                FranUltimateKind kind = (FranUltimateKind)reader.ReadByte();
                if (Main.netMode == NetmodeID.Server)
                    playerIndex = whoAmI;
                if (!iHateAI_ValidPlayer(playerIndex))
                    return;
                FranPlayer fran = Main.player[playerIndex].GetModPlayer<FranPlayer>();
                if (Main.netMode != NetmodeID.Server || !fran.UltimateActive && FranUltimateInfo.iHateAI_IsSelectable(kind))
                    fran.iHateAI_ReceiveUltimateSelection(kind);
                if (Main.netMode == NetmodeID.Server)
                    iHateAI_SendUltimateSelection(playerIndex, fran.SelectedUltimate);
                break;
            }
            case SyncVigilStateMessage:
            {
                int playerIndex = reader.ReadByte();
                bool active = reader.ReadBoolean();
                int age = reader.ReadUInt16();
                if (FranUltimateInfo.iHateAI_IsSelectable(FranUltimateKind.Vigil) &&
                    Main.netMode == NetmodeID.MultiplayerClient && iHateAI_ValidPlayer(playerIndex))
                    Main.player[playerIndex].GetModPlayer<FranVigilPlayer>().iHateAI_ReceiveState(active, age);
                break;
            }
            case SingularityInputMessage:
            {
                int identity = reader.ReadInt32();
                Vector2 mubiao = new(reader.ReadSingle(), reader.ReadSingle());
                bool detonate = reader.ReadBoolean();
                if (FranUltimateInfo.iHateAI_IsSelectable(FranUltimateKind.Singularity) &&
                    Main.netMode == NetmodeID.Server && iHateAI_ValidPlayer(whoAmI))
                {
                    FranSingularityUltimate hole = FranSingularityUltimate.iHateAI_Find(whoAmI);
                    if (hole is not null && hole.Projectile.identity == identity)
                        hole.iHateAI_ReceiveInput(mubiao, detonate);
                }
                break;
            }
            case FranCompanionSystem.PacketType:
                if (FranReleaseContent.CompanionsEnabled)
                    FranCompanionSystem.iHateAI_HandlePacket(reader, whoAmI);
                break;
            case ShiFuArrivalMessage:
                if (FranReleaseContent.ShiFuArrivalEnabled)
                    ShiFuArrivalSystem.iHateAI_HandlePacket(reader, whoAmI);
                break;
            case SyncFranModeMessage:
            {
                int playerIndex = reader.ReadByte();
                bool active = reader.ReadBoolean();
                if (Main.netMode == NetmodeID.Server)
                    playerIndex = whoAmI;
                if (!iHateAI_ValidPlayer(playerIndex))
                    return;

                Main.player[playerIndex].GetModPlayer<FranPlayer>().iHateAI_ReceiveNetworkMode(active);
                if (Main.netMode == NetmodeID.Server)
                    iHateAI_SendFranMode(playerIndex, active, -1, whoAmI);
                break;
            }
            case SyncCombatStateMessage:
            {
                int playerIndex = reader.ReadByte();
                int dashTimer = reader.ReadByte();
                Vector2 dashVelocity = new(reader.ReadSingle(), reader.ReadSingle());
                if (Main.netMode == NetmodeID.Server)
                    playerIndex = whoAmI;
                if (!iHateAI_ValidPlayer(playerIndex))
                    return;

                dashTimer = Math.Clamp(dashTimer, 0, FranPlayer.DashDuration);
                float dashSpeed = dashVelocity.Length();
                if (!float.IsFinite(dashVelocity.X) || !float.IsFinite(dashVelocity.Y) ||
                    !float.IsFinite(dashSpeed) || dashTimer == 0 || dashSpeed < 1f)
                {
                    dashVelocity = Vector2.Zero;
                    dashTimer = 0;
                }
                else {
                    if (!Main.player[playerIndex].GetModPlayer<FranEvolutionPlayer>()
                            .iHateAI_HasNode(FranEvolutionNode.AerialHunt))
                        dashVelocity.Y = 0f;
                    if (dashVelocity.LengthSquared() > 22f * 22f)
                        dashVelocity = dashVelocity.SafeNormalize(Vector2.UnitX) * 22f;
                }

                Main.player[playerIndex].GetModPlayer<FranPlayer>()
                    .iHateAI_ReceiveNetworkCombatState(dashTimer, dashVelocity);
                if (Main.netMode == NetmodeID.Server)
                    iHateAI_SendCombatState(playerIndex, dashTimer, dashVelocity, -1, whoAmI);
                break;
            }
            case SyncSkillTakerMarkMessage:
            {
                int npcIndex = reader.ReadUInt16();
                int zhu = reader.ReadByte();
                int duration = Math.Clamp((int)reader.ReadUInt16(), 0, 10 * 60);
                if (Main.netMode == NetmodeID.Server)
                    zhu = whoAmI;
                if (!iHateAI_ValidPlayer(zhu) || !iHateAI_ValidNpc(npcIndex) || duration <= 0)
                    return;

                Main.npc[npcIndex].GetGlobalNPC<SkillTakerGlobalNPC>().iHateAI_Mark(zhu, duration);
                if (Main.netMode == NetmodeID.Server)
                    iHateAI_SendSkillTakerMark(npcIndex, zhu, duration, -1, whoAmI);
                break;
            }
            case RequestUltimateMessage:
            {
                Vector2 focusPoint = new(reader.ReadSingle(), reader.ReadSingle());
                if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(whoAmI))
                    return;
                Main.player[whoAmI].GetModPlayer<FranPlayer>().iHateAI_TryStartUltimate(focusPoint);
                break;
            }
            case SyncUltimateChargeMessage:
            {
                int playerIndex = reader.ReadByte();
                int chargeTicks = reader.ReadUInt16();
                int potential = reader.ReadUInt16();
                if (Main.netMode != NetmodeID.MultiplayerClient || !iHateAI_ValidPlayer(playerIndex))
                    return;
                Main.player[playerIndex].GetModPlayer<FranPlayer>().iHateAI_ReceiveUltimateCharge(chargeTicks, potential);
                break;
            }
            case RequestEvolutionUnlockMessage:
            {
                FranEvolutionNode node = (FranEvolutionNode)reader.ReadByte();
                if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(whoAmI) || !FranEvolutionInfo.iHateAI_IsValid(node))
                    return;
                Main.player[whoAmI].GetModPlayer<FranEvolutionPlayer>().iHateAI_TryUnlockAuthoritative(node);
                break;
            }
            case RequestEvolutionResetMessage:
            {
                if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(whoAmI))
                    return;
                Main.player[whoAmI].GetModPlayer<FranEvolutionPlayer>().iHateAI_TryResetAuthoritative();
                break;
            }
            case SyncEvolutionStateMessage:
            {
                int playerIndex = reader.ReadByte();
                uint mask = reader.ReadUInt32();
                int earnedPoints = reader.ReadUInt16();
                bool includesClaims = reader.ReadBoolean();
                if (Main.netMode != NetmodeID.MultiplayerClient || !iHateAI_ValidPlayer(playerIndex))
                    return;
                List<string> claims = null;
                if (includesClaims)
                {
                    int shu = reader.ReadUInt16();
                    if (shu > FranEvolutionInfo.MaximumClaimedBosses)
                        return;
                    claims = new List<string>(shu);
                    for (int i = 0; i < shu; i++) {
                        string key = iHateAI_ReadBossKey(reader);
                        if (FranEvolutionBossSystem.iHateAI_IsValidBossKey(key))
                            claims.Add(key);
                    }
                }
                Main.player[playerIndex].GetModPlayer<FranEvolutionPlayer>()
                    .iHateAI_ReceiveEvolutionState(mask, earnedPoints, claims);
                break;
            }
            case SubmitEvolutionProfileMessage:
            {
                uint requestedMask = reader.ReadUInt32();
                int count = reader.ReadUInt16();
                if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(whoAmI) ||
                    count > FranEvolutionInfo.MaximumClaimedBosses)
                    return;
                List<string> keys = new(count);
                for (int i = 0; i < count; i++) {
                    string key = iHateAI_ReadBossKey(reader);
                    if (FranEvolutionBossSystem.iHateAI_IsValidBossKey(key))
                        keys.Add(key);
                }
                FranEvolutionPlayer evolution = Main.player[whoAmI].GetModPlayer<FranEvolutionPlayer>();
                evolution.iHateAI_MergeClientProfile(keys, requestedMask);
                iHateAI_BroadcastEvolutionState(Main.player[whoAmI]);
                break;
            }
#if FRAN_DEVELOPMENT
            case RequestBossProgressChangeMessage:
            {
                FranBossProgressAction action = (FranBossProgressAction)reader.ReadByte();
                int index = reader.ReadByte();
                bool state = reader.ReadBoolean();
                if (Main.netMode != NetmodeID.Server || !iHateAI_ValidPlayer(whoAmI) || !Enum.IsDefined(action))
                    return;
                Player requester = Main.player[whoAmI];
                if (requester.HeldItem.type != ModContent.ItemType<Content.Items.VanillaBossProgressAdjuster>() ||
                    (action == FranBossProgressAction.SetSingle &&
                     (index < 0 || index >= FranBossProgressRegistry.Entries.Length)))
                    return;
                if (FranBossProgressRegistry.iHateAI_Apply(action, index, state) > 0)
                    NetMessage.SendData(MessageID.WorldData);
                break;
            }
#endif
            case SyncTacticLoadoutMessage:
            {
                int playerIndex = reader.ReadByte();
                FranSkill[] tactics = new FranSkill[FranPlayer.MaximumTacticSlots];
                for (int i = 0; i < tactics.Length; i++) {
                    FranSkill skill = (FranSkill)reader.ReadByte();
                    tactics[i] = FranSkillInfo.iHateAI_IsRealSkill(skill) ? skill : FranSkill.None;
                }
                if (Main.netMode == NetmodeID.Server)
                    playerIndex = whoAmI;
                if (!iHateAI_ValidPlayer(playerIndex))
                    return;

                FranSkill left = (FranSkill)reader.ReadByte();
                FranSkill right = (FranSkill)reader.ReadByte();
                FranPlayer fran = Main.player[playerIndex].GetModPlayer<FranPlayer>();
                fran.iHateAI_ReceiveTacticLoadout(tactics);
                fran.iHateAI_ReceiveSingleTactics(left, right);
                if (Main.netMode == NetmodeID.Server)
                    iHateAI_SendTacticLoadout(playerIndex, fran, -1, whoAmI);
                break;
            }
        }
    }

    private static bool iHateAI_ValidPlayer(int playerIndex) =>
        playerIndex >= 0 && playerIndex < Main.maxPlayers && Main.player[playerIndex].active;

    private static bool iHateAI_ValidNpc(int npcIndex) =>
        npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.npc[npcIndex].active;

    private static void iHateAI_WriteBossKey(BinaryWriter writer, string key) {
        byte[] bytes = Encoding.ASCII.GetBytes(key);
        int chang = Math.Min(bytes.Length, FranEvolutionInfo.MaximumBossKeyLength);
        writer.Write((byte)chang);
        writer.Write(bytes, 0, chang);
    }

    private static string iHateAI_ReadBossKey(BinaryReader reader) {
        int chang = reader.ReadByte();
        byte[] bytes = reader.ReadBytes(chang);
        if (chang > FranEvolutionInfo.MaximumBossKeyLength || bytes.Length != chang)
            return string.Empty;
        return Encoding.ASCII.GetString(bytes);
    }
}
