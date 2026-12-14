using System;
using System.Collections.Generic;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FranMod.Content.Companions;

public sealed class FranCompanionUI : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => FranReleaseContent.CompanionsEnabled;
    private static int openId;
    private static bool previousRight, previousLeft;
    private static Rectangle panel;
    internal static bool IsOpen => openId != 0;
    internal static bool Hovering { get; private set; }
    internal static void iHateAI_Close() => openId = 0;
    private static string iHateAI_Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.Fran.Companion." + key, args);

    // Run before players use items, so right-clicking Fran cannot also activate a weapon/tile.
    public override void PreUpdatePlayers()
    {
        if (Main.dedServ || Main.gameMenu) return;
        iHateAI_UpdateInput();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        // Autopause stops world updates but the panel must remain usable and closable.
        if (Main.gamePaused && !Main.gameMenu) iHateAI_UpdateInput();
    }

    private static void iHateAI_UpdateInput()
    {
        bool right = Main.mouseRight && !previousRight;
        bool left = Main.mouseLeft && !previousLeft;
        previousRight = Main.mouseRight;
        previousLeft = Main.mouseLeft;
        Player ren = Main.LocalPlayer;
        if (!ren.active || ren.dead || Main.playerInventory)
        {
            iHateAI_Close(); Hovering = false; return;
        }
        FranCompanion own = FranCompanionSystem.iHateAI_FindOwned(ren.whoAmI);
        Hovering = own is not null && own.iHateAI_CanInteract(ren.whoAmI) &&
            new Rectangle((int)own.Projectile.position.X - 12, (int)own.Projectile.position.Y - 10,
                own.Projectile.width + 24, own.Projectile.height + 20).Contains(Main.MouseWorld.ToPoint());
        if (IsOpen && (own is null || own.SummonId != openId || !own.iHateAI_CanInteract(ren.whoAmI) || Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape)))
            iHateAI_Close();
        if (right && (Hovering || IsOpen))
        {
            openId = IsOpen ? 0 : own.SummonId;
            ren.controlUseTile = ren.controlUseItem = false;
            Main.mouseRightRelease = false;
        }
        if (Hovering || IsOpen)
        {
            ren.mouseInterface = true;
            ren.controlUseTile = false;
            if (IsOpen) ren.controlUseItem = false;
        }
        if (!IsOpen) return;
        panel = new Rectangle(Math.Max(10, (int)(Main.screenWidth / Main.UIScale - 370) / 2),
            Math.Max(10, (int)(Main.screenHeight / Main.UIScale - 448) / 2), 370, 448);
        Vector2 shu_biao = new(Main.mouseX / Main.UIScale, Main.mouseY / Main.UIScale);
        if (!left) return;
        if (!panel.Contains(shu_biao.ToPoint())) { iHateAI_Close(); return; }
        for (int row = 0; row < FranSkillInfo.Selectable.Length + 2; row++) {
            if (!iHateAI_Row(row).Contains(shu_biao.ToPoint())) continue;
            if (row == FranSkillInfo.Selectable.Length + 1)
            {
                FranCompanionSystem.iHateAI_Request(FranCompanionSystem.Command.Dismiss, openId);
                iHateAI_Close(); return;
            }
            FranSkill skill = row == 0 ? FranSkill.None : FranSkillInfo.Selectable[row - 1];
            if (skill != FranSkill.None && !FranSkillInfo.iHateAI_IsUnlocked(skill)) return;
            FranCompanionSystem.iHateAI_Request(FranCompanionSystem.Command.Tactic, openId, skill);
        }
    }

    private static Rectangle iHateAI_Row(int index) => new(panel.X + 12, panel.Y + 80 + index * 34, panel.Width - 24, 30);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index < 0) index = layers.Count;
        layers.Insert(index, new LegacyGameInterfaceLayer("Fran: Companion Tactics", iHateAI_Draw, InterfaceScaleType.UI));
    }

    private static bool iHateAI_Draw()
    {
        if (Main.gameMenu) return true;
        FranCompanion own = FranCompanionSystem.iHateAI_FindOwned(Main.myPlayer);
        if (own is null) return true;
        if (!IsOpen)
        {
            if (Hovering)
                Main.instance.MouseText(iHateAI_Text("Hover", own.Automatic ? iHateAI_Text("Automatic") : iHateAI_Text("Manual"),
                    FranSkillInfo.iHateAI_Name(own.ActiveTactic)));
            return true;
        }
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, panel, new Color(18, 23, 40, 240));
        Utils.DrawBorderString(Main.spriteBatch, iHateAI_Text("Title"), new Vector2(panel.X + 14, panel.Y + 12), new Color(160, 222, 255), .92f);
        Utils.DrawBorderString(Main.spriteBatch, iHateAI_Text("Current", FranSkillInfo.iHateAI_Name(own.ActiveTactic)),
            new Vector2(panel.X + 14, panel.Y + 40), Color.White, .72f);
        Utils.DrawBorderString(Main.spriteBatch, iHateAI_Text("Hint"), new Vector2(panel.X + 14, panel.Y + 60), Color.LightGray, .62f);
        Vector2 shu_biao = new(Main.mouseX / Main.UIScale, Main.mouseY / Main.UIScale);
        for (int row = 0; row < FranSkillInfo.Selectable.Length + 2; row++) {
            Rectangle area = iHateAI_Row(row);
            FranSkill tactic = row > 0 && row <= FranSkillInfo.Selectable.Length ? FranSkillInfo.Selectable[row - 1] : FranSkill.None;
            bool enabled = tactic == FranSkill.None || FranSkillInfo.iHateAI_IsUnlocked(tactic);
            bool selected = row == 0 ? own.Automatic : row <= FranSkillInfo.Selectable.Length && !own.Automatic && own.ManualTactic == tactic;
            Color background = selected ? new Color(45, 82, 106) : new Color(30, 36, 56);
            if (area.Contains(shu_biao.ToPoint()) && enabled) background = Color.Lerp(background, Color.SlateGray, .35f);
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, background);
            string label = row == 0 ? iHateAI_Text("Automatic") : row == FranSkillInfo.Selectable.Length + 1 ? iHateAI_Text("Dismiss") : FranSkillInfo.iHateAI_Name(tactic);
            if (!enabled) label += iHateAI_Text("Locked");
            else if (tactic == FranSkill.MagicBarrier) label += iHateAI_Text("ManualOnly");
            if (selected) label = "◆ " + label;
            Utils.DrawBorderString(Main.spriteBatch, label, new Vector2(area.X + 10, area.Y + 5),
                enabled ? Color.White : Color.Gray, .78f);
        }
        return true;
    }
}
