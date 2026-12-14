using System;
using System.Collections.Generic;
using FranMod.Content.Buffs;
using FranMod.Content.Config;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FranMod.Content.UI;

public sealed class FranUISystem : ModSystem
{
    private const float SkillIconDrawScale = 0.75f;
    private const string SkillIconRoot = "Fran/Textures/技能组图标/";
    private const string PureSwordsmanshipIcon = SkillIconRoot + "FranSkill_09_PureSwordsmanship";
    private const string UltimateIcon = SkillIconRoot + "FranSkill_10_Ultimate_BlackHeavenlyTiger";
    private static bool draggingUltimateGauge;
    private static bool previousGaugeMouseHeld;
    private static Vector2 ultimateGaugeDragOffset;

    public static bool IsWheelOpen => false;
    public override void OnWorldUnload() => draggingUltimateGauge = previousGaugeMouseHeld = false;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(i < 0 ? layers.Count : i,
            new LegacyGameInterfaceLayer("Fran: Potential", iHateAI_DrawHud, InterfaceScaleType.UI));
    }

    private static bool iHateAI_DrawHud()
    {
        if (Main.gameMenu || Main.LocalPlayer is null)
        {
            draggingUltimateGauge = false;
            previousGaugeMouseHeld = Mouse.GetState().LeftButton == ButtonState.Pressed;
            return true;
        }

        Player ren = Main.LocalPlayer;
        FranPlayer fran = ren.GetModPlayer<FranPlayer>();
        // Keep input and drawing inside the same UI-scaled layer, including during autopause.
        iHateAI_UpdateUltimateGaugeDrag(ren, fran);
        if (fran.FranMode && fran.UltimateUnlocked && !FranStarMapUISystem.Blocking && !ModContent.GetInstance<FranClientConfig>().HideUltimateGauge)
            iHateAI_DrawUltimateGauge(fran);
        return true;
    }

    private static void iHateAI_UpdateUltimateGaugeDrag(Player player, FranPlayer fran)
    {
        // Inventory and other vanilla UI can consume Main.mouseLeft before this layer draws.
        bool leftHeld = Mouse.GetState().LeftButton == ButtonState.Pressed;
        bool leftPressed = leftHeld && !previousGaugeMouseHeld;
        previousGaugeMouseHeld = leftHeld;
        FranClientConfig config = ModContent.GetInstance<FranClientConfig>();
        if (!fran.FranMode || !fran.UltimateUnlocked || config.HideUltimateGauge || !config.AllowUltimateGaugeDragging ||
            !Main.hasFocus || player.dead || Main.ingameOptionsWindow || Main.inFancyUI ||
            Main.mapFullscreen || FranEvolutionUISystem.IsOpen || FranStarMapUISystem.Blocking)
        {
            draggingUltimateGauge = false;
            return;
        }

        Rectangle gauge = iHateAI_GetUltimateGaugeRect(fran);
        Point shu_biao = Main.MouseScreen.ToPoint();
        bool miao = gauge.Contains(shu_biao);
        if (miao || draggingUltimateGauge)
        {
            Main.blockMouse = true;
            player.mouseInterface = true;
        }

        if (!draggingUltimateGauge && miao && leftPressed)
        {
            draggingUltimateGauge = true;
            ultimateGaugeDragOffset = Main.MouseScreen - gauge.TopLeft();
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.35f, Pitch = 0.1f });
        }

        if (!draggingUltimateGauge)
            return;
        if (!leftHeld)
        {
            draggingUltimateGauge = false;
            return;
        }

        Vector2 topLeft = Main.MouseScreen - ultimateGaugeDragOffset;
        topLeft.X = MathHelper.Clamp(topLeft.X, 8f, Math.Max(8f, Main.screenWidth - gauge.Width - 8f));
        topLeft.Y = MathHelper.Clamp(topLeft.Y, 8f, Math.Max(8f, Main.screenHeight - gauge.Height - 8f));
        Vector2 xin = topLeft + new Vector2(gauge.Width, gauge.Height) * 0.5f;
        fran.iHateAI_SetUltimateGaugeAnchor(new Vector2(xin.X / Math.Max(1f, Main.screenWidth),
            xin.Y / Math.Max(1f, Main.screenHeight)));
    }

    private static Rectangle iHateAI_GetUltimateGaugeRect(FranPlayer fran)
    {
        const int kuan = 188;
        const int gao = 22;
        Vector2 xin = new(fran.UltimateGaugeAnchor.X * Main.screenWidth,
            fran.UltimateGaugeAnchor.Y * Main.screenHeight);
        xin.X = MathHelper.Clamp(xin.X, kuan * 0.5f + 8f, Main.screenWidth - kuan * 0.5f - 8f);
        xin.Y = MathHelper.Clamp(xin.Y, gao * 0.5f + 8f, Main.screenHeight - gao * 0.5f - 8f);
        return new Rectangle((int)(xin.X - kuan * 0.5f), (int)(xin.Y - gao * 0.5f), kuan, gao);
    }

    private static readonly HudText hudText = new();

    private static void iHateAI_DrawUltimateGauge(FranPlayer fran)
    {
        Rectangle wai = iHateAI_GetUltimateGaugeRect(fran);
        Player ren = fran.Player;
        FranStarPlayer xing = ren.GetModPlayer<FranStarPlayer>();
        bool awakening = fran.PotentialActive && FranStarWorld.iHateAI_Has(FranStarId.Awakening);
        bool princess = awakening && FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening);
        bool afterglow = !fran.PotentialActive && ren.HasBuff(ModContent.BuffType<FranAfterglowDebuff>());
        float value = fran.PotentialActive
            ? fran.PotentialTicks / (float)Math.Max(1, FranStarPlayer.PotentialLength)
            : afterglow ? 0f : MathHelper.Clamp(fran.UltimateChargeTicks / (float)fran.SelectedUltimateChargeDuration, 0f, 1f);
        FranGaugeMode mode = princess ? FranGaugeMode.Princess : awakening ? FranGaugeMode.Awakening
            : fran.PotentialActive ? FranGaugeMode.Potential : afterglow ? FranGaugeMode.Afterglow
            : fran.UltimateReady ? FranGaugeMode.Ready : FranGaugeMode.Charging;
        int seconds = (fran.PotentialTicks + 59) / 60;
        string text = mode switch
        {
            FranGaugeMode.Princess => Language.GetTextValue("Mods.Fran.UI.PrincessActive", seconds),
            FranGaugeMode.Awakening => Language.GetTextValue("Mods.Fran.UI.AwakeningActive", seconds),
            FranGaugeMode.Potential => Language.GetTextValue("Mods.Fran.UI.PotentialActive", seconds),
            FranGaugeMode.Afterglow => Language.GetTextValue("Mods.Fran.UI.Afterglow", (ren.buffTime[ren.FindBuffIndex(ModContent.BuffType<FranAfterglowDebuff>())] + 59) / 60),
            FranGaugeMode.Ready => Language.GetTextValue(FranStarWorld.iHateAI_Has(FranStarId.Awakening) ? "Mods.Fran.UI.AwakeningReady" : "Mods.Fran.UI.UltimateReady"),
            _ => Language.GetTextValue("Mods.Fran.UI.UltimateCharge", (int)MathF.Floor(value * 100f))
        };
        FranHudState state = new()
        {
            Gauge = wai, Mode = mode, Value = value, Label = text, Time = Main.GlobalTimeWrappedHourly,
            ShowBlink = FranStarWorld.iHateAI_Has(FranStarId.Blink),
            BlinkCooldown = xing.BlinkCooldown / (float)FranStarPlayer.BlinkCooldownMax,
            BlinkSeconds = xing.BlinkCooldown / 60f,
            BlinkFlash = xing.BlinkReadyFlash,
            BlinkKey = iHateAI_ShortKey(ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.StarBlinkKey)),
            ShowDivine = FranStarWorld.iHateAI_Has(FranStarId.DivineWrath),
            DivineArmed = xing.DivineCooldown <= 0,
            ShowLaser = FranStarWorld.iHateAI_Has(FranStarId.Laser),
            LaserCharging = xing.LaserActive,
            LaserCooldown = xing.LaserCooldown / (float)Math.Max(1, xing.LaserCooldownTotal),
            LaserSeconds = xing.LaserCooldown / 60f,
            LaserFlash = xing.LaserReadyFlash,
            LaserKey = iHateAI_ShortKey(ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.StarLaserKey))
        };
        FranStarHudRenderer.iHateAI_Draw(Main.spriteBatch, TextureAssets.MagicPixel.Value,
            ModContent.Request<Texture2D>(UltimateIcon).Value, state, hudText);
    }

    private static string iHateAI_ShortKey(string key) => key switch
    {
        "OemTilde" => "~",
        null or "" => "",
        _ => key.Length > 2 ? key[..1] : key
    };

    private sealed class HudText : IFranStarText
    {
        public Vector2 iHateAI_Measure(string text, float scale) => FontAssets.MouseText.Value.MeasureString(text) * scale;
        public void iHateAI_Draw(string text, Vector2 position, Color color, float scale) =>
            Utils.DrawBorderString(Main.spriteBatch, text, position, color, scale);
    }

    // Keep legacy icons mapped by name, independently of enum order.
    internal static string iHateAI_SkillIconPath(FranSkill skill) => skill switch
    {
        FranSkill.TelekineticCatapult => SkillIconRoot + "FranSkill_01_TelekineticCatapult",
        FranSkill.SkillTaker => SkillIconRoot + "FranSkill_02_SkillTaker",
        FranSkill.MagicBarrier => SkillIconRoot + "FranSkill_03_MagicBarrier",
        FranSkill.MultipleBodyCreation => SkillIconRoot + "FranSkill_04_MultipleBodyCreation",
        FranSkill.BlueResonance => SkillIconRoot + "FranSkill_05_BlueResonance",
        FranSkill.ThunderChain => SkillIconRoot + "FranSkill_06_ThunderChain",
        FranSkill.PressurizedQuickdraw => SkillIconRoot + "FranSkill_07_PressurizedQuickdraw",
        FranSkill.ThorsHammer => SkillIconRoot + "FranSkill_08_ThorsHammer",
        _ => PureSwordsmanshipIcon
    };

    private static void iHateAI_DrawSkillIcon(Vector2 center, float size, string texturePath, Color tint,
        float opacity) {
        Texture2D tu = ModContent.Request<Texture2D>(texturePath).Value;
        int pixels = Math.Max(1, (int)MathF.Round(size * SkillIconDrawScale));
        Rectangle luodian = new((int)MathF.Round(center.X - pixels * 0.5f),
            (int)MathF.Round(center.Y - pixels * 0.5f), pixels, pixels);
        Main.spriteBatch.Draw(tu, luodian, tint * MathHelper.Clamp(opacity, 0f, 1f));
    }

    private static void iHateAI_DrawCentered(string text, Rectangle area, Color color, float scale) {
        Vector2 daxiao = FontAssets.MouseText.Value.MeasureString(text);
        float actualScale = Math.Min(scale, area.Width / Math.Max(1f, daxiao.X));
        Vector2 pos = new(area.Center.X - daxiao.X * actualScale * 0.5f, area.Center.Y - daxiao.Y * actualScale * 0.5f);
        Utils.DrawBorderString(Main.spriteBatch, text, pos, color, actualScale);
    }

    private static void iHateAI_DrawRect(Rectangle rectangle, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, rectangle, color);

    private static void iHateAI_DrawBorder(Rectangle rectangle, Color color, int thickness) {
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color);
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color);
        iHateAI_DrawRect(new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color);
        iHateAI_DrawRect(new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color);
    }

}
