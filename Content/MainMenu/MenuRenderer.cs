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
        private const float SlideDistance = 140f;

        // Hover and animation. Smoothing rates are per second so they match at any frame rate.
        private const float HoverSmoothing = 14f;
        private const float HoverScale = 1.1f;
        private const float HoverThreshold = 0.02f;
        private const float FooterScale = 0.42f;

        // Hover pop spring. Low damping so it overshoots a little.
        private const float PopStiffness = 420f;
        private const float PopDamping = 15f;

        // Entrance and exit extras.
        private const float EntranceScaleStart = 0.8f;
        private const float ExitShrink = 0.18f;
        private const float ExitDimAlpha = 0.35f;
        private const float LandingGlowAlpha = 0.3f;

        // Underline wipe and diamond marker on hover.
        private const float UnderlineThickness = 2f;
        private const float UnderlineOffset = 0.95f;
        private const float UnderlineAlpha = 0.9f;
        private const float MarkerSize = 9f;
        private const float MarkerGap = 20f;
        private const float MarkerSlide = 16f;

        // Hover aura: soft glow behind the text plus a halo of offset text copies.
        private const float AuraPulseSpeed = 3.5f;
        private const float AuraOuterAlpha = 0.45f;
        private const float AuraCoreAlpha = 0.12f;
        private const float HaloAlpha = 0.35f;
        private const float HaloRadius = 2f;
        private static readonly Vector2 AuraOuterPad = new(170f, 80f);
        private static readonly Vector2 AuraCorePad = new(60f, 28f);

        // Small idle movement. Positions are rounded to whole pixels, so the amplitude is
        // large enough to step visibly instead of flickering.
        private const float IdleBobAmplitude = 1.5f;
        private const float IdleBobSpeed = 1.15f;
        private const float BobFadeRate = 6f;

        private static Texture2D? _auraTexture;

        private readonly MenuAnimation _animation;
        private readonly MenuInput _input;

        private float _themeSwitchHover;
        private float _themeSwitchPop;
        private float _themeSwitchPopVelocity;
        private float _bobAmount = 1f;
        private string? _versionText;

        // Soft white radial falloff, premultiplied so it works with AlphaBlend.
        private static Texture2D AuraTexture
        {
            get
            {
                if (_auraTexture != null)
                    return _auraTexture;

                const int size = 128;
                Color[] data = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float t = MathHelper.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                        data[y * size + x] = Color.White * (t * t);
                    }
                }

                _auraTexture = new Texture2D(Main.instance.GraphicsDevice, size, size);
                _auraTexture.SetData(data);
                return _auraTexture;
            }
        }

        // The aura texture is created lazily on the main thread, so it is released there too.
        public static void ReleaseTextures()
        {
            Texture2D? aura = _auraTexture;
            _auraTexture = null;

            if (aura != null)
                Main.QueueMainThreadAction(aura.Dispose);
        }

        public MenuRenderer(MenuAnimation animation, MenuInput input)
        {
            _animation = animation;
            _input = input;
        }

        public void Reset()
        {
            _themeSwitchHover = 0f;
            _themeSwitchPop = 0f;
            _themeSwitchPopVelocity = 0f;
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
                _animation.Spring(ref button.Pop, ref button.PopVelocity, highlighted ? 1f : 0f, PopStiffness, PopDamping);
            }

            bool themeHighlighted = focus == MenuButtons.ThemeSwitchIndex || selected == MenuButtons.ThemeSwitchIndex;
            _themeSwitchHover = _animation.Smooth(_themeSwitchHover, themeHighlighted ? 1f : 0f, HoverSmoothing);
            _animation.Spring(ref _themeSwitchPop, ref _themeSwitchPopVelocity, themeHighlighted ? 1f : 0f, PopStiffness, PopDamping);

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

                // Screen dims as the menu leaves, sells the transition.
                float exitDim = _animation.GetExitProgress();
                if (exitDim > 0f)
                {
                    Rectangle cover = new(-2, -2, (int)SpriteBatchUtil.UiWidth + 4, (int)SpriteBatchUtil.UiHeight + 4);
                    spriteBatch.Draw(TextureAssets.MagicPixel.Value, cover, Color.Black * (ExitDimAlpha * exitDim));
                }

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

                // Pop overshoots on the way in, entranceEase stays clamped for visibility.
                float pop = _animation.GetEntrancePop(i);
                float exitShrink = i == _animation.SelectedIndex ? 1f : 1f - ExitShrink * exitEase;

                float scale = MenuLayout.ButtonScale * layoutScale
                    * MathHelper.Lerp(1f, HoverScale, button.Pop)
                    * (1f + _animation.GetSelectedPulse(i))
                    * MathHelper.Lerp(EntranceScaleStart, 1f, pop)
                    * exitShrink;
                Vector2 scaledSize = font.MeasureString(button.Label) * scale;

                float dir = leftSide ? -1f : 1f;
                float slideOffset = ((1f - pop) + exitEase) * SlideDistance * layoutScale * dir;

                Vector2 anchor = new(
                    hitbox.X + hitbox.Width * anchorX + slideOffset,
                    hitbox.Y + hitbox.Height * 0.5f);

                // The bob fades in as the button lands and fades out when leaving.
                float bobPhase = Main.GlobalTimeWrappedHourly * IdleBobSpeed + i * 0.9f;
                anchor.Y += MathF.Sin(bobPhase) * IdleBobAmplitude * entranceEase * _bobAmount;

                Vector2 position = new(
                    MathF.Round(anchor.X - scaledSize.X * anchorX),
                    MathF.Round(anchor.Y - scaledSize.Y * 0.5f));

                float landing = _animation.GetLandingFlash(i);

                Color baseColor = Color.Lerp(Color.White, Main.OurFavoriteColor, button.Hover);
                baseColor = Color.Lerp(baseColor, Main.OurFavoriteColor, landing * 0.75f);
                Color color = baseColor * visibility;

                // Soft glow burst behind the text as it lands.
                if (landing > 0.01f)
                    DrawAuraBlob(spriteBatch, position + scaledSize * 0.5f, scaledSize + AuraCorePad * layoutScale * 1.6f, Main.OurFavoriteColor * (LandingGlowAlpha * landing * visibility));

                // While exiting, only the selected button keeps its highlight.
                bool showHighlight = !_animation.Exiting || i == _animation.SelectedIndex;
                if (showHighlight && button.Hover > HoverThreshold)
                    DrawAura(spriteBatch, font, button.Label, position, scaledSize, button.Hover * visibility, scale);

                ChatManager.DrawColorCodedStringWithShadow(
                    spriteBatch,
                    font,
                    button.Label,
                    position,
                    color,
                    0f,
                    Vector2.Zero,
                    new Vector2(scale));

                if (showHighlight && button.Hover > HoverThreshold)
                    DrawHoverAccents(spriteBatch, position, scaledSize, leftSide, button.Hover, visibility);
            }
        }

        // Soft pulsing aura behind the text, plus a colored halo of offset text copies.
        private static void DrawAura(SpriteBatch spriteBatch, DynamicSpriteFont font, string label, Vector2 position, Vector2 textSize, float alpha, float scale)
        {
            if (alpha <= 0f)
                return;

            float layoutScale = SpriteBatchUtil.LayoutScale;
            float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * AuraPulseSpeed);
            Vector2 center = position + textSize * 0.5f;

            // Wide colored aura, then a tighter brighter core.
            DrawAuraBlob(spriteBatch, center, textSize + AuraOuterPad * layoutScale, Main.OurFavoriteColor * (AuraOuterAlpha * alpha * pulse));
            DrawAuraBlob(spriteBatch, center, textSize + AuraCorePad * layoutScale, Color.White * (AuraCoreAlpha * alpha * pulse));

            // Halo: the text itself drawn around its own edges.
            float radius = HaloRadius * layoutScale;
            Color halo = Main.OurFavoriteColor * (HaloAlpha * alpha * pulse);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathHelper.PiOver4;
                Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                ChatManager.DrawColorCodedString(spriteBatch, font, label, position + offset, halo, 0f, Vector2.Zero, new Vector2(scale));
            }
        }

        private static void DrawAuraBlob(SpriteBatch spriteBatch, Vector2 center, Vector2 size, Color color)
        {
            Rectangle rect = new(
                (int)(center.X - size.X * 0.5f),
                (int)(center.Y - size.Y * 0.5f),
                (int)size.X,
                (int)size.Y);

            spriteBatch.Draw(AuraTexture, rect, color);
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        // Underline wipes in from the aligned edge and a diamond slides in toward the text.
        private static void DrawHoverAccents(SpriteBatch spriteBatch, Vector2 position, Vector2 textSize, bool leftSide, float hover, float alpha)
        {
            float layoutScale = SpriteBatchUtil.LayoutScale;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Color accent = Main.OurFavoriteColor;
            float wipe = EaseOutCubic(MathHelper.Clamp(hover, 0f, 1f));

            int width = (int)(textSize.X * wipe);
            if (width > 0)
            {
                int thickness = Math.Max(2, (int)MathF.Round(UnderlineThickness * layoutScale));
                int x = (int)(leftSide ? position.X : position.X + textSize.X - width);
                int y = (int)(position.Y + textSize.Y * UnderlineOffset);
                spriteBatch.Draw(pixel, new Rectangle(x, y, width, thickness), accent * (UnderlineAlpha * alpha));
            }

            float size = MarkerSize * layoutScale * wipe * (1f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * AuraPulseSpeed));
            float gap = (MarkerGap + MarkerSlide * (1f - wipe)) * layoutScale;
            Vector2 center = new(
                MathF.Round(leftSide ? position.X - gap : position.X + textSize.X + gap),
                MathF.Round(position.Y + textSize.Y * 0.5f));

            // Single pixel source, since MagicPixel is not a 1x1 texture.
            Rectangle onePixel = new(0, 0, 1, 1);
            spriteBatch.Draw(pixel, center, onePixel, accent * (alpha * wipe), MathHelper.PiOver4, new Vector2(0.5f), size, SpriteEffects.None, 0f);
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

        private void DrawThemeSwitch(SpriteBatch spriteBatch, DynamicSpriteFont font, float footerEase)
        {
            string text = MenuThemeSwitch.Text;
            Rectangle hitbox = MenuLayout.GetThemeSwitchHitbox(font);
            Color baseColor = Color.Lerp(new Color(200, 200, 200), Main.OurFavoriteColor, _themeSwitchHover);

            // Scales around its center so the selection pulse stays in place.
            float scale = MenuLayout.ThemeSwitchScale * SpriteBatchUtil.LayoutScale
                * (1f + _animation.GetSelectedPulse(MenuButtons.ThemeSwitchIndex))
                * MathHelper.Lerp(1f, HoverScale, _themeSwitchPop);
            Vector2 scaledSize = font.MeasureString(text) * scale;
            Vector2 center = new(hitbox.X + hitbox.Width * 0.5f, hitbox.Y + hitbox.Height * 0.5f);
            Vector2 position = new(
                MathF.Round(center.X - scaledSize.X * 0.5f),
                MathF.Round(center.Y - scaledSize.Y * 0.5f));

            bool showHighlight = !_animation.Exiting || _animation.SelectedIndex == MenuButtons.ThemeSwitchIndex;
            if (showHighlight && _themeSwitchHover > HoverThreshold)
                DrawAura(spriteBatch, font, text, position, scaledSize, _themeSwitchHover * footerEase, scale);

            ChatManager.DrawColorCodedStringWithShadow(
                spriteBatch,
                font,
                text,
                position,
                baseColor * footerEase,
                0f,
                Vector2.Zero,
                new Vector2(scale));
        }
    }
}