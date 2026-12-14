using System;
using Microsoft.Xna.Framework;

namespace FranMod.Core;

/// <summary>每位 Boss 对应一个真实的 IAU 88 星座（v5.4）。纯数据，离线渲染工程也编译这个文件。
/// 数据来源：d3-celestial（BSD-3）的 constellations.lines.json（标准连线）与 stars.6.json（星等），
/// 本地以星座中心做球心投影（gnomonic），东在左、北在上（仰望天空的方向），再归一到 [-1, 1]（保持长宽比，y 向下）。
/// Center / Scale 为总览星图中的归一化位置与相对大小；Mags 为每颗星的视星等（越小越亮，决定星点大小）；Main 为最亮星。
/// 星点本身不可交互，只有整座星座是点击目标。</summary>
public readonly record struct FranConstellation(FranStarBoss Boss, string Code, Vector2 Center, float Scale, int Main,
    Vector2[] Points, float[] Mags, (byte A, byte B)[] Edges, Vector2 Extent);

public static class FranStarConstellations
{
    public static readonly FranConstellation[] All = new FranConstellation[(int)FranStarBoss.MoonLord + 1];

    static FranStarConstellations()
    {
        iHateAI_Add(FranStarBoss.KingSlime, "CrB", 0.071f, 0.83f, 1.00f, 2,
            [new(0.681f, -0.726f), new(1.000f, -0.118f), new(0.602f, 0.546f), new(0.111f, 0.666f), new(-0.309f, 0.726f), new(-0.794f, 0.495f), new(-1.000f, -0.325f)],
            [4.14f, 3.66f, 2.22f, 3.81f, 4.59f, 4.14f, 4.98f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]);
        iHateAI_Add(FranStarBoss.EyeOfCthulhu, "Per", 0.214f, 0.83f, 1.00f, 7,
            [new(-0.670f, 0.968f), new(-0.847f, 0.992f), new(-0.897f, 0.654f), new(-0.841f, 0.307f), new(-0.629f, 0.113f), new(-0.569f, -0.308f), new(-0.480f, -0.337f), new(-0.315f, -0.469f), new(-0.076f, -0.777f), new(0.076f, -0.992f), new(0.058f, -0.726f), new(-0.114f, -0.453f), new(-0.102f, -0.066f), new(-0.068f, 0.250f), new(-0.112f, 0.362f), new(-0.012f, 0.421f), new(0.085f, 0.348f), new(0.063f, 0.236f), new(-0.866f, -0.550f), new(-1.000f, -0.409f), new(-0.923f, -0.339f), new(0.219f, -0.452f), new(1.000f, -0.762f)],
            [3.84f, 2.84f, 3.98f, 2.90f, 3.77f, 3.01f, 4.32f, 1.79f, 2.91f, 3.77f, 3.93f, 4.05f, 3.79f, 2.09f, 4.61f, 3.32f, 4.68f, 5.89f, 4.25f, 4.12f, 3.96f, 4.10f, 4.01f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (5, 20), (6, 7), (7, 8), (8, 9), (9, 10), (10, 11), (11, 12), (11, 21), (12, 13), (13, 14), (13, 17), (14, 15), (15, 16), (16, 17), (18, 19), (19, 20), (21, 22)]);
        iHateAI_Add(FranStarBoss.WorldEvil, "Sco", 0.357f, 0.83f, 1.00f, 4,
            [new(0.953f, -0.435f), new(0.961f, -0.742f), new(0.884f, -1.000f), new(0.525f, -0.512f), new(0.364f, -0.447f), new(0.236f, -0.300f), new(-0.027f, 0.208f), new(-0.054f, 0.523f), new(-0.094f, 0.890f), new(-0.365f, 0.978f), new(-0.761f, 1.000f), new(-0.961f, 0.779f), new(-0.888f, 0.672f), new(-0.758f, 0.489f)],
            [2.89f, 2.29f, 2.56f, 2.90f, 1.06f, 2.82f, 2.29f, 3.00f, 3.62f, 3.32f, 1.86f, 2.99f, 2.39f, 1.62f],
            [(0, 1), (1, 2), (1, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8), (8, 9), (9, 10), (10, 11), (11, 12), (12, 13)]);
        iHateAI_Add(FranStarBoss.QueenBee, "Mus", 0.500f, 0.83f, 1.00f, 2,
            [new(1.000f, -0.730f), new(0.072f, -0.473f), new(-0.450f, -0.136f), new(-0.706f, -0.421f), new(-1.000f, 0.613f), new(-0.315f, 0.730f)],
            [3.63f, 4.06f, 2.69f, 3.04f, 3.61f, 3.84f],
            [(0, 1), (1, 2), (2, 3), (2, 5), (3, 4), (4, 5)]);
        iHateAI_Add(FranStarBoss.Skeletron, "Boo", 0.643f, 0.83f, 1.00f, 2,
            [new(0.509f, 0.781f), new(0.410f, 0.735f), new(0.148f, 0.701f), new(-0.045f, 0.125f), new(-0.044f, -0.278f), new(-0.334f, -0.400f), new(-0.509f, -0.053f), new(-0.196f, 0.289f), new(-0.174f, 1.000f), new(0.102f, -0.685f), new(0.117f, -0.999f), new(0.020f, -1.000f)],
            [4.50f, 2.68f, -0.05f, 3.57f, 3.04f, 3.49f, 3.46f, 2.35f, 3.78f, 4.18f, 4.53f, 4.04f],
            [(0, 1), (1, 2), (2, 3), (2, 7), (2, 8), (3, 4), (4, 5), (4, 9), (5, 6), (6, 7), (9, 10), (9, 11), (10, 11)]);
        iHateAI_Add(FranStarBoss.Deerclops, "UMa", 0.786f, 0.83f, 1.00f, 4,
            [new(-0.266f, -0.433f), new(0.145f, -0.563f), new(0.149f, -0.338f), new(-0.173f, -0.264f), new(-0.504f, -0.473f), new(-0.701f, -0.524f), new(-1.000f, -0.403f), new(-0.170f, -0.010f), new(-0.030f, 0.655f), new(-0.033f, 0.729f), new(0.078f, 0.155f), new(0.446f, 0.274f), new(0.480f, 0.209f), new(0.586f, -0.684f), new(0.924f, -0.729f), new(0.532f, -0.489f), new(0.571f, -0.283f), new(0.717f, -0.216f), new(1.000f, -0.146f), new(0.984f, -0.098f)],
            [3.32f, 1.81f, 2.34f, 2.41f, 1.76f, 2.23f, 1.85f, 3.69f, 3.49f, 3.79f, 3.00f, 3.06f, 3.45f, 3.65f, 3.35f, 3.78f, 4.55f, 3.17f, 3.12f, 3.57f],
            [(0, 1), (0, 3), (0, 4), (1, 2), (1, 13), (2, 3), (2, 15), (2, 16), (3, 7), (4, 5), (5, 6), (7, 8), (7, 10), (8, 9), (10, 11), (10, 12), (13, 14), (14, 15), (16, 17), (17, 18), (17, 19)]);
        iHateAI_Add(FranStarBoss.WallOfFlesh, "Hya", 0.929f, 0.83f, 1.00f, 8,
            [new(0.961f, -0.522f), new(0.954f, -0.512f), new(0.973f, -0.473f), new(0.992f, -0.473f), new(1.000f, -0.512f), new(0.925f, -0.513f), new(0.845f, -0.454f), new(0.748f, -0.402f), new(0.788f, -0.293f), new(0.702f, -0.208f), new(0.637f, -0.244f), new(0.585f, -0.181f), new(0.505f, -0.188f), new(0.367f, 0.066f), new(0.298f, 0.116f), new(-0.128f, 0.037f), new(-0.467f, 0.240f), new(-1.000f, 0.522f)],
            [3.38f, 4.35f, 4.30f, 4.45f, 4.14f, 3.11f, 3.89f, 3.90f, 1.99f, 4.11f, 3.61f, 3.83f, 3.11f, 3.54f, 4.29f, 2.99f, 3.25f, 4.42f],
            [(0, 1), (0, 4), (0, 5), (1, 2), (2, 3), (3, 4), (5, 6), (6, 7), (7, 8), (8, 9), (9, 10), (10, 11), (11, 12), (12, 13), (13, 14), (14, 15), (15, 16), (16, 17)]);
        iHateAI_Add(FranStarBoss.QueenSlime, "Cas", 0.083f, 0.50f, 1.00f, 2,
            [new(-1.000f, -0.616f), new(-0.551f, 0.012f), new(0.025f, -0.039f), new(0.390f, 0.616f), new(1.000f, 0.115f)],
            [3.35f, 2.66f, 2.15f, 2.24f, 2.28f],
            [(0, 1), (1, 2), (2, 3), (3, 4)]);
        iHateAI_Add(FranStarBoss.Twins, "Gem", 0.250f, 0.50f, 1.00f, 5,
            [new(1.000f, -0.041f), new(0.814f, -0.028f), new(0.332f, -0.259f), new(-0.257f, -0.752f), new(-0.745f, -0.938f), new(-1.000f, -0.575f), new(-0.801f, -0.448f), new(-0.471f, 0.046f), new(-0.112f, 0.189f), new(0.505f, 0.586f), new(0.337f, 0.938f), new(-0.440f, 0.577f)],
            [3.31f, 2.87f, 3.06f, 4.41f, 1.58f, 1.16f, 4.06f, 3.50f, 4.01f, 1.93f, 3.35f, 3.58f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8), (7, 11), (8, 9), (9, 10)]);
        iHateAI_Add(FranStarBoss.Destroyer, "Dra", 0.417f, 0.50f, 1.00f, 1,
            [new(-0.710f, 0.642f), new(-0.816f, 0.937f), new(-0.580f, 0.934f), new(-0.568f, 0.769f), new(-0.942f, -0.106f), new(-0.620f, -0.169f), new(-0.336f, 0.210f), new(-0.063f, 0.436f), new(0.111f, 0.576f), new(0.364f, 0.489f), new(0.703f, -0.027f), new(0.826f, -0.624f), new(1.000f, -0.937f), new(-0.593f, -0.241f), new(-1.000f, -0.335f)],
            [3.73f, 2.24f, 2.79f, 4.86f, 3.07f, 4.22f, 3.17f, 2.73f, 4.01f, 3.29f, 3.67f, 3.85f, 3.82f, 3.55f, 3.84f],
            [(0, 1), (0, 3), (0, 4), (1, 2), (2, 3), (4, 5), (4, 14), (5, 6), (5, 13), (6, 7), (7, 8), (8, 9), (9, 10), (10, 11), (11, 12)]);
        iHateAI_Add(FranStarBoss.SkeletronPrime, "Cep", 0.583f, 0.50f, 1.00f, 2,
            [new(0.679f, 0.345f), new(0.548f, 0.492f), new(0.188f, 0.491f), new(-0.062f, 0.855f), new(-0.447f, 1.000f), new(-0.387f, 0.899f), new(-0.602f, 0.855f), new(-0.679f, 0.120f), new(-0.668f, -1.000f), new(0.023f, -0.219f)],
            [4.21f, 3.41f, 2.45f, 4.23f, 4.18f, 3.39f, 4.07f, 3.50f, 3.21f, 3.23f],
            [(0, 1), (1, 2), (2, 3), (2, 9), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8), (7, 9), (8, 9)]);
        iHateAI_Add(FranStarBoss.Plantera, "Vir", 0.750f, 0.50f, 1.00f, 5,
            [new(1.000f, -0.302f), new(0.940f, -0.083f), new(0.601f, 0.025f), new(0.363f, 0.058f), new(0.063f, 0.230f), new(-0.097f, 0.471f), new(-0.645f, 0.258f), new(-0.960f, 0.253f), new(0.145f, -0.471f), new(0.215f, -0.147f), new(-0.197f, 0.022f), new(-0.486f, -0.070f), new(-1.000f, -0.090f)],
            [4.04f, 3.59f, 3.89f, 2.74f, 4.38f, 0.98f, 4.07f, 3.87f, 2.85f, 3.39f, 3.38f, 4.23f, 3.73f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (3, 9), (4, 5), (4, 10), (5, 6), (6, 7), (8, 9), (10, 11), (11, 12)]);
        iHateAI_Add(FranStarBoss.Golem, "Leo", 0.917f, 0.50f, 1.00f, 0,
            [new(0.677f, 0.479f), new(0.682f, 0.155f), new(0.476f, -0.045f), new(-0.375f, -0.110f), new(-1.000f, 0.253f), new(-0.398f, 0.234f), new(0.522f, -0.285f), new(0.883f, -0.479f), new(1.000f, -0.336f)],
            [1.36f, 3.48f, 2.01f, 2.56f, 2.14f, 3.33f, 3.43f, 3.88f, 2.97f],
            [(0, 1), (0, 5), (1, 2), (2, 3), (2, 6), (3, 4), (4, 5), (6, 7), (7, 8)]);
        iHateAI_Add(FranStarBoss.DukeFishron, "Cet", 0.125f, 0.17f, 1.00f, 10,
            [new(-0.767f, -0.365f), new(-0.679f, -0.477f), new(-0.587f, -0.614f), new(-0.789f, -0.700f), new(-0.971f, -0.647f), new(-1.000f, -0.410f), new(-0.720f, -0.227f), new(-0.481f, -0.072f), new(-0.157f, 0.274f), new(-0.072f, 0.547f), new(0.662f, 0.700f), new(1.000f, 0.248f), new(0.352f, 0.280f), new(0.166f, 0.177f)],
            [3.47f, 4.87f, 4.30f, 4.27f, 4.71f, 2.54f, 4.08f, 4.50f, 3.74f, 3.49f, 2.04f, 3.56f, 3.46f, 3.60f],
            [(0, 1), (0, 5), (0, 6), (1, 2), (2, 3), (3, 4), (4, 5), (6, 7), (7, 8), (8, 9), (8, 13), (9, 10), (10, 11), (11, 12), (12, 13)]);
        iHateAI_Add(FranStarBoss.EmpressOfLight, "Cyg", 0.375f, 0.17f, 1.00f, 6,
            [new(-0.875f, 0.770f), new(-0.385f, 0.528f), new(0.017f, 0.070f), new(0.534f, -0.312f), new(0.682f, -0.845f), new(0.816f, -1.000f), new(-0.228f, -0.332f), new(0.409f, 0.466f), new(0.875f, 1.000f)],
            [3.21f, 2.48f, 2.23f, 2.86f, 3.76f, 3.80f, 1.25f, 3.89f, 3.05f],
            [(0, 1), (1, 2), (2, 3), (2, 6), (2, 7), (3, 4), (4, 5), (7, 8)]);
        iHateAI_Add(FranStarBoss.LunaticCultist, "Ara", 0.625f, 0.17f, 1.00f, 5,
            [new(-0.313f, 0.196f), new(-0.412f, 1.000f), new(0.553f, 0.711f), new(0.376f, 0.131f), new(0.379f, -0.393f), new(-0.553f, -1.000f), new(-0.317f, 0.039f)],
            [3.31f, 3.60f, 3.77f, 3.12f, 4.06f, 2.84f, 2.84f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]);
        iHateAI_Add(FranStarBoss.MoonLord, "Ori", 0.875f, 0.17f, 1.00f, 16,
            [new(-0.589f, -0.636f), new(-0.370f, -1.000f), new(-0.522f, -0.998f), new(-0.661f, -0.602f), new(-0.511f, -0.294f), new(-0.396f, -0.145f), new(0.089f, -0.072f), new(0.575f, -0.325f), new(0.524f, 0.228f), new(0.594f, 0.180f), new(0.640f, -0.028f), new(0.661f, -0.117f), new(0.646f, -0.244f), new(0.547f, -0.545f), new(0.414f, -0.667f), new(0.333f, -0.678f), new(0.266f, 0.895f), new(0.100f, 0.500f), new(-0.023f, 0.361f), new(-0.071f, -0.305f), new(-0.167f, 0.470f), new(-0.288f, 1.000f), new(-0.092f, 0.421f)],
            [4.42f, 4.39f, 4.64f, 4.45f, 4.12f, 0.45f, 1.64f, 4.64f, 4.47f, 3.71f, 3.68f, 3.19f, 4.35f, 4.06f, 4.65f, 4.81f, 0.18f, 3.35f, 2.25f, 3.39f, 1.74f, 2.07f, 1.69f],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (5, 19), (5, 20), (6, 7), (6, 18), (6, 19), (7, 12), (7, 13), (8, 9), (9, 10), (10, 11), (11, 12), (13, 14), (14, 15), (16, 17), (17, 18), (18, 22), (20, 21), (20, 22)]);
    }

    public static bool iHateAI_Exists(int boss) => boss > 0 && boss < All.Length && All[boss].Points is not null;

    /// <summary>视星等 → 0..1 亮度（-0.5 等最亮，5 等最暗）。</summary>
    public static float iHateAI_Brightness(float mag) => MathHelper.Clamp((5f - mag) / 5.5f, 0f, 1f);

    private static void iHateAI_Add(FranStarBoss boss, string code, float x, float y, float scale, int main, Vector2[] points, float[] mags,
        (byte, byte)[] edges)
    {
        // 以包围盒居中并归一（最长半轴 = 1），Extent 为 x / y 半轴长度，供总览与放大视图按长宽比铺满。
        Vector2 min = points[0], max = points[0];
        foreach (Vector2 p in points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        Vector2 mid = (min + max) * .5f, half = (max - min) * .5f;
        float norm = MathF.Max(.0001f, MathF.Max(half.X, half.Y));
        for (int i = 0; i < points.Length; i++) points[i] = (points[i] - mid) / norm;
        Vector2 extent = new(MathF.Max(.18f, half.X / norm), MathF.Max(.18f, half.Y / norm));
        All[(int)boss] = new FranConstellation(boss, code, new Vector2(x, y), scale, main, points, mags, edges, extent);
    }
}
