using System.Collections.Generic;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

internal static class FlightSounds
{
    private static SoundStyle iHateAI_Cue(string name, float volume, float variation = .08f) =>
        new("Fran/Sounds/Flight/" + name) { Volume = volume, PitchVariance = variation, MaxInstances = 3 };
    private static readonly SoundStyle Cut = iHateAI_Cue("Cut", .52f);
    private static readonly SoundStyle Lift = iHateAI_Cue("Lift", .48f);
    private static readonly SoundStyle Heavy = iHateAI_Cue("Heavy", .65f);
    private static readonly SoundStyle Launch = iHateAI_Cue("Launch", .59f);
    private static readonly SoundStyle Return = iHateAI_Cue("Return", .38f);
    internal static readonly SoundStyle Hit = iHateAI_Cue("Hit", .47f);
    internal static readonly SoundStyle Slam = iHateAI_Cue("Slam", .72f);
    internal static readonly SoundStyle Release = iHateAI_Cue("Release", .78f, 0f);

    internal static SoundStyle iHateAI_For(FlightBeat beat) => beat switch
    {
        FlightBeat.Cut => Cut, FlightBeat.Lift => Lift, FlightBeat.Impact => Heavy,
        FlightBeat.Cast => Launch, _ => Return
    };
}

public sealed class FlightEffects : ModSystem
{
    private readonly record struct Flash(Vector2 Point, Vector2 Axis, float Size, int Element, bool Gold, ImpactThunder Thunder, FranHitArc Arc, ulong Tick);
    private static readonly List<Flash> Flashes = new(32);
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void Load() => On_Main.DrawProjectiles += iHateAI_Draw;
    public override void OnWorldUnload() => Flashes.Clear();
    public override void Unload()
    {
        On_Main.DrawProjectiles -= iHateAI_Draw;
        Flashes.Clear();
    }
    internal static void iHateAI_Burst(Vector2 point, Vector2 axis, float size, int element, bool gold, ImpactThunder thunder = ImpactThunder.None)
    {
        if (Main.dedServ) return;
        if (Flashes.Count >= 32) Flashes.RemoveAt(0);
        ulong tick = Main.GameUpdateCount;
        int seed = unchecked((int)tick * 31 + (int)point.X * 17 + (int)point.Y);
        var arc = thunder == ImpactThunder.None ? null : new FranHitArc(point, thunder, seed);
        Flashes.Add(new(point, axis, size, element, gold, thunder, arc, tick));
    }
    internal static void iHateAI_Aura(Player p, int ticks)
    {
        Lighting.AddLight(p.Center, new Vector3(.68f, .34f, .09f));
        if (ticks % 3 != 0) return;
        Dust dust = Dust.NewDustPerfect(p.Bottom + new Vector2(Main.rand.NextFloat(-18,18), 0),
            DustID.GoldFlame, -p.velocity * .18f + new Vector2(Main.rand.NextFloat(-.6f,.6f), -3.3f),
            100, default, .95f);
        dust.noGravity = true;
    }
    private static void iHateAI_Draw(On_Main.orig_DrawProjectiles orig, Main self) {
        orig(self);
        for (int i = Flashes.Count - 1; i >= 0; i--) {
            Flash fx = Flashes[i];
            ulong age = Main.GameUpdateCount - fx.Tick;
            if (age >= 10) { Flashes.RemoveAt(i); continue; }
            FranStarVfx.iHateAI_HitLightning(fx.Arc, age, fx.Thunder);
            FranCelMesh.iHateAI_Reserve(1024, false);
            FlyingBladeRenderer.iHateAI_Impact(fx.Point, fx.Axis, age, fx.Size, fx.Element, fx.Gold);
        }
        FlyingBladeRenderer.iHateAI_Flush(false);
    }
}
