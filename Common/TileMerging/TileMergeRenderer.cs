using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;

namespace ShatteredIllusion.Common.TileMerging
{
    // Draws the jagged seam where two merging tiles meet, on top of what the game already drew.
    // Each seam edge gets a wobble of -3 to +3 steps (2px each) that depends only on its world position, so the
    // tiles on both sides agree on its shape. Each tile only draws the partner's material poking into itself.
    // Pokes are at most 6px, so strips from opposite edges never meet.
    // Where a seam ends, the last 4px are pulled toward straight so it doesn't leave a notch. A seam counts as
    // continuing past a corner when the diagonal neighbor is a partner and the straight neighbor is the same type
    // as this tile. Diagonal-only contact draws nothing.
    // The partner's material is sampled from a fixed interior frame (picked by hashing its position), so this
    // assumes the usual 18px frame grid with the fully surrounded frames starting at (18, 18).
    // Each strip uses one flat light color instead of vanilla's per-corner blending. Spelunker/danger glow isn't
    // applied, and strips can overlap a little at concave corners. Strips switch textures, so long seams cost a
    // few extra SpriteBatch flushes. Nothing here allocates per frame.
    public static class TileMergeRenderer
    {
        // Largest wobble in 2px steps (3 steps = 6px).
        private const int MaxStep = 3;

        // Fixed order (left, right, up, down) so overlaps always come out the same.
        public static void Draw(int i, int j, int type, SpriteBatch spriteBatch)
        {
            Tile self = Main.tile[i, j];
            if (!TileDrawing.IsVisible(self))
                return;

            // PostDraw also runs for tiles something else chose not to draw, so treat fully dark tiles as not
            // drawn. Cheaper than the mask lookup, so it goes first.
            Color color = Lighting.GetColor(i, j);
            if (!self.IsTileFullbright && (color.R | color.G | color.B) == 0)
                return;

            ushort mask = TileMergeCache.GetMask(i, j, type);
            if ((mask & 0xFF) == 0)
                return;

            // Same screen position vanilla uses for tiles, with the camera cut to whole pixels so the strips
            // line up with the tile underneath.
            Vector2 origin = new Vector2(i * 16 - (int)Main.screenPosition.X, j * 16 - (int)Main.screenPosition.Y)
                + (Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange));

            if ((mask & TileMergeCache.Left) != 0)
            {
                // This tile is on the far (+x) side of its left seam, so it receives where the wobble is negative.
                bool up = Continues(mask, TileMergeCache.UpLeft, TileMergeCache.SameUp);
                bool down = Continues(mask, TileMergeCache.DownLeft, TileMergeCache.SameDown);
                DrawEdge(spriteBatch, origin, color, i - 1, j, i, j, false, -1, up, down, false);
            }

            if ((mask & TileMergeCache.Right) != 0)
            {
                bool up = Continues(mask, TileMergeCache.UpRight, TileMergeCache.SameUp);
                bool down = Continues(mask, TileMergeCache.DownRight, TileMergeCache.SameDown);
                DrawEdge(spriteBatch, origin, color, i + 1, j, i + 1, j, false, 1, up, down, true);
            }

            if ((mask & TileMergeCache.Up) != 0)
            {
                // Top seam, so start/end run left to right.
                bool left = Continues(mask, TileMergeCache.UpLeft, TileMergeCache.SameLeft);
                bool right = Continues(mask, TileMergeCache.UpRight, TileMergeCache.SameRight);
                DrawEdge(spriteBatch, origin, color, i, j - 1, i, j, true, -1, left, right, false);
            }

            if ((mask & TileMergeCache.Down) != 0)
            {
                bool left = Continues(mask, TileMergeCache.DownLeft, TileMergeCache.SameLeft);
                bool right = Continues(mask, TileMergeCache.DownRight, TileMergeCache.SameRight);
                DrawEdge(spriteBatch, origin, color, i, j + 1, i, j + 1, true, 1, left, right, true);
            }
        }

        // The seam runs on past the corner when the diagonal is a partner and the straight neighbor matches this tile.
        private static bool Continues(ushort mask, byte diagonal, ushort straightSame)
        {
            return (mask & diagonal) != 0 && (mask & straightSame) != 0;
        }

