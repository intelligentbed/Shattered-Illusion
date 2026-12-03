using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using PadButton = Microsoft.Xna.Framework.Input.Buttons;

namespace ShatteredIllusion.Content.MainMenu
{
    public class ShatteredIllusionMenuHooks : ModSystem
    {
        private MenuAnimation _animation = null!;
        private MenuInput _input = null!;
        private MenuRenderer _renderer = null!;

        private bool _wasActive;

        public override void Load()
        {
            MenuButtons.Localize(Mod);

            CreateState();

            On_Main.DrawMenu += Main_DrawMenu;
        }

        public override void Unload()
        {
            On_Main.DrawMenu -= Main_DrawMenu;

            _wasActive = false;

            MenuButtons.ResetHover();
            MenuLayout.Reset();
            MenuThemeSwitch.Reset();

            CreateState();
        }

        private void CreateState()
        {
            _animation = new MenuAnimation();
            _input = new MenuInput(_animation);
            _renderer = new MenuRenderer(_animation, _input);
        }

        private void Main_DrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
        {
            _animation.Advance(gameTime);

            if (_animation.TryFinishExit(out Action? action))
                action?.Invoke();

            bool active = IsMenuActive();

            if (active && !_wasActive)
                ResetInteractionState();

            _wasActive = active;

            if (!active)
            {
                _animation.Cancel();
                _input.ClearFocus();
                _input.Snapshot();

                orig(self, gameTime);
                return;
            }

            _input.Validate();
            _input.Process();
            _renderer.Update();
            _renderer.Draw(Main.spriteBatch, Mod);
        }

        private static bool IsMenuActive()
        {
            return Main.menuMode == 0 &&
                   MenuLoader.CurrentMenu is ShatteredIllusionMainMenu;
        }

        // Clears animation, focus and selection state when the menu becomes active.
        private void ResetInteractionState()
        {
            ShatteredIllusionMainMenu.NotifyMenuShown();
            _animation.StartMenu(ShatteredIllusionMainMenu.EntranceDelay);
            _input.Reset();
            _renderer.Reset();
        }

        internal static void LogWarn(string message)
        {
            ModContent.GetInstance<ShatteredIllusionMenuHooks>()?.Mod.Logger.Warn(message);
        }

        internal static void LogWarn(string message, Exception ex)
        {
            ModContent.GetInstance<ShatteredIllusionMenuHooks>()?.Mod.Logger.Warn($"{message}: {ex}");
        }
    }

    // Owns the menu clock and the entrance/exit timing of the buttons.
    internal sealed class MenuAnimation
    {
        // Button entrance animation.
        private const float StaggerDelay = 0.05f;
        private const float StaggerDuration = 0.3f;

        // Button exit animation. The selected button holds for a moment, then everything
        // slides out, starting with the buttons next to the selected one.
        private const float SelectedHold = 0.1f;
        private const float SelectedPulseScale = 0.12f;
        private const float ExitStagger = 0.02f;
        private const float ExitButtonDuration = 0.18f;

        public const float EntranceCompleteThreshold = 0.99f;
        private const float MaxDeltaTime = 0.1f;

        // Spring substep and how long the glow burst lasts when a button lands.
        private const float SpringStep = 1f / 120f;
        private const float LandingFlashDuration = 0.5f;

        private double _enteredAt = -1000d;
        private double _exitStartedAt;
        private float _exitDuration;
        private Action? _pendingAction;

        public double Time { get; private set; }
        public float DeltaTime { get; private set; }

        // Selection is the item that was activated and is animating out.
        public bool Exiting { get; private set; }
        public int SelectedIndex { get; private set; } = MenuButtons.NoFocus;

        // Keyboard and gamepad navigation starts once the first button has landed.
        // Later buttons are skipped until they appear.
        public bool InputReady => GetEntranceEase(0) > EntranceCompleteThreshold;

        public void Advance(GameTime gameTime)
        {
            DeltaTime = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, MaxDeltaTime);
            Time += gameTime.ElapsedGameTime.TotalSeconds;
        }

