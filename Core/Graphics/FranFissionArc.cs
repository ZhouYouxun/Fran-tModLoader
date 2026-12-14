using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Utilities;

namespace FranMod.Core.Graphics;

// A frozen fracture, built once per discharge. Only its reveal and extinction change over time.
// Drawing requires an additive SpriteBatch and Terraria's 1x1 pixel; no shader or external assets.
internal sealed class FranFissionArc
{
    private const int PointLimit = 132;
    private readonly List<Branch> branches = new();
    private readonly UnifiedRandom random;
    private int pointCount;

    private sealed class Branch
    {
        public Vector2[] Points;
        public float Width;
        public float RevealStart;
        public float RevealSpan;
        public int Depth;
    }

    public FranFissionArc(Vector2 offset, int seed, float width, int depth = 2)
    {
        random = new UnifiedRandom(seed);
        if (!iHateAI_IsFinite(offset) || offset.LengthSquared() < 4f || offset.LengthSquared() > 2400f * 2400f)
            return;
        iHateAI_Build(Vector2.Zero, offset, MathHelper.Clamp(width, 0.6f, 7f),
            0, Math.Clamp(depth, 0, 2), 0f, 1f);
    }

    private void iHateAI_Build(Vector2 start, Vector2 end, float width, int depth, int maxDepth,
        float revealStart, float revealSpan)
    {
        float chang = Vector2.Distance(start, end);
        if (chang < 7f || pointCount >= PointLimit - 3)
            return;
        int shu = Math.Min(PointLimit - pointCount,
            Math.Clamp((int)(chang / (depth == 0 ? 32f : 20f)) + 3, 4, depth == 0 ? 28 : 8));
        pointCount += shu;
        Vector2 zhou = (end - start) / chang;
        Vector2 fa = new(-zhou.Y, zhou.X);
        Vector2[] points = new Vector2[shu];
        points[0] = start;
        points[^1] = end;
        float bend = MathHelper.Clamp(chang * 0.075f, 2f, 24f) / (1f + depth * 0.3f);
        float displacement = 0f;
        for (int i = 1; i < shu - 1; i++) {
            float t = (i + random.NextFloat(-0.24f, 0.24f)) / (shu - 1f);
            displacement = displacement * -0.18f + random.NextFloat(-bend, bend);
            points[i] = Vector2.Lerp(start, end, t) + fa * displacement *
                (0.35f + 0.65f * MathF.Sin(t * MathHelper.Pi));
        }
        branches.Add(new Branch
        {
            Points = points, Width = width, Depth = depth,
            RevealStart = revealStart, RevealSpan = revealSpan
        });

        if (depth >= maxDepth)
            return;
        // Spaced anchor candidates prevent dense webs and keep the main direction legible.
        int forkCount = depth == 0 ? Math.Clamp((int)(chang / 100f), 1, 5) : 1;
        for (int fork = 0; fork < forkCount; fork++) {
            int anchor = Math.Clamp((int)((fork + random.NextFloat(0.65f, 1.35f)) *
                (shu - 2f) / (forkCount + 1f)), 1, shu - 2);
            Vector2 localAxis = (points[anchor + 1] - points[anchor]).SafeNormalize(zhou);
            float bian = random.NextBool() ? 1f : -1f;
            Vector2 fang = localAxis.RotatedBy(bian * random.NextFloat(0.48f, 1.05f));
            float gou = Math.Min(112f, chang * random.NextFloat(0.16f, 0.30f));
            float anchorTime = revealStart + revealSpan * anchor / (shu - 1f);
            iHateAI_Build(points[anchor], points[anchor] + fang * gou, width * 0.48f,
                depth + 1, maxDepth, anchorTime, revealSpan * gou / chang * 0.7f);
        }
    }

    public void iHateAI_Draw(SpriteBatch spriteBatch, Vector2 origin, Color color, float age,
        float lifetime, float growthFrames = 3f, float opacity = 1f)
    {
        if (!iHateAI_IsFinite(origin) || age < 0f || age >= lifetime || opacity <= 0f)
            return;
        float growth = MathHelper.Clamp(age / Math.Max(0.5f, growthFrames), 0f, 1.4f);
        float ming = MathHelper.Clamp(age / Math.Max(1f, lifetime), 0f, 1f);
        float shan = age < growthFrames + 1f ? 1.12f : 1f;
        foreach (Branch branch in branches) {
            float extinction = branch.Depth == 0 ? 1f : branch.Depth == 1 ? 0.78f : 0.57f;
            float dan = 1f - Utils.GetLerpValue(extinction * 0.45f, extinction, ming, true);
            float reveal = MathHelper.Clamp((growth - branch.RevealStart) /
                Math.Max(0.01f, branch.RevealSpan), 0f, 1f);
            if (dan <= 0f || reveal <= 0f)
                continue;
            float visibleSegments = reveal * (branch.Points.Length - 1);
            Color colur = branch.Depth == 0 ? color : Color.Lerp(color, Color.White, 0.2f);
            for (int i = 0; i < branch.Points.Length - 1 && i < visibleSegments; i++) {
                Vector2 a = origin + branch.Points[i];
                Vector2 b = origin + Vector2.Lerp(branch.Points[i], branch.Points[i + 1],
                    Math.Min(1f, visibleSegments - i));
                float along = i / (branch.Points.Length - 1f);
                float shou = branch.Depth == 0 ? 0.82f + 0.18f * along : 1f - along * 0.72f;
                float kuan = branch.Width * shou * (0.75f + dan * 0.25f);
                float li = dan * shan * opacity;
                iHateAI_DrawLine(spriteBatch, a, b, colur * (li * 0.12f), kuan * 5f);
                iHateAI_DrawLine(spriteBatch, a, b, colur * (li * 0.54f), kuan * 1.9f);
                iHateAI_DrawLine(spriteBatch, a, b, Color.Lerp(colur, Color.White, 0.86f) * li,
                    Math.Max(0.65f, kuan * 0.62f));
            }
        }
    }

    internal static void iHateAI_DrawLine(SpriteBatch spriteBatch, Vector2 a, Vector2 b, Color color, float width)
    {
        Vector2 yan = b - a;
        float chang = yan.Length();
        if (!float.IsFinite(chang) || chang < 0.05f || !float.IsFinite(width))
            return;
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, yan.ToRotation(), new Vector2(0f, 0.5f),
            new Vector2(chang, width), SpriteEffects.None, 0f);
    }

    private static bool iHateAI_IsFinite(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y);
}
