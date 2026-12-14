using System;
using System.Collections.Generic;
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
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FranMod.Content.UI;

/// <summary>
/// 技能夺取者星图：自绘，任何时间都能打开。打开时镜头缓动上抬“望向天空”（只在 ModifyScreenPosition 里加垂直偏移，
/// 不写玩家位置/速度），同时压一层夜空遮罩让白天也看得清；关闭时镜头缓动回落，完全回到原来的跟随镜头。
/// 打开期间阻挡玩家输入（FranStarPlayer.SetControls + 鼠标拦截）。
/// </summary>
public sealed class FranStarMapUISystem : ModSystem
{
    private const int OpenTicks = 54, CloseTicks = 44;
    private const string Root = "Fran/Textures/";
    private static bool open;
    private static float gaze;
    private static ulong cameraTick = ulong.MaxValue;
    private static int hovered = -1, previousHovered = -2, selected = -1;
    private static bool closeHovered, backHovered;
    // 放大查看：detail = 被放大的 Boss 星座；zoom 0..1 由 zoomingIn 决定方向（进 26 帧，出 22 帧）。
    private static int detail = -1;
    private static float zoom;
    private static bool zoomingIn;
    private static readonly float[] flash = new float[(int)FranStarBoss.MoonLord + 1];
    private static readonly byte[] levels = new byte[FranStarInfo.Count];
    private static readonly bool[] bossDefeated = new bool[(int)FranStarBoss.MoonLord + 1];
    private static readonly Dictionary<string, string> textCache = new();
    private static GameCulture cachedCulture;
    private static FranStarMapTextures textures;
    private static readonly GameText Text = new();

    public static bool IsOpen => open;
    public static float CameraWeight => iHateAI_Ease(gaze);
    /// <summary>打开中或镜头尚未回落到 20% 以下时阻挡输入。</summary>
    public static bool Blocking => open || gaze > .2f;
    private static float iHateAI_Ease(float t) => t * t * (3f - 2f * t);
    private static bool ExitRequested => Main.playerInventory || Main.mapFullscreen || Main.ingameOptionsWindow || Main.inFancyUI;

    public static void iHateAI_Toggle()
    {
        if (open) iHateAI_Close(false);
        else iHateAI_Open();
    }

