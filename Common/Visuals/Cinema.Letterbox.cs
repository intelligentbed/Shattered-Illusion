using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.GameContent;

namespace ShatteredIllusion.Common.Visuals
{
    public enum LetterboxStyle
    {
        Classic,
        InkSweep,
        SoftFade,
        FracturedEdge
    }

    public static partial class Cinema
    {
        private const int FadeTexH = 128;
        private const int FractureSegments = 6;
        private const float FractureSpan = 1536f;

        private static float LetterboxInFrames => 54f;
        private static float LetterboxOutFrames => 34f;

        private static float InkThick => 0.92f;
        private static float InkTaper => 0.3f;
        private static float InkLean => 0.22f;
        private static int InkRow => 2;

        private static float FadeBody => 0.72f;
        private static float FadeFeather => 0.55f;
        private static float FadeDrift => 0.35f;
        private static int FadeStep => 4;

        private static float FractureBody => 0.675f;
        private static float FractureEdge => 0.65f;
        private static float FractureView => 1024f;
        private static float FractureScroll => 38f;
        private static float FractureGlitch => 0.12f;
        private static int FractureStep => 2;

        private static readonly float[] FractureVerts =
        {
            0, 0.52f,    60, 0.52f,
            60, 0.34f,   200, 0.34f,
            290, 0.78f,  360, 0.78f,
            360, 0.56f,  420, 0.56f,
            560, 0.22f,  600, 0.22f,
            600, 0.46f,  700, 0.46f,
            730, 0.62f,  790, 0.62f,
            900, 0.30f,  900, 0.80f,
            970, 0.80f,  1010, 0.58f,
            1090, 0.58f, 1090, 0.40f,
            1150, 0.40f, 1300, 0.84f,
            1360, 0.84f, 1360, 0.50f,
            1440, 0.50f, 1440, 0.66f,
            1536, 0.66f,
        };

        private static readonly float[] panelBar = new float[FractureSegments];
        private static readonly float[] panelShift = new float[FractureSegments];

        private static Texture2D fadeTex;

        private static float LetterboxAdvance(float goal)
        {
            if (letterboxStyle == LetterboxStyle.Classic)
                return MathHelper.Lerp(letterbox, goal, 0.09f);

            float step = goal > letterbox ? 1f / LetterboxInFrames : 1f / LetterboxOutFrames;
            return letterbox < goal ? Math.Min(letterbox + step, goal) : Math.Max(letterbox - step, goal);
        }

        private static void DrawStyledLetterbox(SpriteBatch sb, float w, float h)
        {
            int W = (int)Math.Ceiling(w) + 2;
            int H = (int)Math.Ceiling(h);
            float full = LetterboxBarHeight(w, h);

            switch (letterboxStyle)
            {
                case LetterboxStyle.InkSweep:
                    DrawInkSweep(sb, W, H, full);
                    break;
                case LetterboxStyle.SoftFade:
                    DrawSoftFade(sb, W, H, full);
                    break;
                case LetterboxStyle.FracturedEdge:
                    DrawFracturedEdge(sb, W, H, full);
                    break;
            }
        }

        private static void DrawInkSweep(SpriteBatch sb, int W, int H, float full)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;

            float t = Main.GlobalTimeWrappedHourly;
            float p = MathHelper.SmoothStep(0f, 1f, letterbox);
            float lean = W * InkLean;
            float front = MathHelper.Lerp(-lean * 0.2f, W * 1.12f + lean, p);
            float thick = full * InkThick;
            int rowH = InkRow;

