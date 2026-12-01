using Terraria;
using Terraria.ID;

namespace ShatteredIllusion.Common.TileMerging
{
    // Remembers which of a tile's 8 neighbors are merge partners, so the draw loop doesn't re-read them every frame.
    // Low 8 bits are the neighbors (Left..DownRight). Bits 8-11 say whether each straight neighbor is the same type
    // as this tile, which the renderer uses to know if a seam carries on past a corner.
    // Masks are worked out the first time a registered tile is drawn, and TileMergeGlobalTile.TileFrame clears them
    // when a tile changes. WorldGen.StartHardmode frames tiles off the main thread, so a mask can very rarely stay
    // stale until that tile is reframed.
    // Stored in 16x16 chunks that are only allocated once a tile in them is drawn, which keeps memory small.
    // Only plain full blocks take part. Anything else gets 0 and stays vanilla.
    public static class TileMergeCache
    {
        public const byte Left = 1 << 0;
        public const byte Right = 1 << 1;
        public const byte Up = 1 << 2;
        public const byte Down = 1 << 3;
        public const byte UpLeft = 1 << 4;
        public const byte UpRight = 1 << 5;
        public const byte DownLeft = 1 << 6;
        public const byte DownRight = 1 << 7;

        // Straight neighbor is a full block of the same type as this tile.
        public const ushort SameLeft = 1 << 8;
        public const ushort SameRight = 1 << 9;
        public const ushort SameUp = 1 << 10;
        public const ushort SameDown = 1 << 11;

        private const int ChunkShift = 4;
        private const int ChunkSize = 1 << ChunkShift;
        private const int ChunkMask = ChunkSize - 1;

        // Added to stored masks so an empty mask isn't mistaken for "not worked out yet" (0).
        private const ushort Computed = 0x8000;

        // One slot per 16x16 chunk, null until a tile in it is stored.
        private static ushort[]?[]? _chunks;
        // Rebuilt when the world size changes.
        private static int _width;
        private static int _height;
        private static int _chunksWide;

        public static ushort GetMask(int i, int j, int type)
        {
            if (_chunks is null || _width != Main.maxTilesX || _height != Main.maxTilesY)
                Allocate();

            ushort[]?[] chunks = _chunks!;
            int chunkIndex = (j >> ChunkShift) * _chunksWide + (i >> ChunkShift);
            ushort[] chunk = chunks[chunkIndex] ??= new ushort[ChunkSize * ChunkSize];

            int slot = ((j & ChunkMask) << ChunkShift) | (i & ChunkMask);
            ushort stored = chunk[slot];
            if (stored != 0)
                return (ushort)(stored & ~Computed);

            ushort mask = Compute(i, j, type);
            chunk[slot] = (ushort)(mask | Computed);
            return mask;
        }

        // A tile change affects its neighbors' masks too, so this clears the whole 3x3.
        public static void Invalidate(int i, int j)
        {
            ushort[]?[]? chunks = _chunks;
            if (chunks is null)
                return;

            for (int x = i - 1; x <= i + 1; x++)
            {
                for (int y = j - 1; y <= j + 1; y++)
                {
                    if (x < 0 || y < 0 || x >= _width || y >= _height)
                        continue;

                    ushort[]? chunk = chunks[(y >> ChunkShift) * _chunksWide + (x >> ChunkShift)];
                    if (chunk is not null)
                        chunk[((y & ChunkMask) << ChunkShift) | (x & ChunkMask)] = 0;
                }
            }
        }

        public static void Clear()
        {
            _chunks = null;
        }

        private static void Allocate()
        {
            _width = Main.maxTilesX;
            _height = Main.maxTilesY;
            _chunksWide = (_width + ChunkMask) >> ChunkShift;
            int chunksHigh = (_height + ChunkMask) >> ChunkShift;
            _chunks = new ushort[chunksHigh * _chunksWide][];
        }

        // Plain full block: has a tile, not actuated, no slope, not a half block.
        public static bool IsEligible(Tile tile)
        {
            return tile.HasTile && !tile.IsActuated && tile.Slope == SlopeType.Solid && !tile.IsHalfBlock;
        }

        private static ushort Compute(int i, int j, int type)
        {
            // World-edge tiles don't have a full set of neighbors, so leave them to vanilla.
            if (i < 1 || j < 1 || i >= Main.maxTilesX - 1 || j >= Main.maxTilesY - 1)
                return 0;

            if (!IsEligible(Main.tile[i, j]))
                return 0;

            int mask = 0;
            mask |= Check(i - 1, j, type, Left);
            mask |= Check(i + 1, j, type, Right);
            mask |= Check(i, j - 1, type, Up);
            mask |= Check(i, j + 1, type, Down);
            mask |= Check(i - 1, j - 1, type, UpLeft);
            mask |= Check(i + 1, j - 1, type, UpRight);
            mask |= Check(i - 1, j + 1, type, DownLeft);
            mask |= Check(i + 1, j + 1, type, DownRight);
            mask |= Same(i - 1, j, type, SameLeft);
            mask |= Same(i + 1, j, type, SameRight);
            mask |= Same(i, j - 1, type, SameUp);
            mask |= Same(i, j + 1, type, SameDown);
            return (ushort)mask;
        }

        private static int Same(int x, int y, int type, ushort bit)
        {
            Tile neighbor = Main.tile[x, y];
            return IsEligible(neighbor) && neighbor.TileType == type ? bit : 0;
        }

        private static int Check(int x, int y, int type, byte bit)
        {
            Tile neighbor = Main.tile[x, y];
            return IsEligible(neighbor) && TileMergeRegistry.ArePartners(type, neighbor.TileType) ? bit : 0;
        }
    }
}
