using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace ShatteredIllusion.Content.MainMenu
{
    public class ShatteredIllusionMainMenu : ModMenu
    {
        public override string DisplayName => "Shattered Illusion";

        private static Asset<Texture2D>? logoAsset;
        private static Asset<Texture2D>? blankPixelAsset;
        private static Asset<Texture2D>? backgroundAsset;

        public override Asset<Texture2D> Logo =>
            logoAsset ??= ModContent.Request<Texture2D>("ShatteredIllusion/Assets/MainMenu/Logo");

        public override Asset<Texture2D> SunTexture =>
            blankPixelAsset ??= ModContent.Request<Texture2D>("ShatteredIllusion/Assets/MainMenu/BlankPixel");

        public override Asset<Texture2D> MoonTexture =>
            blankPixelAsset ??= ModContent.Request<Texture2D>("ShatteredIllusion/Assets/MainMenu/BlankPixel");

        public override int Music => MusicID.Title;

        // Intro timeline, in seconds at normal speed. The logo is a shattered picture: horizontal
        // shards slide back together, and a faint red/cyan double image closes up with them.
        // Once it is whole, a light sweep runs across it like a crack of light.
        private const int ShardCount = 8;
        private const float ShardStagger = 0.05f;
        private const float ShardTravel = 0.5f;
        private const float ShardSlide = 110f;
        private const float ImpactTime = (ShardCount - 1) * ShardStagger + ShardTravel;
        private const float IntroDuration = ImpactTime + 0.05f;
        private const float SettleTime = 0.6f;

        private const float ChromaStart = 10f;
        private const float ChromaAlpha = 0.35f;

        // Coming back from another menu replays a faster version so it does not get old.
        private const float ReplaySpeed = 2.1f;
        private const float FirstEntranceDelay = 0.4f;
        private const float ReplayEntranceDelay = 0.12f;

        // Idle: slow float, and the light sweep every so often.
        private const float FloatAmplitude = 4f;
        private const float FloatSpeed = 1.1f;

        private const float ShineInterval = 10f;
        private const float ShineDuration = 0.9f;
        private const float ShineWidth = 0.22f;
        private const float ShineAlpha = 0.55f;
        private const int ShineColumns = 28;

        private const float FrameStep = 1f / 60f;

        private const float MaxIntroDeltaTime = 0.1f;

        private static bool _introPlayed;
        private static bool _shownBefore;
        private static float _introTimer;
        private static float _introSpeed = 1f;
        private static long _lastIntroTimestamp;

        // Real time since the menu first drew, and real time since the intro finished.
        private static double _clock;
        private static double _idleClock;

        private const float LogoBaseScale = 0.85f;
        private const float LogoPaddingX = 80f;
        private const float LogoPaddingY = 60f;

        private const float VignetteAlpha = 0.18f;

        // Freeze time at midday for a static background.
        private const double FrozenTimeOfDay = 27000;

        private static readonly BlendState ReturnBlendState = BlendState.AlphaBlend;
        private static readonly SamplerState ReturnSamplerState = SamplerState.LinearClamp;

        // Additive for premultiplied textures, used for the ghosts and the shine.
        private static readonly BlendState PremultipliedAdditive = new()
        {
            ColorSourceBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaDestinationBlend = Blend.One
        };

        private static readonly Color GhostRed = new(255, 70, 90);
        private static readonly Color GhostCyan = new(60, 200, 255);

        // How long the buttons wait before sliding in, so they land around the logo.
        internal static float EntranceDelay => _introSpeed > 1f ? ReplayEntranceDelay : FirstEntranceDelay;

        // First time plays the full intro, every time after that is the quick version.
        internal static void NotifyMenuShown()
        {
            if (!_shownBefore)
            {
                _shownBefore = true;
                return;
            }

            _introPlayed = false;
            _introTimer = 0f;
            _introSpeed = ReplaySpeed;
            _lastIntroTimestamp = 0;
            _idleClock = 0d;
        }

        public override bool PreDrawLogo(
            SpriteBatch spriteBatch,
            ref Vector2 logoDrawCenter,
            ref float logoRotation,
            ref float logoScale,
            ref Color drawColor)
        {
            try
            {
                AdvanceIntroTimer();

                DrawBackdrop(spriteBatch);
                DrawVignette(spriteBatch);
                FreezeTimeOfDay();

                drawColor = Color.White;

                DrawLogoAnimated(spriteBatch);
            }
            catch (Exception ex)
            {
                Mod.Logger.Warn($"Menu backdrop/logo draw failed: {ex}");

                SpriteBatchUtil.Restart(spriteBatch, ReturnBlendState, ReturnSamplerState);
            }

            return false;
        }

        // Advances the intro by real elapsed time so it lasts the same at any frame rate.
        private static void AdvanceIntroTimer()
        {
            long now = Stopwatch.GetTimestamp();
            float deltaTime = _lastIntroTimestamp == 0
                ? FrameStep
                : (float)(now - _lastIntroTimestamp) / Stopwatch.Frequency;
            _lastIntroTimestamp = now;

            deltaTime = MathHelper.Clamp(deltaTime, 0f, MaxIntroDeltaTime);
            _clock += deltaTime;

            if (_introPlayed)
            {
                _idleClock += deltaTime;
                return;
            }

            _introTimer += deltaTime * _introSpeed;

            if (_introTimer >= IntroDuration)
            {
                _introTimer = IntroDuration;
                _introPlayed = true;
            }
        }

        private static float EaseOutCubic(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);

            float inv = 1f - t;

            return 1f - inv * inv * inv;
        }

        // Overshoots a little then settles, used for the shard bounce.
        private static float EaseOutBack(float t)
        {
            const float c1 = 1f;
            float u = t - 1f;
            return 1f + (c1 + 1f) * u * u * u + c1 * u * u;
        }

        // Progress 0 to 1 through a repeating pulse, or -1 while it is not active.
        private static float PulseProgress(double time, float interval, float duration)
        {
            if (time < 0d)
                return -1f;

            int index = (int)(time / interval);
            float local = (float)(time - index * (double)interval);
            return local < duration ? local / duration : -1f;
        }

        // The backdrop and vignette are drawn in raw pixels using the real back buffer size, so
        // they cover the whole window at any resolution, aspect ratio or UI scale. The logo
        // and buttons use UI space.
        private static void DrawBackdrop(SpriteBatch spriteBatch)
        {
            Texture2D background = (backgroundAsset ??= ModContent.Request<Texture2D>("ShatteredIllusion/Assets/MainMenu/Background")).Value;

            if (background.Width <= 0 || background.Height <= 0)
                return;

            Rectangle screen = SpriteBatchUtil.ScreenBounds;

            // Scale to cover, then crop the overflow evenly. Sizes round up so no edge pixel is left bare.
            float scale = MathHelper.Max(
                screen.Width / (float)background.Width,
                screen.Height / (float)background.Height);

            int width = (int)MathF.Ceiling(background.Width * scale);
            int height = (int)MathF.Ceiling(background.Height * scale);

            Rectangle destination = new(
                (screen.Width - width) / 2,
                (screen.Height - height) / 2,
                width,
                height);

            SpriteBatchUtil.Restart(spriteBatch, BlendState.AlphaBlend, SamplerState.PointClamp, Matrix.Identity);

            spriteBatch.Draw(background, destination, Color.White);
        }

        private static void DrawVignette(SpriteBatch spriteBatch)
        {
            spriteBatch.Draw(
                TextureAssets.MagicPixel.Value,
                SpriteBatchUtil.ScreenBounds,
                Color.Black * VignetteAlpha);
        }

        private static void FreezeTimeOfDay()
        {
            Main.time = FrozenTimeOfDay;
            Main.dayTime = true;
        }

        private void DrawLogoAnimated(SpriteBatch spriteBatch)
        {
            ShatteredIllusionConfig config = ModContent.GetInstance<ShatteredIllusionConfig>();

            bool buttonsOnLeft = config.MenuButtonPosition == HorizontalPosition.Left;

            Texture2D logoTex = Logo.Value;

            float layoutScale = SpriteBatchUtil.LayoutScale;

            bool introPlaying = !_introPlayed;
            float intro = _introTimer;

            // Float fades in once the logo is whole so nothing jumps.
            float settle = introPlaying ? 0f : EaseOutCubic((float)_idleClock / SettleTime);
            float floatPhase = (float)(_clock * FloatSpeed % MathHelper.TwoPi);
            float floatY = MathF.Sin(floatPhase) * FloatAmplitude * layoutScale * settle;

            Vector2 size = new Vector2(logoTex.Width, logoTex.Height) * (LogoBaseScale * layoutScale);

            float cx = buttonsOnLeft
                ? SpriteBatchUtil.UiWidth - LogoPaddingX * layoutScale - size.X / 2f
                : LogoPaddingX * layoutScale + size.X / 2f;

            float cy = LogoPaddingY * layoutScale + size.Y / 2f + floatY;

            Rectangle dest = new(
                (int)MathF.Round(cx - size.X * 0.5f),
                (int)MathF.Round(cy - size.Y * 0.5f),
                (int)MathF.Round(size.X),
                (int)MathF.Round(size.Y));

            // Light sweep starts the moment the logo is whole, then comes back every so often.
            float shine = introPlaying ? -1f : PulseProgress(_idleClock, ShineInterval, ShineDuration);

            // The double image closes up as the shards land.
            if (introPlaying)
            {
                float approach = MathHelper.Clamp(intro / ImpactTime, 0f, 1f);
                float chroma = MathHelper.Lerp(ChromaStart, 0f, EaseOutCubic(approach)) * layoutScale;
                float ghostAlpha = ChromaAlpha * MathHelper.Clamp(intro / (ImpactTime * 0.5f), 0f, 1f) * (1f - approach);

                if (chroma > 0.5f && ghostAlpha > 0.01f)
                {
                    SpriteBatchUtil.Restart(spriteBatch, PremultipliedAdditive, SamplerState.PointClamp);

                    int shift = (int)MathF.Round(chroma);
                    Rectangle left = dest;
                    left.X -= shift;
                    Rectangle right = dest;
                    right.X += shift;

                    spriteBatch.Draw(logoTex, left, GhostRed * ghostAlpha);
                    spriteBatch.Draw(logoTex, right, GhostCyan * ghostAlpha);
                }
            }

            SpriteBatchUtil.Restart(spriteBatch, BlendState.NonPremultiplied, SamplerState.PointClamp);

            // One draw at rest. During the intro the logo is cut into bands that slide back in.
            int bands = introPlaying ? ShardCount : 1;

            for (int i = 0; i < bands; i++)
            {
                float offsetX = 0f;
                float alpha = 1f;

                if (introPlaying)
                {
                    float local = MathHelper.Clamp((intro - i * ShardStagger) / ShardTravel, 0f, 1f);
                    if (local <= 0f)
                        continue;

                    float dir = (i & 1) == 0 ? -1f : 1f;

                    offsetX = dir * ShardSlide * layoutScale * (1f - EaseOutBack(local));
                    alpha = MathHelper.Clamp(local * 3f, 0f, 1f);
                }

                DrawBand(spriteBatch, logoTex, dest, bands, i, offsetX, Color.White * alpha);
            }

            // Only the few columns near the sweep position get drawn.
            if (shine >= 0f)
            {
                SpriteBatchUtil.Restart(spriteBatch, PremultipliedAdditive, SamplerState.PointClamp);

                float sweep = MathHelper.Lerp(-ShineWidth, 1f + ShineWidth, shine * shine * (3f - 2f * shine));
                Color tint = Color.Lerp(Color.White, Main.OurFavoriteColor, 0.35f);

                for (int k = 0; k < ShineColumns; k++)
                {
                    float d = MathF.Abs((k + 0.5f) / ShineColumns - sweep) / ShineWidth;
                    if (d >= 1f)
                        continue;

                    float a = 1f - d;
                    DrawColumn(spriteBatch, logoTex, dest, ShineColumns, k, tint * (a * a * ShineAlpha));
                }
            }

            SpriteBatchUtil.Restart(spriteBatch, ReturnBlendState, ReturnSamplerState);
        }

        // Neighbouring bands share the same rounded edge, so no gaps show up between them.
        private static void DrawBand(SpriteBatch spriteBatch, Texture2D tex, Rectangle dest, int bands, int index, float offsetX, Color color)
        {
            int srcTop = tex.Height * index / bands;
            int srcBottom = tex.Height * (index + 1) / bands;
            int dstTop = dest.Y + (int)MathF.Round(dest.Height * index / (float)bands);
            int dstBottom = dest.Y + (int)MathF.Round(dest.Height * (index + 1) / (float)bands);

            if (srcBottom <= srcTop || dstBottom <= dstTop)
                return;

            Rectangle source = new(0, srcTop, tex.Width, srcBottom - srcTop);
            Rectangle destination = new(
                dest.X + (int)MathF.Round(offsetX),
                dstTop,
                dest.Width,
                dstBottom - dstTop);

            spriteBatch.Draw(tex, destination, source, color);
        }

        private static void DrawColumn(SpriteBatch spriteBatch, Texture2D tex, Rectangle dest, int columns, int index, Color color)
        {
            int srcLeft = tex.Width * index / columns;
            int srcRight = tex.Width * (index + 1) / columns;
            int dstLeft = dest.X + (int)MathF.Round(dest.Width * index / (float)columns);
            int dstRight = dest.X + (int)MathF.Round(dest.Width * (index + 1) / (float)columns);

            if (srcRight <= srcLeft || dstRight <= dstLeft)
                return;

            Rectangle source = new(srcLeft, 0, srcRight - srcLeft, tex.Height);
            Rectangle destination = new(dstLeft, dest.Y, dstRight - dstLeft, dest.Height);

            spriteBatch.Draw(tex, destination, source, color);
        }
    }
}
