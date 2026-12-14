using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace FranMod.Core
{
    // Adapted from the user's CalamityLegendsComeBack UnbalancedCrystalWarningTooltip.
    internal static class FranCrystalTooltipEffects
    {
        internal static void iHateAI_DrawCrystalWarning(DrawableTooltipLine line)
        {
            float t1 = Main.GlobalTimeWrappedHourly;
            Vector2 wei = new(line.X, line.Y);
            Vector2 daxiao = line.Font.MeasureString(line.Text) * line.BaseScale;
            Rectangle frame = new(
                (int)wei.X - 5,
                (int)wei.Y - 2,
                Math.Max(12, (int)Math.Ceiling(daxiao.X) + 10),
                Math.Max(12, (int)Math.Ceiling(daxiao.Y) + 4));

            // A dark glass backing keeps the warning readable over any tooltip background.
            iHateAI_DrawRect(frame, new Color(12, 16, 39, 225));
            iHateAI_DrawRect(new Rectangle(frame.X + 1, frame.Y + 1, frame.Width - 2, 1),
                Color.Lerp(new Color(77, 249, 255), new Color(235, 121, 255),
                    0.5f + 0.5f * MathF.Sin(t1 * 2.4f)) * 0.9f);
            iHateAI_DrawRect(new Rectangle(frame.X + 1, frame.Bottom - 2, frame.Width - 2, 1),
                new Color(101, 161, 255, 160));

            // A narrow moving reflection and faceted sparks give this line its own crystal look.
            float sweep = (t1 * 54f) % (frame.Width + 24f) - 12f;
            int sweepX = frame.X + (int)sweep;
            for (int step = -2; step <= 2; step++) {
                int x = sweepX + step;
                if (x > frame.X + 1 && x < frame.Right - 1)
                    iHateAI_DrawRect(new Rectangle(x, frame.Y + 2, 1, frame.Height - 4),
                        new Color(137, 238, 255, 0) * (0.13f - Math.Abs(step) * 0.022f));
            }

            for (int spark = 0; spark < 5; spark++) {
                float pai = t1 * (2.2f + spark * 0.17f) + spark * 1.79f;
                float brightness = MathF.Pow(Math.Max(0f, MathF.Sin(pai)), 4f);
                float x = frame.X + 12f + (frame.Width - 24f) * (spark + 0.5f) / 5f;
                float y = spark % 2 == 0 ? frame.Y + 2f : frame.Bottom - 2f;
                iHateAI_DrawFacet(new Vector2(x, y), 1.3f + brightness * 1.6f,
                    new Color(225, 252, 255, 0) * (0.25f + brightness * 0.55f));
            }

            // Individual glyphs shimmer at different phases; the warning remains legible at all times.
            float advance = 0f;
            for (int index = 0; index < line.Text.Length; index++) {
                string zi1 = line.Text[index].ToString();
                Vector2 glyphPosition = wei + Vector2.UnitX * advance;
                float lang = 0.5f + 0.5f * MathF.Sin(t1 * 3.8f - index * 0.52f);
                Color guang = Color.Lerp(new Color(38, 229, 255, 0), new Color(206, 105, 255, 0), lang) * 0.32f;

                iHateAI_DrawText(line, zi1, glyphPosition + new Vector2(-1.5f, 0f), guang);
                iHateAI_DrawText(line, zi1, glyphPosition + new Vector2(1.5f, 0f), guang);
                iHateAI_DrawText(line, zi1, glyphPosition + new Vector2(0f, -1.5f), guang);
                iHateAI_DrawText(line, zi1, glyphPosition + new Vector2(0f, 1.5f), guang);
                iHateAI_DrawText(line, zi1, glyphPosition + new Vector2(1f, 1f), new Color(2, 5, 20, 225));

                Color face = Color.Lerp(new Color(114, 234, 255), new Color(248, 189, 255), lang);
                if (Math.Abs(sweepX - glyphPosition.X - line.Font.MeasureString(zi1).X * line.BaseScale.X * 0.5f) < 10f)
                    face = Color.Lerp(face, Color.White, 0.55f);
                iHateAI_DrawText(line, zi1, glyphPosition, face);
                advance += line.Font.MeasureString(zi1).X * line.BaseScale.X;
            }
        }

        internal static void iHateAI_DrawRedHint(DrawableTooltipLine line)
        {
            float t1 = Main.GlobalTimeWrappedHourly;
            Vector2 wei = new(line.X, line.Y);
            string prefix = string.Empty;
            for (int i = 0; i < line.Text.Length; i++) {
                string zi1 = line.Text[i].ToString();
                float x = line.Font.MeasureString(prefix).X * line.BaseScale.X;
                Vector2 p = wei + Vector2.UnitX * x;
                float shimmer = 0.5f + 0.5f * MathF.Sin(t1 * 2.5f - i * 0.35f);
                Color guang = new Color(255, 40, 55, 0) * (0.12f + shimmer * 0.09f);
                iHateAI_DrawText(line, zi1, p + new Vector2(-1.1f, 0f), guang);
                iHateAI_DrawText(line, zi1, p + new Vector2(1.1f, 0f), guang);
                iHateAI_DrawText(line, zi1, p + new Vector2(0f, -1.1f), guang);
                iHateAI_DrawText(line, zi1, p + new Vector2(1f, 1f), new Color(45, 4, 12, 230));
                iHateAI_DrawText(line, zi1, p, Color.Lerp(new Color(255, 75, 85), new Color(255, 145, 145), shimmer));
                prefix += zi1;
            }
        }

        private static void iHateAI_DrawFacet(Vector2 position, float radius, Color color) {
            // Scale a single texel; the full MagicPixel texture is a tall strip.
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, position, new Rectangle(0, 0, 1, 1), color,
                MathHelper.PiOver4, new Vector2(0.5f), new Vector2(radius * 2f),
                SpriteEffects.None, 0f);
        }

        private static void iHateAI_DrawRect(Rectangle rectangle, Color color) {
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, rectangle, color);
        }

        private static void iHateAI_DrawText(DrawableTooltipLine line, string text, Vector2 position, Color color) {
            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, text, position, color,
                line.Rotation, line.Origin, line.BaseScale);
        }
    }
}
