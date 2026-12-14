using System;
using System.Collections.Generic;
using System.IO;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Content.Projectiles;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FranMod.Content.Systems;

internal sealed class ShiFuArrivalRecord
{
    public int Id;
    public Guid CharacterId;
    public bool IsDebug;
    public Vector2 Landing;
    public int Age;
    public int ItemIndex = -1;
    public int ProjectionIndex = -1;
    public int MissingItemTicks;
}

// Server owns the ledger, spawning and world persistence. Vanilla owns inventory pickup.
// Character lifetime and world lifetime are deliberately separate: other players may take the sword.
public sealed class ShiFuArrivalSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => FranReleaseContent.ShiFuArrivalEnabled;
    private enum Message : byte { Profile, Acknowledgement, Event, Pickup, Removed, Readiness, DebugArrival }
    // Keep the world-sync payload comfortably below Terraria's 16-bit packet length.
    private const int MaximumPending = 512;
    private readonly Dictionary<int, ShiFuArrivalRecord> arrivals = new();
    private readonly HashSet<Guid> spentCharacters = new();
    private int nextId = 1;
    internal static ShiFuArrivalSystem Instance => ModContent.GetInstance<ShiFuArrivalSystem>();
    internal IEnumerable<ShiFuArrivalRecord> Arrivals => arrivals.Values;
    internal bool iHateAI_TryGet(int id, out ShiFuArrivalRecord record) => arrivals.TryGetValue(id, out record);

    public override void ClearWorld()
    {
        arrivals.Clear();
        spentCharacters.Clear();
        nextId = 1;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        var saved = new List<TagCompound>();
        foreach (ShiFuArrivalRecord record in arrivals.Values)
            saved.Add(new TagCompound {
                ["Id"] = record.Id, ["Character"] = record.CharacterId.ToString("N"),
                ["Debug"] = record.IsDebug,
                ["X"] = record.Landing.X, ["Y"] = record.Landing.Y,
                // Reload restores the planted sword, never a second thunder performance.
                ["Age"] = ShiFuArrivalRules.SettledAge
            });
        tag["ShiFuArrivals"] = saved;
        var spent = new List<string>();
        foreach (Guid id in spentCharacters)
            spent.Add(id.ToString("N"));
        tag["ShiFuArrivalSpent"] = spent;
        tag["ShiFuArrivalNextId"] = nextId;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        foreach (string value in tag.GetList<string>("ShiFuArrivalSpent"))
            if (Guid.TryParse(value, out Guid id) && id != Guid.Empty)
                spentCharacters.Add(id);
        foreach (TagCompound saved in tag.GetList<TagCompound>("ShiFuArrivals")) {
            int id = saved.GetInt("Id");
            Vector2 landing = new(saved.GetFloat("X"), saved.GetFloat("Y"));
            bool isDebug = saved.GetBool("Debug");
            if (id <= 0 || id == int.MaxValue || !iHateAI_ValidPosition(landing) ||
                !Guid.TryParse(saved.GetString("Character"), out Guid character) || !isDebug && character == Guid.Empty)
                continue;
            arrivals[id] = new ShiFuArrivalRecord {
                Id = id, CharacterId = character, IsDebug = isDebug,
                Landing = landing, Age = ShiFuArrivalRules.SettledAge
            };
            if (!isDebug)
                spentCharacters.Add(character);
            nextId = Math.Max(nextId, id + 1);
        }
        nextId = Math.Max(nextId, Math.Clamp(tag.GetInt("ShiFuArrivalNextId"), 1, int.MaxValue - 1));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(arrivals.Count);
        foreach (ShiFuArrivalRecord record in arrivals.Values)
            iHateAI_WriteRecord(writer, record);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int shu = reader.ReadInt32();
        if (shu < 0 || shu > MaximumPending)
            throw new InvalidDataException("Invalid ShiFu arrival count.");
        arrivals.Clear();
        for (int i = 0; i < shu; i++) {
            ShiFuArrivalRecord record = iHateAI_ReadRecord(reader);
            if (iHateAI_ValidPosition(record.Landing))
                arrivals[record.Id] = record;
        }
    }

    // PostUpdateWorld is server/single-player only. Presentation clocks must also tick on clients.
    public override void PostUpdateTime()
    {
        foreach (ShiFuArrivalRecord record in arrivals.Values) {
            record.Age = Math.Min(record.Age + 1, ShiFuArrivalRules.SettledAge);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (record.Age >= ShiFuArrivalRules.LandingAge)
                    iHateAI_MaintainWorldItem(record);
                iHateAI_MaintainProjection(record);
            }
            if (!Main.dedServ)
                ShiFuArrivalVisuals.iHateAI_Update(record);
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        foreach (Player player in Main.ActivePlayers) {
            ShiFuArrivalPlayer arrival = player.GetModPlayer<ShiFuArrivalPlayer>();
            if (!arrival.ProfileReady)
                continue;
            if (spentCharacters.Contains(arrival.CharacterId) && !arrival.OpportunitySpent)
            {
                arrival.iHateAI_Spend();
                iHateAI_Acknowledge(player.whoAmI, arrival);
            }
            bool presentationReady = arrival.PresentationReady && (Main.netMode == NetmodeID.SinglePlayer ||
                Main.GameUpdateCount - arrival.LastReadinessTick < 180);
            if (!player.dead && presentationReady)
                arrival.EntryAge = Math.Min(arrival.EntryAge + 1, ShiFuArrivalRules.EntryDelay + 120);
            if (!ShiFuArrivalRules.iHateAI_Eligible(arrival.ProfileReady, arrival.OpportunitySpent,
                    spentCharacters.Contains(arrival.CharacterId), !player.dead, arrival.EntryAge) ||
                (Main.GameUpdateCount + (ulong)player.whoAmI * 7) % 60 != 0 ||
                arrivals.Count >= MaximumPending || nextId == int.MaxValue || !presentationReady)
                continue;
            if (iHateAI_TryFindLanding(player, out Vector2 landing))
                iHateAI_StartArrival(player, arrival, landing);
        }
    }

    private void iHateAI_StartArrival(Player player, ShiFuArrivalPlayer arrival, Vector2 landing)
    {
        var record = new ShiFuArrivalRecord {
            Id = nextId++, CharacterId = arrival.CharacterId, Landing = landing
        };
        arrivals.Add(record.Id, record);
        spentCharacters.Add(arrival.CharacterId);
        arrival.iHateAI_Spend();
        iHateAI_Acknowledge(player.whoAmI, arrival);
        iHateAI_BeginPresentation(record);
    }

