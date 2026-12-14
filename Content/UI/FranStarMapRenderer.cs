using System;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Content.UI;

public interface IFranStarText
{
    Vector2 iHateAI_Measure(string text, float scale);
    void iHateAI_Draw(string text, Vector2 position, Color color, float scale);
}

public sealed class FranStarMapTextures
{
    public Texture2D Pixel, Sparkle, Line, Bloom, Cap, Ring, Hover;

    // 白底只动透明度，不然星星边边一乘又暗一截。
    // Один комплект на устройство. Звёзд много, лишних текстур не надо.
    public static FranStarMapTextures iHateAI_Create(Texture2D pixel, Texture2D ring, Texture2D hover)
    {
        Texture2D iHateAI_Mask(int w, int h, Func<float, float, float> profile)
        {
            Color[] data = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    data[x + y * w] = new Color(1f, 1f, 1f, Math.Clamp(profile((x + .5f) * 2f / w - 1f,
                        (y + .5f) * 2f / h - 1f), 0f, 1f));
            var texture = new Texture2D(pixel.GraphicsDevice, w, h);
            texture.SetData(data);
            return texture;
        }
        static float iHateAI_Ray(float along, float across)
        {
            float v = 1f - Math.Abs(along);
            float d = across / (.012f + .21f * v * v * v * v);
            return MathF.Exp(-d * d) * Math.Min(1f, v * 2f);
        }
        static float iHateAI_Beam(float r2) => .76f * MathF.Exp(-100f * r2) + .28f * MathF.Exp(-6f * r2);
        return new FranStarMapTextures
        {
            Pixel = pixel, Ring = ring, Hover = hover,
            Sparkle = iHateAI_Mask(96, 96, (x, y) => iHateAI_Ray(x, y) + iHateAI_Ray(y, x)),
            Bloom = iHateAI_Mask(128, 128, (x, y) => .65f * MathF.Exp(-12f * (x*x+y*y)) + .35f * MathF.Exp(-52f * (x*x+y*y))),
            Line = iHateAI_Mask(2, 64, (_, y) => iHateAI_Beam(y*y)),
            Cap = iHateAI_Mask(64, 64, (x, y) => iHateAI_Beam(x*x+y*y))
        };
    }

    public void iHateAI_DisposeMasks()
    {
        Sparkle.Dispose();
        Bloom.Dispose();
        Line.Dispose();
        Cap.Dispose();
    }
}

public struct FranStarMapState
{
    public float Gaze;          // 镜头权重（未缓动的 0..1，内部再做 smoothstep）
    public float Opacity;       // 星图不透明度 0..1
    public float Time;
    public int Hovered, Selected; // FranStarBoss 下标（-1 = 无）
    public byte[] Levels;       // 每个技能星：0 未解锁，1 已点亮，2 已强化
    public float[] Flash;       // 每个 Boss 星座：新点亮/点击的一次性闪光 1→0（同时驱动连线描绘动画）
    public bool[] BossDefeated; // 下标 = FranStarBoss
    public string BlinkKey, MapKey;
    public bool CloseHovered;
    public int Detail;          // 放大查看的 Boss 星座（-1 = 总览）
    public float Zoom;          // 放大过渡 0..1（未缓动）
    public bool BackHovered;
}

/// <summary>技能夺取者星图：每位 Boss 是一个抽象简笔星座（FranStarConstellations），主星是点击目标，悬停整座星座高亮。
/// 纯绘制，离线渲染工程直接编译；绘制全部是 SpriteBatch 批处理贴图，无逐帧分配。
/// 白天也要看清：先画自带的夜空遮罩（顶部最浓，向下羽化进真实世界），星点走加法混合并整体提亮。</summary>
public static class FranStarMapRenderer
{
    private const int BossCount = (int)FranStarBoss.MoonLord + 1;
    private static readonly Color Dormant = new(70, 84, 138);
    private static readonly Color Lit = new(255, 222, 116);
    private static readonly Color Pale = new(214, 224, 255);
    private static readonly Color[] BossAccent = new Color[BossCount];

    static FranStarMapRenderer()
    {
        for (int b = 1; b < BossCount; b++) {
            BossAccent[b] = FranStarInfo.iHateAI_BossColor((FranStarBoss)b);
        }
    }

