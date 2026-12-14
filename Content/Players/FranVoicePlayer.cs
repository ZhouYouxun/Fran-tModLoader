using System;
using System.Collections.Generic;
using System.IO;
using FranMod.Content.Config;
using Microsoft.Xna.Framework.Audio;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Content.Players;

/// <summary>Only the client playing Fran may hear these optional local clips.</summary>
public sealed class FranVoicePlayer : ModPlayer
{
    private int hurtCooldown;
    private int idleCountdown = 3000;
    private int quietTicks;
    private bool Enabled => !Main.dedServ && Player.whoAmI == Main.myPlayer &&
        FranClientConfig.Instance?.EnableFranVoice == true &&
        Player.GetModPlayer<FranPlayer>().FranMode;

    public override void OnEnterWorld()
    {
        hurtCooldown = quietTicks = 0;
        idleCountdown = 3000;
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            FranVoicePack.iHateAI_Reset(); // Importing during play only takes a return to the menu.
    }

    public override void PostUpdate()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;
        if (!Enabled)
        {
            FranVoicePack.iHateAI_Stop();
            quietTicks = 0;
            return;
        }

        FranVoicePack.iHateAI_UpdateVolume();
        if (hurtCooldown > 0) --hurtCooldown;
        if (Player.dead || Player.itemAnimation > 0 || Player.controlUseItem || Player.controlUseTile ||
            Player.velocity.LengthSquared() > 1f || Main.playerInventory || Main.gamePaused || hurtCooldown > 0)
        {
            quietTicks = 0;
            return;
        }
        if (quietTicks < 120) { ++quietTicks; return; }
        if (idleCountdown > 0 && --idleCountdown > 0) return;

        if (Player.talkNPC >= 0)
        {
            idleCountdown = 300;
            return;
        }
        foreach (NPC npc in Main.ActiveNPCs) {
            if (npc.CanBeChasedBy() && (npc.Center - Player.Center).LengthSquared() < 450f * 450f)
            {
                idleCountdown = 300;
                return;
            }
        }

        if (FranVoicePack.iHateAI_TryPlay(VoiceCue.Idle, false))
            idleCountdown = Main.rand.Next(2700, 4801);
        else
            idleCountdown = 600;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        quietTicks = 0;
        if (!Enabled || info.Damage < 1) return;
        idleCountdown = Math.Max(2400, idleCountdown);
        if (hurtCooldown > 0 || Player.statLife <= 0)
            return;
        VoiceCue cue = info.Damage * 5L >= Player.statLifeMax2 ? VoiceCue.HeavyHurt : VoiceCue.Hurt;
        if (FranVoicePack.iHateAI_TryPlay(cue, true) || (cue == VoiceCue.HeavyHurt && FranVoicePack.iHateAI_TryPlay(VoiceCue.Hurt, true)))
            hurtCooldown = 75;
    }

    public override void Kill(double damage, int hitDirection, bool pvp, Terraria.DataStructures.PlayerDeathReason damageSource)
    {
        quietTicks = 0;
        idleCountdown = 3000;
        if (Enabled)
            FranVoicePack.iHateAI_TryPlay(VoiceCue.Down, true);
    }
}

internal enum VoiceCue { Idle, Hurt, HeavyHurt, Down }

internal sealed class FranVoicePack : ModSystem
{
    private static readonly string[][] Slots =
    [
        ["fran_idle_01", "fran_idle_02", "fran_idle_03", "fran_idle_04"],
        ["fran_hurt_01", "fran_hurt_02"],
        ["fran_hurt_heavy_01"],
        ["fran_down_01"]
    ];
    private static readonly float[] Gains = [.62f, .76f, .78f, .74f];
    private static readonly Dictionary<VoiceCue, SoundEffect[]> Audio = new();
    private static readonly int[] Last = [-1, -1, -1, -1];
    private static SoundEffectInstance instance;
    private static float gain;

    public override void OnWorldUnload() => iHateAI_Reset();
    public override void Unload() => iHateAI_Reset();

    internal static void iHateAI_Reset()
    {
        iHateAI_Stop();
        foreach (SoundEffect[] set in Audio.Values)
            foreach (SoundEffect clip in set)
                clip.Dispose();
        Audio.Clear();
        Array.Fill(Last, -1);
    }

    internal static void iHateAI_Stop()
    {
        if (instance is null) return;
        instance.Dispose();
        instance = null;
    }

    internal static void iHateAI_UpdateVolume()
    {
        if (instance is null) return;
        if (instance.State == SoundState.Stopped || Main.soundVolume <= 0f)
            iHateAI_Stop();
        else
            instance.Volume = Math.Clamp(gain * Main.soundVolume, 0f, 1f);
    }

    internal static bool iHateAI_TryPlay(VoiceCue cue, bool interrupt)
    {
        if (Main.dedServ || Main.soundVolume <= 0f) return false;
        if (!interrupt && instance?.State == SoundState.Playing) return false;
        var clips = iHateAI_Get(cue);
        if (clips.Length == 0) return false;

        int idx = (int)cue;
        int last = Last[idx];
        int pick = clips.Length == 1 ? 0 : Main.rand.Next(clips.Length - (last >= 0 ? 1 : 0));
        if (clips.Length > 1 && last >= 0 && pick >= last) ++pick;
        iHateAI_Stop();
        try
        {
            instance = clips[pick].CreateInstance();
            gain = Gains[idx];
            instance.Volume = Math.Clamp(gain * Main.soundVolume, 0f, 1f);
            instance.Play();
            Last[idx] = pick;
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or NotSupportedException)
        {
            iHateAI_Stop();
            return false;
        }
    }

    private static SoundEffect[] iHateAI_Get(VoiceCue cue) {
        if (Audio.TryGetValue(cue, out var ready)) return ready;
        var loaded = new List<SoundEffect>();
        foreach (string slot in Slots[(int)cue]) {
            string path = Path.Combine(Main.SavePath, "FranVoice", slot + ".wav");
            if (!File.Exists(path)) continue;
            try
            {
                byte[] pcm = FranVoiceWave.iHateAI_Read(path);
                loaded.Add(new SoundEffect(pcm, FranVoiceWave.SampleRate, AudioChannels.Mono));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                ModContent.GetInstance<FranVoicePack>().Mod.Logger.Warn($"Skipped invalid local Fran voice clip {slot}: {e.Message}");
            }
        }
        return Audio[cue] = loaded.ToArray();
    }
}