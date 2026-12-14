using System;
using System.Collections.Generic;
using FranMod.Content.Config;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FranMod.Content.MainMenu;

// 咱只在底下的主题列表占个座，玩家自己选。别替人点啊。
[Autoload(Side = ModSide.Client)]
public sealed class FranMainMenu : ModMenu
{
    private const string BackgroundPath = "Fran/主菜单背景/04_第二季_紫色斩击";
    private const string FlameTexturePath = "Fran/Textures/Particles/Flame";
    private const int MaximumFlames = 44;

    private readonly List<FallingFlame> flames = [];
    private Asset<Texture2D> background;
    private Asset<Texture2D> flameTexture;
    private int spawnTimer;

    public override string DisplayName => Language.GetTextValue("Mods.Fran.MainMenu.DisplayName");

    public override bool IsAvailable => FranClientConfig.Instance?.EnableCustomMainMenu ?? true;

    public override int Music => MusicID.Title;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        background = ModContent.Request<Texture2D>(BackgroundPath, AssetRequestMode.ImmediateLoad);
        flameTexture = ModContent.Request<Texture2D>(FlameTexturePath, AssetRequestMode.ImmediateLoad);
    }

    public override void Unload()
    {
        background = null;
        flameTexture = null;
        flames.Clear();
    }

    public override void OnSelected() => iHateAI_SeedFlames();

    public override void OnDeselected() => flames.Clear();

    public override void Update(bool isOnTitleScreen)
    {
        if (!IsAvailable)
        {
            flames.Clear();
            return;
        }

        for (int i = flames.Count - 1; i >= 0; i--) {
            FallingFlame huo = flames[i];
            huo.Age++;

            // Ага, огонь тут падает вниз. Так задумано.
            float sway = MathF.Sin(huo.Age * 0.045f + huo.Phase);
            Vector2 xiangqu = new(sway * huo.Drift, huo.FallSpeed);
            huo.Velocity = Vector2.Lerp(huo.Velocity, xiangqu, 0.035f);
            huo.Position += huo.Velocity;
            huo.Rotation = sway * 0.12f;

            if (huo.Age >= huo.Lifetime || huo.Position.Y > Main.screenHeight + 70f)
                flames.RemoveAt(i);
        }

        if (--spawnTimer <= 0 && flames.Count < MaximumFlames)
        {
            flames.Add(iHateAI_CreateFlame(initial: false));
            spawnTimer = Main.rand.Next(4, 9);
        }
    }

    public override bool PreDrawLogo(SpriteBatch spriteBatch, ref Vector2 logoDrawCenter,
        ref float logoRotation, ref float logoScale, ref Color drawColor)
    {
        if (!IsAvailable || background?.Value is null)
            return true;

        drawColor = Color.White;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
        iHateAI_DrawCover(spriteBatch, background.Value);
        iHateAI_DrawReadabilityShade(spriteBatch);
        spriteBatch.End();

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
        iHateAI_DrawFlames(spriteBatch);
        spriteBatch.End();

        // Give the batch back. Glowing buttons were never part of the deal.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
        return true;
    }

    private void iHateAI_SeedFlames()
    {
        flames.Clear();
        if (!IsAvailable)
            return;

        int a123 = Math.Clamp(Main.screenWidth / 70, 18, 34);
        for (int i = 0; i < a123; i++)
            flames.Add(iHateAI_CreateFlame(initial: true));
        spawnTimer = 1;
    }

    private static FallingFlame iHateAI_CreateFlame(bool initial) {
        float shen = Main.rand.NextFloat(0.55f, 1.35f);
        float diao = MathHelper.Lerp(1.1f, 3.35f, shen / 1.35f);
        int lifetime = Math.Clamp((int)((Main.screenHeight + 150f) / diao) + 80, 260, 900);

        return new FallingFlame
        {
            Position = new Vector2(Main.rand.NextFloat(-24f, Main.screenWidth + 24f),
                initial ? Main.rand.NextFloat(-40f, Main.screenHeight + 20f) : Main.rand.NextFloat(-72f, -24f)),
            Velocity = new Vector2(Main.rand.NextFloat(-0.45f, 0.45f), diao),
            FallSpeed = diao,
            Drift = Main.rand.NextFloat(0.35f, 1.15f),
            Phase = Main.rand.NextFloat(MathHelper.TwoPi),
            Scale = shen,
            DrawColor = Color.Lerp(new Color(255, 62, 8), new Color(255, 185, 54), Main.rand.NextFloat()),
            Age = initial ? Main.rand.Next(18, Math.Max(19, lifetime / 2)) : 0,
            Lifetime = lifetime
        };
    }

    private static void iHateAI_DrawCover(SpriteBatch spriteBatch, Texture2D texture) {
        float bei = Math.Max(Main.screenWidth / (float)texture.Width,
            Main.screenHeight / (float)texture.Height);
        Vector2 daxiao = texture.Size() * bei;
        Rectangle luodian = new(
            (int)((Main.screenWidth - daxiao.X) * 0.5f),
            (int)((Main.screenHeight - daxiao.Y) * 0.5f),
            (int)MathF.Ceiling(daxiao.X),
            (int)MathF.Ceiling(daxiao.Y));
        spriteBatch.Draw(texture, luodian, Color.White);
    }

    private static void iHateAI_DrawReadabilityShade(SpriteBatch spriteBatch)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle screen = new(0, 0, Main.screenWidth, Main.screenHeight);
        spriteBatch.Draw(pixel, screen, new Color(7, 2, 13, 34));

        // 左边压暗一点，不然字就跟着剑光一起飞了。
        int hei = Math.Max(280, (int)(Main.screenWidth * 0.47f));
        const int strips = 22;
        for (int i = 0; i < strips; i++) {
            float jin = i / (float)(strips - 1);
            int x0 = i * hei / strips;
            int x1 = (i + 1) * hei / strips;
            float tou = MathF.Pow(1f - jin, 1.65f) * 0.34f;
            spriteBatch.Draw(pixel, new Rectangle(x0, 0, x1 - x0 + 1, Main.screenHeight),
                Color.Black * tou);
        }
    }

    private void iHateAI_DrawFlames(SpriteBatch spriteBatch) {
        if (flameTexture?.Value is null)
            return;

        Texture2D tu = flameTexture.Value;
        Vector2 yuan = tu.Size() * 0.5f;

        foreach (FallingFlame flame in flames) {
            float a2 = MathHelper.Clamp(flame.Age / 18f, 0f, 1f);
            float a3 = MathHelper.Clamp((flame.Lifetime - flame.Age) / 54f, 0f, 1f);
            float dan = a2 * a3;
            if (dan <= 0f)
                continue;

            float boing = 0.88f + MathF.Sin(flame.Age * 0.12f + flame.Phase) * 0.12f;
            Vector2 b2 = new Vector2(17f, 25f) * flame.Scale * boing;
            Vector2 b3 = b2 / tu.Size();

            spriteBatch.Draw(tu, flame.Position, null, flame.DrawColor * (dan * 0.72f), flame.Rotation,
                yuan, b3,
                SpriteEffects.None, 0f);
            spriteBatch.Draw(tu, flame.Position + Vector2.UnitY * (3f * flame.Scale), null,
                new Color(255, 239, 170) * (dan * 0.52f), flame.Rotation, yuan, b3 * 0.46f,
                SpriteEffects.None, 0f);
        }
    }

    private sealed class FallingFlame
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float FallSpeed;
        public float Drift;
        public float Phase;
        public float Scale;
        public float Rotation;
        public Color DrawColor;
        public int Age;
        public int Lifetime;
    }
}
