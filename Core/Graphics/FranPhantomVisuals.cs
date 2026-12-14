using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace FranMod.Core.Graphics;

// 电灼长戟的宽肩尾迹/双轨粒子 + 矩阵核心的四维旋转投影。
// 所有坐标都在世界空间；使用 AlphaBlend 的 A=0 光线，不切换外部 SpriteBatch。
internal static class FranPhantomVisuals
{
    internal const float FlightSize = 0.70f;
    internal const float FlightBrightness = 0.80f;
    internal static float iHateAI_PortalScale(float age) => MathHelper.Lerp(0.50f, 0.70f,
        MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(age / 7f, 0f, 1f)));

    internal const int ImpactLifetime = 44;
    internal const float ImpactIntensity = 0.70f;
    internal static readonly Color Blue = new(40, 125, 255);
    internal static readonly Color Cyan = new(95, 220, 255);
    private static readonly Rectangle Pixel = new(0, 0, 1, 1);

    private static Color iHateAI_Light(Color color, float opacity) =>
        new Color(color.R, color.G, color.B, 0) * MathHelper.Clamp(opacity, 0f, 1f);

    private static void iHateAI_Line(Vector2 a, Vector2 b, Color color, float width) {
        Vector2 cha = b - a;
        float chang = cha.Length();
        if (!float.IsFinite(chang) || chang < 0.01f || chang > 1200f) return;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, Pixel, color,
            MathF.Atan2(cha.Y, cha.X), new Vector2(0f, 0.5f), new Vector2(chang, width), SpriteEffects.None, 0f);
    }

    private static void iHateAI_Texture(string name, Vector2 center, Vector2 size, float angle, Color color) {
        Texture2D tu = ModContent.Request<Texture2D>("Fran/Particles/" + name).Value;
        Main.spriteBatch.Draw(tu, center - Main.screenPosition, null, color, angle,
            new Vector2(tu.Width, tu.Height) * 0.5f,
            size / new Vector2(tu.Width, tu.Height), SpriteEffects.None, 0f);
    }

    private static Vector2 iHateAI_Axis(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    internal static Vector2 iHateAI_PortalPoint(Vector2 center, float angle, float phase, float radius) =>
        center + iHateAI_Axis(angle) * (MathF.Cos(phase) * radius * 0.30f) +
        iHateAI_Axis(angle + MathHelper.PiOver2) * (MathF.Sin(phase) * radius);

    internal static void iHateAI_DrawPortal(Vector2 center, float angle, float age, float launchDelay)
    {
        float open = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(age / 7f, 0f, 1f));
        float close = 1f - MathHelper.Clamp((age - launchDelay) / 8f, 0f, 1f);
        float visibility = open * close;
        if (visibility <= 0f) return;
        float daxiao = iHateAI_PortalScale(age);
        float banjing = 52f * visibility * daxiao;
        iHateAI_Texture("BloomCircle", center, new Vector2(banjing * 0.72f, banjing * 2.1f), angle,
            new Color(3, 10, 30) * (0.88f * visibility));
        // 两道透视门框与断续旋转刻度，中央暗面留出钻出剑体的空间。
        for (int layer = 0; layer < 2; layer++) {
            float r = banjing * (1f + layer * 0.15f);
            for (int i = 0; i < 48; i++) {
                if (layer == 1 && i % 6 >= 4) continue;
                float pai = i * MathHelper.TwoPi / 48f + age * (layer == 0 ? 0.025f : -0.035f);
                Vector2 a = iHateAI_PortalPoint(center, angle, pai, r);
                Vector2 b = iHateAI_PortalPoint(center, angle, pai + MathHelper.TwoPi / 48f, r);
                iHateAI_Line(a, b, iHateAI_Light(Blue, 0.22f * visibility), (layer == 0 ? 7f : 4f) * daxiao);
                iHateAI_Line(a, b, iHateAI_Light(layer == 0 ? Cyan : Blue, 0.82f * visibility), (layer == 0 ? 1.8f : 1.2f) * daxiao);
            }
        }
        for (int i = 0; i < 6; i++) {
            float phase = i * MathHelper.TwoPi / 6f - age * 0.045f;
            Vector2 node = iHateAI_PortalPoint(center, angle, phase, banjing * 1.15f);
            iHateAI_Texture("GlowSpark", node, new Vector2(5f, 16f) * visibility * daxiao,
                angle, iHateAI_Light(Cyan, 0.7f * visibility));
        }
    }

    internal static void iHateAI_DrawFlight(Vector2 center, float angle, float age, float travelDistance, int seed)
    {
        Vector2 qian = iHateAI_Axis(angle);
        Vector2 fa = iHateAI_Axis(angle + MathHelper.PiOver2);
        float chang = Math.Min(360f, travelDistance) * FlightSize;
        if (chang < 1f) return;
        // 在宽肩纹理拖尾外再绘制双轨电流，颜色固定为蓝/青，时间只影响形状。
        for (int strand = 0; strand < 2; strand++) {
            Vector2 shang = center;
            for (int i = 0; i <= 32; i++) {
                float t = i / 32f;
                float bao = MathF.Sin(MathF.PI * t) * (1f - t * 0.55f);
                float pai = t * 11f - age * 0.27f + seed * 0.71f + strand * MathF.PI;
                Vector2 xia = center - qian * (chang * t) + fa * (MathF.Sin(pai) * 24f * bao * FlightSize);
                if (i > 0)
                {
                    iHateAI_Line(shang, xia, iHateAI_Light(Blue, 0.22f * (1f - t) * FlightBrightness), (7f * (1f - t) + 1f) * FlightSize);
                    iHateAI_Line(shang, xia, iHateAI_Light(Cyan, 0.80f * (1f - t) * FlightBrightness), (1.8f * (1f - t) + 0.5f) * FlightSize);
                }
                shang = xia;
            }
        }
        iHateAI_Texture("ForwardSmear", center - qian * (54f * FlightSize), new Vector2(150f, 52f) * FlightSize, angle, iHateAI_Light(Blue, 0.72f * FlightBrightness));
    }

    private static void iHateAI_Rotate(ref float a, ref float b, float angle) {
        float oldA = a;
        a = oldA * MathF.Cos(angle) - b * MathF.Sin(angle);
        b = oldA * MathF.Sin(angle) + b * MathF.Cos(angle);
    }

    internal static float iHateAI_Variation(int seed, int channel)
    {
        uint bits = unchecked((uint)seed * 747796405u + (uint)channel * 2891336453u + 277803737u);
        bits = ((bits >> (int)((bits >> 28) + 4)) ^ bits) * 277803737u;
        return ((bits >> 22) ^ bits) / (float)uint.MaxValue;
    }

    internal static float iHateAI_MatrixScale(float age) => MathHelper.Lerp(0.10f, 0.20f,
        MathHelper.Clamp(age / ImpactLifetime, 0f, 1f));

    internal static float iHateAI_ImpactSpread(int seed, int channel = 200) => 2f + iHateAI_Variation(seed, channel) * 2f;

    internal static void iHateAI_ProjectMatrix(Span<Vector2> vertices, Vector2 center, float angle, float age, int seed)
    {
        float jindu = MathHelper.Clamp(age / ImpactLifetime, 0f, 1f);
        // 沿用上版半径曲线，初始缩至 10%，最终缩至 20%。
        float strike = 1f - MathF.Pow(1f - MathHelper.Clamp(age / 4f, 0f, 1f), 3f);
        float san = MathHelper.Lerp(1f, iHateAI_ImpactSpread(seed), MathHelper.SmoothStep(0f, 1f, jindu));
        float banjing = (64f + 37f * strike + 43f * jindu) * iHateAI_MatrixScale(age) * san;
        float t1 = age * (0.008f + iHateAI_Variation(seed, 1) * 0.012f) + iHateAI_Variation(seed, 2) * MathHelper.TwoPi;
        Matrix zhuan = Matrix.CreateFromYawPitchRoll(iHateAI_Variation(seed, 3) * 6f + t1 * 0.7f,
            iHateAI_Variation(seed, 4) * 6f + t1 * 0.5f, iHateAI_Variation(seed, 5) * 6f + t1 * 0.2f);
        Vector2 qian = iHateAI_Axis(angle);
        Vector2 fa = iHateAI_Axis(angle + MathHelper.PiOver2);
        for (int i = 0; i < 16; i++) {
            Vector4 dian = new((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f,
                (i & 4) == 0 ? -1f : 1f, (i & 8) == 0 ? -1f : 1f);
            iHateAI_Rotate(ref dian.X, ref dian.W, t1 * 0.83f);
            iHateAI_Rotate(ref dian.Y, ref dian.Z, t1 * 0.54f);
            iHateAI_Rotate(ref dian.Z, ref dian.W, t1 * 0.37f);
            float perspective4 = 2.4f / Math.Max(1.2f, 3.4f - dian.W);
            Vector3 p = Vector3.Transform(new Vector3(dian.X, dian.Y, dian.Z) * perspective4, zhuan);
            float perspective3 = 5f / Math.Max(2.5f, 5f + p.Z);
            // 冲击方向拉长，中心向前推进，避免均匀的圆周散射。
            vertices[i] = center + qian * ((32f * strike + jindu * 28f) * iHateAI_MatrixScale(age) * san) +
                (qian * (p.X * 1.15f) + fa * (p.Y * 0.82f)) * (banjing * perspective3);
        }
    }

    // 命中专用：烟冠采用现有完整烟雾材质；矩阵和碎片始终逐顶点投影、逐边绘制。
    private static void iHateAI_ImpactCloud(Vector2 center, float radius, float angle, float progress, int variant, Color color) {
        Texture2D tu = ModContent.Request<Texture2D>("Fran/Particles/FranHeavySmokeParticle").Value;
        // 该资源是单张烟团，不是 80px 分帧图集，切块会露出方形边界。
        Vector2 daxiao = new(tu.Width, tu.Height);
        Main.spriteBatch.Draw(tu, center - Main.screenPosition, null, color, angle + progress * .25f,
            daxiao * .5f, new Vector2(radius * 2.3f, radius * 1.8f) / daxiao,
            variant % 2 == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
    }

    private static void iHateAI_ImpactArc(Vector2 center, float radius, float start, float sweep,
        float squash, float tilt, Color color, float width) {
        Vector2 qian = iHateAI_Axis(tilt), bian = iHateAI_Axis(tilt + MathHelper.PiOver2);
        Vector2 shang = center + (qian * MathF.Cos(start) + bian * (MathF.Sin(start) * squash)) * radius;
        const int segments = 28;
        for (int i = 1; i <= segments; i++) {
            float t = i / (float)segments;
            float pai = start + sweep * t;
            Vector2 xia = center + (qian * MathF.Cos(pai) + bian * (MathF.Sin(pai) * squash)) * radius;
            float shou = MathF.Sin(t * MathHelper.Pi);
            iHateAI_Line(shang, xia, color * (shou * .22f), width * 3.5f);
            iHateAI_Line(shang, xia, color * shou, width);
            shang = xia;
        }
    }

    private static void iHateAI_ImpactShard(Vector2 center, float radius, float age, int seed, float fade) {
        Span<Vector2> points = stackalloc Vector2[8];
        Matrix zhuan = Matrix.CreateFromYawPitchRoll(iHateAI_Variation(seed, 301) * 6f + age * .055f,
            iHateAI_Variation(seed, 302) * 6f + age * .038f, iHateAI_Variation(seed, 303) * 6f - age * .025f);
        for (int i = 0; i < 8; i++) {
            Vector3 corner = new((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f,
                (i & 4) == 0 ? -.6f : .6f);
            Vector3 dian = Vector3.Transform(corner, zhuan);
            points[i] = center + new Vector2(dian.X, dian.Y) * (radius * 4f / Math.Max(2f, 4f + dian.Z));
        }
        for (int i = 0; i < 8; i++)
            for (int bit = 0; bit < 3; bit++) {
                int other = i ^ (1 << bit);
                if (other < i) continue;
                iHateAI_Line(points[i], points[other], new Color(2, 9, 26) * (fade * .7f), 2.8f);
                iHateAI_Line(points[i], points[other], iHateAI_Light(bit == 2 ? Cyan : Blue, fade * .75f), .8f);
            }
    }

    internal static void iHateAI_DrawMatrixImpact(Vector2 center, float angle, float age, int seed)
    {
        float jindu = MathHelper.Clamp(age / ImpactLifetime, 0f, 1f);
        if (jindu >= 1f) return;
        float dan = MathF.Pow(1f - jindu, 1.4f) * ImpactIntensity;
        // 快速撑开、缓慢散去：烟冠/魔力丝/冲击弧各用自己的扩张时钟。
        float burst = 1f - MathF.Pow(1f - MathHelper.Clamp(age / 18f, 0f, 1f), 3f);
        float san = iHateAI_ImpactSpread(seed);
        float banjing = (4f + 23f * burst + 8f * jindu) * san;
        Vector2 qian = iHateAI_Axis(angle);
        Vector2 core = center + qian * (banjing * .19f);
        float bodyFade = dan * (1f - MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((age - 15f) / 22f, 0f, 1f)));

        // 黑键式不规则烟冠，方向和瓣大小由种子固定，避免逐帧随机闪动。
        for (int lobe = 0; lobe < 7; lobe++) {
            float pai = angle + lobe * MathHelper.TwoPi / 7f + (iHateAI_Variation(seed, 320 + lobe) - .5f) * .65f;
            float ben = MathHelper.Clamp((age - iHateAI_Variation(seed, 330 + lobe) * 3f) / 25f, 0f, 1f);
            float zhang = 1f - MathF.Pow(1f - ben, 3f);
            float gou = (6f + 22f * zhang) * iHateAI_ImpactSpread(seed, 340 + lobe);
            // 前方烟瓣更远，后方烟瓣收紧，保留剑砸穿敌人的方向感。
            gou *= .78f + .22f * MathF.Cos(pai - angle);
            Vector2 plume = core + iHateAI_Axis(pai) * gou * .72f;
            float daxiao = (8f + banjing * (.20f + iHateAI_Variation(seed, 350 + lobe) * .13f)) * (1f - jindu * .35f);
            iHateAI_ImpactCloud(plume, daxiao, pai + ben, ben, lobe, new Color(4, 13, 34) * (bodyFade * .82f));
            iHateAI_ImpactCloud(plume - iHateAI_Axis(pai) * daxiao * .12f, daxiao * .87f, pai + ben, ben, lobe,
                iHateAI_Light(Blue, bodyFade * (.17f + iHateAI_Variation(seed, 360 + lobe) * .13f)));
            iHateAI_ImpactArc(plume, daxiao * .72f, pai - 1.8f + ben, 2.2f, .72f, angle,
                iHateAI_Light(Cyan, bodyFade * .32f), .9f);
        }
        iHateAI_Texture("BloomCircle", core, new Vector2(banjing * 1.65f, banjing * 1.28f), angle,
            new Color(3, 10, 28) * (bodyFade * .82f));
        iHateAI_Texture("BloomCircle", core, new Vector2(banjing * 1.28f, banjing * .97f), angle + jindu * .4f,
            iHateAI_Light(Blue, bodyFade * .24f));
        // 小而集中的青色爆心只亮一次，外层始终保留深蓝层次。
        float punch = MathF.Pow(1f - MathHelper.Clamp(age / 10f, 0f, 1f), 1.5f);
        iHateAI_Texture("GlowSpark", center, new Vector2(12f + 10f * punch, 35f + 28f * punch),
            angle + MathHelper.PiOver2, iHateAI_Light(Cyan, punch * .85f * ImpactIntensity));
        iHateAI_Texture("SlashSmear", core, new Vector2(72f + burst * 35f, 32f), angle - .55f,
            iHateAI_Light(Cyan, punch * .7f * ImpactIntensity));

        // 深靛式弯曲魔力丝：宽底色衬细线，分瓣速度/弯曲方向错开。
        for (int petal = 0; petal < 6; petal++) {
            float local = MathHelper.Clamp((age - iHateAI_Variation(seed, 370 + petal) * 4f) / 32f, 0f, 1f);
            if (local <= 0f || local >= 1f) continue;
            float expansion = 1f - MathF.Pow(1f - local, 3f);
            float petalFade = MathF.Pow(1f - local, 1.3f) * ImpactIntensity;
            float phase = angle + petal * MathHelper.TwoPi / 6f + (iHateAI_Variation(seed, 380 + petal) - .5f) * .8f;
            float reach = (5f + 30f * expansion) * iHateAI_ImpactSpread(seed, 390 + petal) *
                (.80f + .20f * MathF.Cos(phase - angle));
            float curl = (petal % 2 == 0 ? 1f : -1f) * (.6f + iHateAI_Variation(seed, 400 + petal) * .8f);
            Vector2 shang = core;
            for (int segment = 1; segment <= 14; segment++) {
                float t = segment / 14f;
                float curve = phase + MathF.Sin(t * MathHelper.Pi) * curl * (1f - local * .5f);
                Vector2 xia = core + iHateAI_Axis(curve) * (reach * t);
                float li = MathF.Sin(t * MathHelper.Pi) * petalFade;
                iHateAI_Line(shang, xia, iHateAI_Light(Blue, li * .24f), 4f * (1f - t) + 1f);
                iHateAI_Line(shang, xia, iHateAI_Light(Cyan, li * .74f), 1.15f - t * .45f);
                shang = xia;
            }
        }
        // 和弦式错相冲击波：并非匀速同心圆，各层有独立延迟、倾斜和缺口。
        for (int wave = 0; wave < 3; wave++) {
            float local = MathHelper.Clamp((age - wave * 3f) / (23f + wave * 4f), 0f, 1f);
            if (local <= 0f || local >= 1f) continue;
            float waveRadius = (4f + (28f - wave * 3f) * (1f - MathF.Pow(1f - local, 3f))) *
                iHateAI_ImpactSpread(seed, 410 + wave);
            float waveFade = MathF.Pow(1f - local, 1.25f) * ImpactIntensity;
            iHateAI_ImpactArc(core + qian * (waveRadius * .16f), waveRadius,
                -.9f + iHateAI_Variation(seed, 420 + wave) * 1.6f, 4.3f + iHateAI_Variation(seed, 430 + wave),
                .60f + wave * .1f, angle + (wave - 1) * .45f,
                iHateAI_Light(wave == 1 ? Blue : Cyan, waveFade * .75f), 1.5f - wave * .25f);
        }

        // 真实四维投影作为爆心骨架；展开后断裂，让烟冠和魔力流承担爆炸主体。
        Span<Vector2> vertices = stackalloc Vector2[16];
        iHateAI_ProjectMatrix(vertices, center, angle, age, seed);
        float matrixFade = dan * (1f - MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((age - 10f) / 25f, 0f, 1f)));
        float fracture = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((age - 6f) / 19f, 0f, 1f));
        for (int vertex = 0; vertex < 16; vertex++)
            for (int bit = 0; bit < 4; bit++) {
                int other = vertex ^ (1 << bit);
                if (other < vertex) continue;
                float variation = iHateAI_Variation(seed, vertex * 4 + bit + 20);
                Vector2 a = vertices[vertex], b = vertices[other];
                Vector2 end = Vector2.Lerp(a, b, 1f - fracture * (.35f + variation * .45f));
                iHateAI_Line(a, end, iHateAI_Light(Blue, .14f * matrixFade), 3f);
                iHateAI_Line(a, end, iHateAI_Light(bit == 3 ? Cyan : Blue, (.35f + variation * .3f) * matrixFade), .9f);
            }

        for (int shard = 0; shard < 5; shard++) {
            float local = MathHelper.Clamp((age - 4f - iHateAI_Variation(seed, 440 + shard) * 5f) / 32f, 0f, 1f);
            if (local <= 0f || local >= 1f) continue;
            float shardAngle = angle + (iHateAI_Variation(seed, 450 + shard) - .5f) * 2.8f;
            Vector2 zhou = iHateAI_Axis(shardAngle);
            float reach = (5f + (22f + iHateAI_Variation(seed, 460 + shard) * 12f) *
                (1f - MathF.Pow(1f - local, 2f))) * iHateAI_ImpactSpread(seed, 470 + shard);
            Vector2 wei = center + zhou * reach;
            float shardFade = MathF.Sin(MathHelper.Clamp(local * 5f, 0f, 1f) * MathHelper.PiOver2) *
                MathF.Pow(1f - local, 1.2f);
            iHateAI_ImpactShard(wei, (2.5f + iHateAI_Variation(seed, 480 + shard) * 3f) * (1f - local * .35f),
                age, seed + shard * 31, shardFade * ImpactIntensity);
            iHateAI_Line(wei - zhou * (7f * shardFade), wei, iHateAI_Light(Cyan, shardFade * .7f * ImpactIntensity), .9f);
        }
    }
}
