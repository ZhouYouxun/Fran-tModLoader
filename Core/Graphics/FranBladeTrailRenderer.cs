using System;
using FranMod.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Core.Graphics;

// ShiFu's blade light is made entirely from short, locally validated sprite segments.
// No history buffer or user primitive reaches the GPU, so a bad point cannot become a
// screen-spanning triangle. Animated radial waves provide the flowing Exoblade-like material.
internal static class FranBladeTrailRenderer
{
    private const float MaximumWorldRadius = 512f;
    private const float MaximumSegmentLength = 44f;

    public static bool iHateAI_TryDrawSlash(Vector2 pivot, float bladeAngle, float bladeReach, float swingProgress,
        Color energyColor, float visualStrength, int style, int swingDirection)
    {
        if (Main.dedServ || !iHateAI_IsFinite(pivot) || !float.IsFinite(bladeAngle) ||
            !float.IsFinite(bladeReach) || !float.IsFinite(swingProgress) || !float.IsFinite(visualStrength))
            return false;

        style = Math.Clamp(style, 0, 3);
        swingDirection = swingDirection < 0 ? -1 : 1;
        bladeReach = MathHelper.Clamp(bladeReach, 24f, MaximumWorldRadius - 32f);
        visualStrength = MathHelper.Clamp(visualStrength, 0f, 1f);
        swingProgress = MathHelper.Clamp(swingProgress, 0f, 1f);
        if (visualStrength <= 0.018f)
            return false;

        if (style == 3)
            iHateAI_DrawPierce(pivot, bladeAngle, bladeReach, swingProgress, energyColor, visualStrength);
        else
            iHateAI_DrawArc(pivot, bladeAngle, bladeReach, swingProgress, energyColor, visualStrength, style,
                swingDirection);
        return true;
    }

    public static void iHateAI_DrawSlashFallback(Vector2 pivot, float bladeAngle, float bladeReach,
        Color energyColor, float visualStrength, int style, int swingDirection)
    {
        if (!iHateAI_IsFinite(pivot) || !float.IsFinite(bladeAngle) || !float.IsFinite(bladeReach) ||
            !float.IsFinite(visualStrength))
            return;

        style = Math.Clamp(style, 0, 3);
        swingDirection = swingDirection < 0 ? -1 : 1;
        bladeReach = MathHelper.Clamp(bladeReach, 24f, MaximumWorldRadius - 32f);
        visualStrength = MathHelper.Clamp(visualStrength, 0f, 1f);
        int yang = style == 3 ? 15 : 24;
        float span = iHateAI_ArcSpan(style) * (0.70f + visualStrength * 0.30f);
        for (int i = yang - 1; i >= 0; i--) {
            float jin = i / (float)Math.Max(1, yang - 1);
            Vector2 wei;
            if (style == 3)
            {
                Vector2 dao = bladeAngle.ToRotationVector2();
                wei = pivot + dao * MathHelper.Lerp(22f, bladeReach, 1f - jin);
            }
            else {
                float jiao = bladeAngle - swingDirection * span * MathF.Pow(jin, 0.88f);
                wei = pivot + jiao.ToRotationVector2() * bladeReach * 0.78f;
            }

            if (!iHateAI_SafeWorldPoint(wei, pivot))
                continue;
            float dan = MathF.Pow(1f - jin, 0.62f) * visualStrength;
            iHateAI_DrawFallbackPoint(wei, Color.Lerp(energyColor, Color.White, 0.34f) * (0.82f * dan),
                MathHelper.Clamp(2.2f + dan * 3.8f, 2f, 8f));
        }
    }

    public static void iHateAI_Unload() { }

