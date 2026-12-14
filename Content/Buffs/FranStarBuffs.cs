using FranMod.Content.Players;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Buffs;

/// <summary>毒魔术：麻痹毒（NPC），移动按 ×0.90（Boss ×0.96）结算，不叠乘。</summary>
public sealed class FranParalyticVenomBuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Venom}";
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = false;
    }
}

/// <summary>高速自我修复 II：喝药后 8 秒内匀速回复该次药水量的 35%。</summary>
public sealed class FranRapidRegenBuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Regeneration}";
    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }
}

/// <summary>觉醒余晖：结束后 3 秒，移动速度 -15%，不能再次触发黑雷。</summary>
public sealed class FranAfterglowDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Electrified}";
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed -= .15f;
        if (!Main.dedServ && Main.rand.NextBool(14))
        {
            Dust dust = Dust.NewDustPerfect(player.Center + Main.rand.NextVector2Circular(14f, 20f), DustID.PurpleTorch,
                new Vector2(0f, -1.2f), 120, default, .7f);
            dust.noGravity = true;
        }
    }
}
