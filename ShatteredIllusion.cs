using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using ShatteredIllusion.Common.Players.ParrySystem;
using ShatteredIllusion.Common.Cutscenes;
using ShatteredIllusion.Core.Packets;
using ShatteredIllusion.Common.Systems;
using ShatteredIllusion.Common.Visuals;

namespace ShatteredIllusion
{
    public class ShatteredIllusion : Mod
    {
        public override void Unload()
        {
            Core.OverrideSystem.NPCBehaviorOverrideLoader.Unload();
        }

        public override void PostSetupContent()
        {
            Core.OverrideSystem.NPCBehaviorOverrideLoader.Load();

            if (ModLoader.TryGetMod("BossChecklist", out Mod bossChecklist))
            {
                int attractorType = ModContent.ItemType<Content.Items.SummonItems.AntlionAttractor>();

                bossChecklist.Call(
                    "LogBoss",
                    this,
                    "GreatAntlionCharger",
                    1.5f,
                    (Func<bool>)(() => DownedSystem.downedGreatAntlionCharger),
                    ModContent.NPCType<Content.NPCs.BossAI.GreatAntlionCharger.GreatAntlionCharger>(),
                    new Dictionary<string, object>
                    {
                        ["spawnItems"] = attractorType,
                        ["spawnInfo"] = Language.GetOrRegister(
                            "Mods.ShatteredIllusion.Bosses.GreatAntlionCharger.SpawnInfo",
                            () => $"Use an [i:{attractorType}] while in the Underground Railway in the deepest part of the Underground Desert."
                        )
                    }
                );
            }
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            if (reader.BaseStream.Position >= reader.BaseStream.Length)
                return;

            var messageType = (MessageType)reader.ReadByte();

            try
            {
                DispatchPacket(messageType, reader, whoAmI);
            }
            catch (EndOfStreamException)
            {
                Logger.Warn($"Dropped truncated {messageType} packet from {whoAmI}.");
            }
        }

        private void DispatchPacket(MessageType messageType, BinaryReader reader, int whoAmI)
        {
            switch (messageType)
            {
                case MessageType.SyncDownedGreatAntlionCharger:

                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        DownedSystem.ReceiveDownedState(reader.ReadBoolean());
                    break;

                case MessageType.TutorialProcUpdate:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        ParryTutorialSystem.ReceiveProcUpdate(reader.ReadInt32());
                    break;

                case MessageType.RequestParry:
                    if (Main.netMode == NetmodeID.Server)
                        ParryPlayer.HandleParryRequest(whoAmI);
                    break;

                case MessageType.ParrySucceeded:
                    if (Main.netMode == NetmodeID.Server)
                        ParryPlayer.HandleParrySuccessRequest(whoAmI, reader);
                    break;

                case MessageType.RequestActivateSteeled:
                    if (Main.netMode == NetmodeID.Server)
                        ParryPlayer.HandleActivateSteeledRequest(whoAmI);
                    break;

                case MessageType.SyncParryState:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        ParryPlayer.ReceiveSyncedState(reader);
                    break;

                case MessageType.ParryVisualEffect:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        ParryPlayer.ReceiveVisualEffect(reader);
                    break;

                case MessageType.StartBossCutscene:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                    {
                        int npcIndex = reader.ReadInt32();
                        int npcType = reader.ReadInt32();

                        BossCutsceneSystem.ReceiveStart(npcIndex, npcType);
                    }
                    break;

                case MessageType.SyncAntlionDiveState:
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        Content.NPCs.BossAI.GreatAntlionCharger.GreatAntlionCharger.ReceiveDiveState(reader);
                    break;

                default:
                    Logger.Warn($"Ignoring unknown packet type {(byte)messageType} from player {whoAmI}.");
                    break;
            }
        }

        public override object Call(params object[] args)
        {
            return ScreenFXCall.Handle(args);
        }
    }
}