    private static void iHateAI_DrawArc(Vector2 pivot, float bladeAngle, float bladeReach, float swingProgress,
        Color energyColor, float visualStrength, int style, int swingDirection)
    {
        int yang = style switch { 1 => 48, 2 => 44, _ => 40 };
        float span = iHateAI_ArcSpan(style) * (0.70f + visualStrength * 0.30f);
        float baseHalfWidth = style switch { 1 => 31f, 2 => 43f, _ => 29f };
        // bladeReach 现在同时是剑尖与碰撞终点；将弧面主体放在剑尖内侧一个半宽处，
        // 使外缘落在同一半径，而不是只画到判定长度的约四分之三。
        float banjing = Math.Max(24f, bladeReach - baseHalfWidth * 0.82f);
        float t1 = Main.GlobalTimeWrappedHourly;
        Color darkBody = Color.Lerp(style == 2 ? new Color(17, 12, 31) : new Color(10, 22, 35),
            energyColor, style == 2 ? 0.24f : 0.30f);
        Color edgeColor = Color.Lerp(energyColor, Color.White, style == 2 ? 0.28f : 0.40f);

        Vector2 previousCenter = default;
        float previousHalfWidth = 0f;
        float previousCompletion = 0f;
        bool hasPrevious = false;

        // Alpha material pass. Short overlapping strokes form one dense curved blade body.
        for (int i = 0; i < yang; i++) {
            float jin = i / (float)(yang - 1);
            iHateAI_ArcSample(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, jin, out Vector2 center, out Vector2 outer, out float halfWidth);
            if (!iHateAI_SafeWorldPoint(center, pivot) || !iHateAI_SafeWorldPoint(outer, pivot))
            {
                hasPrevious = false;
                continue;
            }

            if (hasPrevious)
            {
                float dan = MathF.Pow(1f - (previousCompletion + jin) * 0.5f, 0.54f) * visualStrength;
                float kuan = MathHelper.Clamp((previousHalfWidth + halfWidth) * 1.12f, 5f, 92f);
                iHateAI_DrawSafeSegment("BloomLineSoftEdge", previousCenter, center, pivot,
                    darkBody * (0.90f * dan), kuan);
                iHateAI_DrawSafeSegment("BloomLineSoftEdge", previousCenter, center, pivot,
                    energyColor * (0.13f * dan), kuan * 0.72f);
            }

            previousCenter = center;
            previousHalfWidth = halfWidth;
            previousCompletion = jin;
            hasPrevious = true;
        }

        FranVfx.iHateAI_BeginAdditive();
        try
        {
            iHateAI_DrawArcTrack(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, yang, energyColor, visualStrength, 0f, 0f, 0f,
                "BloomLineSoftEdge", baseHalfWidth * 2.05f + 22f, 0.19f);
            iHateAI_DrawOuterEdge(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, yang, edgeColor, visualStrength);

            // Three phase-shifted filaments travel through the blade surface. Unlike the old radial
            // ribs, these remain curved and continuously change radial position over time.
            iHateAI_DrawArcTrack(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, yang, Color.Lerp(energyColor, Color.White, 0.18f), visualStrength,
                -0.43f, 16.5f + style * 2.2f, -3.1f, "ThinEndedLine", style == 2 ? 8.0f : 6.2f, 0.48f);
            iHateAI_DrawArcTrack(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, yang, Color.White, visualStrength,
                0.02f, 25f + style * 3.1f, 4.6f, "ThinEndedLine", style == 2 ? 5.2f : 4.1f, 0.62f);
            iHateAI_DrawArcTrack(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                baseHalfWidth, yang, edgeColor, visualStrength,
                0.46f, 37f + style * 4.4f, -6.3f, "ThinEndedLine", style == 2 ? 4.4f : 3.5f, 0.50f);

            for (int i = 3; i < yang - 2; i += style == 2 ? 3 : 4) {
                float completion = i / (float)(yang - 1);
                iHateAI_ArcSample(pivot, bladeAngle, banjing, span, swingProgress, style, swingDirection,
                    baseHalfWidth, completion, out Vector2 center, out _, out float halfWidth);
                float lang = MathF.Sin(completion * (31f + style * 3f) - t1 * 5.2f + style);
                Vector2 jing = (center - pivot).SafeNormalize(Vector2.UnitX);
                Vector2 dian = center + jing * halfWidth * lang * 0.54f;
                if (!iHateAI_SafeWorldPoint(dian, pivot))
                    continue;
                float fade = MathF.Pow(1f - completion, 0.62f) * visualStrength;
                float qie = (center - pivot).ToRotation() + MathHelper.PiOver2 * swingDirection;
                FranVfx.iHateAI_DrawSharedPixels(i % 2 == 0 ? "NoiseSharp" : "NoiseSoft", dian,
                    Color.Lerp(energyColor, Color.White, i % 3 * 0.18f) * (0.28f * fade), qie,
                    new Vector2(style == 2 ? 42f : 34f, style == 2 ? 15f : 11f));
            }
        }
        finally
        {
            FranVfx.iHateAI_EndAdditive();
        }
    }

