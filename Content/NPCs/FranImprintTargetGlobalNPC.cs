using System;
using FranMod.Content.Companions;
using System.Collections.Generic;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FranImprintTargetGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private int skillSealOwner = -1;
    private int skillSealSummonId;
    private bool snapshotFullLoadout;
    private bool skillSealUsesSnapshot;
    private int skillSealTacticLayers = 1;
    private int skillSealFramesSinceHit;
    private float skillSealSustainedFrames;

    private bool HasSkillTakerMark => skillSealOwner >= 0;

    private int SkillTakerRampFrames => Math.Max(120,
        FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerBaseRampFrames),
            FranBalance.SkillTakerBaseRampFrames) -
        FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerExtraLayerRampReductionFrames),
            FranBalance.SkillTakerExtraLayerRampReductionFrames) * (skillSealTacticLayers - 1));

    private int SkillTakerDecayFrames => Math.Max(60,
        FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerBaseDecayFrames),
            FranBalance.SkillTakerBaseDecayFrames) +
        FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerExtraLayerDecayFrames),
            FranBalance.SkillTakerExtraLayerDecayFrames) * (skillSealTacticLayers - 1));

    private int SkillTakerHitGraceFrames => Math.Max(1,
        FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerContinuousHitGraceFrames),
            FranBalance.SkillTakerContinuousHitGraceFrames));

    private float SkillTakerRampProgress => Utils.GetLerpValue(60f, SkillTakerRampFrames,
        skillSealSustainedFrames, true);

    private float SkillTakerFade => skillSealFramesSinceHit <= SkillTakerHitGraceFrames
        ? 1f
        : 1f - Utils.GetLerpValue(SkillTakerHitGraceFrames, SkillTakerDecayFrames,
            skillSealFramesSinceHit, true);

    public float iHateAI_ApplySkillTakerMark(int owner, int tacticLayers, int summonId = 0)
    {
        if (skillSealOwner != owner || skillSealSummonId != summonId)
            skillSealSustainedFrames = 0f;
        skillSealOwner = owner;
        skillSealSummonId = summonId;
        skillSealUsesSnapshot = summonId > 0 || !FranPlayer.TacticCombinationsAllowed;
        snapshotFullLoadout = skillSealUsesSnapshot && FranPlayer.iHateAI_IsFullAttackStack(tacticLayers);
        skillSealTacticLayers = Math.Clamp(tacticLayers, 1, FranPlayer.MaximumTacticSlots);
        skillSealFramesSinceHit = 0;
        return SkillTakerRampProgress;
    }

    private void iHateAI_ContinueSkillTakerMark(int owner, int summonId = 0) {
        if (!HasSkillTakerMark || skillSealOwner != owner || skillSealSummonId != summonId ||
            (skillSealUsesSnapshot && summonId == 0))
            return;
        skillSealFramesSinceHit = 0;
        if (summonId == 0 && Main.player.IndexInRange(owner) && Main.player[owner].active)
            skillSealTacticLayers = Math.Clamp(Main.player[owner].GetModPlayer<FranPlayer>()
                .iHateAI_GetSkillStacks(FranSkill.SkillTaker), 1, FranPlayer.MaximumTacticSlots);
    }

    public float SkillTakerDamageMultiplier
    {
        get
        {
            if (!HasSkillTakerMark) return 1f;
            float minimum = FranBalance.iHateAI_GetFloat(nameof(FranBalance.SkillTakerMinimumDamageMultiplier),
                FranBalance.SkillTakerMinimumDamageMultiplier);
            float maximum = Math.Max(minimum, FranBalance.iHateAI_GetFloat(
                nameof(FranBalance.SkillTakerMaximumDamageMultiplier),
                FranBalance.SkillTakerMaximumDamageMultiplier));
            if (snapshotFullLoadout || !skillSealUsesSnapshot && Main.player.IndexInRange(skillSealOwner) && Main.player[skillSealOwner].active &&
                Main.player[skillSealOwner].GetModPlayer<FranPlayer>()
                    .iHateAI_IsFullTacticLoadout(FranSkill.SkillTaker))
                maximum = Math.Max(maximum, FranBalance.iHateAI_GetFloat(
                    nameof(FranBalance.SkillTakerFullLoadoutMaximumDamageMultiplier),
                    FranBalance.SkillTakerFullLoadoutMaximumDamageMultiplier));
            return MathHelper.Lerp(minimum, maximum, SkillTakerRampProgress);
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers) =>
        modifiers.FinalDamage *= SkillTakerDamageMultiplier;

    public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone) =>
        iHateAI_ContinueSkillTakerMark(player.whoAmI);

    public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        if (FranReleaseContent.CompanionsEnabled &&
            projectile.TryGetGlobalProjectile(out FranCompanionProjectile companion) && companion.Linked)
            iHateAI_ContinueSkillTakerMark(projectile.owner, companion.SummonId);
        else if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
            iHateAI_ContinueSkillTakerMark(projectile.owner);
    }

    public override void PostAI(NPC npc)
    {
        if (!HasSkillTakerMark)
            return;

        skillSealFramesSinceHit++;
        if (skillSealFramesSinceHit <= SkillTakerHitGraceFrames)
            skillSealSustainedFrames = Math.Min(SkillTakerRampFrames, skillSealSustainedFrames + 1f);
        else
            skillSealSustainedFrames = Math.Max(0f,
                skillSealSustainedFrames - SkillTakerRampFrames / (float)SkillTakerDecayFrames);

        if (skillSealFramesSinceHit < SkillTakerDecayFrames)
            return;
        skillSealOwner = -1;
        skillSealFramesSinceHit = 0;
        skillSealSustainedFrames = 0f;
    }

    public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!HasSkillTakerMark)
            return true;
        float jindu = SkillTakerRampProgress;
        float dan = SkillTakerFade;
        if (dan > 0f)
            FranSkillTakerOrbitRenderer.iHateAI_TryDrawLayer(npc, jindu, dan, skillSealTacticLayers,
                frontLayer: false);
        return true;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!HasSkillTakerMark)
            return;
        float jindu = SkillTakerRampProgress;
        float dan = SkillTakerFade;
        if (dan <= 0f)
            return;

        bool shaderTrailAvailable = FranSkillTakerOrbitRenderer.iHateAI_TryDrawLayer(npc, jindu, dan,
            skillSealTacticLayers, frontLayer: true);
        if (!shaderTrailAvailable)
            FranSkillTakerOrbitRenderer.iHateAI_DrawFallback(npc, jindu, dan, skillSealTacticLayers);

        FranVfx.iHateAI_BeginAdditive();
        float banjing = Math.Max(npc.width, npc.height) * 0.62f + 12f + jindu * 9f;
        Color markColor = Color.Lerp(new Color(175, 70, 255), new Color(245, 165, 255), jindu);
        FranVfx.iHateAI_DrawRing(npc.Center, markColor, banjing, (0.08f + jindu * 0.08f) * dan,
            Main.GlobalTimeWrappedHourly * (0.7f + jindu * 1.3f), "FranVfx_FadedStarRing");
        FranVfx.iHateAI_DrawRing(npc.Center, Color.White, banjing * 0.72f, (0.035f + jindu * 0.055f) * dan,
            -Main.GlobalTimeWrappedHourly * (1.1f + jindu * 1.7f), "FranVfx_BloomRing");
        FranVfx.iHateAI_EndAdditive();
    }
}
