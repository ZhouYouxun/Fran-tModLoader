using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FranMod.Content.Items;

// One batched pass in the existing tooltip layer. Effects sit behind the baseline,
// leaving the binding and cooldown legible even at peak brightness.
internal static class FranShiFuTooltipFx
{
    internal static Microsoft.Xna.Framework.Graphics.Texture2D Pixel = null;
    private enum Style { Dash, Pierce, Laser, Blink, Potential, Thunder, Princess }
    private static readonly Dictionary<char, string> glyphs = new();
    private static readonly Color Ink = new(5, 6, 25);
    private static readonly Color Ice = new(232, 253, 255);
    private static readonly Color Gold = new(255, 206, 86);

    private static string iHateAI_G(char c) {
        if (!glyphs.TryGetValue(c, out string s)) glyphs[c] = s = c.ToString();
        return s;
    }

    private static float iHateAI_Hash(int x) {
        uint v = (uint)x * 747796405u + 2891336453u;
        v = ((v >> (int)((v >> 28) + 4u)) ^ v) * 277803737u;
        return ((v >> 22) ^ v) / 4294967295f;
    }

    internal static void iHateAI_Dash(DynamicSpriteFont f, string s, float x, float y, float scale, bool pierce) =>
        iHateAI_Draw(f, s, x, y, scale, pierce ? Style.Pierce : Style.Dash);
    internal static void iHateAI_Laser(DynamicSpriteFont f, string s, float x, float y, float scale) =>
        iHateAI_Draw(f, s, x, y, scale, Style.Laser);
    internal static void iHateAI_Blink(DynamicSpriteFont f, string s, float x, float y, float scale) =>
        iHateAI_Draw(f, s, x, y, scale, Style.Blink);
    internal static void iHateAI_Potential(DynamicSpriteFont f, string s, float x, float y, float scale) =>
        iHateAI_Draw(f, s, x, y, scale, Style.Potential);
    internal static void iHateAI_BlackThunder(DynamicSpriteFont f, string s, float x, float y, float scale, bool princess) =>
        iHateAI_Draw(f, s, x, y, scale, princess ? Style.Princess : Style.Thunder);

    private static void iHateAI_Stroke(float x, float y, float dx, float dy, float width, Color tint) {
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < .2f || width <= 0) return;
        Main.spriteBatch.Draw(Pixel ?? TextureAssets.MagicPixel.Value, new Vector2(x, y), new Rectangle(0, 0, 1, 1),
            tint, MathF.Atan2(dy, dx), new Vector2(0, .5f), new Vector2(len, width),
            Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
    }

    private static void iHateAI_Flare(float x, float y, float r, Color tint) {
        if (r < 1f) return;
        iHateAI_Stroke(x - r * 1.7f, y, r * 3.4f, 0, r * .44f, tint * .35f);
        iHateAI_Stroke(x - r * 1.3f, y, r * 2.6f, 0, 1.2f, Ice);
        iHateAI_Stroke(x - r * .35f, y + r, r * .7f, -r * 2, 1.2f, Ice);
    }

