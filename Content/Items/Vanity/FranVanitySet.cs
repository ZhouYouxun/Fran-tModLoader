using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Items.Vanity;

public abstract class FranVanityPiece : ModItem
{
    protected abstract EquipType EquipmentType { get; }
    protected abstract string SheetName { get; }
    protected abstract int SilkCost { get; }

    public override string Texture => $"Fran/Content/Items/Vanity/{Name}";

    public override void OnCreated(ItemCreationContext context)
    {
        // Initial registration runs after the item receives its Type, before equipment arrays resize.
        // Load() is too early to associate a custom-path sheet with the correct item ID.
        if (context is InitializationItemCreationContext)
            EquipLoader.AddEquipTexture(Mod, $"Fran/Textures/角色图/{SheetName}", EquipmentType, this);
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.vanity = true;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 10);
        Item.ResearchUnlockCount = 1;
    }

    public override void AddRecipes() => CreateRecipe()
        .AddIngredient(ItemID.Silk, SilkCost)
        .AddTile(TileID.Loom)
        .Register();
}

public sealed class FranVanityHead : FranVanityPiece
{
    protected override EquipType EquipmentType => EquipType.Head;
    protected override string SheetName => "Fran_Head";
    protected override int SilkCost => 5;
}

public sealed class FranVanityBody : FranVanityPiece
{
    protected override EquipType EquipmentType => EquipType.Body;
    protected override string SheetName => "Fran_Body";
    protected override int SilkCost => 10;
}

public sealed class FranVanityLegs : FranVanityPiece
{
    protected override EquipType EquipmentType => EquipType.Legs;
    protected override string SheetName => "Fran_Legs";
    protected override int SilkCost => 5;
}