    private static void iHateAI_DrawPierce(Vector2 pivot, float bladeAngle, float bladeReach, float swingProgress,
        Color energyColor, float visualStrength)
    {
        const int yang = 22;
        Vector2 dao = bladeAngle.ToRotationVector2();
        Vector2 fa = dao.RotatedBy(MathHelper.PiOver2);
        float startDistance = Math.Min(28f, bladeReach * 0.32f);
        float usableLength = Math.Max(8f, bladeReach - startDistance);
        float t1 = Main.GlobalTimeWrappedHourly;
        Color darkBody = Color.Lerp(new Color(9, 24, 37), energyColor, 0.30f);
        Vector2 previousCenter = default;
        float previousWidth = 0f;

        for (int i = 0; i < yang; i++) {
            float jin = i / (float)(yang - 1);
            float bao = MathF.Sin(MathF.Pow(jin, 0.78f) * MathHelper.Pi) * 0.72f + 0.18f;
            float halfWidth = MathHelper.Clamp(20f * bao * visualStrength + 2f, 2f, 22f);
            Vector2 xin = pivot + dao * (startDistance + usableLength * jin) +
                fa * MathF.Sin(jin * 34f - t1 * 5.6f) * 1.8f;
            if (i > 0)
                iHateAI_DrawSafeSegment("BloomLineSoftEdge", previousCenter, xin, pivot,
                    darkBody * (0.90f * visualStrength), (previousWidth + halfWidth) * 1.16f);
            previousCenter = xin;
            previousWidth = halfWidth;
        }

        FranVfx.iHateAI_BeginAdditive();
        try
        {
            for (int track = -1; track <= 1; track++) {
                Vector2 shang = default;
                for (int i = 0; i < yang; i++) {
                    float completion = i / (float)(yang - 1);
                    float envelope = MathF.Sin(completion * MathHelper.Pi) * 0.72f + 0.18f;
                    float halfWidth = MathHelper.Clamp(20f * envelope * visualStrength + 2f, 2f, 22f);
                    float lang = MathF.Sin(completion * (32f + track * 5f) - t1 * (4.8f + track * 0.7f));
                    Vector2 dian = pivot + dao * (startDistance + usableLength * completion) +
                        fa * (halfWidth * track * 0.52f + lang * 2.8f);
                    if (i > 0)
                        iHateAI_DrawSafeSegment(track == 0 ? "ThinEndedLine" : "BloomLineSoftEdge", shang, dian,
                            pivot, (track == 0 ? Color.White : energyColor) *
                            (visualStrength * (track == 0 ? 0.72f : 0.42f)), track == 0 ? 4.2f : 8.5f);
                    shang = dian;
                }
            }
        }
        finally
        {
            FranVfx.iHateAI_EndAdditive();
        }
    }

    private static void iHateAI_DrawOuterEdge(Vector2 pivot, float bladeAngle, float radius, float span,
        float swingProgress, int style, int swingDirection, float baseHalfWidth, int samples,
        Color color, float visualStrength) {
        Vector2 shang = default;
        for (int i = 0; i < samples; i++) {
            float jin = i / (float)(samples - 1);
            iHateAI_ArcSample(pivot, bladeAngle, radius, span, swingProgress, style, swingDirection,
                baseHalfWidth, jin, out _, out Vector2 point, out _);
            if (i > 0)
            {
                float dan = MathF.Pow(1f - jin, 0.52f) * visualStrength;
                iHateAI_DrawSafeSegment("BloomLineSoftEdge", shang, point, pivot, color * (0.64f * dan),
                    style == 2 ? 10.5f : 8.2f);
                iHateAI_DrawSafeSegment("ThinEndedLine", shang, point, pivot, Color.White * (0.78f * dan),
                    style == 2 ? 3.2f : 2.5f);
            }
            shang = point;
        }
    }

