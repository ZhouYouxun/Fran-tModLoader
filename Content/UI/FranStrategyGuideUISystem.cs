using System;
using System.Collections.Generic;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FranMod.Content.UI;

[Autoload(Side = ModSide.Client)]
public sealed class FranStrategyGuideUISystem : ModSystem
{
    private const int MinimumSlots = 2;
    private const int MaximumSlots = 4;
    private const int OuterPadding = 16;
    private const int CardGap = 8;
    private const string TextRoot = "Mods.Fran.StrategyGuide";

    private static readonly GuideEntry[] TwoSlotEntries =
    [
        new("Page2.Entry1", FranSkill.TelekineticCatapult, FranSkill.TelekineticCatapult),
        new("Page2.Entry2", FranSkill.SkillTaker, FranSkill.SkillTaker),
        new("Page2.Entry3", FranSkill.MagicBarrier, FranSkill.MagicBarrier),
        new("Page2.Entry4", FranSkill.BlueResonance, FranSkill.BlueResonance),
        new("Page2.Entry5", FranSkill.TelekineticCatapult, FranSkill.SkillTaker),
        new("Page2.Entry6", FranSkill.MagicBarrier, FranSkill.BlueResonance)
    ];

    private static readonly GuideEntry[] ThreeSlotEntries =
    [
        new("Page3.Entry1", FranSkill.SkillTaker, FranSkill.SkillTaker, FranSkill.SkillTaker),
        new("Page3.Entry2", FranSkill.BlueResonance, FranSkill.BlueResonance, FranSkill.BlueResonance),
        new("Page3.Entry3", FranSkill.SkillTaker, FranSkill.SkillTaker, FranSkill.TelekineticCatapult),
        new("Page3.Entry4", FranSkill.MagicBarrier, FranSkill.MagicBarrier, FranSkill.BlueResonance),
        new("Page3.Entry5", FranSkill.MultipleBodyCreation, FranSkill.MultipleBodyCreation,
            FranSkill.PressurizedQuickdraw),
        new("Page3.Entry6", FranSkill.TelekineticCatapult, FranSkill.SkillTaker, FranSkill.MagicBarrier)
    ];

    private static readonly GuideEntry[] FourSlotEntries =
    [
        new("Page4.Entry1", FranSkill.TelekineticCatapult, FranSkill.TelekineticCatapult,
            FranSkill.TelekineticCatapult, FranSkill.TelekineticCatapult),
        new("Page4.Entry2", FranSkill.SkillTaker, FranSkill.SkillTaker,
            FranSkill.SkillTaker, FranSkill.SkillTaker),
        new("Page4.Entry3", FranSkill.MagicBarrier, FranSkill.MagicBarrier,
            FranSkill.MagicBarrier, FranSkill.MagicBarrier),
        new("Page4.Entry4", FranSkill.PressurizedQuickdraw, FranSkill.PressurizedQuickdraw,
            FranSkill.PressurizedQuickdraw, FranSkill.PressurizedQuickdraw),
        new("Page4.Entry5", FranSkill.SkillTaker, FranSkill.SkillTaker,
            FranSkill.TelekineticCatapult, FranSkill.BlueResonance),
        new("Page4.Entry6", FranSkill.MagicBarrier, FranSkill.MagicBarrier,
            FranSkill.BlueResonance, FranSkill.BlueResonance),
        new("Page4.Entry7", FranSkill.MultipleBodyCreation, FranSkill.MultipleBodyCreation,
            FranSkill.PressurizedQuickdraw, FranSkill.PressurizedQuickdraw),
        new("Page4.Entry8", FranSkill.TelekineticCatapult, FranSkill.SkillTaker,
            FranSkill.MagicBarrier, FranSkill.BlueResonance)
    ];

    private static bool visible;
    private static bool previousMouseLeft;
    private static bool previousMouseRight;
    private static int viewedSlots = MinimumSlots;

    public static bool iHateAI_Toggle()
    {
        visible = !visible;
        previousMouseLeft = Main.mouseLeft;
        previousMouseRight = Main.mouseRight;
        if (visible)
            viewedSlots = Math.Clamp(FranBalance.iHateAI_GetAvailableTacticSlots(), MinimumSlots, MaximumSlots);
        return visible;
    }