        // ni/nj is the neighbor poking in. lineX/lineY is the far-side tile the seam sits on (at its left or top
        // edge), which is what both sides hash so they get the same wobble. side is -1 when this tile is on the far
        // (+x/+y) side and +1 on the near side. farEdge means the seam is on this tile's right or bottom edge.
        // continuesStart/End say whether the seam goes on past this tile toward lower/higher x or y.
        private static void DrawEdge(SpriteBatch spriteBatch, Vector2 origin, Color color, int ni, int nj,
            int lineX, int lineY, bool horizontal, int side, bool continuesStart, bool continuesEnd, bool farEdge)
        {
            Tile neighbor = Main.tile[ni, nj];
            if (!TileDrawing.IsVisible(neighbor))
                return;

            // line = which seam, along = where this tile starts on it.
            int line = horizontal ? lineY : lineX;
            int along = horizontal ? lineX : lineY;

            // Three lattice values cover this tile's 8 rows: at the start, middle and end.
            int a = Lattice(line, along * 2, horizontal);
            int b = Lattice(line, along * 2 + 1, horizontal);
            int c = Lattice(line, along * 2 + 2, horizontal);

            Span<int> depth = stackalloc int[8];
            for (int k = 0; k < 8; k++)
            {
                int offset = k < 4 ? Blend(a, b, k) : Blend(b, c, k - 4);
                // Positive offset means the far side pokes in.
                depth[k] = Math.Max(0, offset * (side < 0 ? -1 : 1));
            }

            // Taper the ends of a seam that stops here.
            if (!continuesStart)
            {
                depth[0] = 0;
                depth[1] /= 2;
            }

            if (!continuesEnd)
            {
                depth[7] = 0;
                depth[6] /= 2;
            }

            // The strip shows the neighbor's material, so its glow coating decides if lighting applies.
            if (neighbor.IsTileFullbright)
                color = Color.White;

            int nType = neighbor.TileType;
            if (!TextureAssets.Tile[nType].IsLoaded)
                Main.instance.LoadTiles(nType);

            // Painted texture, so the partner's paint is respected.
            Texture2D texture = Main.instance.TilesRenderer.GetTileDrawTexture(neighbor, ni, nj);
            int variant = (int)(Hash(ni, nj, 7u) % 3u);
            int frameX = 18 * (1 + variant);
            int frameY = 18;

            // Draw each run of equal depth as one rectangle.
            int k0 = 0;
            while (k0 < 8)
            {
                int d = depth[k0];
                int k1 = k0 + 1;
                while (k1 < 8 && depth[k1] == d)
                    k1++;

                if (d > 0)
                {
                    int alongPos = k0 * 2;
                    int alongLen = (k1 - k0) * 2;
                    int thick = d * 2;
                    int inset = farEdge ? 16 - thick : 0;

                    // Position inside the 16x16 tile. The same numbers pick the matching pixels in the source frame.
                    int x = horizontal ? alongPos : inset;
                    int y = horizontal ? inset : alongPos;
                    int w = horizontal ? alongLen : thick;
                    int h = horizontal ? thick : alongLen;

                    spriteBatch.Draw(texture, new Vector2(origin.X + x, origin.Y + y),
                        new Rectangle(frameX + x, frameY + y, w, h), color);
                }

                k0 = k1;
            }
        }

        // Linear blend at f/4 of the way, rounded to a whole step.
        private static int Blend(int from, int to, int f)
        {
            int n = from * (4 - f) + to * f;
            return n >= 0 ? (n + 2) >> 2 : -((-n + 2) >> 2);
        }

        // Random-looking whole number in [-3, 3] for one 8px point along a seam.
        private static int Lattice(int line, int index, bool horizontal)
        {
            return (int)(Hash(line, index, horizontal ? 1u : 0u) % (2 * MaxStep + 1)) - MaxStep;
        }

        // Small integer hash. No Random, so it's the same on every client and every frame.
        private static uint Hash(int a, int b, uint salt)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA6Bu ^ (salt + 1u) * 0xC2B2AE35u;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }
    }
}
