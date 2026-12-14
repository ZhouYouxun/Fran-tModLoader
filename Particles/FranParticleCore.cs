using System;
using System.Collections.Generic;
using FranMod.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Particles;

internal enum FranParticleLayer : byte
{
    BehindProjectiles,
    AfterProjectiles
}

internal abstract class FranParticle
{
    public Vector2 Position;
    public Vector2 Velocity;
    public Color Color;
    public float Rotation;
    public float Scale = 1f;
    public int Time;
    public int Lifetime = 20;
    public FranParticleLayer Layer = FranParticleLayer.AfterProjectiles;
    public virtual bool Additive => true;
    public virtual bool Important => false;
    public float Completion => MathHelper.Clamp(Time / (float)Math.Max(1, Lifetime), 0f, 1f);

    public bool iHateAI_Step()
    {
        Position += Velocity;
        Time++;
        iHateAI_Update();
        return Time < Lifetime && float.IsFinite(Position.X) && float.IsFinite(Position.Y) &&
            float.IsFinite(Velocity.X) && float.IsFinite(Velocity.Y) &&
            float.IsFinite(Rotation) && float.IsFinite(Scale);
    }

    protected virtual void iHateAI_Update() { }
    public abstract void iHateAI_Draw(SpriteBatch spriteBatch);
}

internal static class FranParticleAssets
{
    // Fran/Particles 是粒子运行时的唯一资源入口。Textures/Particles 可以保留共享材质副本，
    // 供弹幕 PreDraw 使用，但粒子类自身不会跨目录请求贴图。
    private const string Root = "Fran/Particles/";
    private const string ParticleRoot = Root;
    private const float MaximumRenderedDimension = 256f;

    public static Texture2D iHateAI_Get(string name) => ModContent.Request<Texture2D>(Root + name).Value;
    public static Texture2D iHateAI_GetParticle(string className) =>
        ModContent.Request<Texture2D>(ParticleRoot + className).Value;

    public static void iHateAI_Draw(SpriteBatch spriteBatch, string textureName, Vector2 worldPosition, Color color,
        float rotation, Vector2 scale, Rectangle? frame = null, SpriteEffects effects = SpriteEffects.None)
    {
        if (!float.IsFinite(worldPosition.X) || !float.IsFinite(worldPosition.Y) ||
            !float.IsFinite(rotation) || !float.IsFinite(scale.X) || !float.IsFinite(scale.Y) ||
            MathF.Abs(scale.X) > 96f || MathF.Abs(scale.Y) > 96f)
            return;

        Texture2D tu = iHateAI_Get(textureName);
        Rectangle source = frame ?? tu.Bounds;
        float renderedWidth = source.Width * MathF.Abs(scale.X);
        float renderedHeight = source.Height * MathF.Abs(scale.Y);
        if (!float.IsFinite(renderedWidth) || !float.IsFinite(renderedHeight) ||
            renderedWidth > MaximumRenderedDimension || renderedHeight > MaximumRenderedDimension)
            return;
        spriteBatch.Draw(tu, worldPosition - Main.screenPosition, source, color, rotation,
            source.Size() * 0.5f, scale, effects, 0f);
    }

    public static void iHateAI_DrawPixels(SpriteBatch spriteBatch, string textureName, Vector2 worldPosition, Color color,
        float rotation, Vector2 desiredSize, Rectangle? frame = null, SpriteEffects effects = SpriteEffects.None)
    {
        Texture2D tu = iHateAI_Get(textureName);
        Rectangle source = frame ?? tu.Bounds;
        desiredSize = new Vector2(MathHelper.Clamp(MathF.Abs(desiredSize.X), 0.5f, MaximumRenderedDimension),
            MathHelper.Clamp(MathF.Abs(desiredSize.Y), 0.5f, MaximumRenderedDimension));
        iHateAI_Draw(spriteBatch, textureName, worldPosition, color, rotation,
            new Vector2(desiredSize.X / Math.Max(1f, source.Width), desiredSize.Y / Math.Max(1f, source.Height)),
            frame, effects);
    }

    public static void iHateAI_DrawParticle(SpriteBatch spriteBatch, string className, Vector2 worldPosition, Color color,
        float rotation, Vector2 scale, Rectangle? frame = null, SpriteEffects effects = SpriteEffects.None)
    {
        if (!float.IsFinite(worldPosition.X) || !float.IsFinite(worldPosition.Y) ||
            !float.IsFinite(rotation) || !float.IsFinite(scale.X) || !float.IsFinite(scale.Y) ||
            MathF.Abs(scale.X) > 96f || MathF.Abs(scale.Y) > 96f)
            return;

        Texture2D tu = iHateAI_GetParticle(className);
        Rectangle source = frame ?? tu.Bounds;
        float renderedWidth = source.Width * MathF.Abs(scale.X);
        float renderedHeight = source.Height * MathF.Abs(scale.Y);
        if (!float.IsFinite(renderedWidth) || !float.IsFinite(renderedHeight) ||
            renderedWidth > MaximumRenderedDimension || renderedHeight > MaximumRenderedDimension)
            return;
        spriteBatch.Draw(tu, worldPosition - Main.screenPosition, source, color, rotation,
            source.Size() * 0.5f, scale, effects, 0f);
    }