        // Returns true once the exit has fully played, handing back the action that was waiting on it.
        public bool TryFinishExit(out Action? action)
        {
            action = null;

            if (!Exiting || Time - _exitStartedAt < _exitDuration)
                return false;

            Exiting = false;
            SelectedIndex = MenuButtons.NoFocus;

            action = _pendingAction;
            _pendingAction = null;
            return true;
        }

        // Restarts the entrance and clears any exit in progress.
        // The delay gives the logo a head start on the first launch.
        public void StartMenu(float entranceDelay = 0f)
        {
            _enteredAt = Time + entranceDelay;
            Cancel();
        }

        public void Cancel()
        {
            Exiting = false;
            _pendingAction = null;
            SelectedIndex = MenuButtons.NoFocus;
        }

        public void ValidateSelection()
        {
            if (SelectedIndex < MenuButtons.NoFocus || SelectedIndex >= MenuButtons.FocusCount)
                SelectedIndex = MenuButtons.NoFocus;

            // A selection only exists while the exit animation is playing.
            if (!Exiting)
                SelectedIndex = MenuButtons.NoFocus;
        }

        // Starts the button exit animation and marks the activated item as selected.
        public void BeginExit(int selectedIndex, Action action)
        {
            if (Exiting)
                return;

            Exiting = true;
            _exitStartedAt = Time;
            SelectedIndex = selectedIndex;
            _pendingAction = action;

            // The action runs once the last button has finished leaving.
            float longest = 0f;
            for (int i = 0; i < MenuButtons.All.Length; i++)
                longest = MathF.Max(longest, GetExitDelay(i) + ExitButtonDuration);

            _exitDuration = longest;
        }

        // Focus cannot sit on an item that has not finished appearing.
        public bool IsFocusable(int index)
        {
            if (index == MenuButtons.ThemeSwitchIndex)
                return GetFooterEase() > EntranceCompleteThreshold;

            return index >= 0
                && index < MenuButtons.All.Length
                && GetEntranceEase(index) > EntranceCompleteThreshold;
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        // Exponential smoothing that behaves the same at any frame rate.
        public float Smooth(float current, float target, float rate)
        {
            return MathHelper.Lerp(current, target, 1f - MathF.Exp(-rate * DeltaTime));
        }

        // Damped spring, substepped so a long frame cannot blow it up.
        public void Spring(ref float value, ref float velocity, float target, float stiffness, float damping)
        {
            float remaining = DeltaTime;
            while (remaining > 0f)
            {
                float step = MathF.Min(remaining, SpringStep);
                velocity += ((target - value) * stiffness - velocity * damping) * step;
                value += velocity * step;
                remaining -= step;
            }
        }

        // Ease that overshoots the target a bit then settles.
        private static float EaseOutBack(float t)
        {
            const float c1 = 1.7f;
            float u = t - 1f;
            return 1f + (c1 + 1f) * u * u * u + c1 * u * u;
        }

        // Returns the entrance animation progress for a button.
        public float GetEntranceEase(int index)
        {
            float elapsed = (float)(Time - _enteredAt - index * StaggerDelay);
            return EaseOutCubic(MathHelper.Clamp(elapsed / StaggerDuration, 0f, 1f));
        }

        // Overshooting entrance, only for position and scale. Visibility and focus still use GetEntranceEase.
        public float GetEntrancePop(int index)
        {
            float elapsed = (float)(Time - _enteredAt - index * StaggerDelay);
            return EaseOutBack(MathHelper.Clamp(elapsed / StaggerDuration, 0f, 1f));
        }

        // A glow pulse that peaks right after a button lands.
        public float GetLandingFlash(int index)
        {
            float elapsed = (float)(Time - _enteredAt - index * StaggerDelay) - StaggerDuration * 0.4f;
            float t = elapsed / LandingFlashDuration;
            return t <= 0f || t >= 1f ? 0f : MathF.Sin(t * MathHelper.Pi);
        }

        // Returns how long a button waits before it starts leaving.
        private float GetExitDelay(int index)
        {
            if (index == SelectedIndex)
                return SelectedHold;

            int order = Math.Max(1, Math.Abs(index - SelectedIndex));
            return (order - 1) * ExitStagger;
        }

        // Returns the exit animation progress for a button.
        public float GetExitEase(int index)
        {
            if (!Exiting)
                return 0f;

            float elapsed = (float)(Time - _exitStartedAt) - GetExitDelay(index);
            float t = MathHelper.Clamp(elapsed / ExitButtonDuration, 0f, 1f);
            return t * t;
        }

        // Returns a short size pulse for the activated item while it holds in place.
        public float GetSelectedPulse(int index)
        {
            if (!Exiting || index != SelectedIndex)
                return 0f;

            float t = MathHelper.Clamp((float)(Time - _exitStartedAt) / SelectedHold, 0f, 1f);
            return MathF.Sin(t * MathHelper.Pi) * SelectedPulseScale;
        }

        // 0 to 1 over the whole exit, for things that cover the screen.
        public float GetExitProgress()
        {
            if (!Exiting)
                return 0f;

            float t = MathHelper.Clamp((float)((Time - _exitStartedAt) / _exitDuration), 0f, 1f);
            return t * t;
        }

        // Returns the footer fade progress.
        public float GetFooterEase()
        {
            if (Exiting)
            {
                float t = MathHelper.Clamp(
                    (float)((Time - _exitStartedAt) / _exitDuration),
                    0f,
                    1f);

                return 1f - t * t;
            }

            float elapsed = (float)(Time - _enteredAt);
            return EaseOutCubic(MathHelper.Clamp(elapsed / StaggerDuration, 0f, 1f));
        }
    }

