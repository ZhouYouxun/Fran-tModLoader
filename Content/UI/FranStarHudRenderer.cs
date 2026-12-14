using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FranMod.Content.UI;

public enum FranGaugeMode : byte { Charging, Ready, Potential, Awakening, Princess, Afterglow }

public struct FranHudState
{
    public Rectangle Gauge;
    public FranGaugeMode Mode;
    public float Value;          // 0..1
    public string Label;
    public float Time;
    public bool ShowBlink;
    public float BlinkCooldown;  // 0 = 就绪，1 = 刚用
    public float BlinkSeconds;
    public int BlinkFlash;       // 冷却结束的 12 帧四芒闪
    public string BlinkKey;
    public bool ShowDivine, DivineArmed;
    public bool ShowLaser, LaserCharging;
    public float LaserCooldown, LaserSeconds;
    public int LaserFlash;
    public string LaserKey;
}

/// <summary>大招仪表（188×22）+ 左侧 32×32 瞬移冷却图标 + 14×14 神威指示。纯 MagicPixel 矩形，无分配。</summary>
public static class FranStarHudRenderer
{
    private static readonly Color Gold = new(255, 205, 105);

    public static Rectangle iHateAI_BlinkIcon(Rectangle gauge) => new(gauge.X - 40, gauge.Center.Y - 16, 32, 32);
    public static Rectangle iHateAI_DivineIcon(Rectangle gauge) => new(gauge.X - 58, gauge.Center.Y - 7, 14, 14);
    public static Rectangle iHateAI_LaserIcon(Rectangle gauge) => new(gauge.Right + 8, gauge.Center.Y - 16, 32, 32);

    public static void iHateAI_Draw(SpriteBatch sb, Texture2D pixel, Texture2D ultimateIcon, in FranHudState s, IFranStarText text)
    {
        iHateAI_DrawGauge(sb, pixel, ultimateIcon, s, text);
        if (s.ShowBlink) iHateAI_DrawBlink(sb, pixel, s, text);
        if (s.ShowDivine) iHateAI_DrawDivine(sb, pixel, s);
        if (s.ShowLaser) iHateAI_DrawLaser(sb, pixel, s, text);
    }

    private static void iHateAI_DrawGauge(SpriteBatch sb, Texture2D pixel, Texture2D icon, in FranHudState s, IFranStarText text)
    {
        Rectangle wai = s.Gauge;
        float boing = .5f + .5f * MathF.Sin(s.Time * 5.5f);
        bool hao = s.Mode == FranGaugeMode.Ready;
        Color border = s.Mode switch
        {
            FranGaugeMode.Ready => Color.Lerp(new Color(255, 211, 105), Color.White, boing * .42f),
            FranGaugeMode.Awakening => Color.Lerp(new Color(140, 92, 255), new Color(255, 196, 70), .35f),
            FranGaugeMode.Princess => new Color(255, 214, 120),
            FranGaugeMode.Afterglow => new Color(110, 112, 130),
            _ => new Color(92, 175, 215)
        };
        iHateAI_Rect(sb, pixel, wai, new Color(5, 8, 15, 224));
        iHateAI_Border(sb, pixel, wai, new Color(18, 31, 48, 245), 3);
        iHateAI_Border(sb, pixel, new Rectangle(wai.X + 2, wai.Y + 2, wai.Width - 4, wai.Height - 4), border, 1);
        if (s.Mode == FranGaugeMode.Princess)
            iHateAI_Border(sb, pixel, new Rectangle(wai.X - 1, wai.Y - 1, wai.Width + 2, wai.Height + 2), new Color(255, 214, 120) * .8f, 1);
        if (icon is not null)
        {
            int px = (int)MathF.Round(18f * .75f);
            sb.Draw(icon, new Rectangle(wai.X + 12 - px / 2, wai.Center.Y - px / 2, px, px), Color.White * (hao ? 1f : .84f));
        }
        Rectangle track = new(wai.X + 27, wai.Y + 7, wai.Width - 34, wai.Height - 14);
        iHateAI_Rect(sb, pixel, track, new Color(21, 18, 38, 235));
        int filled = (int)(track.Width * Math.Clamp(s.Value, 0f, 1f));
        if (filled > 0)
        {
            Rectangle fill = new(track.X, track.Y, filled, track.Height);
            Color c = s.Mode switch
            {
                FranGaugeMode.Potential => new Color(219, 118, 38),
                FranGaugeMode.Awakening => new Color(70, 38, 140),
                FranGaugeMode.Princess => new Color(96, 60, 182),
                FranGaugeMode.Afterglow => new Color(80, 82, 96),
                _ => Color.Lerp(new Color(91, 74, 178), new Color(103, 218, 245), s.Value) * .92f
            };
            iHateAI_Rect(sb, pixel, fill, c);
            if (hao) iHateAI_Rect(sb, pixel, new Rectangle(fill.X, fill.Y, fill.Width, 1), Color.White * (.65f + boing * .25f));
            if (s.Mode is FranGaugeMode.Awakening or FranGaugeMode.Princess)
            {
                iHateAI_Rect(sb, pixel, new Rectangle(fill.X, fill.Y, fill.Width, 1), new Color(255, 196, 70) * .8f);
                iHateAI_Rect(sb, pixel, new Rectangle(track.X + 2, track.Center.Y - 1, 3, 3), new Color(255, 60, 70) * (.6f + .4f * boing));
            }
        }
        for (int i = 1; i < 10; i++)
            iHateAI_Rect(sb, pixel, new Rectangle(track.X + track.Width * i / 10, track.Y, 1, track.Height), new Color(4, 7, 14, 175));
        if (!string.IsNullOrEmpty(s.Label))
        {
            Rectangle area = new(wai.X + 24, wai.Y, wai.Width - 24, wai.Height);
            Vector2 daxiao = text.iHateAI_Measure(s.Label, 1f);
            float bei = Math.Min(.52f, area.Width / Math.Max(1f, daxiao.X));
            text.iHateAI_Draw(s.Label, new Vector2(area.Center.X - daxiao.X * bei * .5f, area.Center.Y - daxiao.Y * bei * .5f), Color.White, bei);
        }
    }