    public static void iHateAI_DrawParticlePixels(SpriteBatch spriteBatch, string className, Vector2 worldPosition,
        Color color, float rotation, Vector2 desiredSize, Rectangle? frame = null,
        SpriteEffects effects = SpriteEffects.None)
    {
        Texture2D tu = iHateAI_GetParticle(className);
        Rectangle source = frame ?? tu.Bounds;
        desiredSize = new Vector2(MathHelper.Clamp(MathF.Abs(desiredSize.X), 0.5f, MaximumRenderedDimension),
            MathHelper.Clamp(MathF.Abs(desiredSize.Y), 0.5f, MaximumRenderedDimension));
        iHateAI_DrawParticle(spriteBatch, className, worldPosition, color, rotation,
            new Vector2(desiredSize.X / Math.Max(1f, source.Width),
                desiredSize.Y / Math.Max(1f, source.Height)), frame, effects);
    }

    public static void iHateAI_DrawLine(SpriteBatch spriteBatch, string textureName, Vector2 start, Vector2 end,
        Color color, float width)
    {
        Vector2 yan = end - start;
        float lengthSquared = yan.LengthSquared();
        if (!float.IsFinite(start.X) || !float.IsFinite(start.Y) ||
            !float.IsFinite(end.X) || !float.IsFinite(end.Y) || !float.IsFinite(width) ||
            !float.IsFinite(lengthSquared) || lengthSquared <= 0.001f || lengthSquared > 256f * 256f)
            return;

        Texture2D tu = iHateAI_Get(textureName);
        float chang = MathF.Sqrt(lengthSquared);
        Vector2 bei = new(MathHelper.Clamp(width, 0.5f, 64f) / Math.Max(1f, tu.Width),
            chang / Math.Max(1f, tu.Height));
        spriteBatch.Draw(tu, (start + end) * 0.5f - Main.screenPosition, null, color,
            yan.ToRotation() - MathHelper.PiOver2, tu.Size() * 0.5f, bei, SpriteEffects.None, 0f);
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class FranParticleSystem : ModSystem
{
    private const int ParticleLimit = 2200;
    private static readonly List<FranParticle> Active = new();
    private static readonly List<FranParticle> Pending = new();

    public override void Load() => On_Main.DrawProjectiles += iHateAI_DrawProjectiles;

    public override void Unload()
    {
        On_Main.DrawProjectiles -= iHateAI_DrawProjectiles;
        Active.Clear();
        Pending.Clear();
        FranVanillaDustEffects.iHateAI_ResetBudget();
    }

    public override void OnWorldUnload()
    {
        Active.Clear();
        Pending.Clear();
        FranVanillaDustEffects.iHateAI_ResetBudget();
    }

    public override void PostUpdateEverything()
    {
        if (Pending.Count > 0)
        {
            Active.AddRange(Pending);
            Pending.Clear();
        }

        for (int i = Active.Count - 1; i >= 0; i--) {
            if (!Active[i].iHateAI_Step())
                Active.RemoveAt(i);
        }
    }

    internal static void iHateAI_Spawn(FranParticle particle, bool spawnSupportingDust = true)
    {
        if (Main.dedServ || Main.gameMenu || particle is null || particle.Lifetime <= 0)
            return;

        int shu = Active.Count + Pending.Count;
        if (shu >= ParticleLimit && !particle.Important)
            return;

        if (shu >= ParticleLimit + 120)
            return;

        Pending.Add(particle);
        if (spawnSupportingDust)
            FranVanillaDustEffects.iHateAI_RegisterCustomParticle(particle);
    }

    internal static int FreeSlots => Math.Max(0, ParticleLimit - Active.Count - Pending.Count);

    private static void iHateAI_DrawProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        iHateAI_DrawLayer(FranParticleLayer.BehindProjectiles, false, BlendState.AlphaBlend);
        iHateAI_DrawLayer(FranParticleLayer.BehindProjectiles, true, BlendState.Additive);
        orig(self);
        iHateAI_DrawLayer(FranParticleLayer.AfterProjectiles, false, BlendState.AlphaBlend);
        iHateAI_DrawLayer(FranParticleLayer.AfterProjectiles, true, BlendState.Additive);
    }

    private static void iHateAI_DrawLayer(FranParticleLayer layer, bool additive, BlendState blendState)
    {
        bool any = false;
        foreach (FranParticle particle in Active) {
            if (particle.Layer == layer && particle.Additive == additive)
            {
                any = true;
                break;
            }
        }
        if (!any)
            return;

        Main.spriteBatch.Begin(SpriteSortMode.Deferred, blendState, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (FranParticle particle in Active) {
            if (particle.Layer == layer && particle.Additive == additive)
                particle.iHateAI_Draw(Main.spriteBatch);
        }
        Main.spriteBatch.End();
    }
}
