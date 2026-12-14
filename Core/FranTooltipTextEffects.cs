using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace FranMod.Core;

internal static class FranTooltipTextEffects
{
    private static readonly Color[] ShiFuPrismPalette =
    [
        new Color(76, 218, 255),  // telekinetic ice blue
        new Color(128, 145, 255), // sword-steel periwinkle
        new Color(211, 103, 244), // Fran violet
        new Color(255, 183, 92),  // ShiFu gold
        new Color(118, 239, 206)  // magic-stone mint
    ];

    public static Color iHateAI_PrismaticColor(float position)
    {
        float wrapped = position % ShiFuPrismPalette.Length;
        if (wrapped < 0f)
            wrapped += ShiFuPrismPalette.Length;
        int hao = (int)wrapped;
        float amount = wrapped - hao;
        amount = amount * amount * (3f - 2f * amount);
        return Color.Lerp(ShiFuPrismPalette[hao],
            ShiFuPrismPalette[(hao + 1) % ShiFuPrismPalette.Length], amount);
    }

    /// <summary>
    /// Draws a restrained travelling prism across ShiFu's name. The dark indigo shadow keeps the
    /// letters readable; the one-pixel halo is deliberately kept smaller than heavy endgame blooms.
    /// </summary>
    public static void iHateAI_DrawShiFuPrismaticName(DrawableTooltipLine line)
    {
        Vector2 wei = new(line.X, line.Y);
        float t1 = Main.GlobalTimeWrappedHourly;

        ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, line.Text,
            wei + new Vector2(1.25f, 1.5f), new Color(18, 12, 35, 220),
            line.Rotation, line.Origin, line.BaseScale);

        string prefix = string.Empty;
        for (int i = 0; i < line.Text.Length; i++) {
            string zi1 = line.Text[i].ToString();
            float advance = line.Font.MeasureString(prefix).X * line.BaseScale.X;
            Vector2 glyphPosition = wei + (Vector2.UnitX * advance).RotatedBy(line.Rotation);
            float pai = t1 * 0.72f + advance * 0.018f;
            Color prism = iHateAI_PrismaticColor(pai);
            float breathe = 0.5f + 0.5f * MathF.Sin(t1 * 2.6f - i * 0.58f);
            Color shen = Color.Lerp(prism, Color.White, 0.06f + breathe * 0.14f);
            Color halo = prism * (0.13f + breathe * 0.05f);

            for (int side = 0; side < 4; side++) {
                Vector2 pian = (MathHelper.PiOver2 * side + t1 * 0.20f)
                    .ToRotationVector2() * 1.05f;
                ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, zi1,
                    glyphPosition + pian, halo, line.Rotation, line.Origin, line.BaseScale);
            }

            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, zi1,
                glyphPosition, shen, line.Rotation, line.Origin, line.BaseScale);
            prefix += zi1;
        }
    }

    /// <summary>Draws stable golden body text with a soft halo and a travelling warm highlight.</summary>
    public static void iHateAI_DrawGolden(DrawableTooltipLine line)
    {
        Vector2 wei = new(line.X, line.Y);
        float t1 = Main.GlobalTimeWrappedHourly;
        float boing = 0.5f + 0.5f * MathF.Sin(t1 * 3.1f);
        float haloRadius = 1.35f + boing * 0.45f;
        Color halo = new Color(255, 171, 42, 0) * (0.22f + boing * 0.08f);

        const int HaloDraws = 10;
        for (int i = 0; i < HaloDraws; i++) {
            Vector2 pian = (MathHelper.TwoPi * i / HaloDraws + t1 * 0.35f)
                .ToRotationVector2() * haloRadius;
            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, line.Text,
                wei + pian, halo, line.Rotation, line.Origin, line.BaseScale);
        }

        ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, line.Text,
            wei + new Vector2(1.25f, 1.5f), new Color(45, 24, 5, 210),
            line.Rotation, line.Origin, line.BaseScale);

        string prefix = string.Empty;
        for (int i = 0; i < line.Text.Length; i++) {
            string zi1 = line.Text[i].ToString();
            float advance = line.Font.MeasureString(prefix).X * line.BaseScale.X;
            Vector2 glyphPosition = wei + (Vector2.UnitX * advance).RotatedBy(line.Rotation);
            float travellingWave = 0.5f + 0.5f * MathF.Sin(t1 * 4.2f - i * 0.82f);
            travellingWave *= travellingWave;
            Color shen = Color.Lerp(new Color(211, 132, 28),
                new Color(255, 246, 166), travellingWave);

            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, zi1,
                glyphPosition, shen, line.Rotation, line.Origin, line.BaseScale);
            prefix += zi1;
        }
    }
}
