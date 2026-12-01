using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace ShatteredIllusion.Common.TileMerging
{
    // Draws the seams and keeps the neighbor cache fresh.
    public class TileMergeGlobalTile : GlobalTile
    {
        // Runs for every drawn tile, so the first check is a single array read.
        public override void PostDraw(int i, int j, int type, SpriteBatch spriteBatch)
        {
            if (!TileMergeRegistry.HasPartners(type))
                return;

            TileMergeRenderer.Draw(i, j, type, spriteBatch);
        }

        // Called on any tile change (place, mine, hammer, convert, actuate, network sync). A tile that turns into
        // air skips this, but its neighbors reframe and each clears its own 3x3, which covers the emptied spot.
        public override bool TileFrame(int i, int j, int type, ref bool resetFrame, ref bool noBreak)
        {
            TileMergeCache.Invalidate(i, j);
            return true;
        }
    }
}