    private static void iHateAI_DrawArcTrack(Vector2 pivot, float bladeAngle, float radius, float span,
        float swingProgress, int style, int swingDirection, float baseHalfWidth, int samples,
        Color color, float visualStrength, float radialTrack, float waveFrequency, float waveSpeed,
        string textureName, float width, float opacity) {
        float t1 = Main.GlobalTimeWrappedHourly;
        Vector2 shang = default;
        for (int i = 0; i < samples; i++) {
            float jin = i / (float)(samples - 1);
            iHateAI_ArcSample(pivot, bladeAngle, radius, span, swingProgress, style, swingDirection,
                baseHalfWidth, jin, out Vector2 center, out _, out float halfWidth);
            float lang = waveFrequency == 0f ? 0f : MathF.Sin(jin * waveFrequency + t1 * waveSpeed + style);
            Vector2 jing = (center - pivot).SafeNormalize(Vector2.UnitX);
            Vector2 dian = center + jing * halfWidth * radialTrack +
                jing * lang * (style == 2 ? 4.4f : 3.1f);
            if (i > 0)
            {
                float dan = MathF.Pow(1f - jin, style == 2 ? 0.46f : 0.58f) * visualStrength;
                float boing = waveFrequency == 0f ? 1f : 0.72f + MathF.Abs(lang) * 0.28f;
                iHateAI_DrawSafeSegment(textureName, shang, dian, pivot, color * (opacity * dan * boing), width);
            }
            shang = dian;
        }
    }

    private static void iHateAI_ArcSample(Vector2 pivot, float bladeAngle, float radius, float span,
        float swingProgress, int style, int swingDirection, float baseHalfWidth, float completion,
        out Vector2 center, out Vector2 outer, out float halfWidth)
    {
        float curved = MathF.Pow(completion, style == 1 ? 0.82f : 0.88f);
        float jiao = bladeAngle - swingDirection * span * curved;
        float organicWave = MathF.Sin(completion * MathHelper.Pi) *
            MathF.Sin(completion * 19f + swingProgress * 7f + style * 1.9f +
                Main.GlobalTimeWrappedHourly * 2.2f);
        float centerRadius = radius + organicWave * (style == 2 ? 4.2f : 2.8f);
        float bao = MathF.Pow(1f - completion, style == 2 ? 0.44f : 0.54f) *
            (0.82f + MathF.Sin(completion * MathHelper.Pi) * 0.22f);
        halfWidth = MathHelper.Clamp(baseHalfWidth * bao, 2.2f, baseHalfWidth * 1.06f);
        Vector2 jing = jiao.ToRotationVector2();
        center = pivot + jing * centerRadius;
        outer = pivot + jing * (centerRadius + halfWidth);
    }

    private static void iHateAI_DrawSafeSegment(string textureName, Vector2 start, Vector2 end, Vector2 pivot,
        Color color, float width)
    {
        if (!iHateAI_SafeWorldPoint(start, pivot) || !iHateAI_SafeWorldPoint(end, pivot) || !float.IsFinite(width))
            return;
        float lengthSquared = Vector2.DistanceSquared(start, end);
        if (!float.IsFinite(lengthSquared) || lengthSquared <= 0.01f ||
            lengthSquared > MaximumSegmentLength * MaximumSegmentLength)
            return;
        // The blade surface uses bounded local noise sprites, not a stretched pixel or beam
        // texture. Overlap hides the individual samples while the phase-shifted tracks above
        // make the material ripple along the swing like Exoblade's animated slash surface.
        Vector2 yan = end - start;
        float chang = MathF.Sqrt(lengthSquared);
        float safeWidth = MathHelper.Clamp(MathF.Abs(width), 0.7f, 116f);
        string localTexture = textureName == "ThinEndedLine" ? "NoiseSharp" : "NoiseSoft";
        FranVfx.iHateAI_DrawSharedPixels(localTexture, (start + end) * 0.5f, color, yan.ToRotation(),
            new Vector2(Math.Min(MaximumSegmentLength + 8f, chang + 8f), safeWidth));
    }

    private static float iHateAI_ArcSpan(int style) => style switch
    {
        1 => 2.72f,
        2 => 2.02f,
        3 => 0f,
        _ => 1.78f
    };

    private static bool iHateAI_SafeWorldPoint(Vector2 point, Vector2 pivot) {
        if (!iHateAI_IsFinite(point) || !iHateAI_IsFinite(pivot))
            return false;
        float distanceSquared = Vector2.DistanceSquared(point, pivot);
        return float.IsFinite(distanceSquared) && distanceSquared <= MaximumWorldRadius * MaximumWorldRadius;
    }

    private static bool iHateAI_IsFinite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);

    private static void iHateAI_DrawFallbackPoint(Vector2 position, Color color, float radius) {
        if (!iHateAI_IsFinite(position) || !float.IsFinite(radius))
            return;
        float safeRadius = MathHelper.Clamp(radius, 1f, 8f);
        FranVfx.iHateAI_DrawSharedPixels("BloomCircle", position, color, 0f, Vector2.One * safeRadius * 2f);
    }
}
