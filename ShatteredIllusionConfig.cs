using System.ComponentModel;
using ShatteredIllusion.Common.GUI.SturdinessBar;
using ShatteredIllusion.Common.Visuals;
using Terraria.ModLoader.Config;

namespace ShatteredIllusion
{
    public enum HorizontalPosition
    {
        Left,
        Right
    }

    public class ShatteredIllusionConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ClientSide;

        [Header("Client")]

        [DefaultValue(true)]
        public bool SturdinessBarLocked;

        [DefaultValue(SturdinessBarUI.DefaultPosX)]
        public float SturdinessBarPosX = SturdinessBarUI.DefaultPosX;

        [DefaultValue(SturdinessBarUI.DefaultPosY)]
        public float SturdinessBarPosY = SturdinessBarUI.DefaultPosY;

        [DefaultValue(HorizontalPosition.Left)]
        public HorizontalPosition MenuButtonPosition;

        [DefaultValue(true)]
        public bool JournalNotifications;

        [Header("BossCinematics")]

        [DefaultValue(true)]
        public bool Cinematics;

        [DefaultValue(true)]
        public bool Letterbox;

        [DefaultValue(LetterboxStyle.Classic)]
        public LetterboxStyle LetterboxStyle;

        [DefaultValue(true)]
        public bool CameraZoom;

        [DefaultValue(true)]
        public bool Vignette;

        [DefaultValue(true)]
        public bool TitleCard;

        [DefaultValue(true)]
        public bool HitStop;

        [DefaultValue(true)]
        public bool ImpactParticles;

        [DefaultValue(true)]
        public bool SlamTelegraph;

        [DefaultValue(true)]
        public bool IntroEntrance;

        [DefaultValue(true)]
        public bool DeathSequence;

        [DefaultValue(1f)]
        [Range(0f, 2f)]
        [Increment(0.1f)]
        [Slider]
        public float ZoomIntensity = 1f;

        [DefaultValue(1f)]
        [Range(0f, 2f)]
        [Increment(0.1f)]
        [Slider]
        public float FlashIntensity = 1f;

        [DefaultValue(1f)]
        [Range(0f, 2f)]
        [Increment(0.1f)]
        [Slider]
        public float ShakeIntensity = 1f;


        [DefaultValue(1f)]
        [Range(0.25f, 1f)]
        [Increment(0.25f)]
        [Slider]
        public float EffectDensity = 1f;

        [DefaultValue(true)]
        public bool ScreenFilters;

        [DefaultValue(1f)]
        [Range(0f, 1f)]
        [Increment(0.1f)]
        [Slider]
        public float ScreenFilterIntensity = 1f;

        [DefaultValue(1f)]
        [Range(0f, 1f)]
        [Increment(0.1f)]
        [Slider]
        public float ScreenColorIntensity = 1f;

        [DefaultValue(false)]
        public bool ScreenReduceFlashing;
    }
}