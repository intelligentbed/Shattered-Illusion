using Microsoft.Xna.Framework.Graphics;
using ParticleLibrary.Core;
using ParticleLibrary.Core.V3;
using ParticleLibrary.Core.V3.Particles;
using Terraria;
using Terraria.ModLoader;

namespace ShatteredIllusion.Content.Particles
{
    /// <summary>
    /// Owns every particle buffer used by boss AI in the mod. Register new
    /// buffers here rather than creating one ModSystem per boss - buffers are
    /// cheap to keep around and this keeps all the wiring in one place.
    /// </summary>
    public class BossParticleSystem : ModSystem
    {
        /// <summary>Elongated glow streaks - dash charge-ups, converging trails.</summary>
        public static ParticleBuffer<SandStreakParticle> SandStreaks { get; private set; }

        /// <summary>Small outward sparks - parries, impacts, transition bursts.</summary>
        public static ParticleBuffer<EmberBurstParticle> EmberBursts { get; private set; }

        /// <summary>Expanding rings - phase transitions, burrow eruptions.</summary>
        public static ParticleBuffer<ShockwaveRingParticle> Shockwaves { get; private set; }

        /// <summary>Flickering vertical warning bars - falling/telegraphed attack lines.</summary>
        public static ParticleBuffer<TelegraphSegmentParticle> TelegraphSegments { get; private set; }

        /// <summary>Stationary pulsing rings - "this exact spot is about to get hit" markers.</summary>
        public static ParticleBuffer<GroundWarningRingParticle> GroundWarnings { get; private set; }

        /// <summary>Steady rings with no pulse - respawn every tick for a smooth landing-zone marker.</summary>
        public static ParticleBuffer<GroundMarkerParticle> GroundMarkers { get; private set; }

        /// <summary>Single growing focal point for long charge-up windups (e.g. King Slime's split).</summary>
        public static ParticleBuffer<ChargeCoreParticle> ChargeCores { get; private set; }

        /// <summary>Quick soft glow pops - impact flashes, charge-up finishers. Drawn above NPCs.</summary>
        public static ParticleBuffer<FlashParticle> Flashes { get; private set; }

        // Per-tick effects (ground markers, telegraph segments) are recreated every tick with this duration.
        // A particle is updated and drawn once per remaining frame, so 1 means exactly one visible copy per tick.
        // Anything longer stacks copies and brightens additive effects.
        public const int RefreshDuration = 1;

        // Never build particle buffers on the server - there's nothing to draw.
        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public override void OnModLoad()
        {
            // Buffer size = how many of that particle type can exist AT ONCE before new ones are dropped.
            // ParticleLibrary's ParticleLimit setting (needs a reload) divides every size below by 8 (Low), 4 (Medium)
            // or 2 (High), so the numbers are picked for the smaller settings too.
            // A particle keeps its slot for one update after it expires, so a refreshed effect holds two slots per copy.
            // All of these textures are smooth gradients, so they use linear filtering. Point sampling made scaled glows
            // blocky and shrunk rings shimmer.

            SandStreaks = Register<SandStreakParticle>(600, Layer.BeforeNPCs);
            EmberBursts = Register<EmberBurstParticle>(400, Layer.BeforeNPCs);
            Shockwaves = Register<ShockwaveRingParticle>(96, Layer.BeforeNPCs);
            TelegraphSegments = Register<TelegraphSegmentParticle>(600, Layer.BeforeNPCs);
            GroundWarnings = Register<GroundWarningRingParticle>(32, Layer.BeforeNPCs);
            GroundMarkers = Register<GroundMarkerParticle>(128, Layer.BeforeNPCs);
            ChargeCores = Register<ChargeCoreParticle>(32, Layer.BeforeNPCs);
            Flashes = Register<FlashParticle>(64, Layer.BeforeProjectiles);
        }

        private static ParticleBuffer<T> Register<T>(int capacity, Layer layer) where T : Behavior<ParticleInfo>, new()
        {
            ParticleBuffer<T> buffer = new ParticleBuffer<T>(capacity)
                .SetBlendState(BlendState.Additive)
                .SetSamplerState(SamplerState.LinearClamp);

            ParticleManagerV3.RegisterUpdatable(buffer);
            ParticleManagerV3.RegisterRenderable(layer, buffer);
            return buffer;
        }
    }
}