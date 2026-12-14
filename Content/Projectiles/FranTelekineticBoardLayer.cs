using FranMod.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

// Like vanilla's hoverboard, draw with the player, behind the feet, using seven vertical frames.
public sealed class FranTelekineticBoardLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Wings);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player ren = drawInfo.drawPlayer;
        return !ren.dead && !ren.mount.Active && !drawInfo.hideEntirePlayer &&
            !ren.GetModPlayer<FranPlayer>().HasExternalWings &&
            ren.GetModPlayer<FranPlayer>().TelekineticFlightVisualActive;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player ren = drawInfo.drawPlayer;
        Texture2D tu = ModContent.Request<Texture2D>("Fran/Textures/师父飞剑-Sheet").Value;
        Rectangle frame = tu.Frame(1, 7, 0, (int)(Main.GameUpdateCount / 6 % 7));
        // The deck surface is eight pixels below the frame top. Keep it touching the soles.
        Vector2 wei = (drawInfo.Position - Main.screenPosition +
            new Vector2(ren.width * 0.5f, ren.gravDir > 0f ? ren.height : 0f)).Floor();
        Vector2 yuan = new(frame.Width * 0.5f, ren.gravDir > 0f ? 8f : frame.Height - 8f);
        float visibility = (1f - drawInfo.shadow) * drawInfo.stealth;
        if (drawInfo.shadow == 0f)
        {
            float boing = 0.22f + 0.05f * (float)System.Math.Sin(Main.GameUpdateCount * 0.08);
            for (int i = 0; i < 4; i++) {
                Vector2 pian = (MathHelper.PiOver2 * i).ToRotationVector2();
                drawInfo.DrawDataCache.Add(new DrawData(tu, wei + pian, frame,
                    new Color(65, 140, 255, 0) * boing * visibility, ren.bodyRotation,
                    yuan, 1f, drawInfo.playerEffect, 0f));
            }
        }
        Color light = Color.Lerp(drawInfo.colorArmorBody, Color.White, 0.25f) * visibility;
        drawInfo.DrawDataCache.Add(new DrawData(tu, wei, frame, light,
            ren.bodyRotation, yuan, 1f, drawInfo.playerEffect, 0f));
    }
}