            for (int side = 0; side < 2; side++)
            {
                bool bottom = side == 1;
                float taper = InkTaper * (bottom ? 0.8f : 1f);
                float sway = 1f + 0.025f * MathF.Sin(t * 0.55f + side * 2.3f);

                for (int y = 0; y < thick * 1.3f; y += rowH)
                {
                    float r = y / thick;
                    int seed = y / rowH * 7 + side * 4099;

                    float jag = (Noise(y / 2.5f + side * 31, 5) - 0.5f) * 0.1f
                        + (Hash(seed) - 0.5f) * 0.03f
                        + (Noise(y / 6f + t * 0.5f, 9 + side) - 0.5f) * 0.03f;

                    float ext = W * MathHelper.Lerp(1.06f, taper, MathF.Pow(Math.Min(r, 1.3f), 2.2f)) * sway + W * jag * (0.25f + r * 1.6f);

                    if (r < 0.45f)
                        ext = W + 2f;

                    if (r > 0.8f && Hash(seed + 1) < (r - 0.8f) * 1.3f)
                        continue;

                    float end = Math.Min(ext, front - lean * r - Hash(seed + 2) * W * 0.04f);

                    if (end < 2f)
                        continue;

                    int ys = bottom ? H - y - rowH : y;
                    int h = rowH + (y == 0 ? 2 : 0);
                    float soft = r > 0.7f ? 10f : 0f;

                    if (r > 0.5f && Hash(seed + 3) < 0.4f * r)
                    {
                        float gapStart = Hash(seed + 4) * end * 0.7f;
                        float gapEnd = gapStart + (0.05f + 0.3f * Hash(seed + 5)) * W;

                        InkSpan(sb, px, 0f, gapStart, ys, h, 0f);
                        InkSpan(sb, px, gapEnd, end, ys, h, soft);
                    }
                    else
                    {
                        InkSpan(sb, px, 0f, end, ys, h, soft);
                    }
                }
            }
        }

        private static void InkSpan(SpriteBatch sb, Texture2D px, float from, float to, int y, int h, float soft)
        {
            if (to - from < 1f)
                return;

            float cut = Math.Max(from, to - soft);

            if (cut > from)
                sb.Draw(px, new Rectangle((int)from, y, (int)(cut - from), h), Color.Black);

            if (to > cut)
                sb.Draw(px, new Rectangle((int)cut, y, (int)(to - cut), h), Color.Black * 0.5f);
        }

        private static void DrawSoftFade(SpriteBatch sb, int W, int H, float full)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;
            Texture2D tex = fadeTex ??= BuildFadeTexture();