    private static void iHateAI_Draw(DynamicSpriteFont font, string text, float x, float y, float scale, Style style)
    {
        if (string.IsNullOrEmpty(text) || scale <= 0) return;
        float t1 = Main.GlobalTimeWrappedHourly;
        bool thunder = style is Style.Thunder or Style.Princess;
        bool dash = style is Style.Dash or Style.Pierce;
        Color hue = style switch
        {
            Style.Dash => new(47, 228, 206), Style.Pierce => new(45, 187, 255),
            Style.Laser => new(29, 242, 255), Style.Blink => new(150, 126, 255),
            Style.Potential => new(255, 146, 36), _ => new(166, 85, 255)
        };
        Color liang = style switch
        {
            Style.Princess or Style.Potential => Gold, Style.Blink => new(77, 244, 255),
            Style.Laser => new(255, 245, 164), Style.Pierce => new(139, 255, 227), _ => Ice
        };
        int key = text.IndexOf('['), end = text.IndexOf(']');
        Vector2 daxiao = font.MeasureString(text) * scale;
        float w = daxiao.X, h = Math.Min(25f * scale, daxiao.Y);
        float nameW = 0;
        for (int i = 0; i < (key <= 0 ? text.Length : key) && (i + 1 != key || !char.IsWhiteSpace(text[i])); i++)
            nameW += font.MeasureString(iHateAI_G(text[i])).X * scale;
        float u = t1 * (dash ? 1.1f : style == Style.Laser ? .55f : .72f) % 1f;
        float pai = style == Style.Laser ? Math.Clamp((u - .52f) * 3.1f, 0, 1) : u;
        float tou1 = w * pai, mid = y + h * .5f, baseY = y + h - scale * 2;
        float boing = MathF.Sin(MathHelper.Pi * pai);
        float shine = .5f + .5f * MathF.Sin(t1 * 4f);
        Color aura = new(hue.R, hue.G, hue.B, (byte)0);

        // 这里留白！上次多画一撇，按键前就凭空长了个斜杠。
        iHateAI_Stroke(x - 2 * scale, mid, nameW + 7 * scale, 0, h * .91f, Ink * .91f);
        float qi = x + nameW + 5 * scale;
        // Справа плавно в ноль, а то будто ножницами отрезали.
        for (int k = 0; k < 16; k++) {
            float fraction = k / 16f;
            float run = Math.Max(0f, w - nameW - 5 * scale) / 16f;
            float at = qi + run * k;
            iHateAI_Stroke(at, mid, run+.3f, 0, h*.85f, Ink * (.65f * (1f - fraction)));
            iHateAI_Stroke(at, baseY, run+.3f, 0, scale, hue * (.66f * (1f-fraction)));
        }
        for (int i = 0; i < 8; i++) {
            float k = i / 8f;
            iHateAI_Stroke(x + k * nameW, mid, nameW / 8f + .45f, 0, h * .85f, aura * (.37f - k * .24f));
        }
        iHateAI_Stroke(x - 2 * scale, baseY, nameW + 3 * scale, 0, 1.2f * scale, hue);
        // Light show on the baseline, please. People still need to read the key.
        iHateAI_Stroke(x - 3*scale, y + 2*scale, nameW*.44f, 0, scale*.8f, liang * (.47f+.32f*shine));
        if (dash)
        {
            for (int i = 0; i < 11; i++) {
                float t = (u + iHateAI_Hash(13*i)) % 1f;
                float len = Math.Min(t * w, (12f + 67f * iHateAI_Hash(61*i+1)) * scale);
                iHateAI_Stroke(x + t * w, y + h * (.13f + .78f * iHateAI_Hash(i+13)), -len, 2.8f * scale,
                    scale * (i % 3 == 0 ? 1.6f : .8f), (i % 2 == 0 ? liang : hue) * .58f);
            }
            for (int i = 0; i < 3; i++) {
                float at = x + tou1 - (i + 1) * 7 * scale;
                if (at < x || at > x+w-7*scale) continue;
                iHateAI_Stroke(at, baseY - h * .28f, 6*scale, h*.14f, 1.6f*scale, Ice * boing);
                iHateAI_Stroke(at, baseY, 6*scale, -h*.14f, 1.6f*scale, Ice * boing);
            }
        }
        else if (style == Style.Laser)
        {
            float xu = Math.Min(u * 2f, 1f) * (1f - pai);
            for (int i = 0; i < 7; i++) {
                float v = (u * 2f + i / 7f) % 1f;
                iHateAI_Stroke(x + (1-v)*w, baseY - (i%2)*3*scale, -Math.Min((1-v)*w, 17*scale), 0, scale, hue * xu);
            }
            iHateAI_Stroke(x, baseY, tou1, 0, 5*scale, aura * (.58f * boing));
            iHateAI_Stroke(x, baseY, tou1, 0, 1.6f*scale, Ice * boing);
            iHateAI_Flare(x + tou1, baseY - 2*scale, (xu * 5f + boing * 10f) * scale, hue);
        }
        else if (style == Style.Blink)
        {
            for (int i = 0; i < 7; i++) {
                float f = (u + iHateAI_Hash(i * 17)) % 1f;
                float at = x + (.04f + .92f * iHateAI_Hash(i * 37 + 7)) * w;
                float r = h * .23f * MathF.Sin(MathHelper.Pi * f);
                for (int j = -1; j <= 1; j += 2) {
                    iHateAI_Stroke(at, baseY - r + j*r, r*.56f, -j*r, 1.3f*scale, hue);
                    iHateAI_Stroke(at, baseY - r + j*r, -r*.56f, -j*r, scale, liang);
                }
            }
        }
        else if (thunder)
        {
            int tick = (int)(t1 * 11);
            for (int k = 0; k < 2; k++) {
                float at = x + w * (.50f*k + .055f*iHateAI_Hash(tick + k * 131));
                float py = baseY;
                for (int i = 0; i < 15; i++) {
                    float xia = baseY - (i % 3 == 0 ? .17f : .065f) * iHateAI_Hash(tick*29 + i + k*17) * h;
                    float dx = w * (i%3 == 1 ? -.008f : .048f);
                    iHateAI_Stroke(at, py, dx, xia-py, 3.8f*scale, hue * .62f);
                    iHateAI_Stroke(at, py, dx, xia-py, 2.2f*scale, Ink);
                    iHateAI_Stroke(at, py, dx, xia-py, scale*.75f, (i%4==1 ? liang : hue) * .92f);
                    at += dx;
                    py = xia;
                }
            }
        }
        else {
            for (int i = 0; i < 14; i++) {
                float f = (u + iHateAI_Hash(i)) % 1f;
                float at = x + w * iHateAI_Hash(i*47+16);
                iHateAI_Stroke(at, baseY - f*h*.68f, 3*scale, -5*scale, 1.7f*scale, liang * (1-f));
            }
        }
        float pen = x;
        for (int i = 0; i < text.Length; i++) {
            string g = iHateAI_G(text[i]);
            float advance = font.MeasureString(g).X * scale;
            float v = (pen - x + advance*.5f) / Math.Max(1f, w);
            float hot = Math.Max(0f, 1f - Math.Abs(v - pai)*11f) * boing;
            if (style == Style.Blink) hot = MathF.Pow(Math.Max(0f, MathF.Cos(v*15f - t1*6f)), 6f);
            if (style == Style.Potential) hot = .5f*shine;
            bool title = i < key, binding = i >= key && i <= end && key >= 0;
            Color c = binding ? liang : Color.Lerp(hue, Ice, title ? .63f : .72f);
            if (title) c = Color.Lerp(c, Color.White, .45f + .32f * MathF.Sin(t1*5f - i*.9f));
            if (thunder && title) c = Color.Lerp(c, liang, .16f + .26f*shine);
            if (char.IsDigit(text[i]) && !binding) c = Color.Lerp(c, liang, .8f);
            Vector2 pos = new(pen, y - hot * scale * (title ? 1.35f : .55f));
            if (hot > .05f || title)
            {
                float shift = scale * (1.5f + hot * (dash ? 6f : 3f));
                Color guang = aura * (title ? .42f : hot*.46f);
                Main.spriteBatch.DrawString(font, g, pos - Vector2.UnitX * shift, guang, 0, Vector2.Zero, scale, 0, 0);
                if (style == Style.Blink || thunder)
                    Main.spriteBatch.DrawString(font, g, pos + Vector2.UnitX * shift, liang * (hot*.66f), 0, Vector2.Zero, scale, 0, 0);
            }
            // 名字压一道硬阴影，别把整句话都描粗了。
            if (title)
                Main.spriteBatch.DrawString(font, g, pos + new Vector2(.9f, 1.3f)*scale, hue * .95f, 0, Vector2.Zero, scale, 0, 0);
            Utils.DrawBorderStringFourWay(Main.spriteBatch, font, g, pos.X, pos.Y, Color.Lerp(c, Color.White, hot), Ink, Vector2.Zero, scale);
            pen += advance;
        }
        if (thunder || style == Style.Potential)
            iHateAI_Flare(x + nameW * (.12f + .83f*u), y + 3*scale, (1.8f + 2.2f*shine)*scale, liang);
        if (dash) iHateAI_Flare(x + tou1, baseY - scale, 5f * scale * boing, hue);
    }
}
