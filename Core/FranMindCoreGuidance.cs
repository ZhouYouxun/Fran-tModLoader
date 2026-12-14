using System;
using Microsoft.Xna.Framework;

namespace FranMod.Core;

// 念核先估计短距离交会点，再用旧追踪算法的速度与转向预算约束它。
internal static class FranMindCoreGuidance
{
    internal const float AcquisitionRadius = 400f;
    internal const float PursuitSpeed = 24f;
    private const float Inertia = 20f;

    internal static Vector2 iHateAI_Steer(Vector2 velocity, Vector2 offset, Vector2 targetVelocity,
        int updatesPerTick, float pursuitSpeed)
    {
        float juli = offset.Length();
        Vector2 fang = juli > 0.0001f ? offset / juli : Vector2.UnitY;
        Vector2 direct = (velocity * Inertia + fang * pursuitSpeed) / (Inertia + 1f);
        float spd = velocity.Length();
        if (spd < 0.0001f || direct.LengthSquared() < 0.000001f)
            return direct;

        // NPC.velocity 按游戏帧计，弹幕 velocity 按子更新计；预瞄不得多乘 extraUpdates。
        float leadTime = Math.Min(6f, juli / (Math.Max(spd, pursuitSpeed) * Math.Max(1, updatesPerTick)) * 0.35f);
        Vector2 lead = targetVelocity * leadTime * Math.Clamp(juli / 64f, 0f, 1f);
        float leadLength = lead.Length();
        if (leadLength < 0.0001f)
            return direct;
        if (leadLength > 48f)
            lead *= 48f / leadLength;

        Vector2 yao = offset + lead;
        if (yao.LengthSquared() < 0.000001f)
            return direct;
        float oldTurn = Math.Abs(iHateAI_SignedAngle(velocity, direct));
        float guai = Math.Clamp(iHateAI_SignedAngle(velocity, yao), -oldTurn, oldTurn);
        float cosine = MathF.Cos(guai);
        float sine = MathF.Sin(guai);
        return new Vector2(velocity.X * cosine - velocity.Y * sine,
            velocity.X * sine + velocity.Y * cosine) * (direct.Length() / spd);
    }

    private static float iHateAI_SignedAngle(Vector2 from, Vector2 to) =>
        MathF.Atan2(from.X * to.Y - from.Y * to.X, Vector2.Dot(from, to));
}