    private static void iHateAI_DrawBlink(SpriteBatch sb, Texture2D pixel, in FranHudState s, IFranStarText text)
    {
        Rectangle r = iHateAI_BlinkIcon(s.Gauge);
        bool hao = s.BlinkCooldown <= 0f;
        float breath = .5f + .5f * MathF.Sin(s.Time * 3f);
        iHateAI_Rect(sb, pixel, r, new Color(6, 9, 22, 230));
        iHateAI_Border(sb, pixel, r, new Color(18, 31, 48, 245), 2);
        iHateAI_Border(sb, pixel, new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2),
            hao ? Color.Lerp(Gold * .7f, Gold, breath) : new Color(120, 104, 70), 1);
        // 图标：两道错位的转移裂线 + 落点菱形（程序绘制，不借用占位贴图）。
        Color zi1 = hao ? new Color(150, 186, 255) : new Color(70, 80, 112);
        Color core = hao ? Color.White : new Color(120, 126, 150);
        Vector2 c = new Vector2(r.Center.X, r.Center.Y);
        iHateAI_Bar(sb, pixel, c + new Vector2(-9, 6), c + new Vector2(5, -6), 3f, zi1);
        iHateAI_Bar(sb, pixel, c + new Vector2(-9, 6), c + new Vector2(5, -6), 1f, core);
        iHateAI_Bar(sb, pixel, c + new Vector2(-5, 10), c + new Vector2(-12, 2), 1.4f, zi1 * .8f);
        iHateAI_Diamond(sb, pixel, c + new Vector2(7, -8), 7f, zi1);
        iHateAI_Diamond(sb, pixel, c + new Vector2(7, -8), 3.5f, core);
        if (!hao)
        {
            // 自上向下擦除式遮罩（纯矩形）+ 剩余秒数（一位小数）。
            int h = (int)MathF.Round((r.Height - 4) * Math.Clamp(s.BlinkCooldown, 0f, 1f));
            iHateAI_Rect(sb, pixel, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, h), new Color(0, 0, 0, 150));
            string sec = s.BlinkSeconds.ToString("0.0");
            Vector2 daxiao = text.iHateAI_Measure(sec, .5f);
            text.iHateAI_Draw(sec, c - daxiao * .5f, Color.White, .5f);
        }
        if (s.BlinkFlash > 0)
        {
            float f = s.BlinkFlash / 12f;
            iHateAI_Bar(sb, pixel, c - new Vector2(22f * f, 0), c + new Vector2(22f * f, 0), 2f, Color.White * f);
            iHateAI_Bar(sb, pixel, c - new Vector2(0, 22f * f), c + new Vector2(0, 22f * f), 2f, Color.White * f);
        }
        if (!string.IsNullOrEmpty(s.BlinkKey))
        {
            Rectangle badge = new(r.Right - 12, r.Bottom - 10, 14, 12);
            iHateAI_Rect(sb, pixel, badge, new Color(10, 12, 24, 235));
            iHateAI_Border(sb, pixel, badge, Gold * .8f, 1);
            Vector2 size = text.iHateAI_Measure(s.BlinkKey, .42f);
            text.iHateAI_Draw(s.BlinkKey, new Vector2(badge.Center.X, badge.Center.Y) - size * .5f, new Color(255, 225, 150), .42f);
        }
    }

    private static void iHateAI_DrawLaser(SpriteBatch sb, Texture2D pixel, in FranHudState s, IFranStarText text)
    {
        Rectangle r = iHateAI_LaserIcon(s.Gauge);
        bool hao = s.LaserCooldown <= 0f;
        float breath = .5f + .5f * MathF.Sin(s.Time * 3f);
        Color qing = new(120, 220, 255);
        iHateAI_Rect(sb, pixel, r, new Color(6, 9, 22, 230));
        iHateAI_Border(sb, pixel, r, new Color(18, 31, 48, 245), 2);
        iHateAI_Border(sb, pixel, new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2),
            s.LaserCharging ? Color.Lerp(qing, Color.White, breath) : hao ? Color.Lerp(qing * .6f, qing, breath) : new Color(60, 90, 112), 1);
        // 图标：左侧剑尖菱形 + 向右射出的分层直线（墨边 / 青 / 白芯），程序绘制。
        Color zi1 = hao ? qing : new Color(60, 84, 110);
        Color core = hao ? Color.White : new Color(120, 130, 150);
        Vector2 c = new(r.Center.X, r.Center.Y);
        iHateAI_Bar(sb, pixel, c + new Vector2(-6, 0), c + new Vector2(13, 0), 9f, new Color(26, 64, 168) * (hao ? 1f : .5f));
        iHateAI_Bar(sb, pixel, c + new Vector2(-6, 0), c + new Vector2(13, 0), 5f, zi1);
        iHateAI_Bar(sb, pixel, c + new Vector2(-6, 0), c + new Vector2(13, 0), 1.6f, core);
        iHateAI_Diamond(sb, pixel, c + new Vector2(-8, 0), 9f, zi1);
        iHateAI_Diamond(sb, pixel, c + new Vector2(-8, 0), 4f, core);
        if (!hao)
        {
            int hh = (int)MathF.Round((r.Height - 4) * Math.Clamp(s.LaserCooldown, 0f, 1f));
            iHateAI_Rect(sb, pixel, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, hh), new Color(0, 0, 0, 150));
            string sec = s.LaserSeconds >= 10f ? ((int)MathF.Ceiling(s.LaserSeconds)).ToString() : s.LaserSeconds.ToString("0.0");
            Vector2 daxiao = text.iHateAI_Measure(sec, .5f);
            text.iHateAI_Draw(sec, c - daxiao * .5f, Color.White, .5f);
        }
        if (s.LaserFlash > 0)
        {
            float f = s.LaserFlash / 12f;
            iHateAI_Bar(sb, pixel, c - new Vector2(22f * f, 0), c + new Vector2(22f * f, 0), 2f, Color.White * f);
            iHateAI_Bar(sb, pixel, c - new Vector2(0, 22f * f), c + new Vector2(0, 22f * f), 2f, Color.White * f);
        }
        if (!string.IsNullOrEmpty(s.LaserKey))
        {
            Rectangle badge = new(r.Right - 12, r.Bottom - 10, 14, 12);
            iHateAI_Rect(sb, pixel, badge, new Color(10, 12, 24, 235));
            iHateAI_Border(sb, pixel, badge, qing * .8f, 1);
            Vector2 size = text.iHateAI_Measure(s.LaserKey, .42f);
            text.iHateAI_Draw(s.LaserKey, new Vector2(badge.Center.X, badge.Center.Y) - size * .5f, new Color(200, 240, 255), .42f);
        }
    }

    private static void iHateAI_DrawDivine(SpriteBatch sb, Texture2D pixel, in FranHudState s)
    {
        Rectangle r = iHateAI_DivineIcon(s.Gauge);
        Vector2 c = new Vector2(r.Center.X, r.Center.Y);
        float boing = .5f + .5f * MathF.Sin(s.Time * 4f);
        iHateAI_Diamond(sb, pixel, c, 9f, new Color(10, 17, 41));
        iHateAI_Diamond(sb, pixel, c, 7f, s.DivineArmed ? new Color(140, 92, 255) : new Color(48, 40, 74));
        iHateAI_Diamond(sb, pixel, c, 3f, s.DivineArmed ? Color.Lerp(new Color(255, 196, 70), Color.White, boing * .5f) : new Color(70, 64, 90));
    }

    private static void iHateAI_Rect(SpriteBatch sb, Texture2D pixel, Rectangle r, Color c) => sb.Draw(pixel, r, c);
    private static void iHateAI_Border(SpriteBatch sb, Texture2D pixel, Rectangle r, Color c, int t) {
        iHateAI_Rect(sb, pixel, new Rectangle(r.X, r.Y, r.Width, t), c);
        iHateAI_Rect(sb, pixel, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
        iHateAI_Rect(sb, pixel, new Rectangle(r.X, r.Y, t, r.Height), c);
        iHateAI_Rect(sb, pixel, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
    }
    private static void iHateAI_Bar(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, float w, Color c) {
        Vector2 e = b - a;
        sb.Draw(pixel, a, new Rectangle(0, 0, 1, 1), c, MathF.Atan2(e.Y, e.X), new Vector2(0f, .5f), new Vector2(e.Length(), w), SpriteEffects.None, 0f);
    }
    private static void iHateAI_Diamond(SpriteBatch sb, Texture2D pixel, Vector2 c, float size, Color color) =>
        sb.Draw(pixel, c, new Rectangle(0, 0, 1, 1), color, MathHelper.PiOver4, new Vector2(.5f), new Vector2(size), SpriteEffects.None, 0f);
}
