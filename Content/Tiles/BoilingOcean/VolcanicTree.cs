using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ShatteredIllusion.Content.Tiles.BoilingOcean
{
    public class VolcanicTree : ModTree
    {
        private const string TexturePath = "ShatteredIllusion/Content/Tiles/BoilingOcean/VolcanicTree";

        // the red / orange parts of the sprite are what paint is allowed to recolour
        public override TreePaintingSettings TreeShaderSettings => new TreePaintingSettings
        {
            UseSpecialGroups = true,
            SpecialGroupMinimalHueValue = 0f,
            SpecialGroupMaximumHueValue = 0.1f,
            SpecialGroupMinimumSaturationValue = 0.6f,
            SpecialGroupMaximumSaturationValue = 1f,
        };

        public override void SetStaticDefaults()
        {
            GrowsOnTileId = new[] { ModContent.TileType<AshenSand>() };
        }

        public override Asset<Texture2D> GetTexture() => ModContent.Request<Texture2D>(TexturePath);

        public override Asset<Texture2D> GetTopTextures() => ModContent.Request<Texture2D>(TexturePath + "_Tops");

        public override Asset<Texture2D> GetBranchTextures() => ModContent.Request<Texture2D>(TexturePath + "_Branches");


        public override void SetTreeFoliageSettings(Tile tile, ref int xoffset, ref int treeFrame, ref int floorY, ref int topTextureFrameWidth, ref int topTextureFrameHeight)
        {
            treeFrame = 0;
            topTextureFrameWidth = 108;
            topTextureFrameHeight = 88;
        }

        public override int DropWood() => ItemID.AshWood;
    }
}
