using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using ShatteredIllusion.Common.Visuals;
using ShatteredIllusion.Common.Systems;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using ReLogic.Content;
using ReLogic.Graphics;

namespace ShatteredIllusion.Common.GUI.JournalUI
{
    // Same bar sizing formula as Cinema, just with thinner limits, so the two look consistent on any aspect ratio.
    internal static class JournalBackdrop
    {
        private const float MinBarFraction = 0.04f;
        private const float MaxBarFraction = 0.09f;

        // Returns 0 if the letterbox config toggle is off.
        public static float TargetBarHeight(float uiWidth, float uiHeight)
        {
            if (!Cinema.LetterboxAllowed)
            {
                return 0f;
            }

            return Cinema.LetterboxBarHeight(uiWidth, uiHeight, MinBarFraction, MaxBarFraction);
        }
    }
}