    public static Rectangle iHateAI_GetCanvas(Vector2 size, float gaze)
    {
        int kuan = (int)Math.Min(1400f, Math.Max(760f, size.X - 40f));
        int gao = (int)Math.Min(880f, Math.Max(560f, size.Y - 36f));
        float drop = (1f - iHateAI_Ease(gaze)) * 70f;
        return new Rectangle((int)(size.X - kuan) / 2, (int)((size.Y - gao) / 2 - drop), kuan, gao);
    }

    // 底部说明栏：总览时矮（140），放大查看时升高（232）。
    public const float BarOverview = 140f, BarDetail = 232f;
    public static Rectangle iHateAI_Bar(Rectangle canvas, float zoomEase)
    {
        int h = (int)MathHelper.Lerp(BarOverview, BarDetail, zoomEase);
        return new Rectangle(canvas.X + 24, canvas.Bottom - h - 12, canvas.Width - 48, h);
    }

    private static Vector4 iHateAI_Chart(Rectangle canvas) =>
        new(canvas.X + 50f, canvas.Y + 92f, canvas.Width - 100f, canvas.Height - 92f - BarOverview - 18f);

    // 总览：三行（肉前 7 / 肉后 6 / 后期 4），每座星座按所在行的格宽决定半径。
    private static int iHateAI_RowCount(int boss) {
        float y = FranStarConstellations.All[boss].Center.Y;
        return y > .6f ? 7 : y > .3f ? 6 : 4;
    }

    private const float LabelSpace = 44f;

    public static float iHateAI_Radius(Rectangle canvas, int boss)
    {
        Vector4 c = iHateAI_Chart(canvas);
        FranConstellation k = FranStarConstellations.All[boss];
        float halfW = c.Z / iHateAI_RowCount(boss) * .44f, halfH = (c.W / 3f - LabelSpace) * .5f;
        return Math.Min(halfW / k.Extent.X, halfH / k.Extent.Y) * k.Scale;
    }

    public static Vector2 iHateAI_Center(Rectangle canvas, int boss)
    {
        Vector4 c = iHateAI_Chart(canvas);
        Vector2 n = FranStarConstellations.All[boss].Center;
        return new Vector2(c.X + n.X * c.Z, c.Y + n.Y * c.W - LabelSpace * .5f);
    }

    // 放大查看：星座移到画面中上部并放大到约 0.27 画布高。
    private static float iHateAI_DetailTop(Rectangle canvas) => canvas.Y + 128f;
    private static float iHateAI_DetailBottom(Rectangle canvas) => canvas.Bottom - BarDetail - 30f;
    public static Vector2 iHateAI_DetailCenter(Rectangle canvas) => new(canvas.Center.X, (iHateAI_DetailTop(canvas) + iHateAI_DetailBottom(canvas)) * .5f);
    public static float iHateAI_DetailRadius(Rectangle canvas, int boss)
    {
        FranConstellation k = FranStarConstellations.All[boss];
        float halfH = (iHateAI_DetailBottom(canvas) - iHateAI_DetailTop(canvas)) * .5f - 8f, halfW = canvas.Width * .36f;
        return Math.Min(halfW / k.Extent.X, halfH / k.Extent.Y);
    }

    /// <summary>放大视图中鼠标是否落在星座范围内（椭圆，按星座长宽比）。</summary>
    public static bool iHateAI_DetailContains(Rectangle canvas, int boss, Vector2 mouse)
    {
        Vector2 e = FranStarConstellations.All[boss].Extent * iHateAI_DetailRadius(canvas, boss) + new Vector2(28f);
        Vector2 d = mouse - iHateAI_DetailCenter(canvas);
        return d.X * d.X / (e.X * e.X) + d.Y * d.Y / (e.Y * e.Y) <= 1f;
    }
    public static Rectangle iHateAI_BackButton(Rectangle canvas) => new(canvas.X + 18, canvas.Y + 18, 150, 38);
    public static float iHateAI_ZoomEase(float zoom) { zoom = iHateAI_Sat(zoom); return zoom * zoom * (3f - 2f * zoom); }

    /// <summary>星座在当前过渡中的实际中心/半径（总览 ↔ 放大之间插值）。</summary>
    public static void iHateAI_Placement(Rectangle canvas, in FranStarMapState s, int boss, out Vector2 center, out float radius)
    {
        center = iHateAI_Center(canvas, boss);
        radius = iHateAI_Radius(canvas, boss);
        if (boss == s.Detail && s.Detail >= 1)
        {
            float z = iHateAI_ZoomEase(s.Zoom);
            center = Vector2.Lerp(center, iHateAI_DetailCenter(canvas), z);
            radius = MathHelper.Lerp(radius, iHateAI_DetailRadius(canvas, boss), z);
        }
    }