    // Reads mouse, keyboard and gamepad input and owns which item is focused.
    internal sealed class MenuInput
    {
        // Keyboard and gamepad navigation
        private const float StickThreshold = 0.55f;
        private const double RepeatInitialDelay = 0.4;
        private const double RepeatInterval = 0.11;
        private const float MouseMoveThresholdSquared = 0.25f;

        private readonly MenuAnimation _animation;

        // tracks mouse state
        private bool _mouseWasDown;
        private bool _mouseWasRightDown;
        private Vector2 _lastMouse;

        // Tracks keyboard and gamepad state between frames.
        private KeyboardState _prevKeys;
        private GamePadState _prevPad;
        private int _repeatDirection;
        private double _nextRepeatAt;

        // Focus is the highlighted item.
        public int FocusIndex { get; private set; } = MenuButtons.NoFocus;
        public MenuInputSource Source { get; private set; } = MenuInputSource.None;

        public MenuInput(MenuAnimation animation)
        {
            _animation = animation;
        }

        public void ClearFocus()
        {
            FocusIndex = MenuButtons.NoFocus;
        }

        public void Reset()
        {
            FocusIndex = MenuButtons.NoFocus;
            Source = MenuInputSource.None;

            Snapshot();
        }

        // Records the current input so a press held from another screen is not read as a new press.
        public void Snapshot()
        {
            _mouseWasDown = Main.mouseLeft;
            _mouseWasRightDown = Main.mouseRight;
            _lastMouse = SpriteBatchUtil.UiMouse;

            bool hasFocus = Main.hasFocus;
            _prevKeys = hasFocus ? Keyboard.GetState() : default;
            _prevPad = hasFocus ? GamePad.GetState(PlayerIndex.One) : default;

            _repeatDirection = 0;
        }

        // Keeps focus and selection inside valid ranges and in sync with the animation state.
        public void Validate()
        {
            if (FocusIndex < MenuButtons.NoFocus || FocusIndex >= MenuButtons.FocusCount)
                FocusIndex = MenuButtons.NoFocus;

            _animation.ValidateSelection();

            if (!_animation.Exiting && FocusIndex != MenuButtons.NoFocus && !_animation.IsFocusable(FocusIndex))
                FocusIndex = MenuButtons.NoFocus;
        }

