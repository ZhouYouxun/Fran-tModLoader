using System;
using FranMod.Content.Players;
using FranMod.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Core.Graphics;

[Autoload(Side = ModSide.Client)]
public sealed class FranBarrierRechargeSystem : ModSystem
{
    public override void PostDrawTiles()
    {
        Player zhu = Main.LocalPlayer;
        if (Main.gameMenu || !zhu.active || zhu.dead)
            return;

        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        int skill = (int)FranSkill.MagicBarrier;
        int sheng = fran.SkillCooldowns[skill];
        int maxx = fran.SkillCooldownMaximums[skill];
        if (fran.iHateAI_GetSkillStacks(FranSkill.MagicBarrier) <= 0 || sheng <= 0 || maxx <= 0 ||
            FranAutoBarrierProjectile.iHateAI_IsActive(zhu))
            return;

        // A visual preview only: recharge never creates a projectile or grants protection.
        float jindu = MathHelper.Clamp(1f - sheng / (float)Math.Max(1, maxx), 0f, 1f);
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            FranBarrierRenderer.iHateAI_TryDraw(zhu.MountedCenter + new Vector2(0f, zhu.gfxOffY),
                jindu, 0f, Main.GlobalTimeWrappedHourly * 0.72f);
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }
}