    public override void OnWorldUnload() => iHateAI_ResetState();
    public override void Unload() => iHateAI_ResetState();

    public override void UpdateUI(GameTime gameTime)
    {
        bool mouseLeft = Main.mouseLeft;
        bool mouseRight = Main.mouseRight;
        bool leftPressed = mouseLeft && !previousMouseLeft;
        bool rightPressed = mouseRight && !previousMouseRight;
        previousMouseLeft = mouseLeft;
        previousMouseRight = mouseRight;

        if (!visible || Main.gameMenu)
            return;

        Player ren = Main.LocalPlayer;
        if (!ren.active || ren.dead || Main.playerInventory ||
            ren.HeldItem.type != ModContent.ItemType<StrategyGuideBook>())
        {
            iHateAI_Close(silent: true);
            return;
        }

        Main.blockMouse = true;
        ren.mouseInterface = true;
        PlayerInput.LockVanillaMouseScroll("FranStrategyGuide");

        if (rightPressed)
        {
            iHateAI_Close();
            return;
        }

        if (!leftPressed)
            return;

        Rectangle kuang = iHateAI_GetPanelRectangle();
        Point shu_biao = Main.MouseScreen.ToPoint();
        if (iHateAI_GetCloseButton(kuang).Contains(shu_biao))
        {
            iHateAI_Close();
            return;
        }

        for (int slotCount = MinimumSlots; slotCount <= MaximumSlots; slotCount++) {
            if (!iHateAI_GetTabRectangle(kuang, slotCount).Contains(shu_biao))
                continue;
            viewedSlots = slotCount;
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f, Pitch = 0.12f });
            return;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer =>
            layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (index < 0)
            index = layers.Count;
        layers.Insert(index, new LegacyGameInterfaceLayer("Fran: Strategy Guide", iHateAI_DrawInterface,
            InterfaceScaleType.UI));
    }

    private static bool iHateAI_DrawInterface()
    {
        if (!visible || Main.gameMenu)
            return true;

        Rectangle kuang = iHateAI_GetPanelRectangle();
        Point shu_biao = Main.MouseScreen.ToPoint();
        bool combinationsAllowed = FranPlayer.TacticCombinationsAllowed;
        int currentSlots = combinationsAllowed
            ? Math.Clamp(FranBalance.iHateAI_GetAvailableTacticSlots(), MinimumSlots, MaximumSlots)
            : 0;

        iHateAI_DrawRect(new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Color(0, 3, 8, 145));
        iHateAI_DrawRect(kuang, new Color(5, 10, 18, 246));
        iHateAI_DrawBorder(kuang, new Color(92, 188, 229), 2);
        iHateAI_DrawRect(new Rectangle(kuang.X + 3, kuang.Y + 3, kuang.Width - 6, 2),
            new Color(170, 115, 255) * 0.72f);

        Rectangle close = iHateAI_GetCloseButton(kuang);
        bool closeHovered = close.Contains(shu_biao);
        iHateAI_DrawRect(close, closeHovered ? new Color(108, 48, 68) : new Color(40, 30, 48));
        iHateAI_DrawBorder(close, closeHovered ? new Color(255, 155, 178) : new Color(139, 102, 151), 1);
        iHateAI_DrawCentered("×", close, Color.White, 0.72f);

        iHateAI_DrawCentered(Language.GetTextValue($"{TextRoot}.Title"),
            new Rectangle(kuang.X + 48, kuang.Y + 8, kuang.Width - 96, 25),
            new Color(224, 245, 255), 0.78f);
        iHateAI_DrawCentered(Language.GetTextValue($"{TextRoot}.Subtitle"),
            new Rectangle(kuang.X + 42, kuang.Y + 32, kuang.Width - 84, 20),
            new Color(145, 184, 204), 0.50f);

        for (int slotCount = MinimumSlots; slotCount <= MaximumSlots; slotCount++)
            iHateAI_DrawTab(kuang, slotCount, currentSlots, shu_biao);

        Rectangle structure = iHateAI_GetStructureRectangle(kuang);
        iHateAI_DrawRect(structure, new Color(14, 24, 36, 235));
        iHateAI_DrawBorder(structure, new Color(72, 132, 164), 1);
        string status = combinationsAllowed
            ? Language.GetTextValue($"{TextRoot}.CurrentStatus", currentSlots, viewedSlots)
            : Language.GetTextValue($"{TextRoot}.SingleModeStatus", viewedSlots);
        iHateAI_DrawText(status, new Vector2(structure.X + 10, structure.Y + 5),
            new Color(244, 211, 116), 0.52f, structure.Width - 20);
        iHateAI_DrawWrapped(Language.GetTextValue($"{TextRoot}.Page{viewedSlots}.Structure"),
            new Rectangle(structure.X + 10, structure.Y + 27, structure.Width - 20, structure.Height - 30),
            new Color(202, 222, 232), 0.50f, 2);

        GuideEntry[] entries = iHateAI_GetEntries(viewedSlots);
        Rectangle cardArea = iHateAI_GetCardArea(kuang);
        int rows = (entries.Length + 1) / 2;
        int cardWidth = (cardArea.Width - CardGap) / 2;
        int cardHeight = (cardArea.Height - CardGap * (rows - 1)) / rows;
        for (int i = 0; i < entries.Length; i++) {
            int column = i % 2;
            int row = i / 2;
            Rectangle card = new(cardArea.X + column * (cardWidth + CardGap),
                cardArea.Y + row * (cardHeight + CardGap), cardWidth, cardHeight);
            iHateAI_DrawEntry(entries[i], card, card.Contains(shu_biao));
        }

        Rectangle summary = iHateAI_GetSummaryRectangle(kuang);
        iHateAI_DrawRect(summary, new Color(18, 14, 31, 240));
        iHateAI_DrawBorder(summary, new Color(151, 105, 218), 1);
        iHateAI_DrawCentered(Language.GetTextValue($"{TextRoot}.FullLoadoutTitle"),
            new Rectangle(summary.X + 8, summary.Y + 3, summary.Width - 16, 20),
            new Color(224, 185, 255), 0.55f);
        iHateAI_DrawWrappedCentered(Language.GetTextValue(combinationsAllowed ? $"{TextRoot}.FullLoadoutSummary" : $"{TextRoot}.SingleModeSummary"),
            new Rectangle(summary.X + 12, summary.Y + 23, summary.Width - 24, summary.Height - 27),
            new Color(215, 226, 236), 0.47f, 3);

        iHateAI_DrawCentered(Language.GetTextValue($"{TextRoot}.CloseHint"),
            new Rectangle(kuang.X + 20, kuang.Bottom - 23, kuang.Width - 40, 18),
            new Color(112, 145, 161), 0.44f);
        return true;
    }

    private static void iHateAI_DrawTab(Rectangle panel, int slotCount, int currentSlots, Point mouse)
    {
        Rectangle tab = iHateAI_GetTabRectangle(panel, slotCount);
        bool selected = viewedSlots == slotCount;
        bool miao = tab.Contains(mouse);
        Color liang = slotCount switch
        {
            2 => new Color(84, 183, 235),
            3 => new Color(145, 116, 232),
            _ => new Color(242, 185, 89)
        };
        Color back = selected ? Color.Lerp(new Color(22, 29, 42), liang, 0.28f) : new Color(25, 31, 42);
        if (miao)
            back = Color.Lerp(back, new Color(82, 92, 112), 0.40f);
        iHateAI_DrawRect(tab, back);
        iHateAI_DrawBorder(tab, selected ? liang : new Color(74, 85, 103), selected ? 2 : 1);
        string label = Language.GetTextValue($"{TextRoot}.Tabs.Slots{slotCount}");
        if (slotCount == currentSlots)
            label = Language.GetTextValue($"{TextRoot}.Tabs.Current", label);
        iHateAI_DrawCentered(label, tab, selected ? Color.White : new Color(185, 199, 211), 0.54f);
    }

    private static void iHateAI_DrawEntry(GuideEntry entry, Rectangle card, bool hovered)
    {
        Color liang = FranSkillInfo.iHateAI_Color(entry.Skills[0]);
        Color back = hovered ? new Color(27, 38, 53, 248) : new Color(12, 20, 30, 242);
        iHateAI_DrawRect(card, back);
        iHateAI_DrawBorder(card, hovered ? Color.Lerp(liang, Color.White, 0.28f) : liang * 0.72f,
            hovered ? 2 : 1);

        const int iconSize = 22;
        const int iconGap = 3;
        int iconsWidth = entry.Skills.Length * iconSize + (entry.Skills.Length - 1) * iconGap;
        int iconsX = card.Right - 8 - iconsWidth;
        for (int i = 0; i < entry.Skills.Length; i++) {
            Rectangle iconBack = new(iconsX + i * (iconSize + iconGap), card.Y + 7, iconSize, iconSize);
            iHateAI_DrawRect(iconBack, new Color(4, 8, 14, 220));
            iHateAI_DrawBorder(iconBack, FranSkillInfo.iHateAI_Color(entry.Skills[i]) * 0.64f, 1);
            iHateAI_DrawSkillIcon(entry.Skills[i], iconBack);
        }

        string title = Language.GetTextValue($"{TextRoot}.{entry.Key}.Title");
        iHateAI_DrawText(title, new Vector2(card.X + 9, card.Y + 8),
            Color.Lerp(liang, Color.White, 0.48f), 0.56f,
            Math.Max(70, iconsX - card.X - 15));

        int bodyTop = card.Y + 34;
        iHateAI_DrawWrapped(Language.GetTextValue($"{TextRoot}.{entry.Key}.Body"),
            new Rectangle(card.X + 9, bodyTop, card.Width - 18, card.Bottom - bodyTop - 5),
            new Color(210, 224, 234), card.Height < 92 ? 0.43f : 0.48f,
            card.Height < 92 ? 2 : 3);
    }

    private static void iHateAI_DrawSkillIcon(FranSkill skill, Rectangle area) {
        Texture2D tu = ModContent.Request<Texture2D>(FranUISystem.iHateAI_SkillIconPath(skill)).Value;
        int daxiao = Math.Min(area.Width - 2, area.Height - 2);
        Rectangle luodian = new(area.Center.X - daxiao / 2, area.Center.Y - daxiao / 2, daxiao, daxiao);
        Main.spriteBatch.Draw(tu, luodian, Color.White);
    }

    private static GuideEntry[] iHateAI_GetEntries(int slotCount) => slotCount switch
    {
        2 => TwoSlotEntries,
        3 => ThreeSlotEntries,
        _ => FourSlotEntries
    };

    private static Rectangle iHateAI_GetPanelRectangle() {
        int kuan = Math.Min(940, Math.Max(620, Main.screenWidth - 32));
        int gao = Math.Min(690, Math.Max(520, Main.screenHeight - 32));
        return new Rectangle((Main.screenWidth - kuan) / 2, (Main.screenHeight - gao) / 2,
            kuan, gao);
    }

    private static Rectangle iHateAI_GetCloseButton(Rectangle panel) =>
        new(panel.Right - 38, panel.Y + 9, 27, 25);

    private static Rectangle iHateAI_GetTabRectangle(Rectangle panel, int slotCount) {
        const int gap = 8;
        int kuan = (panel.Width - OuterPadding * 2 - gap * 2) / 3;
        return new Rectangle(panel.X + OuterPadding + (slotCount - MinimumSlots) * (kuan + gap),
            panel.Y + 58, kuan, 32);
    }

    private static Rectangle iHateAI_GetStructureRectangle(Rectangle panel) =>
        new(panel.X + OuterPadding, panel.Y + 98, panel.Width - OuterPadding * 2, 64);

    private static Rectangle iHateAI_GetCardArea(Rectangle panel) =>
        new(panel.X + OuterPadding, panel.Y + 170, panel.Width - OuterPadding * 2,
            panel.Height - 170 - 104);

    private static Rectangle iHateAI_GetSummaryRectangle(Rectangle panel) =>
        new(panel.X + OuterPadding, panel.Bottom - 96, panel.Width - OuterPadding * 2, 68);

    private static void iHateAI_Close(bool silent = false) {
        if (!visible)
            return;
        visible = false;
        if (!silent)
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.58f, Pitch = 0.04f });
    }

    private static void iHateAI_ResetState() {
        visible = false;
        previousMouseLeft = Main.mouseLeft;
        previousMouseRight = Main.mouseRight;
        viewedSlots = MinimumSlots;
    }

    private static void iHateAI_DrawText(string text, Vector2 position, Color color, float scale, float maxWidth) {
        Vector2 daxiao = FontAssets.MouseText.Value.MeasureString(text);
        float actualScale = Math.Min(scale, maxWidth / Math.Max(1f, daxiao.X));
        Utils.DrawBorderString(Main.spriteBatch, text, position, color, actualScale);
    }

    private static void iHateAI_DrawCentered(string text, Rectangle area, Color color, float scale) {
        Vector2 daxiao = FontAssets.MouseText.Value.MeasureString(text);
        float actualScale = Math.Min(scale, (area.Width - 6f) / Math.Max(1f, daxiao.X));
        Vector2 wei = area.Center.ToVector2() - daxiao * actualScale * 0.5f;
        Utils.DrawBorderString(Main.spriteBatch, text, wei, color, actualScale);
    }

    private static void iHateAI_DrawWrapped(string text, Rectangle area, Color color, float scale, int maxLines)
    {
        List<string> lines = iHateAI_WrapText(text, area.Width, scale);
        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
            lines[^1] = lines[^1].TrimEnd('…') + "…";
        }
        float lineHeight = FontAssets.MouseText.Value.MeasureString("国").Y * scale;
        float y = area.Y;
        foreach (string line in lines) {
            Utils.DrawBorderString(Main.spriteBatch, line, new Vector2(area.X, y), color, scale);
            y += lineHeight;
        }
    }

    private static void iHateAI_DrawWrappedCentered(string text, Rectangle area, Color color, float scale,
        int maxLines)
    {
        List<string> lines = iHateAI_WrapText(text, area.Width, scale);
        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
            lines[^1] = lines[^1].TrimEnd('…') + "…";
        }
        float lineHeight = FontAssets.MouseText.Value.MeasureString("国").Y * scale;
        float y = area.Center.Y - lines.Count * lineHeight * 0.5f;
        foreach (string line in lines) {
            Vector2 daxiao = FontAssets.MouseText.Value.MeasureString(line) * scale;
            Utils.DrawBorderString(Main.spriteBatch, line,
                new Vector2(area.Center.X - daxiao.X * 0.5f, y), color, scale);
            y += lineHeight;
        }
    }

    private static List<string> iHateAI_WrapText(string text, float maxWidth, float scale) {
        List<string> lines = [];
        string sheng = text.Trim();
        while (sheng.Length > 0) {
            int bestLength = 1;
            int lastWhitespace = -1;
            for (int i = 0; i < sheng.Length; i++) {
                if (char.IsWhiteSpace(sheng[i]))
                    lastWhitespace = i;
                if (FontAssets.MouseText.Value.MeasureString(sheng[..(i + 1)]).X * scale <= maxWidth)
                {
                    bestLength = i + 1;
                    continue;
                }
                if (lastWhitespace > 0)
                    bestLength = lastWhitespace;
                break;
            }
            string line = sheng[..bestLength].Trim();
            lines.Add(line.Length == 0 ? sheng[..1] : line);
            sheng = sheng[bestLength..].TrimStart();
        }
        return lines;
    }

    private static void iHateAI_DrawRect(Rectangle rectangle, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, rectangle, color);

    private static void iHateAI_DrawBorder(Rectangle rectangle, Color color, int thickness) {
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color);
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color);
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color);
        iHateAI_DrawRect(new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color);
    }

    private sealed class GuideEntry
    {
        public string Key { get; }
        public FranSkill[] Skills { get; }

        public GuideEntry(string key, params FranSkill[] skills)
        {
            Key = key;
            Skills = skills;
        }
    }
}