#if FRAN_DEVELOPMENT
    internal static void iHateAI_RequestDebugArrival(Player player, Vector2 target)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Instance.iHateAI_StartDebugArrival(target);
        else if (Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI == Main.myPlayer)
        {
            ModPacket packet = iHateAI_Packet(Message.DebugArrival);
            packet.Write(target.X);
            packet.Write(target.Y);
            packet.Send();
        }
    }

    private void iHateAI_StartDebugArrival(Vector2 target)
    {
        // Only engine safety limits apply. No profile, lifetime, delay, surface, roof or visibility gate.
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShiFuArrivalRules.iHateAI_Finite(target) ||
            arrivals.Count >= MaximumPending || nextId == int.MaxValue)
            return;
        Vector2 landing = iHateAI_FindDebugLanding(target);
        var record = new ShiFuArrivalRecord {
            Id = nextId++, CharacterId = Guid.Empty, IsDebug = true, Landing = landing
        };
        arrivals.Add(record.Id, record);
        // Debug rewards persist and can be picked up, but never modify any character's opportunity.
        iHateAI_BeginPresentation(record);
    }

    private static Vector2 iHateAI_FindDebugLanding(Vector2 target)
    {
        int x = Math.Clamp((int)(Math.Clamp(target.X, 160f, (Main.maxTilesX - 11) * 16f) / 16f),
            10, Main.maxTilesX - 11);
        int y = Math.Clamp((int)(Math.Clamp(target.Y, 160f, (Main.maxTilesY - 11) * 16f) / 16f),
            10, Main.maxTilesY - 11);
        // Prefer a nearby tile top under the cursor, including underground/platforms.
        // If there is no ground, still play at the cursor instead of silently rejecting a debug click.
        for (int yy = Math.Max(10, y - 6); yy <= Math.Min(Main.maxTilesY - 11, y + 30); yy++)
        {
            Tile tile = Framing.GetTileSafely(x, yy);
            Tile above = Framing.GetTileSafely(x, yy - 1);
            if (tile.HasTile && !tile.IsActuated &&
                (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]) &&
                (!above.HasTile || above.IsActuated || !Main.tileSolid[above.TileType]))
                return new Vector2(x * 16f + 8f, yy * 16f + 7f + (tile.IsHalfBlock ? 8f : 0f));
        }
        return new Vector2(x * 16f + 8f, y * 16f + 7f);
    }
