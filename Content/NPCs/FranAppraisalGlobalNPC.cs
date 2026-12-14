using FranMod.Content.Buffs;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Content.NPCs;

/// <summary>鉴定与毒魔术的 NPC 侧状态。鉴定目标记录在每名玩家的 FranStarPlayer，各端独立按相同规则计算（不额外发包）。</summary>
public sealed class FranAppraisalGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private static int venomMarksThisFrame;
    private static ulong venomFrame;

    /// <summary>鉴定：被标记的敌人受到所有来源（任意玩家的武器、召唤物、弹幕）伤害 ×1.1，Boss 同样 ×1.1。</summary>
    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (FranStarPlayer.iHateAI_IsMarked(npc.whoAmI))
            modifiers.FinalDamage *= 1.1f;
    }

    public override void PostAI(NPC npc)
    {
        int venom = ModContent.BuffType<FranParalyticVenomBuff>();
        if (!npc.HasBuff(venom)) return;
        // 位置修正而非速度连乘：等效移动 ×0.90 / Boss ×0.96。
        float slow = npc.boss ? .04f : .10f;
        npc.position -= npc.velocity * slow;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        int venom = ModContent.BuffType<FranParalyticVenomBuff>();
        if (!npc.HasBuff(venom)) return;
        drawColor = Color.Lerp(drawColor, new Color(176, 120, 230), .22f);
        if (venomFrame != Main.GameUpdateCount) { venomFrame = Main.GameUpdateCount; venomMarksThisFrame = 0; }
        if ((Main.GameUpdateCount + (ulong)npc.whoAmI) % 12 != 0 || venomMarksThisFrame >= 8) return;
        venomMarksThisFrame++;
        FranParticleSystem.iHateAI_Spawn(new FranToxicMoteParticle(npc.Center + Main.rand.NextVector2Circular(npc.width * .4f, npc.height * .4f),
            new Vector2(Main.rand.NextFloat(-.4f, .4f), -.9f), FranStarPalette.VenomAccent, .7f, 26));
    }
}