        // Reads mouse, keyboard and gamepad input and updates focus and activation.
        public void Process()
        {
            bool hasFocus = Main.hasFocus;
            KeyboardState keys = hasFocus ? Keyboard.GetState() : default;
            GamePadState pad = hasFocus ? GamePad.GetState(PlayerIndex.One) : default;

            try
            {
                if (_animation.Exiting)
                    return;

                Vector2 mouse = SpriteBatchUtil.UiMouse;
                bool mouseMoved = Vector2.DistanceSquared(mouse, _lastMouse) > MouseMoveThresholdSquared;
                _lastMouse = mouse;

                bool leftPressed = Main.mouseLeft && !_mouseWasDown;
                bool rightPressed = Main.mouseRight && !_mouseWasRightDown;

                UpdateMouseFocus(mouse, mouseMoved);

                if ((leftPressed || rightPressed) && HandleMouseClick(mouse, leftPressed))
                    return;

                if (!_animation.InputReady)
                    return;

                HandleDirectionalInput(keys, pad);
            }
            finally
            {
                _mouseWasDown = Main.mouseLeft;
                _mouseWasRightDown = Main.mouseRight;
                _prevKeys = keys;
                _prevPad = pad;
            }
        }

        // Returns the focus index under a UI-space point, or NoFocus.
        private int HitTest(Vector2 mouse)
        {
            ShatteredIllusionConfig config = ModContent.GetInstance<ShatteredIllusionConfig>();
            DynamicSpriteFont font = MenuLayout.Font;
            Point point = mouse.ToPoint();

            for (int i = 0; i < MenuButtons.All.Length; i++)
            {
                if (_animation.IsFocusable(i) && MenuLayout.GetButtonHitbox(i, config, font).Contains(point))
                    return i;
            }

            if (_animation.IsFocusable(MenuButtons.ThemeSwitchIndex) && MenuLayout.GetThemeSwitchHitbox(font).Contains(point))
                return MenuButtons.ThemeSwitchIndex;

            return MenuButtons.NoFocus;
        }

        // The mouse only takes focus when it moves, so it does not steal focus from the keyboard.
        private void UpdateMouseFocus(Vector2 mouse, bool mouseMoved)
        {
            if (!mouseMoved && Source is not (MenuInputSource.None or MenuInputSource.Mouse))
                return;

            int hit = HitTest(mouse);

            if (hit != MenuButtons.NoFocus)
                SetFocus(hit, MenuInputSource.Mouse);
            else if (Source == MenuInputSource.Mouse)
                FocusIndex = MenuButtons.NoFocus;
        }

        // Returns true when the click activated something.
        private bool HandleMouseClick(Vector2 mouse, bool leftPressed)
        {
            int hit = HitTest(mouse);
            if (hit == MenuButtons.NoFocus)
                return false;

            SetFocus(hit, MenuInputSource.Mouse);

            if (hit == MenuButtons.ThemeSwitchIndex)
            {
                Activate(hit, leftPressed ? 1 : -1);
                return true;
            }

            if (!leftPressed)
                return false;

            Activate(hit, 1);
            return true;
        }

        private void HandleDirectionalInput(KeyboardState keys, GamePadState pad)
        {
            // Vertical movement, with repeat while held.
            bool keyUp = keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W);
            bool keyDown = keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S);
            bool padUp = pad.IsButtonDown(PadButton.DPadUp) || pad.ThumbSticks.Left.Y > StickThreshold;
            bool padDown = pad.IsButtonDown(PadButton.DPadDown) || pad.ThumbSticks.Left.Y < -StickThreshold;

            int delta = ReadRepeatedDirection(keyUp || padUp, keyDown || padDown);
            MenuInputSource source = (padUp || padDown) && !(keyUp || keyDown)
                ? MenuInputSource.Gamepad
                : MenuInputSource.Keyboard;

            if (delta == 0 && KeyPressed(keys, Keys.Tab))
            {
                bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
                delta = shift ? -1 : 1;
                source = MenuInputSource.Keyboard;
            }

            if (delta != 0)
            {
                MoveFocus(delta, source);
                return;
            }

            // Left and right cycle the theme when the theme switch is focused.
            int keyHorizontal = Axis(
                KeyPressed(keys, Keys.Left) || KeyPressed(keys, Keys.A),
                KeyPressed(keys, Keys.Right) || KeyPressed(keys, Keys.D));
            int padHorizontal = Axis(
                PadPressed(pad, PadButton.DPadLeft),
                PadPressed(pad, PadButton.DPadRight));

