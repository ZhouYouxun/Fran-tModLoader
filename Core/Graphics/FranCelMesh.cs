using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FranMod.Core.Graphics;

// Shared cel flat-shading mesh: the untextured triangle batch, primitives and band helper
// extracted unchanged from FlyingBladeRenderer so other cel effects can reuse them.
// Opaque cel bands and split tips need alpha blending even on bright backgrounds.
internal static class FranCelMesh
{
    private static BasicEffect effect;
    private static readonly VertexPositionColor[] Mesh = new VertexPositionColor[24576];
    private static int count;

    internal static void iHateAI_Unload()
    {
        BasicEffect old = effect;
        effect = null;
        count = 0;
        if (old != null) Main.QueueMainThreadAction(old.Dispose);
    }

    private static Vector2 iHateAI_Perp(Vector2 a) => new(-a.Y, a.X);
    private static void iHateAI_Tri(Vector2 a, Vector2 b, Vector2 c, Color tint) {
        if (count + 3 > Mesh.Length) return;
        Mesh[count++] = new(new Vector3(a - Main.screenPosition, 0), tint);
        Mesh[count++] = new(new Vector3(b - Main.screenPosition, 0), tint);
        Mesh[count++] = new(new Vector3(c - Main.screenPosition, 0), tint);
    }
    internal static void iHateAI_Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
    {
        iHateAI_Tri(a, b, c, tint);
        iHateAI_Tri(a, c, d, tint);
    }
    internal static void iHateAI_Needle(Vector2 p, Vector2 dir, float length, float width, Color color, float back = .12f)
    {
        Vector2 offsets = iHateAI_Perp(dir) * width;
        iHateAI_Quad(p + dir * length, p + offsets, p - dir * (length * back), p - offsets, color);
    }

    // Зубцы сидят на самой полоске. Куда игрок повернулся, им всё равно.
    // The arc is x * cos(angle) + y * sin(angle), angle lerped from tail to head over u in [lo, hi].
    internal static void iHateAI_Band(Vector2 grip, Vector2 x, Vector2 y, float tail, float head, float power,
        float lo, float hi, float radius, float thickness, Color color, Vector2[] profile, float rough = 0)
    {
        Vector2 wai = default, inner = default;
        int bu1 = profile.Length - 1;
        color *= power;
        for (int i = 0; i <= bu1; i++) {
            float v = i / (float)bu1, u = MathHelper.Lerp(lo, hi, v);
            float r = radius + .003f * MathF.Sin(15f * u);
            var (sin, cos) = MathF.SinCos(MathHelper.Lerp(tail, head, u));
            Vector2 jing = x * cos + y * sin;
            Vector2 a = grip + jing * r;
            Vector2 b = a - jing * (power * (profile[i].X * thickness - profile[i].Y * rough));
            if (i > 0) iHateAI_Quad(wai, a, b, inner, color);
            wai = a;
            inner = b;
        }
    }

    // 手持弹幕插队画完，马上把带贴图的 pass 还回去。这个真不能拖。
    internal static void iHateAI_Reserve(int vertices, bool resume)
    {
        if (count + vertices + 1024 > Mesh.Length) iHateAI_Flush(resume);
    }
    internal static void iHateAI_FlushHeld() => iHateAI_Flush(true, heldBlade: true);
    internal static void iHateAI_Flush(bool resume) => iHateAI_Flush(resume, heldBlade: false);
    private static void iHateAI_Flush(bool resume, bool heldBlade)
    {
        if (count == 0) return;
        GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
        if(resume) Main.spriteBatch.End();
        BlendState blend = device.BlendState;
        DepthStencilState shen = device.DepthStencilState;
        RasterizerState raster = device.RasterizerState;
        SamplerState sampler = device.SamplerStates[0];
        try
        {
            effect ??= new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = false };
            effect.World = Main.GameViewMatrix.TransformationMatrix;
            effect.Projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, Mesh, 0, count / 3);
        }
        finally
        {
            count = 0;
            device.BlendState = blend;
            device.DepthStencilState = shen;
            device.RasterizerState = raster;
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
            // Held projectiles interrupt the player's immediate SpriteDrawBuffer pass.
            // Deferred Begin leaves the untextured BasicEffect vertex shader bound
            // when the next textured player layer is submitted (FNA D3D11 X3018).
            if (resume && heldBlade)
                Main.spriteBatch.Begin(SpriteSortMode.Immediate, blend, sampler, shen, raster,
                    null, Main.GameViewMatrix.TransformationMatrix);
            else if (resume)
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                    DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }
}
