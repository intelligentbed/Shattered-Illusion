using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace ShatteredIllusion.Content.MainMenu
{
    // Where everything sits on the menu, in UI space.
    internal static class MenuLayout
    {
        // Button layout settings
        private const float ButtonStartY = 300f;
        private const float ButtonSpacingYMin = 58f;
        private const float ButtonRowGap = 16f;
        private const float ButtonInset = 90f;
        public const float ButtonScale = 0.72f;
        public const float ThemeSwitchScale = 0.39f;
        private const float ThemeSwitchBottomPadding = 16f;

        // Row height at layout scale 1. It depends on the label text, so it is measured again
        // when the language changes, and multiplied by the layout scale when used.
        private static float _cachedRowHeight = -1f;
        private static string? _cachedRowHeightCulture;

        public static DynamicSpriteFont Font => FontAssets.DeathText.Value;

        public static void Reset()
        {
            _cachedRowHeight = -1f;
            _cachedRowHeightCulture = null;
        }

        // Returns the height of each button row.
        public static float GetButtonRowHeight(DynamicSpriteFont font)
        {
            string culture = Language.ActiveCulture.Name;
            if (_cachedRowHeight <= 0f || culture != _cachedRowHeightCulture)
            {
                _cachedRowHeightCulture = culture;

                float tallest = 0f;
                foreach (MenuButton button in MenuButtons.All)
                    tallest = MathF.Max(tallest, font.MeasureString(button.Label).Y);

                _cachedRowHeight = MathF.Max(ButtonSpacingYMin, tallest * ButtonScale + ButtonRowGap);
            }

            return _cachedRowHeight * SpriteBatchUtil.LayoutScale;
        }

        // Returns a button's clickable area in UI space.
        public static Rectangle GetButtonHitbox(int index, ShatteredIllusionConfig config, DynamicSpriteFont font)
        {
            float layoutScale = SpriteBatchUtil.LayoutScale;
            Vector2 textSize = font.MeasureString(MenuButtons.All[index].Label) * ButtonScale * layoutScale;

            float x = config.MenuButtonPosition == HorizontalPosition.Left
                ? ButtonInset * layoutScale
                : SpriteBatchUtil.UiWidth - ButtonInset * layoutScale - textSize.X;

            Vector2 position = new(x, ButtonStartY * layoutScale + index * GetButtonRowHeight(font));

            return new Rectangle((int)position.X, (int)position.Y, (int)textSize.X, (int)textSize.Y);
        }

        public static Rectangle GetThemeSwitchHitbox(DynamicSpriteFont font)
        {
            float layoutScale = SpriteBatchUtil.LayoutScale;
            Vector2 size = font.MeasureString(MenuThemeSwitch.Text) * ThemeSwitchScale * layoutScale;
            float x = SpriteBatchUtil.UiWidth * 0.5f - size.X * 0.5f;
            float y = SpriteBatchUtil.UiHeight - ThemeSwitchBottomPadding * layoutScale - size.Y;
            return new Rectangle((int)x, (int)y, (int)size.X, (int)size.Y);
        }
    }

    // Draws the buttons and footer, and owns the hover and idle-bob visuals.
    internal sealed class MenuRenderer
    {
        private const string UnderlineReferenceGlyphs = "AEIOUXY";

        private const float SlideDistance = 140f;

        // Hover and animation. Smoothing rates are per second so they match at any frame rate.
        private const float HoverSmoothing = 14f;
        private const float HoverScale = 1.08f;
        private const float HoverThresholdForUnderline = 0.02f;
        private const float FooterScale = 0.42f;

        // Hover glow, drawn as stacked rectangles that get bigger and fainter outward.
        private const int GlowLayers = 4;
        private const float GlowMaxAlpha = 0.24f;
        private const float GlowMaxPad = 16f;

        // Small idle movement. Positions are rounded to whole pixels, so the amplitude is
        // large enough to step visibly instead of flickering.
        private const float IdleBobAmplitude = 1.5f;
        private const float IdleBobSpeed = 1.15f;
        private const float BobFadeRate = 6f;

        private readonly MenuAnimation _animation;
        private readonly MenuInput _input;

        private float _themeSwitchHover;
        private float _bobAmount = 1f;
        private string? _versionText;

        public MenuRenderer(MenuAnimation animation, MenuInput input)
        {
            _animation = animation;
            _input = input;
        }

        public void Reset()
        {
            _themeSwitchHover = 0f;
            _bobAmount = 1f;

            MenuButtons.ResetHover();
        }

        // Moves hover values toward the focused or selected item.
        public void Update()
        {
            int focus = _input.FocusIndex;
            int selected = _animation.SelectedIndex;

            for (int i = 0; i < MenuButtons.All.Length; i++)
            {
                bool highlighted = (i == focus || i == selected)
                    && _animation.GetEntranceEase(i) > MenuAnimation.EntranceCompleteThreshold;

                MenuButton button = MenuButtons.All[i];
                button.Hover = _animation.Smooth(button.Hover, highlighted ? 1f : 0f, HoverSmoothing);
            }

            bool themeHighlighted = focus == MenuButtons.ThemeSwitchIndex || selected == MenuButtons.ThemeSwitchIndex;
            _themeSwitchHover = _animation.Smooth(_themeSwitchHover, themeHighlighted ? 1f : 0f, HoverSmoothing);

            _bobAmount = _animation.Smooth(_bobAmount, _animation.Exiting ? 0f : 1f, BobFadeRate);
        }

        public void Draw(SpriteBatch spriteBatch, Mod mod)
        {
            try
            {
                if (MenuLoader.CurrentMenu is ShatteredIllusionMainMenu menu)
                {
                    Vector2 logoCenter = default;
                    float logoRotation = 0f;
                    float logoScale = 1f;
                    Color drawColor = Color.White;
                    menu.PreDrawLogo(spriteBatch, ref logoCenter, ref logoRotation, ref logoScale, ref drawColor);
                }

                SpriteBatchUtil.Restart(spriteBatch, BlendState.AlphaBlend, SamplerState.PointClamp);

                DrawButtons(spriteBatch);

                DrawFooter(spriteBatch, mod);

                // Keyboard and gamepad users do not need the mouse cursor on screen.
                if (_input.Source is MenuInputSource.None or MenuInputSource.Mouse)
                    Main.DrawCursor(Main.DrawThickCursor(false), false);
            }
            catch (Exception ex)
            {
                ShatteredIllusionMenuHooks.LogWarn("Menu draw failed", ex);
            }
            finally
            {
                SpriteBatchUtil.TryEnd(spriteBatch);
            }
        }

        // Draws all menu buttons.
        private void DrawButtons(SpriteBatch spriteBatch)
        {
            ShatteredIllusionConfig config = ModContent.GetInstance<ShatteredIllusionConfig>();
            DynamicSpriteFont font = MenuLayout.Font;

            bool leftSide = config.MenuButtonPosition == HorizontalPosition.Left;

            // Text scales around the edge it is aligned to, so hovering never pushes it
            // toward the screen edge or into the logo.
            float anchorX = leftSide ? 0f : 1f;
            float layoutScale = SpriteBatchUtil.LayoutScale;

            for (int i = 0; i < MenuButtons.All.Length; i++)
            {
                MenuButton button = MenuButtons.All[i];

                float entranceEase = _animation.GetEntranceEase(i);
                float exitEase = _animation.GetExitEase(i);
                float visibility = entranceEase * (1f - exitEase);
                if (visibility <= 0f)
                    continue;

                Rectangle hitbox = MenuLayout.GetButtonHitbox(i, config, font);

                float scale = MenuLayout.ButtonScale * layoutScale
                    * MathHelper.Lerp(1f, HoverScale, button.Hover)
                    * (1f + _animation.GetSelectedPulse(i));
                Vector2 scaledSize = font.MeasureString(button.Label) * scale;

                float dir = leftSide ? -1f : 1f;
                float slideOffset = ((1f - entranceEase) + exitEase) * SlideDistance * layoutScale * dir;

                Vector2 anchor = new(
                    hitbox.X + hitbox.Width * anchorX + slideOffset,
                    hitbox.Y + hitbox.Height * 0.5f);

                // The bob fades in as the button lands and fades out when leaving.
                float bobPhase = Main.GlobalTimeWrappedHourly * IdleBobSpeed + i * 0.9f;
                anchor.Y += MathF.Sin(bobPhase) * IdleBobAmplitude * entranceEase * _bobAmount;

                Vector2 position = new(
                    MathF.Round(anchor.X - scaledSize.X * anchorX),
                    MathF.Round(anchor.Y - scaledSize.Y * 0.5f));

                Color baseColor = Color.Lerp(Color.White, Main.OurFavoriteColor, button.Hover);
                Color color = baseColor * visibility;

                // While exiting, only the selected button keeps its highlight.
                bool showHighlight = !_animation.Exiting || i == _animation.SelectedIndex;
                if (showHighlight && button.Hover > HoverThresholdForUnderline)
                {
                    DrawHoverGlow(spriteBatch, position, scaledSize, button.Hover * visibility);
                    DrawUnderline(spriteBatch, position, font, scaledSize, button.Hover * visibility, scale);
                }

                ChatManager.DrawColorCodedStringWithShadow(
                    spriteBatch,
                    font,
                    button.Label,
                    position,
                    color,
                    0f,
                    Vector2.Zero,
                    new Vector2(scale));
            }
        }

        // Draws the glow behind a highlighted button as stacked rectangles, bigger and fainter outward.
        private static void DrawHoverGlow(SpriteBatch spriteBatch, Vector2 position, Vector2 textSize, float alpha)
        {
            if (alpha <= 0f)
                return;

            float layerAlpha = GlowMaxAlpha / GlowLayers * alpha;

            for (int layer = GlowLayers; layer >= 1; layer--)
            {
                float pad = GlowMaxPad * SpriteBatchUtil.LayoutScale * layer / GlowLayers;

                Rectangle glowRect = new(
                    (int)(position.X - pad),
                    (int)(position.Y - pad * 0.5f),
                    (int)(textSize.X + pad * 2f),
                    (int)(textSize.Y + pad));

                spriteBatch.Draw(TextureAssets.MagicPixel.Value, glowRect, Main.OurFavoriteColor * layerAlpha);
            }
        }

        // Draws the underline under a highlighted button.
        private static void DrawUnderline(SpriteBatch spriteBatch, Vector2 position, DynamicSpriteFont font, Vector2 textSize, float alpha, float scale)
        {
            float capHeight = font.MeasureString(UnderlineReferenceGlyphs).Y * scale;

            Rectangle bar = new(
                (int)position.X,
                (int)(position.Y + capHeight + 2f),
                (int)textSize.X,
                Math.Max(2, (int)MathF.Round(2f * SpriteBatchUtil.LayoutScale)));

            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, Main.OurFavoriteColor * alpha);
        }

        // Draws the version text and theme switcher.
        private void DrawFooter(SpriteBatch spriteBatch, Mod mod)
        {
            float footerEase = _animation.GetFooterEase();
            if (footerEase <= 0f)
                return;

            DynamicSpriteFont font = MenuLayout.Font;

            float layoutScale = SpriteBatchUtil.LayoutScale;

            _versionText ??= $"{mod.Name} v{mod.Version}";
            Vector2 position = new(20f * layoutScale, SpriteBatchUtil.UiHeight - 34f * layoutScale);

            ChatManager.DrawColorCodedStringWithShadow(
                spriteBatch,
                font,
                _versionText,
                position,
                Color.White * (0.7f * footerEase),
                0f,
                Vector2.Zero,
                new Vector2(FooterScale * layoutScale));

            DrawThemeSwitch(spriteBatch, font, footerEase);
        }

        // Draws the theme switch button.
        private void DrawThemeSwitch(SpriteBatch spriteBatch, DynamicSpriteFont font, float footerEase)
        {
            string text = MenuThemeSwitch.Text;
            Rectangle hitbox = MenuLayout.GetThemeSwitchHitbox(font);
            Color baseColor = Color.Lerp(new Color(200, 200, 200), Main.OurFavoriteColor, _themeSwitchHover);

            // Scales around its center so the selection pulse stays in place.
            float scale = MenuLayout.ThemeSwitchScale * SpriteBatchUtil.LayoutScale * (1f + _animation.GetSelectedPulse(MenuButtons.ThemeSwitchIndex));
            Vector2 scaledSize = font.MeasureString(text) * scale;
            Vector2 center = new(hitbox.X + hitbox.Width * 0.5f, hitbox.Y + hitbox.Height * 0.5f);
            Vector2 position = new(
                MathF.Round(center.X - scaledSize.X * 0.5f),
                MathF.Round(center.Y - scaledSize.Y * 0.5f));

            ChatManager.DrawColorCodedStringWithShadow(
                spriteBatch,
                font,
                text,
                position,
                baseColor * footerEase,
                0f,
                Vector2.Zero,
                new Vector2(scale));

            bool showHighlight = !_animation.Exiting || _animation.SelectedIndex == MenuButtons.ThemeSwitchIndex;
            if (showHighlight && _themeSwitchHover > HoverThresholdForUnderline)
            {
                Rectangle bar = new(hitbox.X, hitbox.Bottom + 1, hitbox.Width, 1);
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, Main.OurFavoriteColor * (_themeSwitchHover * footerEase));
            }
        }
    }
}
