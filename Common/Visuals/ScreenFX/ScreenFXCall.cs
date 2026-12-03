using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace ShatteredIllusion.Common.Visuals
{
    // Reached through ShatteredIllusion.Call, so other mods can use the screen filters without a reference:
    //     ModLoader.GetMod("ShatteredIllusion").Call("Ripple", pos, 600f)
    //   "Ripple", Vector2 pos, float radius, [int frames, float strength]
    //   "Preset", string name, Vector2 pos, [float scale]
    //   "Pulse", string channel, float value, [int frames]
    //   "Hold", string channel, float value, string tag
    //   "Release", string tag        "Clear"
    // Returns true on success, false for bad arguments or an unknown name, null for an unknown verb.
    // Screen effects are client only, so a dedicated server ignores every call.
    public static class ScreenFXCall
    {
        private const int MaxFrames = 600;
        private const float MaxRadius = 4000f;

        public static object Handle(params object[] args)
        {
            if (args == null || args.Length == 0 || args[0] is not string verb)
                return null;

            if (Main.dedServ)
                return false;

            try
            {
                switch (verb.ToLowerInvariant())
                {
                    case "ripple":
                        if (!TryVector(args, 1, out Vector2 ripplePos) || !TryFloat(args, 2, out float radius))
                            return false;

                        ScreenFX.Ripple(
                            ripplePos,
                            MathHelper.Clamp(radius, 0f, MaxRadius),
                            Math.Clamp(OptionalInt(args, 3, 30), 1, MaxFrames),
                            OptionalFloat(args, 4, 1f));
                        return true;

                    case "preset":
                        if (args.Length < 3 || args[1] is not string presetName
                            || !ScreenPresets.All.TryGetValue(presetName, out FxDef def)
                            || !TryVector(args, 2, out Vector2 presetPos))
                            return false;

                        VisualFX.Play(def, presetPos, default, OptionalFloat(args, 3, 1f));
                        return true;

                    case "pulse":
                        if (!TryChannel(args, 1, out Channel pulse) || !TryFloat(args, 2, out float pulseValue))
                            return false;

                        ScreenFX.Pulse(pulse, pulseValue, Math.Clamp(OptionalInt(args, 3, 30), 1, MaxFrames));
                        return true;

                    case "hold":
                        if (!TryChannel(args, 1, out Channel held) || !TryFloat(args, 2, out float heldValue)
                            || args.Length < 4 || args[3] is not string holdTag || string.IsNullOrEmpty(holdTag))
                            return false;

                        ScreenFX.Hold(held, heldValue, tag: holdTag);
                        return true;

                    case "release":
                        if (args.Length < 2 || args[1] is not string releaseTag || string.IsNullOrEmpty(releaseTag))
                            return false;

                        ScreenFX.Release(releaseTag);
                        return true;

                    case "clear":
                        ScreenFX.Clear();
                        return true;
                }
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
            {
                return false;
            }

            return null;
        }

        private static bool TryVector(object[] args, int index, out Vector2 value)
        {
            value = default;

            if (args.Length <= index || args[index] is not Vector2 v || float.IsNaN(v.X) || float.IsNaN(v.Y))
                return false;

            value = v;
            return true;
        }

        private static bool TryFloat(object[] args, int index, out float value)
        {
            value = 0f;

            if (args.Length <= index || args[index] is null)
                return false;

            value = Convert.ToSingle(args[index]);
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool TryChannel(object[] args, int index, out Channel channel)
        {
            channel = default;
            return args.Length > index && args[index] is string name && Enum.TryParse(name, true, out channel)
                && Enum.IsDefined(typeof(Channel), channel);
        }

        private static float OptionalFloat(object[] args, int index, float fallback)
        {
            return args.Length > index && args[index] is not null ? Convert.ToSingle(args[index]) : fallback;
        }

        private static int OptionalInt(object[] args, int index, int fallback)
        {
            return args.Length > index && args[index] is not null ? Convert.ToInt32(args[index]) : fallback;
        }
    }
}
