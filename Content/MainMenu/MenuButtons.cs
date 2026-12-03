using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.Localization;
using Terraria.ModLoader;

namespace ShatteredIllusion.Content.MainMenu
{
    // Which device last drove the focus. Keyboard and gamepad hide the mouse cursor.
    internal enum MenuInputSource
    {
        None,
        Mouse,
        Keyboard,
        Gamepad
    }

    // Stores a menu button, its localized label and what it does.
    internal sealed class MenuButton
    {
        private readonly string _key;
        private readonly string _fallback;
        private LocalizedText? _text;

        public readonly Action OnClick;
        public float Hover;

        // Springy hover scale, overshoots past 1 on purpose.
        public float Pop;
        public float PopVelocity;

        // Read live, so the label follows the language setting.
        public string Label => _text?.Value ?? _fallback;

        public MenuButton(string key, string fallback, Action onClick)
        {
            _key = key;
            _fallback = fallback;
            OnClick = onClick;
        }

        // Registers the label under Mods.ShatteredIllusion.MainMenu.Buttons.<key>.
        // The fallback is the English default used until a translation exists.
        public void Localize(Mod mod)
        {
            _text = mod.GetLocalization($"MainMenu.Buttons.{_key}", () => _fallback);
        }
    }

    internal static class MenuButtons
    {
        // Focus targets are the buttons in order, followed by the theme switch.
        public const int NoFocus = -1;

        // Main menu buttons
        public static readonly MenuButton[] All =
        {
            new("SinglePlayer", "Single Player", () => Main.menuMode = 1),
            new("Multiplayer", "Multiplayer", () => Main.menuMode = 12),
            new("Achievements", "Achievements", OpenAchievements),
            new("Settings", "Settings", () => Main.menuMode = 11),
            new("Workshop", "Workshop", OpenWorkshop),
            new("Exit", "Exit", () => Main.instance.Exit()),
        }; //TODO: Add the credits button back once the credits menuMode is confirmed

        public static int ThemeSwitchIndex => All.Length;
        public static int FocusCount => All.Length + 1;

        public static void Localize(Mod mod)
        {
            foreach (MenuButton button in All)
                button.Localize(mod);
        }

        public static void ResetHover()
        {
            foreach (MenuButton button in All)
            {
                button.Hover = 0f;
                button.Pop = 0f;
                button.PopVelocity = 0f;
            }
        }

        private static void OpenAchievements()
        {
            try
            {
                Main.menuMode = 888;
                Main.MenuUI.SetState(Main.AchievementsMenu);
            }
            catch (Exception ex)
            {
                ShatteredIllusionMenuHooks.LogWarn("Failed to open achievements", ex);
            }
        }

        private static void OpenWorkshop()
        {
            try
            {
                Main.menuMode = 888;
                UIWorkshopHub workshopHub = new(null);
                workshopHub.EnterHub();
                Main.MenuUI.SetState(workshopHub);
            }
            catch (Exception ex)
            {
                ShatteredIllusionMenuHooks.LogWarn("Failed to open workshop", ex);
            }
        }
    }

    // The footer theme switcher: its label and the reflection that cycles tModLoader's menu.
    internal static class MenuThemeSwitch
    {
        private static MethodInfo? _offsetModMenu;
        private static FieldInfo? _currentMenuField;
        private static FieldInfo? _switchToMenuField;
        private static FieldInfo? _lastSelectedModMenuField;
        private static bool _menuLoaderAccessResolved;

        private static string? _cachedText;
        private static string? _cachedCulture;
        private static string? _cachedMenuName;

        // Text shown for the theme switcher. Only rebuilt when the language or active menu changes,
        // since this gets read several times a frame.
        public static string Text
        {
            get
            {
                string culture = Language.ActiveCulture.Name;
                string menuName = MenuLoader.CurrentMenu?.DisplayName ?? "tModLoader";

                if (_cachedText == null || culture != _cachedCulture || menuName != _cachedMenuName)
                {
                    _cachedCulture = culture;
                    _cachedMenuName = menuName;
                    _cachedText = Language.GetTextValue("tModLoader.ModMenuSwap") + ": " + menuName;
                }

                return _cachedText;
            }
        }

        public static void Reset()
        {
            _offsetModMenu = null;
            _currentMenuField = null;
            _switchToMenuField = null;
            _lastSelectedModMenuField = null;
            _menuLoaderAccessResolved = false;

            _cachedText = null;
            _cachedCulture = null;
            _cachedMenuName = null;
        }

        //The Larp menu cycle of doom
        public static void Cycle(int offset)
        {
            EnsureMenuLoaderAccess();
            if (_offsetModMenu == null || _currentMenuField == null || _switchToMenuField == null)
            {
                ShatteredIllusionMenuHooks.LogWarn("Could not cycle menu themes: MenuLoader internals were not found.");
                return;
            }

            _offsetModMenu.Invoke(null, new object[] { offset });

            if (_switchToMenuField.GetValue(null) is not ModMenu switchTo)
                return;

            if (_currentMenuField.GetValue(null) is not ModMenu current || current == switchTo)
                return;

            current.OnDeselected();
            _currentMenuField.SetValue(null, switchTo);
            switchTo.OnSelected();
            _switchToMenuField.SetValue(null, null);

            _lastSelectedModMenuField?.SetValue(null, switchTo.FullName);
            Main.SaveSettings();
        }

        //MAN I HATE WARNINGS SO MUCH LIKE WHY CANT THE CODE BE ASS LIKE WHY
        [SuppressMessage("Security", "S3011:Method should not allow accessing private members via reflection", Justification = "No public tModLoader API exists for cycling MenuLoader's active mod menu; reflection into its internals is required.")]
        private static void EnsureMenuLoaderAccess()
        {
            if (_menuLoaderAccessResolved)
                return;

            _menuLoaderAccessResolved = true;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            Type menuLoader = typeof(MenuLoader);
            _offsetModMenu = menuLoader.GetMethod("OffsetModMenu", flags);
            _currentMenuField = menuLoader.GetField("currentMenu", flags);
            _switchToMenuField = menuLoader.GetField("switchToMenu", flags);
            _lastSelectedModMenuField = menuLoader.GetField("LastSelectedModMenu", flags);
        }
    }
}
