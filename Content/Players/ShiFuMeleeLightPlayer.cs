using System;
using FranMod.Content.Items;
using FranMod.Content.Projectiles;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Content.Players;

/// <summary>
/// Owns ShiFu's continuous melee light independently from individual swing projectiles.
/// This keeps the light centered on the player and prevents combo or tactic transitions from flashing.
/// </summary>
public sealed class ShiFuMeleeLightPlayer : ModPlayer
{
    private const float MinimumActiveStrength = 0.24f;
    private const float MaximumActiveStrength = 0.48f;
    private const float FadeInStep = 1f / 12f;
    private const float FadeOutStep = 1f / 24f;
    private const float ColorBlendRate = 0.12f;

    private static readonly Color DefaultLightColor = new(115, 222, 255);

    private float activation;
    private Vector3 currentColor;
    private bool colorInitialized;

    public override void Initialize()
    {
        activation = 0f;
        currentColor = DefaultLightColor.ToVector3();
        colorInitialized = true;
    }

    public override void UpdateDead()
    {
        activation = 0f;
        currentColor = DefaultLightColor.ToVector3();
        colorInitialized = true;
    }

    public override void PostUpdate()
    {
        if (Main.dedServ)
            return;

        bool holdingShiFu = Player.HeldItem.type == ModContent.ItemType<ShiFu>();
        bool requested = holdingShiFu && iHateAI_IsLeftAttackHeld();
        float bu = requested ? FadeInStep : FadeOutStep;
        activation = Math.Clamp(activation + (requested ? bu : -bu), 0f, 1f);

        Vector3 targetColor = iHateAI_ResolveTargetColor().ToVector3();
        if (!colorInitialized)
        {
            currentColor = targetColor;
            colorInitialized = true;
        }
        else {
            currentColor = Vector3.Lerp(currentColor, targetColor, ColorBlendRate);
        }

        if (activation <= 0f)
            return;

        float smoothActivation = MathHelper.SmoothStep(0f, 1f, activation);
        float activeStrength = MathHelper.Lerp(MinimumActiveStrength, MaximumActiveStrength, smoothActivation);
        Lighting.AddLight(Player.Center, currentColor * (activeStrength * smoothActivation));
    }

    private bool iHateAI_IsLeftAttackHeld() => Player.ownedProjectileCounts[ModContent.ProjectileType<ShiFuFlight>()] > 0;
    private Color iHateAI_ResolveTargetColor() => Player.GetModPlayer<FranPlayer>().PotentialActive ?
        new Color(255, 177, 62) : DefaultLightColor;
}
