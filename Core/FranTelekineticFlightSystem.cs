using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Core;

public sealed class FranTelekineticFlightSystem : ModSystem
{
    private const string InvisibleWingTexture = "Fran/Assets/Flight/InvisibleWing";
    private static readonly int[] WingSlots = { -1, -1, -1, -1 };

    public static int CurrentTier => FranBalance.iHateAI_GetFlightTier();

    public static bool HasInfiniteFlight => FranBalance.iHateAI_HasInfiniteFlight();

    public override void Load()
    {
        for (int i = 0; i < WingSlots.Length; i++) {
            WingSlots[i] = EquipLoader.AddEquipTexture(Mod, InvisibleWingTexture, EquipType.Wings,
                name: $"FranTelekineticFlightTier{i + 1}");
        }
    }

    public override void PostSetupContent()
    {
        iHateAI_RefreshWingStats();
    }

    public override void Unload()
    {
        for (int i = 0; i < WingSlots.Length; i++)
            WingSlots[i] = -1;
    }

    public static int iHateAI_GetCurrentWingSlot()
    {
        int tier = CurrentTier;
        return tier <= 0 ? -1 : WingSlots[tier - 1];
    }

    public static bool iHateAI_IsTelekineticWingSlot(int slot)
    {
        if (slot <= 0)
            return false;

        for (int i = 0; i < WingSlots.Length; i++)
            if (WingSlots[i] == slot)
                return true;
        return false;
    }

    public static WingStats iHateAI_GetCurrentWingStats()
    {
        iHateAI_RefreshWingStats();
        int ge = iHateAI_GetCurrentWingSlot();
        return ge > 0 ? ArmorIDs.Wing.Sets.Stats[ge] : default;
    }

    private static void iHateAI_RefreshWingStats() {
        for (int tier = 1; tier <= WingSlots.Length; tier++)
            iHateAI_SetWingStats(tier, new WingStats(
                FranBalance.iHateAI_GetFlightTime(tier),
                FranBalance.iHateAI_GetFlightRunSpeed(tier),
                FranBalance.iHateAI_GetFlightAcceleration(tier),
                FranBalance.iHateAI_GetFlightHasDownHover(tier),
                FranBalance.iHateAI_GetFlightDownHoverSpeed(tier),
                FranBalance.iHateAI_GetFlightDownHoverAcceleration(tier)));
    }

    private static void iHateAI_SetWingStats(int tier, WingStats stats) {
        int ge = WingSlots[tier - 1];
        if (ge > 0)
            ArmorIDs.Wing.Sets.Stats[ge] = stats;
    }
}
