using System;
using Microsoft.Xna.Framework;

namespace FranMod.Core;

internal enum FlightBeat : byte { Cut, Lift, Impact, Cast, Recall, Rest }
internal readonly record struct BladePose(Vector2 Grip, Vector2 Tip)
{
    public Vector2 Edge => Tip - Grip;
    public Vector2 Center => (Grip + Tip) * 0.5f;
}

// Positions are in world pixels. The contact sweep, cel contours and offline previews
// all sample this same pose. One continuous blade, including both halves of a cast.
internal readonly record struct FlightMotion(FlightBeat Beat, Vector2 From, Vector2 Target,
    Vector2 Axis, int Facing, float Radius, int Element, bool Charged, float Reach = 1f, float Height = 1f, float Skew = 0f)
{
    public static int ElementStage => FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Golem) ? 3 :
        FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh) ? 2 :
        FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Skeletron) ? 1 : 0;

    public static float CastRange => Math.Min(1440f, FranBalance.iHateAI_GetDiscDistanceLimit() * 1.35f);

    public static int iHateAI_Frames(FlightBeat beat) => beat switch
    {
        FlightBeat.Lift or FlightBeat.Impact => 18, FlightBeat.Cast => 18, FlightBeat.Recall => 12,
        FlightBeat.Rest => 7, _ => 12
    };

    // The clip has its own clock. Haste gets a vote on the swing, though.
    public static int iHateAI_DurationForUse(FlightBeat beat, int ticks)
    {
        ticks = Math.Clamp(ticks, 6, beat is FlightBeat.Cast or FlightBeat.Recall ? 75 : 60);
        int outbound = (int)MathF.Round(ticks * .6f);
        return beat switch
        {
            FlightBeat.Cast => outbound,
            FlightBeat.Recall => ticks - outbound,
            FlightBeat.Rest => 6,
            _ => ticks
        };
    }

    // 嗯嗯，半帧先欠着。两趟加起来 65 帧，别每趟都抹零。
    public static int iHateAI_ThrowDuration(int slashTicks, ref float remainder)
    {
        float exact = Math.Clamp(slashTicks, 6, 60) / FranBalance.ThrowRate + remainder;
        int whole = (int)exact;
        remainder = exact - whole;
        return whole;
    }

    public static int iHateAI_Duration(FlightBeat beat, float speed)
    {
        int ticks = (int)(FranBalance.ShiFuUseTimeFrames / Math.Max(.25f, speed));
        float fraction = 0;
        return iHateAI_DurationForUse(beat, beat is FlightBeat.Cast or FlightBeat.Recall ? iHateAI_ThrowDuration(ticks, ref fraction) : ticks);
    }

    public float iHateAI_FrameAt(int age, int duration)
    {
        float end = iHateAI_Frames(Beat) - 1;
        if (!Slash) return age * end / (duration - 1);
        // Быстрая сабля, ага. Кадр перед носом всё равно нужен.
        int contact = Math.Clamp((int)MathF.Ceiling(duration * .72f), 1, duration - 2);
        return age <= contact ? age * HitFrame / contact :
            HitFrame + (age - contact) * (end - HitFrame) / (duration - contact - 1);
    }

    public static float iHateAI_Weight(FlightBeat beat) => beat switch
    {
        FlightBeat.Lift or FlightBeat.Impact => FranBalance.iHateAI_GetFloat(nameof(FranBalance.FinisherWeight), FranBalance.FinisherWeight),
        // Cast starts at panel damage. Select the destination or path ratio per target in ModifyHitNPC.
        FlightBeat.Recall => FranBalance.iHateAI_GetFloat(nameof(FranBalance.ReturnPathWeight), FranBalance.ReturnPathWeight),
        FlightBeat.Rest => 0f, _ => 1f
    };

    public bool Slash => Beat <= FlightBeat.Impact;
    public bool Heavy => Beat is FlightBeat.Lift or FlightBeat.Impact;
    public bool Held => Slash || Beat == FlightBeat.Rest;
    public Vector2 iHateAI_HeldEdge(float time) => Slash ? iHateAI_Arc(iHateAI_Angle(time)) : Axis * Radius;
    public Vector2 iHateAI_StrikePoint(Vector2 hand) => hand + Axis * (Radius * .8f);
    public Vector2 Normal => new(-Axis.Y * Facing, Axis.X * Facing);
    public float HitFrame => Heavy ? 7f : 5f;
    private static float iHateAI_Ease(float x) => MathHelper.SmoothStep(0, 1, MathHelper.Clamp(x, 0, 1));

    public float iHateAI_Angle(float time)
    {
        if (Beat is FlightBeat.Cut or FlightBeat.Lift)
        {
            // 手别往回拧，绕到背后正好接下一刀。
            if (time <= HitFrame)
            {
                float u = Math.Clamp(time / HitFrame, 0, 1);
                float pull = .3f * (1 - MathF.Pow(1 - u, 3)) + .7f * MathF.Pow(u, 4.5f);
                return MathHelper.Pi * (pull - 1);
            }
            float sheng = Math.Clamp((iHateAI_Frames(Beat) - 1f - time) / (iHateAI_Frames(Beat) - 1f - HitFrame), 0, 1);
            return MathHelper.Pi * (1 - MathF.Pow(sheng, 1.65f));
        }
        ReadOnlySpan<float> track = [-2.08f,-2.21f,-2.34f,-2.28f,-1.99f,-1.46f,-.70f,.15f,.66f,1.15f,
            1.53f,1.82f,2.13f,2.50f,2.98f,3.56f,4.16f,4.61f];
        float t = Math.Clamp(time, 0, track.Length - 1);
        int i = (int)t;
        return MathHelper.Lerp(track[i], track[Math.Min(track.Length - 1, i + 1)], t - i);
    }

    public Vector2 iHateAI_Arc(float angle)
    {
        if (Beat == FlightBeat.Impact) angle -= .115f;
        var (sin, cos) = MathF.SinCos(angle);
        return (Axis * (cos + Skew * sin) + Normal * (sin * Height)) * Radius;
    }

    // Along the launch axis the first 7 frames cover only 21% of the journey.
    // The faster second leg drives the pressure ring and the through-cut.
    public Vector2 iHateAI_CastGrip(float t)
    {
        float d = Vector2.Distance(From, Target);
        float fei = Math.Max(0, d - Radius * .55f);
        float x = t switch
        {
            < 3 => -Radius * .18f * iHateAI_Ease(t / 3f),
            < 7 => MathHelper.Lerp(-Radius * .18f, fei * .21f, MathF.Pow((t - 3f) / 4f, 1.8f)),
            < 11 => MathHelper.Lerp(fei * .21f, fei, (t - 7) / 4f),
            _ => fei + Radius * (1.04f * (1f - MathF.Pow(1f - Math.Clamp((t-11)/6f,0f,1f), 2f)))
        };
        return From + Axis * x - Normal * (Radius * .37f * MathF.Sin(MathHelper.Pi * iHateAI_Ease((t - 11) / 6f)));
    }

    public BladePose iHateAI_Pose(float time, Vector2 hand)
    {
        if (Held) return new(hand, hand + iHateAI_HeldEdge(time));
        if (Beat == FlightBeat.Cast)
        {
            Vector2 grip = iHateAI_CastGrip(time);
            float bend = iHateAI_Ease((time - 12f) / 5f);
            float a = -.23f * (1f - iHateAI_Ease(time / 3f)) - bend * MathHelper.Pi;
            return new(grip, grip + (Axis * MathF.Cos(a) + Normal * MathF.Sin(a)) * Radius);
        }
        float t = Math.Clamp(time / (iHateAI_Frames(Beat) - 1), 0f, 1f);
        Vector2 toHand = hand - From;
        Vector2 dir = toHand.LengthSquared() < 1 ? -Axis : Vector2.Normalize(toHand);
        Vector2 n = new(-dir.Y * Facing, dir.X * Facing);
        Vector2 pos = Vector2.Lerp(From, hand, 1f - (1f - t) * (1f - t))
            - n * (Radius * .22f * MathF.Sin(t * MathHelper.Pi));
        float guai = MathHelper.Pi * iHateAI_Ease((t - .43f) / .57f);
        Vector2 yan = dir * MathF.Cos(guai) + n * MathF.Sin(guai);
        return new(pos, pos + yan * Radius);
    }
}