#endif

    private void iHateAI_BeginPresentation(ShiFuArrivalRecord record) {
        iHateAI_Broadcast(record);
        iHateAI_MaintainProjection(record);
        // Do not truncate or replace rain that was already occurring naturally.
        if (!Main.raining)
        {
            Main.StartRain();
            Main.rainTime = 600;
            Main.maxRaining = 0.55f;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }
    }

    private void iHateAI_MaintainProjection(ShiFuArrivalRecord record)
    {
        bool needProjection = record.Age < ShiFuArrivalRules.LandingAge || record.ItemIndex < 0;
        if (!needProjection)
            return;
        if (Main.projectile.IndexInRange(record.ProjectionIndex) &&
            Main.projectile[record.ProjectionIndex] is Projectile current && current.active &&
            current.type == ModContent.ProjectileType<ShiFuArrivalProjectile>() && (int)current.ai[0] == record.Id)
            return;
        if (Main.GameUpdateCount % 30 != 0 && record.Age > 0)
            return;
        record.ProjectionIndex = Projectile.NewProjectile(new EntitySource_Misc("ShiFuArrival"),
            record.Landing, Vector2.Zero, ModContent.ProjectileType<ShiFuArrivalProjectile>(),
            0, 0f, Main.myPlayer, record.Id);
    }

    private void iHateAI_MaintainWorldItem(ShiFuArrivalRecord record)
    {
        if (Main.item.IndexInRange(record.ItemIndex))
        {
            Item dangqian = Main.item[record.ItemIndex];
            if (dangqian.active && dangqian.type == ModContent.ItemType<ShiFu>() &&
                dangqian.GetGlobalItem<ShiFuArrivalWorldItem>().ArrivalId == record.Id)
            {
                record.MissingItemTicks = 0;
                return;
            }
            // Give the normal pickup packet and its notification time to arrive.
            if (++record.MissingItemTicks < 90)
                return;
            record.ItemIndex = -1;
        }
        // Cooperate with world-item persistence mods / soft reloads: adopt an existing projection.
        for (int i = 0; i < Main.maxItems; i++)
            if (Main.item[i].active && Main.item[i].type == ModContent.ItemType<ShiFu>() &&
                Main.item[i].GetGlobalItem<ShiFuArrivalWorldItem>().ArrivalId == record.Id)
            {
                record.ItemIndex = i;
                return;
            }
        // Never evict another world item just to create this event's reward.
        bool free = false;
        for (int i = 0; i < Main.maxItems; i++)
            if (!Main.item[i].active && Main.timeItemSlotCannotBeReusedFor[i] == 0) { free = true; break; }
        if (!free)
            return;
        int hao = Item.NewItem(new EntitySource_Misc("ShiFuArrivalLanding"), record.Landing,
            ModContent.ItemType<ShiFu>(), 1, noBroadcast: true, noGrabDelay: true);
        if (hao < 0 || hao >= Main.maxItems)
            return;
        Item item = Main.item[hao];
        item.GetGlobalItem<ShiFuArrivalWorldItem>().iHateAI_Plant(record.Id, record.Landing, record.Age);
        item.velocity = Vector2.Zero;
        item.Center = record.Landing - Vector2.UnitY * 30f;
        item.newAndShiny = false;
        record.ItemIndex = hao;
        record.MissingItemTicks = 0;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, -1, -1, null, hao);
        iHateAI_Broadcast(record);
    }

    private bool iHateAI_TryFindLanding(Player player, out Vector2 landing)
    {
        landing = default;
        if (!ShiFuArrivalRules.iHateAI_Finite(player.Center) || player.Center.Y > Main.worldSurface * 16f ||
            player.Center.Y < 320f || player.pulley)
            return false;
        int px = (int)(player.Center.X / 16f);
        int py = (int)(player.Bottom.Y / 16f);
        for (int attempt = 0; attempt < 30; attempt++) {
            int bian = (attempt % 2 == 0 ? player.direction : -player.direction);
            int x = px + bian * (9 + attempt / 2);
            if (x < 12 || x >= Main.maxTilesX - 12)
                continue;
            for (int y = Math.Max(12, py - 7); y <= Math.Min(Main.maxTilesY - 12, py + 15); y++) {
                if (!iHateAI_SolidFloor(x, y) || !iHateAI_SolidFloor(x - 1, y) || !iHateAI_SolidFloor(x + 1, y))
                    continue;
                bool clear = true;
                for (int xx = x - 1; xx <= x + 1 && clear; xx++)
                    for (int yy = y - 1; yy >= 10; yy--) {
                        Tile tile = Framing.GetTileSafely(xx, yy);
                        if (tile.LiquidAmount > 0 || tile.HasTile && !tile.IsActuated &&
                            (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                        { clear = false; break; }
                    }
                Vector2 houxuan = new(x * 16f + 8f, y * 16f + 7f);
                if (!clear || !Collision.CanHitLine(player.Center, 1, 1,
                        houxuan - Vector2.UnitY * 44f, 1, 1))
                    continue;
                bool occupied = false;
                foreach (ShiFuArrivalRecord other in arrivals.Values)
                    if (Vector2.DistanceSquared(other.Landing, houxuan) < 80f * 80f) { occupied = true; break; }
                if (occupied)
                    continue;
                landing = houxuan;
                return true;
            }
        }
        return false;
    }

    private static bool iHateAI_SolidFloor(int x, int y) {
        Tile tile = Framing.GetTileSafely(x, y);
        return tile.HasTile && !tile.IsActuated && Main.tileSolid[tile.TileType] &&
            !Main.tileSolidTop[tile.TileType] && !tile.IsHalfBlock && tile.Slope == SlopeType.Solid &&
            tile.LiquidAmount == 0;
    }

    private static bool iHateAI_ValidPosition(Vector2 p) => ShiFuArrivalRules.iHateAI_Finite(p) &&
        p.X >= 160f && p.Y >= 160f && p.X < (Main.maxTilesX - 10) * 16f && p.Y < (Main.maxTilesY - 10) * 16f;

    private static ModPacket iHateAI_Packet(Message message) {
        ModPacket packet = ModContent.GetInstance<FranModMain>().GetPacket();
        packet.Write(FranModMain.ShiFuArrivalMessage);
        packet.Write((byte)message);
        return packet;
    }

    internal static void iHateAI_SendProfile(ShiFuArrivalPlayer player)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = iHateAI_Packet(Message.Profile);
        packet.Write(player.CharacterId.ToByteArray());
        packet.Write(player.OpportunitySpent);
        packet.Send();
    }

    internal static void iHateAI_SendReadiness(bool ready)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        ModPacket packet = iHateAI_Packet(Message.Readiness);
        packet.Write(ready);
        packet.Send();
    }

    private static void iHateAI_Acknowledge(int playerIndex, ShiFuArrivalPlayer player)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = iHateAI_Packet(Message.Acknowledgement);
        packet.Write(player.CharacterId.ToByteArray());
        packet.Write(player.OpportunitySpent);
        packet.Send(playerIndex);
    }

    private static void iHateAI_Broadcast(ShiFuArrivalRecord record) {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket packet = iHateAI_Packet(Message.Event);
        iHateAI_WriteRecord(packet, record);
        packet.Send();
    }

    internal static void iHateAI_NotifyPickup(int id, int itemIndex)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Instance.arrivals.Remove(id);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = iHateAI_Packet(Message.Pickup);
            packet.Write(id);
            packet.Write((short)itemIndex);
            packet.Send();
        }
    }

    internal static void iHateAI_HandlePacket(BinaryReader reader, int sender)
    {
        if (!FranReleaseContent.ShiFuArrivalEnabled)
            return;
        Message message = (Message)reader.ReadByte();
        bool server = Main.netMode == NetmodeID.Server;
        bool client = Main.netMode == NetmodeID.MultiplayerClient;
        switch (message)
        {
#if FRAN_DEVELOPMENT
            case Message.DebugArrival when server:
            {
                Vector2 target = new(reader.ReadSingle(), reader.ReadSingle());
                // Validate the requesting item, not the ordinary ceremony's eligibility conditions.
                if (Main.player.IndexInRange(sender) && Main.player[sender].active &&
                    Main.player[sender].HeldItem.type == ModContent.ItemType<ShiFuArrivalDebugger>())
                    Instance.iHateAI_StartDebugArrival(target);
                break;
            }
#endif
            case Message.Readiness when server:
            {
                bool hao = reader.ReadBoolean();
                if (!Main.player.IndexInRange(sender) || !Main.player[sender].active)
                    return;
                var ren = Main.player[sender].GetModPlayer<ShiFuArrivalPlayer>();
                ren.PresentationReady = hao;
                ren.LastReadinessTick = Main.GameUpdateCount;
                break;
            }
            case Message.Profile when server:
            {
                Guid id = new(reader.ReadBytes(16));
                bool spent = reader.ReadBoolean();
                if (!Main.player.IndexInRange(sender) || !Main.player[sender].active)
                    return;
                var player = Main.player[sender].GetModPlayer<ShiFuArrivalPlayer>();
                if (!player.iHateAI_AcceptProfile(id, spent || Instance.spentCharacters.Contains(id)))
                    return;
                iHateAI_Acknowledge(sender, player);
                break;
            }
            case Message.Acknowledgement when client:
                Main.LocalPlayer.GetModPlayer<ShiFuArrivalPlayer>().iHateAI_Acknowledge(
                    new Guid(reader.ReadBytes(16)), reader.ReadBoolean());
                break;
            case Message.Event when client:
            {
                ShiFuArrivalRecord record = iHateAI_ReadRecord(reader);
                if (iHateAI_ValidPosition(record.Landing) && record.Id > 0)
                    Instance.arrivals[record.Id] = record;
                break;
            }
            case Message.Pickup when server:
            {
                int id = reader.ReadInt32();
                int index = reader.ReadInt16();
                // Death can arrive ahead of this notification under latency; native item ownership is authoritative.
                if (!Main.player.IndexInRange(sender) || !Main.player[sender].active ||
                    !Instance.arrivals.TryGetValue(id, out ShiFuArrivalRecord record) || record.ItemIndex != index ||
                    record.Age < ShiFuArrivalRules.LandingAge + ShiFuArrivalRules.HighlightHold ||
                    index < 0 || index >= Main.maxItems ||
                    (Main.item[index].playerIndexTheItemIsReservedFor != sender &&
                     Vector2.DistanceSquared(Main.player[sender].Center, record.Landing) > 240f * 240f))
                    return;
                // The normal item-owner/SyncItem protocol arbitrates simultaneous grabs.
                Instance.arrivals.Remove(id);
                ModPacket packet = iHateAI_Packet(Message.Removed);
                packet.Write(id);
                packet.Send();
                break;
            }
            case Message.Removed when client:
                Instance.arrivals.Remove(reader.ReadInt32());
                break;
        }
    }

    private static void iHateAI_WriteRecord(BinaryWriter writer, ShiFuArrivalRecord record)
    {
        writer.Write(record.Id);
        writer.Write(record.CharacterId.ToByteArray());
        writer.Write(record.Landing.X);
        writer.Write(record.Landing.Y);
        writer.Write(record.Age);
        writer.Write((short)record.ItemIndex);
        writer.Write(record.IsDebug);
    }

    private static ShiFuArrivalRecord iHateAI_ReadRecord(BinaryReader reader) => new() {
        Id = reader.ReadInt32(), CharacterId = new Guid(reader.ReadBytes(16)),
        Landing = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
        Age = Math.Clamp(reader.ReadInt32(), 0, ShiFuArrivalRules.SettledAge),
        ItemIndex = reader.ReadInt16(), IsDebug = reader.ReadBoolean()
    };
}