            float t = Main.GlobalTimeWrappedHourly;
            float a = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, letterbox / 0.7f));
            float barH = full * MathHelper.SmoothStep(0f, 1f, letterbox);

            for (int side = 0; side < 2; side++)
            {
                bool bottom = side == 1;
                float breathe = 1f + 0.04f * MathF.Sin(t * 0.8f + side * 2f);

                for (int x = 0; x < W; x += FadeStep)
                {
                    float m = Noise(x / 280f + t * 0.16f, 71 + side * 9) * 0.65f + Noise(x / 95f - t * 0.28f, 83 + side * 9) * 0.35f;
                    float f = Noise(x / 150f + t * 0.22f, 97 + side * 9);

                    int body = (int)(barH * FadeBody * (1f + 0.12f * (m - 0.5f) * 2f) * breathe);
                    int feather = (int)(barH * FadeFeather * (1f + FadeDrift * (f - 0.5f) * 2f));

                    if (!bottom)
                    {
                        sb.Draw(px, new Rectangle(x, 0, FadeStep, body), Color.Black * a);
                        sb.Draw(tex, new Rectangle(x, body, FadeStep, feather), Color.White * a);
                    }
                    else
                    {
                        sb.Draw(px, new Rectangle(x, H - body, FadeStep, body + 2), Color.Black * a);
                        sb.Draw(tex, new Rectangle(x, H - body - feather, FadeStep, feather), null, Color.White * a, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
                    }
                }
            }
        }

        private static void DrawFracturedEdge(SpriteBatch sb, int W, int H, float full)
        {
            Texture2D px = TextureAssets.MagicPixel.Value;

            float t = Main.GlobalTimeWrappedHourly;
            float mid = (FractureSegments - 1) * 0.5f;
            float slot = t * 1.6f;
            int tick = (int)slot;
            float env = 1f - (slot - tick);
            env = env * env * env;

            for (int side = 0; side < 2; side++)
            {
                bool bottom = side == 1;

                for (int i = 0; i < FractureSegments; i++)
                {
                    float delay = Math.Abs(i - mid) / mid;
                    float k = MathHelper.Clamp((letterbox - delay * 0.35f) / 0.65f, 0f, 1f);

                    panelBar[i] = full * EaseOutBack(k) * (1f + 0.035f * MathF.Sin(t * (0.7f + 0.13f * i) + i * 1.7f + side * 3f));
                    panelShift[i] = 0f;
                }

                for (int k = 0; k < 2; k++)
                {
                    int s = tick * 31 + k * 7 + side * 1009;
                    int hit = (int)(Hash(s) * FractureSegments) % FractureSegments;
                    panelShift[hit] += (Hash(s + 1) - 0.5f) * 2f * full * FractureGlitch * env;
                }

                float scroll = t * FractureScroll * (bottom ? -1f : 1f);
                float offset = bottom ? FractureSpan - FractureView : 0f;

                for (int x = 0; x < W; x += FractureStep)
                {
                    int i = Math.Min(FractureSegments - 1, x * FractureSegments / W);
                    float bar = panelBar[i];

                    if (bar <= 0.5f)
                        continue;

                    float u = (x / (float)W * FractureView + offset + scroll) % FractureSpan;

                    if (u < 0f)
                        u += FractureSpan;

                    Strip(sb, px, x, FractureStep, bar * (FractureBody + FractureEdge * FractureProfile(u)) + panelShift[i], H, bottom, 1);
                }
            }
        }

        private static float EaseOutBack(float k)
        {
            const float c = 1.70158f;
            float m = k - 1f;
            return 1f + (c + 1f) * m * m * m + c * m * m;
        }

        private static float FractureProfile(float x)
        {
            for (int i = 0; i + 3 < FractureVerts.Length; i += 2)
            {
                float x0 = FractureVerts[i];
                float x1 = FractureVerts[i + 2];

                if (x >= x0 && x < x1)
                    return MathHelper.Lerp(FractureVerts[i + 1], FractureVerts[i + 3], (x - x0) / (x1 - x0));
            }

            return FractureVerts[^1];
        }

        private static void Strip(SpriteBatch sb, Texture2D px, int x, int step, float h, int H, bool bottom, int soft)
        {
            if (h <= 0f)
                return;

            float half = soft * 0.5f;
            int solid = Math.Max(0, (int)(h - half));

            if (solid > 0)
            {
                if (bottom)
                    sb.Draw(px, new Rectangle(x, H - solid, step, solid + 2), Color.Black);
                else
                    sb.Draw(px, new Rectangle(x, 0, step, solid), Color.Black);
            }

            int last = (int)(h + half);

            for (int j = solid; j <= last; j++)
            {
                float a = MathHelper.Clamp((h + half - j - 0.5f) / soft, 0f, 1f);

                if (a <= 0.02f)
                    continue;

                sb.Draw(px, new Rectangle(x, bottom ? H - 1 - j : j, step, 1), Color.Black * a);
            }
        }

        private static float Hash(int n)
        {
            unchecked
            {
                uint v = (uint)n * 747796405u + 2891336453u;
                v = ((v >> (int)((v >> 28) + 4u)) ^ v) * 277803737u;
                v = (v >> 22) ^ v;
                return (v & 0xFFFFFF) / 16777216f;
            }
        }

        private static float Noise(float x, int seed)
        {
            int i = (int)MathF.Floor(x);
            float f = x - i;
            f = f * f * (3f - 2f * f);

            return MathHelper.Lerp(Hash(i * 31 + seed * 7919), Hash((i + 1) * 31 + seed * 7919), f);
        }

        private static Texture2D BuildFadeTexture()
        {
            var data = new Color[FadeTexH];

            for (int y = 0; y < FadeTexH; y++)
            {
                float t = y / (float)(FadeTexH - 1);
                float s = t * t * t * (t * (t * 6f - 15f) + 10f);
                data[y] = new Color((byte)0, (byte)0, (byte)0, (byte)((1f - s) * 255f + 0.5f));
            }

            var tex = new Texture2D(Main.graphics.GraphicsDevice, 1, FadeTexH);
            tex.SetData(data);
            return tex;
        }

        internal static void DisposeLetterboxTextures()
        {
            Main.QueueMainThreadAction(() =>
            {
                fadeTex?.Dispose();
                fadeTex = null;
            });
        }
    }
}