            int horizontal = keyHorizontal != 0 ? keyHorizontal : padHorizontal;
            if (horizontal != 0 && FocusIndex == MenuButtons.ThemeSwitchIndex)
            {
                Source = keyHorizontal != 0 ? MenuInputSource.Keyboard : MenuInputSource.Gamepad;
                Activate(MenuButtons.ThemeSwitchIndex, horizontal);
                return;
            }

            // Shoulder buttons cycle the theme from anywhere.
            int shoulder = Axis(
                PadPressed(pad, PadButton.LeftShoulder),
                PadPressed(pad, PadButton.RightShoulder));
            if (shoulder != 0)
            {
                Source = MenuInputSource.Gamepad;
                Activate(MenuButtons.ThemeSwitchIndex, shoulder);
                return;
            }

            // Alt+Enter is the fullscreen shortcut, so it must not activate a button.
            bool alt = keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt);
            bool keyActivate = (KeyPressed(keys, Keys.Enter) && !alt) || KeyPressed(keys, Keys.Space);
            bool padActivate = PadPressed(pad, PadButton.A);

            if ((keyActivate || padActivate) && FocusIndex != MenuButtons.NoFocus)
            {
                Source = keyActivate ? MenuInputSource.Keyboard : MenuInputSource.Gamepad;
                Activate(FocusIndex, 1);
            }
        }

        // Returns -1 or 1 on the first frame a direction is held, then again on a repeat timer.
        private int ReadRepeatedDirection(bool up, bool down)
        {
            int direction = up == down ? 0 : (up ? -1 : 1);

            if (direction == 0)
            {
                _repeatDirection = 0;
                return 0;
            }

            if (direction != _repeatDirection)
            {
                _repeatDirection = direction;
                _nextRepeatAt = _animation.Time + RepeatInitialDelay;
                return direction;
            }

            if (_animation.Time >= _nextRepeatAt)
            {
                _nextRepeatAt = _animation.Time + RepeatInterval;
                return direction;
            }

            return 0;
        }

        private static int Axis(bool negative, bool positive)
        {
            if (negative == positive)
                return 0;

            return negative ? -1 : 1;
        }

        private bool KeyPressed(KeyboardState keys, Keys key) =>
            keys.IsKeyDown(key) && _prevKeys.IsKeyUp(key);

        private bool PadPressed(GamePadState pad, PadButton button) =>
            pad.IsButtonDown(button) && _prevPad.IsButtonUp(button);

        // Moves focus up or down, wrapping at the ends and skipping items that have not appeared yet.
        private void MoveFocus(int delta, MenuInputSource source)
        {
            int candidate = FocusIndex;

            for (int step = 0; step < MenuButtons.FocusCount; step++)
            {
                candidate = candidate == MenuButtons.NoFocus
                    ? (delta > 0 ? 0 : MenuButtons.FocusCount - 1)
                    : (candidate + delta + MenuButtons.FocusCount) % MenuButtons.FocusCount;

                if (_animation.IsFocusable(candidate))
                {
                    SetFocus(candidate, source);
                    return;
                }
            }
        }

        private void SetFocus(int index, MenuInputSource source)
        {
            Source = source;

            if (index == FocusIndex)
                return;

            FocusIndex = index;

            if (index != MenuButtons.NoFocus)
                SoundEngine.PlaySound(SoundID.MenuTick);
        }

        // Activates a focus target. Direction only matters for the theme switch.
        private void Activate(int index, int direction)
        {
            if (_animation.Exiting)
                return;

            if (index == MenuButtons.ThemeSwitchIndex)
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                _animation.BeginExit(index, () => MenuThemeSwitch.Cycle(direction));
                return;
            }

            if (index < 0 || index >= MenuButtons.All.Length)
                return;

            SoundEngine.PlaySound(SoundID.MenuOpen);
            _animation.BeginExit(index, MenuButtons.All[index].OnClick);
        }
    }
}