    public static Vector2 iHateAI_PointOf(Rectangle canvas, int boss, int point) =>
        iHateAI_Center(canvas, boss) + FranStarConstellations.All[boss].Points[point] * iHateAI_Radius(canvas, boss);

    public static Rectangle iHateAI_CloseButton(Rectangle canvas) => new(canvas.Right - 136, canvas.Y + 18, 118, 38);

    /// <summary>返回悬停的 Boss 下标：整座星座（中心半径 1.15 倍）都是悬停区域。</summary>
    public static int iHateAI_HitTest(Rectangle canvas, Vector2 mouse)
    {
        int zuijia = -1;
        float gaofen = 1f;
        for (int b = 1; b < BossCount; b++) {
            if (!FranStarConstellations.iHateAI_Exists(b)) continue;
            Vector2 e = FranStarConstellations.All[b].Extent * iHateAI_Radius(canvas, b) + new Vector2(16f);
            Vector2 d = mouse - iHateAI_Center(canvas, b);
            float fen = MathF.Sqrt(d.X * d.X / (e.X * e.X) + d.Y * d.Y / (e.Y * e.Y));
            if (fen < gaofen) { gaofen = fen; zuijia = b; }
        }
        return zuijia;
    }

    private static float iHateAI_Sat(float x) => Math.Clamp(x, 0f, 1f);
    private static float iHateAI_Ease(float t) { t = iHateAI_Sat(t); return t * t * (3f - 2f * t); }
    private static float iHateAI_Hash01(int seed)
    {
        uint value = (uint)seed;
        value ^= value << 13; value ^= value >> 17; value ^= value << 5;
        return (value & 0x00FFFFFF) / 16777215f;
    }

    // 进入时按行自下而上点亮（肉前 → 肉后 → 后期），退出时反向熄灭。
    private static float iHateAI_Appear(int boss, float opacity) {
        float y = FranStarConstellations.All[boss].Center.Y;
        return iHateAI_Ease((opacity - (1f - y) * .45f) / .55f);
    }

    private static bool iHateAI_Upgraded(in FranStarMapState s, int boss) {
        for (int i = 0; i < FranStarInfo.Count; i++)
            if (s.Levels[i] == 2 && (int)FranStarInfo.Stars[i].UpgradeBoss == boss) return true;
        return false;
    }

    public static void iHateAI_Draw(SpriteBatch sb, FranStarMapTextures tex, Matrix transform, Vector2 size, in FranStarMapState s,
        IFranStarText text, Func<string, string> L)
    {
        if (s.Gaze <= 0f && s.Opacity <= 0f) return;
        Rectangle canvas = iHateAI_GetCanvas(size, s.Gaze);
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, transform);
        iHateAI_DrawVeil(sb, tex, size, s.Gaze);
        sb.End();

        sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, transform);
        iHateAI_DrawSky(sb, tex, size, s);
        if (s.Opacity > 0f)
        {
            for (int b = 1; b < BossCount; b++)
                if (FranStarConstellations.iHateAI_Exists(b) && b != s.Detail) iHateAI_DrawConstellation(sb, tex, canvas, s, b);
            if (s.Detail >= 1 && FranStarConstellations.iHateAI_Exists(s.Detail)) iHateAI_DrawConstellation(sb, tex, canvas, s, s.Detail);
        }
        sb.End();

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, transform);
        if (s.Opacity > 0f) iHateAI_DrawTexts(sb, tex, canvas, s, text, L);
        sb.End();
    }

    private static void iHateAI_DrawVeil(SpriteBatch sb, FranStarMapTextures tex, Vector2 size, float gaze) {
        // 夜空遮罩：顶部 0.975，向下 52% 之后羽化到真实世界（白天也压得住天空）。
        float w = iHateAI_Ease(gaze);
        int kuan = (int)size.X + 2, gao = (int)(size.Y + 2);
        int bands = Math.Max(48, gao / 4);
        for (int band = 0; band < bands; band++) {
            float y = band / (float)bands;
            float a = 1f - iHateAI_Ease(iHateAI_Sat((y - .52f) / .46f));
            Color top = new(6, 9, 30), bottom = new(16, 22, 58);
            int y0 = band * gao / bands, y1 = (band + 1) * gao / bands;
            sb.Draw(tex.Pixel, new Rectangle(0, y0, kuan, y1 - y0), Color.Lerp(top, bottom, y) * (w * a * .975f));
        }
    }

    private static void iHateAI_DrawSky(SpriteBatch sb, FranStarMapTextures tex, Vector2 size, in FranStarMapState s)
    {
        float w = iHateAI_Ease(s.Gaze);
        float breath = .5f + .5f * MathF.Sin(s.Time * .72f);
        // 银河：沿对角的一条细碎星尘带（大量极小的淡星点，不用整块光团，避免出现色块/硬边）。
        Rectangle dot = new(0, 0, 1, 1);
        for (int i = 0; i < 180; i++) {
            float u = iHateAI_Hash01(i * 29 + 7);
            float san = (iHateAI_Hash01(i * 61 + 13) - .5f) * (iHateAI_Hash01(i * 17 + 3) + .35f) * 150f;
            Vector2 p = new(size.X * (.04f + .92f * u), size.Y * (.64f - .44f * u) + MathF.Sin(u * 5f) * 30f + san);
            Color c = Color.Lerp(new Color(110, 140, 255), new Color(196, 150, 255), u);
            float a = (.10f + .16f * iHateAI_Hash01(i * 7 + 1)) * (1f - Math.Abs(san) / 110f) * (.85f + .15f * breath) * w;
            if (a <= .01f) continue;
            sb.Draw(tex.Pixel, p, dot, c * a, 0f, new Vector2(.5f), 1f + iHateAI_Hash01(i * 11 + 5) * 1.6f, SpriteEffects.None, 0f);
        }
        int shu = 110;
        for (int i = 0; i < shu; i++) {
            float x = iHateAI_Hash01(i * 37 + 11) * size.X;
            float y = iHateAI_Hash01(i * 53 + 29) * size.Y * .78f;
            float spd = .8f + iHateAI_Hash01(i * 71 + 5) * 1.3f;
            float twinkle = .5f + .5f * MathF.Sin(s.Time * spd + i * 1.71f);
            float sz = 2.6f + iHateAI_Hash01(i * 97 + 17) * 5.4f;
            float fadeDown = 1f - iHateAI_Sat((y / size.Y - .5f) / .3f);
            Color c = Color.Lerp(new Color(120, 160, 255), new Color(235, 220, 255), iHateAI_Hash01(i * 43 + 3));
            iHateAI_Sparkle(sb, tex, new Vector2(x, y), c * ((.45f + twinkle * .35f) * w * fadeDown), c * (.3f * w * fadeDown), sz, i + 101, s.Time);
        }
    }

    private static void iHateAI_DrawConstellation(SpriteBatch sb, FranStarMapTextures tex, Rectangle canvas, in FranStarMapState s, int b)
    {
        bool isDetail = s.Detail >= 1 && b == s.Detail;
        float z = s.Detail >= 1 ? iHateAI_ZoomEase(s.Zoom) : 0f;
        float appear = iHateAI_Appear(b, s.Opacity) * (isDetail ? 1f : 1f - z);
        if (appear <= .01f) return;
        FranConstellation c = FranStarConstellations.All[b];
        bool lit = s.BossDefeated[b];
        bool jiao_dian = s.Hovered == b || isDetail;
        float shan = s.Flash is null ? 0f : s.Flash[b];
        Color liang = BossAccent[b];
        iHateAI_Placement(canvas, s, b, out Vector2 center, out float radius);
        float grow = isDetail ? MathHelper.Lerp(1f, 1.6f, z) : 1f;
        // 放大时连线重新按顺序描出；总览中新点亮/点击时用 Flash 驱动重描。
        float trace = isDetail ? iHateAI_Sat((s.Zoom - .3f) / .7f) : lit ? appear * (1f - shan) : appear;
        int edgeCount = c.Edges.Length;

        for (int k = 0; k < edgeCount; k++) {
            Vector2 pa = center + c.Points[c.Edges[k].A] * radius, pb = center + c.Points[c.Edges[k].B] * radius;
            float part = lit ? iHateAI_Sat(trace * edgeCount * 1.15f - k) : 1f;
            if (part <= 0f) continue;
            Vector2 end = Vector2.Lerp(pa, pb, part);
            Color line = lit ? liang : Dormant;
            float li = lit ? (jiao_dian ? .95f : .76f) : (jiao_dian ? .60f : .29f);
            iHateAI_Line(sb, tex, pa, end, line, (jiao_dian ? 12f : 9f) * grow, appear * li);
            if (part < 1f)
                iHateAI_Sparkle(sb, tex, end, Color.White * appear, line * appear, 13f * grow, b * 7 + k, s.Time);
        }

        // 星点大小 = 真实视星等；主星（最亮）额外有柔光。星点本身不可交互。
        float boing = .5f + .5f * MathF.Sin(s.Time * 4.2f);
        for (int i = 0; i < c.Points.Length; i++) {
            Vector2 p = center + c.Points[i] * radius;
            bool main = i == c.Main;
            float bright = FranStarConstellations.iHateAI_Brightness(c.Mags[i]);
            float daxiao = (main ? 23f + 8f * bright : 10f + 10f * bright) * grow;
            if (jiao_dian && !isDetail) daxiao *= 1.12f;
            if (!lit) daxiao *= .74f;
            float ben = lit && !isDetail ? iHateAI_Sat(trace * 1.6f - (main ? 0f : .25f)) : 1f;
            Color core = lit ? Color.White : new Color(138, 157, 212);
            Color bloom = lit ? liang : Dormant;
            float a = appear * ben * (lit ? .97f : jiao_dian ? .9f : .65f);
            iHateAI_Sparkle(sb, tex, p, core * a, bloom * a, daxiao, b * 13 + i, s.Time);
            if (!main) continue;
            if (lit && iHateAI_Upgraded(s, b))
                iHateAI_DrawPixels(sb, tex.Sparkle, p, Lit * (.65f * a), MathHelper.PiOver4, new Vector2(daxiao * 1.3f));
            if (jiao_dian && !isDetail)
                iHateAI_DrawPixels(sb, tex.Hover, p, Color.Lerp(bloom, Color.White, .3f) * ((.4f + boing * .2f) * appear), -s.Time * .36f,
                    new Vector2(daxiao * 2.3f + boing * 6f));
            if (shan > 0f && !isDetail)
            {
                float g = 1f - shan;
                iHateAI_DrawPixels(sb, tex.Sparkle, p, Color.White * shan, .3f, new Vector2(daxiao * (1.6f + g * 2.6f)));
                iHateAI_DrawPixels(sb, tex.Ring, p, bloom * shan, 0f, new Vector2(daxiao * (1.2f + g * 3f), daxiao * (1.2f + g * 3f) * .6f));
            }
        }
    }

    private static string iHateAI_ConstellationName(Func<string, string> L, int b) =>
        L($"Constellations.{(FranStarBoss)b}.Name");

    private static void iHateAI_DrawTexts(SpriteBatch sb, FranStarMapTextures tex, Rectangle canvas, in FranStarMapState s,
        IFranStarText text, Func<string, string> L)
    {
        float o = iHateAI_Ease(iHateAI_Sat((s.Opacity - .35f) / .65f));
        if (o <= 0f) return;
        float z = s.Detail >= 1 ? iHateAI_ZoomEase(s.Zoom) : 0f;
        int lit = 0, total = 0;
        for (int b = 1; b < BossCount; b++)
            if (FranStarConstellations.iHateAI_Exists(b)) { total++; if (s.BossDefeated[b]) lit++; }
        iHateAI_Centered(text, L("Title"), new Vector2(canvas.Center.X, canvas.Y + 30f), Lit * o, 1.25f);
        iHateAI_Centered(text, L("Subtitle"), new Vector2(canvas.Center.X, canvas.Y + 64f), Pale * (.85f * o * (1f - z)), .78f);
        // 点亮数量：左上角一行安静的小字「已点亮 / 总数」，只在总览显示（放大时左上角是返回按钮）。
        string shu = lit + " / " + total;
        Vector2 countSize = text.iHateAI_Measure(shu, .66f);
        text.iHateAI_Draw(shu, new Vector2(canvas.X + 26f, canvas.Y + 37f - countSize.Y * .5f), new Color(150, 162, 205) * (.62f * o * (1f - z)), .66f);

        float labels = o * (1f - z);
        if (labels > .01f)
            for (int b = 1; b < BossCount; b++) {
                if (!FranStarConstellations.iHateAI_Exists(b)) continue;
                float appear = iHateAI_Appear(b, s.Opacity);
                if (appear <= .3f) continue;
                bool litBoss = s.BossDefeated[b];
                bool jiao_dian = s.Hovered == b;
                Vector2 xin = iHateAI_Center(canvas, b);
                float banjing = iHateAI_Radius(canvas, b);
                float bottom = xin.Y + FranStarConstellations.All[b].Extent.Y * banjing + 4f;
                Color se = litBoss ? FranStarInfo.iHateAI_RewardColor((FranStarBoss)b) : new Color(128, 138, 176);
                float a = labels * appear * (jiao_dian ? 1f : .86f);
                string label = L($"Bosses.{(FranStarBoss)b}");
                float available = iHateAI_Chart(canvas).Z / iHateAI_RowCount(b) - 9f;
                float labelScale = Math.Min(jiao_dian ? .8f : .72f, available / Math.Max(1f, text.iHateAI_Measure(label, 1f).X));
                iHateAI_Centered(text, label, new Vector2(xin.X, bottom + 12f), se * a, labelScale);
                iHateAI_Centered(text, iHateAI_ConstellationName(L, b),
                    new Vector2(xin.X, bottom + 31f), (litBoss ? Pale : new Color(124, 134, 174)) * (a * .9f), .58f);
            }

        if (z > .01f && s.Detail >= 1)
        {
            int b = s.Detail;
            Vector2 c = iHateAI_DetailCenter(canvas);
            float top = c.Y - FranStarConstellations.All[b].Extent.Y * iHateAI_DetailRadius(canvas, b) - 30f;
            Color liang = s.BossDefeated[b] ? Color.Lerp(BossAccent[b], Color.White, .45f) : new Color(170, 178, 210);
            iHateAI_Centered(text, iHateAI_ConstellationName(L, b), new Vector2(c.X, Math.Max(canvas.Y + 100f, top)), liang * (o * z), 1.1f);
            Rectangle back = iHateAI_BackButton(canvas);
            sb.Draw(tex.Pixel, back, new Color(12, 16, 38) * (.75f * o * z));
            iHateAI_Border(sb, tex, back, (s.BackHovered ? Color.White : new Color(120, 136, 210)) * (o * z));
            iHateAI_Centered(text, L("Back"), back.Center.ToVector2(), (s.BackHovered ? Color.White : Pale) * (o * z), .8f);
        }

        Rectangle close = iHateAI_CloseButton(canvas);
        sb.Draw(tex.Pixel, close, new Color(12, 16, 38) * (.75f * o));
        iHateAI_Border(sb, tex, close, (s.CloseHovered ? Color.White : new Color(120, 136, 210)) * o);
        iHateAI_Centered(text, L("Close"), close.Center.ToVector2(), (s.CloseHovered ? Color.White : Pale) * o, .82f);

        iHateAI_DrawDescription(sb, tex, canvas, s, text, L, o);
    }

    private static void iHateAI_DrawDescription(SpriteBatch sb, FranStarMapTextures tex, Rectangle canvas, in FranStarMapState s,
        IFranStarText text, Func<string, string> L, float o)
    {
        float zb = s.Detail >= 1 ? iHateAI_ZoomEase(s.Zoom) : 0f;
        Rectangle bar = iHateAI_Bar(canvas, zb);
        for (int k = 0; k < 12; k++) {
            int y0 = bar.Y + k * bar.Height / 12, y1 = bar.Y + (k + 1) * bar.Height / 12;
            sb.Draw(tex.Pixel, new Rectangle(bar.X, y0, bar.Width, y1 - y0), new Color(8, 11, 30) * ((.62f + k * .025f) * o));
        }
        sb.Draw(tex.Pixel, new Rectangle(bar.X, bar.Y, bar.Width, 1), Lit * (.45f * o));
        float left = bar.X + 18f, top = bar.Y + 10f, maxWidth = bar.Width - 36f;
        float z = s.Detail >= 1 ? iHateAI_ZoomEase(s.Zoom) : 0f;
        if (z > .5f)
        {
            iHateAI_DrawDetailPanel(text, s, L, s.Detail, left, top, maxWidth, bar, o * iHateAI_Sat((z - .5f) * 2f));
            return;
        }
        float a = o * (1f - z * 2f);
        int boss = s.Hovered;
        if (boss < 1)
        {
            iHateAI_Centered(text, L("Overview"), new Vector2(bar.Center.X, bar.Y + 50f), Pale * a, .9f);
            iHateAI_Centered(text, string.Format(L("CloseHint"), s.MapKey), new Vector2(bar.Center.X, bar.Y + 92f), new Color(150, 162, 205) * a, .74f);
            return;
        }
        bool litBoss = s.BossDefeated[boss];
        text.iHateAI_Draw("✦ " + iHateAI_ConstellationName(L, boss) + "  ·  " + L($"Bosses.{(FranStarBoss)boss}"), new Vector2(left, top),
            (litBoss ? Color.Lerp(BossAccent[boss], Color.White, .4f) : new Color(170, 178, 210)) * a, 1f);
        text.iHateAI_Draw(L($"Constellations.{(FranStarBoss)boss}.Reason"), new Vector2(left, top + 34f), new Color(170, 182, 220) * a, .72f);
        string names = string.Empty;
        for (int i = 0; i < FranStarInfo.Count; i++) {
            FranStarDefinition d = FranStarInfo.Stars[i];
            if ((int)d.Boss == boss) names += (names.Length > 0 ? " · " : "") + L($"Stars.{d.Id}.DisplayName");
            else if ((int)d.UpgradeBoss == boss) names += (names.Length > 0 ? " · " : "") + L($"Stars.{d.Id}.UpgradeName");
        }
        text.iHateAI_Draw(string.Format(L("Grants"), names), new Vector2(left, top + 60f), Color.Lerp(BossAccent[boss], Color.White, .5f) * a, .78f);
        text.iHateAI_Draw(litBoss ? L("StatusUnlocked") : string.Format(L("StatusLocked"), L($"Bosses.{(FranStarBoss)boss}")), new Vector2(left, top + 88f),
            (litBoss ? Lit : new Color(205, 180, 160)) * a, .76f);
        string hint = L("ClickToView");
        text.iHateAI_Draw(hint, new Vector2(bar.Right - 18f - text.iHateAI_Measure(hint, .72f).X, top + 88f), new Color(170, 182, 230) * a, .72f);
    }

    private static void iHateAI_DrawDetailPanel(IFranStarText text, in FranStarMapState s, Func<string, string> L, int boss,
        float left, float top, float maxWidth, Rectangle bar, float a)
    {
        if (a <= .01f) return;
        bool litBoss = s.BossDefeated[boss];
        string bossName = L($"Bosses.{(FranStarBoss)boss}");
        text.iHateAI_Draw("✦ " + string.Format(L("ConstellationOf"), bossName), new Vector2(left, top),
            (litBoss ? Color.Lerp(BossAccent[boss], Color.White, .4f) : new Color(170, 178, 210)) * a, .95f);
        text.iHateAI_Draw(L($"Constellations.{(FranStarBoss)boss}.Reason"), new Vector2(left, top + 36f), new Color(170, 182, 220) * a, .7f);
        float y = top + 70f;
        int entries = 0;
        for (int i = 0; i < FranStarInfo.Count; i++)
            if ((int)FranStarInfo.Stars[i].Boss == boss || (int)FranStarInfo.Stars[i].UpgradeBoss == boss) entries++;
        for (int i = 0; i < FranStarInfo.Count && y < bar.Bottom - 22f; i++) {
            FranStarDefinition d = FranStarInfo.Stars[i];
            bool grants = (int)d.Boss == boss, upgrades = (int)d.UpgradeBoss == boss;
            if (!grants && !upgrades) continue;
            bool unlocked = grants ? s.Levels[i] >= 1 : s.Levels[i] == 2;
            string title = grants
                ? "◆ " + L($"Stars.{d.Id}.DisplayName") + "  [" + L($"Kind.{d.Kind}") + "]"
                : "◆ " + string.Format(L("UpgradeTitle"), L($"Stars.{d.Id}.DisplayName"), L($"Stars.{d.Id}.UpgradeName"));
            string shen = grants ? string.Format(L($"Stars.{d.Id}.Description"), s.BlinkKey ?? "~") : L($"Stars.{d.Id}.UpgradeDescription");
            string status = unlocked ? L(grants ? "StatusUnlocked" : "StatusUpgraded")
                : string.Format(L("StatusLocked"), L($"Bosses.{(FranStarBoss)(grants ? d.Boss : d.UpgradeBoss)}"));
            Color titleColor = unlocked ? FranStarInfo.iHateAI_RewardColor((FranStarBoss)boss) : new Color(150, 156, 180);
            text.iHateAI_Draw(title, new Vector2(left, y), titleColor * a, .8f);
            Vector2 st = text.iHateAI_Measure(status, .72f);
            text.iHateAI_Draw(status, new Vector2(bar.Right - 18f - st.X, y + 2f), (unlocked ? Lit : new Color(205, 180, 160)) * a, .72f);
            y += 26f;
            int qi = 0, lines = 0, maxLines = entries == 1 ? 4 : entries == 2 ? 2 : 1;
            while (qi < shen.Length && lines < maxLines && y < bar.Bottom - 16f) {
                int end = iHateAI_Fit(text, shen, qi, maxWidth - 20f, .7f);
                string part = shen.Substring(qi, end - qi).Trim();
                if (lines == maxLines - 1 && end < shen.Length) part = part[..Math.Max(0, part.Length - 1)] + "…";
                text.iHateAI_Draw(part, new Vector2(left + 20f, y), (unlocked ? new Color(228, 234, 250) : new Color(160, 166, 188)) * a, .7f);
                qi = end;
                lines++;
                y += 23f;
            }
            y += 5f;
        }
    }

    // ---------- small helpers ----------
    private static int iHateAI_Fit(IFranStarText text, string value, int start, float maxWidth, float scale)
    {
        int end = start + 1, lastSpace = -1;
        while (end <= value.Length && text.iHateAI_Measure(value.Substring(start, end - start), scale).X <= maxWidth) {
            if (end < value.Length && value[end] == ' ') lastSpace = end;
            end++;
        }
        end--;
        if (end >= value.Length) return value.Length;
        return lastSpace > start ? lastSpace + 1 : Math.Max(start + 1, end);
    }

    private static void iHateAI_Centered(IFranStarText text, string value, Vector2 center, Color color, float scale) {
        Vector2 daxiao = text.iHateAI_Measure(value, scale);
        text.iHateAI_Draw(value, center - daxiao * .5f, color, scale);
    }

    private static void iHateAI_Border(SpriteBatch sb, FranStarMapTextures tex, Rectangle r, Color c) {
        sb.Draw(tex.Pixel, new Rectangle(r.X, r.Y, r.Width, 1), c);
        sb.Draw(tex.Pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), c);
        sb.Draw(tex.Pixel, new Rectangle(r.X, r.Y, 1, r.Height), c);
        sb.Draw(tex.Pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), c);
    }

    private static void iHateAI_DrawPixels(SpriteBatch sb, Texture2D texture, Vector2 position, Color color, float rotation, Vector2 pixelSize) {
        Vector2 daxiao = new(texture.Width, texture.Height);
        sb.Draw(texture, position, null, color, rotation, daxiao * .5f,
            new Vector2(pixelSize.X / Math.Max(1f, daxiao.X), pixelSize.Y / Math.Max(1f, daxiao.Y)), SpriteEffects.None, 0f);
    }

    private static void iHateAI_Sparkle(SpriteBatch sb, FranStarMapTextures tex, Vector2 p, Color color, Color bloom, float size, int index, float time)
    {
        float boing = .94f + .06f * MathF.Sin(time * 2.6f + index * .83f);
        float jiao = iHateAI_Hash01(index * 31) * MathHelper.PiOver2;
        size *= boing;
        iHateAI_DrawPixels(sb, tex.Bloom, p, bloom * .68f, 0f, new Vector2(size * 3f));
        iHateAI_DrawPixels(sb, tex.Sparkle, p, color * .72f, jiao + MathHelper.PiOver4, new Vector2(size * .75f));
        iHateAI_DrawPixels(sb, tex.Sparkle, p, color, jiao, new Vector2(size));
    }

    private static void iHateAI_Line(SpriteBatch sb, FranStarMapTextures tex, Vector2 a, Vector2 b, Color color, float width, float opacity)
    {
        Vector2 e = b - a;
        if (e.LengthSquared() < .01f) return;
        float rot = MathF.Atan2(e.Y, e.X);
        Color colur = color * MathF.Sqrt(iHateAI_Sat(opacity));
        iHateAI_DrawPixels(sb, tex.Line, (a + b) * .5f, colur, rot, new Vector2(e.Length(), width));
        // Only the exposed half of each cap is drawn, avoiding hot seams at short connections.
        int half = tex.Cap.Width / 2;
        Rectangle cap = new(0, 0, half, tex.Cap.Height);
        Vector2 pivot = new(half, tex.Cap.Height * .5f);
        float bei = width / tex.Cap.Height;
        sb.Draw(tex.Cap, a, cap, colur, rot, pivot, bei, SpriteEffects.None, 0f);
        sb.Draw(tex.Cap, b, cap, colur, rot + MathHelper.Pi, pivot, bei, SpriteEffects.None, 0f);
    }
}
