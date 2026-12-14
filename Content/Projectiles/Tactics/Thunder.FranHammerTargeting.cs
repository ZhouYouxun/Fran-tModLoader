using FranMod.Content.Companions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FranMod.Content.Projectiles;

internal static class FranHammerTargeting
{
    // Called by the owning client at release. Companion actors use their own combat aim.
    public static NPC iHateAI_Select(Player owner)
    {
        Vector2 aim = FranCompanionContext.iHateAI_Aim(owner);
        NPC boss = null;
        NPC nearest = null;
        float bossDistance = float.MaxValue;
        float nearestDistance = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!iHateAI_CanTrack(npc) || !iHateAI_InSelectionView(owner, npc))
                continue;
            float juli = Vector2.DistanceSquared(aim, npc.Center);
            if (iHateAI_IsBoss(npc) && juli < bossDistance)
            {
                boss = npc;
                bossDistance = juli;
            }
            if (juli < nearestDistance)
            {
                nearest = npc;
                nearestDistance = juli;
            }
        }
        return boss ?? nearest;
    }

    // Cursor movement after launch must not redirect a hammer away from its selected enemy.
    public static NPC iHateAI_Resolve(Player owner, int currentIndex) => iHateAI_GetLockedTarget(currentIndex) ?? iHateAI_Select(owner);

    public static NPC iHateAI_GetLockedTarget(int index) =>
        index >= 0 && index < Main.npc.Length && iHateAI_CanTrack(Main.npc[index]) ? Main.npc[index] : null;

    private static bool iHateAI_InSelectionView(Player owner, NPC npc)
    {
        // Only the player's owning client has the relevant camera. Companion aim remains autonomous.
        if (Main.dedServ || FranCompanionContext.iHateAI_IsActor(owner))
            return true;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 xin = Main.screenPosition + screenSize * 0.5f;
        Vector2 halfSize = screenSize * 0.5f / Main.GameViewMatrix.Zoom;
        return npc.Right.X >= xin.X - halfSize.X && npc.Left.X <= xin.X + halfSize.X &&
            npc.Bottom.Y >= xin.Y - halfSize.Y && npc.Top.Y <= xin.Y + halfSize.Y;
    }

    private static bool iHateAI_CanTrack(NPC npc) => npc is not null && npc.active && !npc.friendly && npc.life > 0 &&
        !npc.dontTakeDamage && !npc.immortal && npc.CanBeChasedBy();

    private static bool iHateAI_IsBoss(NPC npc) => npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || iHateAI_HasBossRoot(npc);

    // Worm body/tail sections do not necessarily carry their head's boss flag.
    private static bool iHateAI_HasBossRoot(NPC npc) => npc.realLife >= 0 && npc.realLife < Main.npc.Length &&
        Main.npc[npc.realLife] is NPC root && root.active && root.boss;
}
