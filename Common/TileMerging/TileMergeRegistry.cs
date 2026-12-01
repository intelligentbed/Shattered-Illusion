using System;
using Terraria;
using Terraria.ModLoader;

namespace ShatteredIllusion.Common.TileMerging
{
    // Which tile type pairs blend with a jagged seam. Pairs are symmetric.
    // Each type holds a small array of its partners (null if none), so the draw code only needs an array read and
    // a short scan, no dictionaries.
    // This is the source of truth, not Main.tileMerge, since other mods write to that. We still set it for our
    // pairs so vanilla framing picks the fully surrounded frame and draws no outline at the seam, and our renderer
    // draws the jagged edge on top.
    public static class TileMergeRegistry
    {
        // Indexed by tile type, null when a type has no partners.
        private static ushort[]?[] _partners = [];

        public static void RegisterMerge(int tileA, int tileB)
        {
            int count = TileLoader.TileCount;
            if (tileA == tileB || (uint)tileA >= (uint)count || (uint)tileB >= (uint)count)
                return;

            if (_partners.Length != count)
                Array.Resize(ref _partners, count);

            Add(tileA, tileB);
            Add(tileB, tileA);

            Main.tileMerge[tileA][tileB] = true;
            Main.tileMerge[tileB][tileA] = true;
        }

        private static void Add(int type, int partner)
        {
            ushort[]? existing = _partners[type];

            if (existing is null)
            {
                _partners[type] = [(ushort)partner];
                return;
            }

            if (Array.IndexOf(existing, (ushort)partner) >= 0)
                return;

            Array.Resize(ref existing, existing.Length + 1);
            existing[^1] = (ushort)partner;
            _partners[type] = existing;
        }

        // One array read, safe for the draw loop.
        public static bool HasPartners(int type)
        {
            ushort[]?[] partners = _partners;
            return (uint)type < (uint)partners.Length && partners[type] is not null;
        }

        public static bool ArePartners(int a, int b)
        {
            ushort[]?[] partners = _partners;
            if ((uint)a >= (uint)partners.Length)
                return false;

            ushort[]? list = partners[a];
            if (list is null)
                return false;

            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == b)
                    return true;
            }

            return false;
        }

        // tML rebuilds Main.tileMerge on reload, so only our own list needs clearing.
        public static void Clear()
        {
            _partners = [];
        }
    }
}