    public static void iHateAI_Open()
    {
        if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is null || Main.LocalPlayer.dead) return;
        Main.playerInventory = false;
        Main.CloseNPCChatOrSign();
        open = true;
        hovered = -1;
        previousHovered = -2;
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = .7f, Pitch = -.08f });
    }

    public static void iHateAI_Close(bool silent)
    {
        if (open && !silent) SoundEngine.PlaySound(SoundID.MenuClose with { Volume = .6f });
        open = false;
        hovered = -1;
        zoomingIn = false;
    }

    private static void iHateAI_OpenDetail(int boss) {
        detail = boss;
        zoomingIn = true;
        SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = .5f, Pitch = .25f });
    }

    private static void iHateAI_CloseDetail() {
        if (!zoomingIn) return;
        zoomingIn = false;
        SoundEngine.PlaySound(SoundID.MenuClose with { Volume = .45f, Pitch = .2f });
    }

    internal static void iHateAI_FlashNewStars(uint added)
    {
        // 新点亮的技能星 / 强化 → 对应 Boss 星座重新描绘连线并闪光。
        for (int i = 0; i < FranStarInfo.Count; i++)
            if ((added & (1u << i)) != 0) flash[(int)FranStarInfo.Stars[i].Boss] = 1f;
        for (int k = 0; k < FranStarWorld.UpgradeOrder.Length; k++)
            if ((added & (1u << (FranStarInfo.Count + k))) != 0)
                flash[(int)FranStarInfo.iHateAI_Get(FranStarWorld.UpgradeOrder[k]).UpgradeBoss] = 1f;
    }

    private static void iHateAI_ResetScene()
    {
        open = false;
        gaze = 0f;
        hovered = selected = -1;
        detail = -1;
        zoom = 0f;
        zoomingIn = false;
        cameraTick = ulong.MaxValue;
        Array.Clear(flash);
    }

    public override void OnWorldUnload() => iHateAI_ResetScene();
    public override void Unload()
    {
        iHateAI_ResetScene();
        if (textures is { } owned) Main.QueueMainThreadAction(owned.iHateAI_DisposeMasks);
        textures = null;
        textCache.Clear();
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || gaze <= 0f && !open) return;
        Player ren = Main.LocalPlayer;
        if (ren is null || !ren.active || ren.dead || ren.ghost) { iHateAI_ResetScene(); return; }
        if (open && ExitRequested) iHateAI_Close(true);
        if (cameraTick != Main.GameUpdateCount)
        {
            cameraTick = Main.GameUpdateCount;
            gaze = MathHelper.Clamp(gaze + (open ? 1f / OpenTicks : -1f / CloseTicks), 0f, 1f);
            for (int i = 0; i < flash.Length; i++) flash[i] = Math.Max(0f, flash[i] - 1f / 40f);
            zoom = MathHelper.Clamp(zoom + (zoomingIn ? 1f / 26f : -1f / 22f), 0f, 1f);
            if (zoom <= 0f && !zoomingIn) detail = -1;
        }
        float lift = MathHelper.Clamp(Main.screenHeight * .52f, 300f, 680f);
        Main.screenPosition.Y -= Math.Min(Math.Max(0f, Main.screenPosition.Y), lift * CameraWeight);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        bool escape = Main.keyState.IsKeyDown(Keys.Escape) && !Main.oldKeyState.IsKeyDown(Keys.Escape);
        if (open && escape && zoomingIn) { iHateAI_CloseDetail(); Main.playerInventory = false; return; }
        if (open && (ExitRequested || escape))
            iHateAI_Close(false);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (gaze > .2f)
            foreach (GameInterfaceLayer layer in layers)
                if (layer.Name is "Vanilla: Map / Minimap" or "Vanilla: Hotbar" or "Vanilla: Resource Bars" or "Vanilla: Info Accessories Bar" or "Fran: Potential")
                    layer.Active = false;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index,
            new LegacyGameInterfaceLayer("Fran: Star Map", iHateAI_DrawInterface, InterfaceScaleType.None));
    }

    private static string iHateAI_L(string key) {
        if (cachedCulture != Language.ActiveCulture) { textCache.Clear(); cachedCulture = Language.ActiveCulture; }
        if (!textCache.TryGetValue(key, out string value))
            textCache[key] = value = Language.GetTextValue("Mods.Fran.StarMap." + key);
        return value;
    }

    private static FranStarMapTextures iHateAI_Textures() => textures ??= FranStarMapTextures.iHateAI_Create(
        TextureAssets.MagicPixel.Value,
        ModContent.Request<Texture2D>(Root + "Particles/BloomRing", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value,
        ModContent.Request<Texture2D>(Root + "KsTexture/magic_05", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value);

    private static bool iHateAI_DrawInterface()
    {
        if (Main.dedServ || Main.gameMenu || gaze <= 0f) return true;
        Player ren = Main.LocalPlayer;
        Vector2 viewport = new(Main.screenWidth, Main.screenHeight);
        if (viewport.X <= 0f || viewport.Y <= 0f) return true;
        float preferred = Math.Max(.25f, Main.UIScale) * MathHelper.Clamp(viewport.Y / 1080f, 1f, 2.5f);
        float fit = Math.Min(preferred, Math.Min(viewport.X / 1160f, viewport.Y / 740f));
        Matrix transform = Matrix.CreateScale(fit);
        Vector2 daxiao = viewport / fit;
        float tou = iHateAI_Ease(MathHelper.Clamp((gaze - .17f) / .73f, 0f, 1f));
        Rectangle canvas = FranStarMapRenderer.iHateAI_GetCanvas(daxiao, gaze);
        Vector2 shu_biao = new Vector2(Main.mouseX, Main.mouseY) / fit;

        for (int i = 0; i < FranStarInfo.Count; i++) {
            FranStarId id = (FranStarId)i;
            levels[i] = (byte)(!FranStarWorld.iHateAI_Has(id) ? 0 : FranStarWorld.iHateAI_Upgraded(id) ? 2 : 1);
        }
        for (int b = 0; b < bossDefeated.Length; b++) bossDefeated[b] = FranStarWorld.iHateAI_Defeated((FranStarBoss)b);

        bool interactive = open && tou >= .6f;
        bool inDetail = detail >= 1;
        hovered = interactive && !inDetail ? FranStarMapRenderer.iHateAI_HitTest(canvas, shu_biao) : -1;
        closeHovered = interactive && FranStarMapRenderer.iHateAI_CloseButton(canvas).Contains(shu_biao.ToPoint());
        backHovered = interactive && inDetail && FranStarMapRenderer.iHateAI_BackButton(canvas).Contains(shu_biao.ToPoint());
        if (Blocking)
        {
            ren.mouseInterface = true;
            Main.blockMouse = true;
            PlayerInput.LockVanillaMouseScroll("Fran/StarMap");
        }
        if (hovered != previousHovered)
        {
            if (hovered >= 1) SoundEngine.PlaySound(SoundID.MenuTick with { Volume = .32f, Pitch = .2f });
            previousHovered = hovered;
        }
        if (interactive && Main.mouseLeft && Main.mouseLeftRelease)
        {
            Main.mouseLeftRelease = false;
            if (closeHovered) { iHateAI_Close(false); }
            else if (inDetail)
            {
                // 放大视图里：返回按钮或星座外（且不在下方说明栏）点击 → 缩回总览；星座内的星星不可交互。
                bool onConstellation = FranStarMapRenderer.iHateAI_DetailContains(canvas, detail, shu_biao);
                bool onPanel = FranStarMapRenderer.iHateAI_Bar(canvas, 1f).Contains(shu_biao.ToPoint());
                if (backHovered || (!onConstellation && !onPanel)) iHateAI_CloseDetail();
            }
            else if (hovered >= 1)
            {
                selected = hovered;
                iHateAI_OpenDetail(hovered);
            }
            else if (!canvas.Contains(shu_biao.ToPoint())) iHateAI_Close(false);
        }
        if (interactive && Main.mouseRight && Main.mouseRightRelease)
        {
            Main.mouseRightRelease = false;
            if (inDetail && zoomingIn) iHateAI_CloseDetail();
            else if (!inDetail) iHateAI_Close(false);
        }

        FranStarPlayer star = ren.GetModPlayer<FranStarPlayer>();
        FranStarMapState state = new()
        {
            Gaze = gaze, Opacity = tou, Time = Main.GlobalTimeWrappedHourly, Hovered = hovered, Selected = selected,
            Levels = levels, Flash = flash, BossDefeated = bossDefeated, CloseHovered = closeHovered,
            Detail = detail, Zoom = zoom, BackHovered = backHovered,
            BlinkKey = iHateAI_ShortKey(ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.StarBlinkKey)),
            MapKey = ShiFu.iHateAI_GetAssignedKeyOrUnbound(FranModMain.StarMapKey)
        };
        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        try
        {
            FranStarMapRenderer.iHateAI_Draw(sb, iHateAI_Textures(), transform, daxiao, state, Text, iHateAI_L);
        }
        finally
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Matrix.Identity);
        }
        if (hovered >= 1 && interactive)
            Main.instance.MouseText(iHateAI_L($"Constellations.{(FranStarBoss)hovered}.Name") + " · " + iHateAI_L($"Bosses.{(FranStarBoss)hovered}"));
        return true;
    }

    internal static string iHateAI_ShortKey(string key) => key == "OemTilde" ? "~" : key ?? string.Empty;

    private sealed class GameText : IFranStarText
    {
        public Vector2 iHateAI_Measure(string text, float scale) => FontAssets.MouseText.Value.MeasureString(text) * scale;
        public void iHateAI_Draw(string text, Vector2 position, Color color, float scale) =>
            Utils.DrawBorderString(Main.spriteBatch, text, position, color, scale);
    }
}
