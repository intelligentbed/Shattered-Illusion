using System;
using ShatteredIllusion.Content.NPCs.BossAI.GreatAntlionCharger;
using Terraria;
using Terraria.ID;
using ShatteredIllusion.Common.Systems;

namespace ShatteredIllusion.Common.GUI.JournalUI
{

    internal static class JournalContent
    {
        public static void Define(JournalBuilder j)
        {
            JournalUnlock kingSlime = j.Unlock("KingSlime", p => NPC.downedSlimeKing);
            JournalUnlock alan = j.Unlock("alan", p => DownedSystem.downedGreatAntlionCharger);
            JournalUnlock secretWord = j.Unlock("SecretWord");

            Func<int, Func<bool>, Func<Player, bool>> town = (npc, saved) => p => NPC.AnyNPCs(npc) || (saved != null && saved());

            j.Chapter("HowToRead")
                .Page("Hello")
                .Page("Controls");

            j.Chapter("Entry1")
                .Page("Main")
                .Page("Parry");

            j.Chapter("Entry2")
                .Page("Main")
                .Page("KingSlime", kingSlime)
                .Page("Antlion", alan)
                .Page("EyeOfCthulhu", p => NPC.downedBoss1)
                .Page("EvilBoss", p => NPC.downedBoss2)
                .Page("QueenBee", p => NPC.downedQueenBee)
                .Page("Skeletron", p => NPC.downedBoss3)
                .Page("Deerclops", p => NPC.downedDeerclops)
                .Page("WallOfFlesh", p => Main.hardMode);

            j.Chapter("Entry3")
                .Page("Main")
                .Page("Guide", town(NPCID.Guide, null))
                .Page("Merchant", town(NPCID.Merchant, null))
                .Page("Nurse", town(NPCID.Nurse, null))
                .Page("Demolitionist", town(NPCID.Demolitionist, null))
                .Page("ArmsDealer", town(NPCID.ArmsDealer, null))
                .Page("Dryad", town(NPCID.Dryad, null))
                .Page("Angler", town(NPCID.Angler, () => NPC.savedAngler))
                .Page("Stylist", town(NPCID.Stylist, () => NPC.savedStylist))
                .Page("Golfer", town(NPCID.Golfer, () => NPC.savedGolfer))
                .Page("Zoologist", town(NPCID.BestiaryGirl, null))
                .Page("DyeTrader", town(NPCID.DyeTrader, null))
                .Page("Painter", town(NPCID.Painter, null))
                .Page("Mechanic", town(NPCID.Mechanic, () => NPC.savedMech))
                .Page("GoblinTinkerer", town(NPCID.GoblinTinkerer, () => NPC.savedGoblin))
                .Page("Tavernkeep", town(NPCID.DD2Bartender, () => NPC.savedBartender))
                .Page("WitchDoctor", town(NPCID.WitchDoctor, null))
                .Page("Clothier", town(NPCID.Clothier, null))
                .Page("PartyGirl", town(NPCID.PartyGirl, null));

            j.Chapter("Credits").StartOnLeft()
                .Page("Lead")
                .Page("Artists")
                .Page("Audio")
                .Page("Writers");

            /* DEMO chapter showing every kind of lock. Delete it (and its hjson block) once you've seen it work.
            j.Chapter("SealedPages").StartOnLeft()
                .Page("Open")
                .Page("Boss", kingSlime)                       // opens when King Slime has been defeated
                .Page("Manual", secretWord)                    // opens only through code
                .Page("Night", p => !Main.dayTime);            // opens the first time the player is in the world at night
            */
            j.Chapter("Credits")
                .Page("Lead")
                .Page("Artist");
        }
    }
}
