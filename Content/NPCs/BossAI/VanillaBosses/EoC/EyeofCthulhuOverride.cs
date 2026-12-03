using Microsoft.Xna.Framework;
using ShatteredIllusion.Common.Utilities;
using ShatteredIllusion.Common.Visuals;
using ShatteredIllusion.Core.OverrideSystem;
using Terraria;
using Terraria.ID;

namespace ShatteredIllusion.Content.NPCs.BossAI.VanillaBosses.EoC
{
    public class EyeofCthulhuOverride : NPCBehaviorOverride
    {
        public override int NPCOverrideType => NPCID.EyeofCthulhu;

        public enum AttackPhase
        {
            Hover,
            Dash
        }

        private static readonly AttackPhase[] AttackSequence =
        {
            AttackPhase.Hover,
            AttackPhase.Dash,
        };

        private const int AttackTimer = 0;
        private const int SequenceIndex = 1;
        private const int AttackStep = 2;

        private const int DespawnTimer = 0;

        public static float DespawnDistance { get; set; } = 3000f;
        public static int DespawnDelay { get; set; } = 60;

        public static float HoverHeight { get; set; } = 280f;
        public static float HoverSpeed { get; set; } = 14f;
        public static float HoverInertia { get; set; } = 0.06f;
        public static int HoverTime { get; set; } = 90;

        public static int DashWindup { get; set; } = 40;
        public static int DashTime { get; set; } = 30;
        public static float DashSpeed { get; set; } = 26f;

        public override bool PreAI(NPC npc)
        {
            npc.TargetClosest(true);

            if (!npc.HasValidTarget || npc.Distance(Main.player[npc.target].Center) > DespawnDistance)
            {
                HandleDespawn(npc);
                return false;
            }

            Player target = Main.player[npc.target];

            npc.localAI[DespawnTimer] = 0f;
            npc.ai[AttackTimer]++;

            switch (AttackSequence[(int)npc.ai[SequenceIndex]])
            {
                case AttackPhase.Hover:
                    DoHover(npc, target);
                    break;
                case AttackPhase.Dash:
                    DoDash(npc, target);
                    break;
            }

            return false;
        }

        private void HandleDespawn(NPC npc)
        {
            npc.velocity.Y -= 0.4f;
            npc.localAI[DespawnTimer]++;

            if (npc.localAI[DespawnTimer] >= DespawnDelay)
            {
                npc.active = false;
                npc.netUpdate = true;
            }
        }

        private void NextAttack(NPC npc)
        {
            if (AttackSequence.Length == 0)
                return;

            npc.ai[SequenceIndex]++;

            if (npc.ai[SequenceIndex] >= AttackSequence.Length)
                npc.ai[SequenceIndex] = 0;

            npc.ai[AttackTimer] = 0f;
            npc.ai[AttackStep] = 0f;
            npc.netUpdate = true;
        }

        private void FaceTarget(NPC npc, Player target)
        {
            npc.rotation = npc.Center.DirTo(target.Center).ToRotation() - MathHelper.PiOver2;
        }

        private void DoHover(NPC npc, Player target)
        {
            Vector2 goal = target.Center + new Vector2(0f, -HoverHeight);
            Vector2 desired = npc.Center.DirTo(goal) * HoverSpeed;

            npc.velocity = Vector2.Lerp(npc.velocity, desired, HoverInertia);
            FaceTarget(npc, target);

            if (npc.ai[AttackTimer] > HoverTime)
                NextAttack(npc);
        }

        private void DoDash(NPC npc, Player target)
        {
            if (npc.ai[AttackTimer] <= DashWindup)
            {
                if (npc.ai[AttackTimer] == 1f)
                    VisualFX.PlayOn(Fx.ChargeUp, npc);

                npc.velocity *= 0.92f;
                FaceTarget(npc, target);
                return;
            }

            if (npc.ai[AttackStep] == 0f)
            {
                npc.ai[AttackStep] = 1f;

                if (Net.IsAuthority)
                {
                    npc.velocity = npc.Center.DirTo(target.Center) * DashSpeed;
                    npc.netUpdate = true;
                }
            }

            npc.rotation = npc.velocity.ToRotation() - MathHelper.PiOver2;

            if (npc.ai[AttackTimer] > DashWindup + DashTime)
                NextAttack(npc);
        }
    }
}