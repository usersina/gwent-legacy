using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Gwent.Rules;

namespace Gwent.Rules.Tests
{
    public class RoundRulesTests
    {
        private const int Fiend = 47;           // M close 6
        private const int EarthElemental = 30;  // M siege 6
        private const int Draug = 27;           // M hero close 10

        [Test]
        public void NilfgaardWinsTies_UnlessBothAreNilfgaard()
        {
            Assert.AreEqual(RoundWinner.Player, RoundRules.DecideRound(11, 10, Faction.Monsters, Faction.Monsters));
            Assert.AreEqual(RoundWinner.Player, RoundRules.DecideRound(10, 10, Faction.Nilfgaard, Faction.Monsters));
            Assert.AreEqual(RoundWinner.Enemy, RoundRules.DecideRound(10, 10, Faction.Scoiatael, Faction.Nilfgaard));
            Assert.AreEqual(RoundWinner.Draw, RoundRules.DecideRound(10, 10, Faction.Nilfgaard, Faction.Nilfgaard));
            Assert.AreEqual(RoundWinner.Draw, RoundRules.DecideRound(0, 0, Faction.NorthernRealms, Faction.Monsters));
        }

        // The Witcher 3 passes a side automatically when its hand is empty and its leader could do nothing right now
        [Test]
        public void AnEmptyHandWithALeaderThatWouldDoNothingIsDone()
        {
            PlayerState p = TestBoard.Player(Faction.NorthernRealms, LeaderIds.FoltestLordCommander);
            Board board = new Board { Player = p, Enemy = TestBoard.Player(Faction.Monsters), Db = TestBoard.Db };
            Assert.IsTrue(RoundRules.OutOfPlays(board, true), "no weather to clear: done");
            board.Weather.Add(CardIds.BitingFrost);
            Assert.IsFalse(RoundRules.OutOfPlays(board, true), "weather to clear: the leader is a play");
            p.canLeader = false;
            Assert.IsTrue(RoundRules.OutOfPlays(board, true), "leader used: done");
            p.HandList.Add(Fiend);
            Assert.IsFalse(RoundRules.OutOfPlays(board, true), "a card in hand: not done");
        }

        [Test]
        public void DrawCostsBothALife()
        {
            PlayerState p = TestBoard.Player();
            PlayerState e = TestBoard.Player(Faction.Monsters);
            RoundRules.ApplyRoundResult(p, e, RoundWinner.Draw);
            Assert.AreEqual(1, p.Lives);
            Assert.AreEqual(1, e.Lives);
            Assert.AreEqual(1, p.RoundsScore.Count);
        }

        [Test]
        public void MonstersMirrorMatchKeepsEachUnitOnItsOwnRow()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                PlayerState p = TestBoard.Player(Faction.Monsters, LeaderIds.EredinTheTreacherous);
                PlayerState e = TestBoard.Player(Faction.Monsters, LeaderIds.EredinCommanderOfTheRedRiders);
                p.CloseList.Add(Fiend);
                e.SiegeList.Add(EarthElemental);
                Random rnd = new Random(seed);

                RoundRules.CleanupBoard(p, rnd, TestBoard.Db);
                RoundRules.CleanupBoard(e, rnd, TestBoard.Db);

                CollectionAssert.AreEqual(new[] { Fiend }, p.CloseList);
                CollectionAssert.AreEqual(new[] { EarthElemental }, e.SiegeList);
                Assert.IsEmpty(e.CloseList);
                Assert.IsEmpty(p.DiscardList);
                Assert.IsEmpty(e.DiscardList);
            }
        }

        [Test]
        public void CowLeavingTheBoardSummonsTheBovineDefenseForce()
        {
            PlayerState p = TestBoard.Player();
            p.RangeList.Add(CardIds.Cow);
            RoundRules.CleanupBoard(p, new Random(0), TestBoard.Db);
            CollectionAssert.AreEqual(new[] { CardIds.BovineDefenseForce }, p.CloseList);
            CollectionAssert.AreEqual(new[] { CardIds.Cow }, p.DiscardList);
        }

        [Test]
        public void EachCowSummonsItsOwnDefenseForce()
        {
            PlayerState p = TestBoard.Player();
            p.RangeList.Add(CardIds.Cow);
            p.RangeList.Add(CardIds.Cow);
            RoundRules.CleanupBoard(p, new Random(0), TestBoard.Db);
            CollectionAssert.AreEqual(new[] { CardIds.BovineDefenseForce, CardIds.BovineDefenseForce }, p.CloseList);
        }

        [Test]
        public void ACowThatMonstersKeepSummonsNothing()
        {
            PlayerState p = TestBoard.Player(Faction.Monsters, LeaderIds.EredinTheTreacherous);
            p.RangeList.Add(CardIds.Cow);
            RoundRules.CleanupBoard(p, new Random(0), TestBoard.Db);
            CollectionAssert.AreEqual(new[] { CardIds.Cow }, p.RangeList);
            Assert.IsEmpty(p.CloseList);
            Assert.IsEmpty(p.DiscardList);
        }

        [Test]
        public void TheDefenseForceVanishesInsteadOfGoingToTheDiscardPile()
        {
            PlayerState p = TestBoard.Player();
            p.CloseList.Add(CardIds.BovineDefenseForce);
            p.CloseList.Add(Fiend);
            RoundRules.CleanupBoard(p, new Random(0), TestBoard.Db);
            Assert.IsEmpty(p.CloseList);
            CollectionAssert.AreEqual(new[] { Fiend }, p.DiscardList);
        }

        [Test]
        public void MonstersNeverKeepAHeroOrADecoy()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                PlayerState p = TestBoard.Player(Faction.Monsters, LeaderIds.EredinTheTreacherous);
                p.CloseList.AddRange(new[] { Draug, CardIds.Decoy, Fiend });
                RoundRules.CleanupBoard(p, new Random(seed), TestBoard.Db);
                CollectionAssert.AreEqual(new[] { Fiend }, p.CloseList);
            }
        }

        [Test]
        public void MonstersCanKeepTheDefenseForce()
        {
            PlayerState p = TestBoard.Player(Faction.Monsters, LeaderIds.EredinTheTreacherous);
            p.CloseList.Add(CardIds.BovineDefenseForce);
            RoundRules.CleanupBoard(p, new Random(0), TestBoard.Db);
            CollectionAssert.AreEqual(new[] { CardIds.BovineDefenseForce }, p.CloseList);
            Assert.IsEmpty(p.DiscardList);
        }

        [Test]
        public void DrawingFromAShortDeckDrawsWhatIsLeft()
        {
            PlayerState p = TestBoard.Player();
            p.DeckList.Add(Fiend);
            Assert.AreEqual(1, RoundRules.Draw(p, 2));
            CollectionAssert.AreEqual(new[] { Fiend }, p.HandList);
            Assert.IsEmpty(p.DeckList);
            Assert.AreEqual(0, RoundRules.Draw(p, 2));
        }

        [Test]
        public void ARedrawTakesTheTopCardAndSendsTheCardToTheBottom()
        {
            PlayerState p = TestBoard.Player();
            p.HandList.AddRange(new[] { 1, 2, 3 });
            p.DeckList.AddRange(new[] { 7, 8 });
            Assert.AreEqual(7, RoundRules.Redraw(p, 2));
            CollectionAssert.AreEqual(new[] { 1, 7, 3 }, p.HandList, "the new card takes the old one's place");
            CollectionAssert.AreEqual(new[] { 8, 2 }, p.DeckList, "the old card goes to the bottom");

            p.DeckList.Clear();
            Assert.AreEqual(-1, RoundRules.Redraw(p, 1), "an empty deck keeps the hand");
            CollectionAssert.AreEqual(new[] { 1, 7, 3 }, p.HandList);
        }

        [Test]
        public void EachRoundsWinnerIsRecorded()
        {
            PlayerState p = TestBoard.Player(Faction.Nilfgaard);
            PlayerState e = TestBoard.Player(Faction.Monsters);
            RoundRules.ApplyRoundResult(p, e, RoundWinner.Player);
            RoundRules.ApplyRoundResult(p, e, RoundWinner.Draw);
            CollectionAssert.AreEqual(new[] { true, false }, p.RoundsWon);
            CollectionAssert.AreEqual(new[] { false, false }, e.RoundsWon);
        }
    }

    public class DeckRulesTests
    {
        // Resources/Decks/player_default.json
        private static Deck DefaultDeck()
        {
            return new Deck
            {
                Faction = Faction.NorthernRealms,
                Name = "NR Default",
                Leader = LeaderIds.FoltestTheSiegemaster,
                Cards = new List<int> { 203, 203, 202, 202, 205, 200, 14, 143, 135, 92, 132, 45, 96, 11, 11, 123, 123, 4, 4, 99, 17, 17, 28, 115, 7, 7, 7, 119 }
            };
        }

        [Test]
        public void NamesThatOnlyDifferByCaseOrSpacingCollide()
        {
            Assert.IsTrue(DeckRules.NamesCollide("My Deck", "my deck"));
            Assert.IsTrue(DeckRules.NamesCollide("My  Deck ", "MY DECK"));
            Assert.IsTrue(DeckRules.NamesCollide("my deck!", "My_Deck"));
            Assert.IsFalse(DeckRules.NamesCollide("Deck A", "Deck B"));
        }

        [Test]
        public void FileNamesAreSanitized()
        {
            Assert.AreEqual("hello_world", DeckRules.ToFileName("  Hello   World! "));
            Assert.AreEqual("etcpasswd", DeckRules.ToFileName("../../etc/passwd"));
            Assert.AreEqual("a_b", DeckRules.ToFileName("a/ b"));
            Assert.IsNull(DeckRules.ToFileName("   "));
            Assert.IsNull(DeckRules.ToFileName("???"));
            Assert.IsNull(DeckRules.ToFileName(DeckRules.EmptyDeckName));
            Assert.AreEqual("mdico", DeckRules.ToFileName("Médico"), "as it was before other alphabets had files");
        }

        [Test]
        public void NamesInOtherAlphabetsHaveAFileEach()
        {
            string[] names = { "狂猎", "北方", "狂猎 1", "北方 1", "Моя колода", "Твоя колода", "Моя 1", "1", "Wild 狂猎" };
            HashSet<string> files = new HashSet<string>();
            foreach (string name in names)
            {
                string file = DeckRules.ToFileName(name);
                Assert.IsNotNull(file, name);
                StringAssert.IsMatch("^[a-z0-9_-]+$", file, name);
                Assert.IsTrue(files.Add(file), name + " shares its file with another");
            }
            // The decks saved are found again by it: it must never change
            Assert.AreEqual("uacc0f251", DeckRules.ToFileName("狂猎"));
            Assert.AreEqual("wild_u80c15f2e", DeckRules.ToFileName("Wild 狂猎"));
            Assert.IsTrue(DeckRules.NamesCollide("狂猎！", "狂猎"));
            Assert.IsTrue(DeckRules.NamesCollide("Моя  Колода", "моя колода"));
            Assert.IsFalse(DeckRules.NamesCollide("狂猎", "北方"));
            Assert.IsNull(DeckRules.ToFileName("！？"));
        }

        [Test]
        public void DisplayNamesAreTrimmedAndCapped()
        {
            Assert.AreEqual("My Deck", DeckRules.NormalizeDisplayName("  My \t Deck  "));
            Assert.AreEqual(DeckRules.MaxNameLength, DeckRules.NormalizeDisplayName(new string('x', 80)).Length);
        }

        [Test]
        public void CopiesOfALongNamedPresetKeepTheirNumbers()
        {
            // A preset's copies: its own name gives way, never "(copy n)", so each copy has a name (and a file) of its own
            const string preset = "Riders of the Wild Hunt";
            Assert.AreEqual("Riders of the Wild Hunt (copy)", DeckRules.CopyName(preset, 1));
            HashSet<string> files = new HashSet<string>();
            for (int n = 1; n <= 99; n++)
            {
                string name = DeckRules.CopyName(preset, n);
                Assert.LessOrEqual(name.Length, DeckRules.MaxNameLength, name);
                Assert.AreEqual(name, DeckRules.NormalizeDisplayName(name), "kept as it is when saved");
                StringAssert.EndsWith(n == 1 ? "(copy)" : "(copy " + n + ")", name);
                Assert.IsTrue(files.Add(DeckRules.ToFileName(name)), name + " shares its file with an earlier copy");
            }
        }

        [Test]
        public void DefaultDeckIsValid()
        {
            CollectionAssert.IsEmpty(DeckRules.Validate(DefaultDeck(), TestBoard.Db));
        }

        [Test]
        public void InvalidDecksAreRejected()
        {
            Deck small = DefaultDeck();
            small.Cards.RemoveRange(0, 20);
            Assert.IsFalse(DeckRules.IsValid(small, TestBoard.Db), "too few units");

            Deck wrong_leader = DefaultDeck();
            wrong_leader.Leader = LeaderIds.EredinTheTreacherous;
            Assert.IsFalse(DeckRules.IsValid(wrong_leader, TestBoard.Db), "leader from another faction");

            Deck many_specials = DefaultDeck();
            many_specials.Cards.AddRange(new[] { 200, 200, 201, 201, 204 });
            Assert.IsFalse(DeckRules.IsValid(many_specials, TestBoard.Db), "11 specials");

            Deck two_heroes = DefaultDeck();
            two_heroes.Cards.Add(14);
            Assert.IsFalse(DeckRules.IsValid(two_heroes, TestBoard.Db), "same hero twice");

            Deck unknown = DefaultDeck();
            unknown.Cards.Add(9999);
            Assert.IsFalse(DeckRules.IsValid(unknown, TestBoard.Db), "unknown card");
        }

        [Test]
        public void DecksHoldOnlyTheCopiesTheWitcher3Has()
        {
            Card dandelion = TestBoard.Db.Get(CardIds.Dandelion);
            Card infantry = TestBoard.Db.Get(98);  // Poor Fucking Infantry: 4 in The Witcher 3
            Card defender = TestBoard.Db.Get(87);  // Mahakaman Defender: 5
            Assert.AreEqual(1, DeckRules.MaxCopies(dandelion));
            Assert.AreEqual(4, DeckRules.MaxCopies(infantry));
            Assert.AreEqual(5, DeckRules.MaxCopies(defender));
            Assert.AreEqual(1, DeckRules.MaxCopies(TestBoard.Db.Get(143)), "a hero");
            Assert.AreEqual(0, DeckRules.MaxCopies(TestBoard.Db.Get(CardIds.BovineDefenseForce)), "summoned by the Cow only");

            Deck four_infantry = DefaultDeck();
            four_infantry.Cards.AddRange(new[] { 98, 98, 98, 98 });
            CollectionAssert.IsEmpty(DeckRules.Validate(four_infantry, TestBoard.Db));
            four_infantry.Cards.Add(98);
            Assert.That(DeckRules.Validate(four_infantry, TestBoard.Db), Has.Member("There are only 4 copies of Poor Fucking Infantry"));

            Deck two_dandelions = DefaultDeck();
            two_dandelions.Cards.AddRange(new[] { CardIds.Dandelion, CardIds.Dandelion });
            Assert.That(DeckRules.Validate(two_dandelions, TestBoard.Db), Has.Member("There is only one Dandelion"));

            Deck cow_force = DefaultDeck();
            cow_force.Cards.Add(CardIds.BovineDefenseForce);
            Assert.IsFalse(DeckRules.IsValid(cow_force, TestBoard.Db), "the Bovine Defense Force");
        }

        [Test]
        public void SanitizeKeepsOnlyTheCopiesThatExist()
        {
            // A deck saved before the copy limits still loads, without the extra copies
            Deck deck = DefaultDeck();
            deck.Cards.AddRange(new[] { CardIds.Dandelion, CardIds.Dandelion, CardIds.Dandelion, CardIds.BovineDefenseForce, 135 });
            DeckRules.Sanitize(deck, TestBoard.Db);
            Assert.AreEqual(1, deck.Cards.Count(id => id == CardIds.Dandelion));
            Assert.AreEqual(1, deck.Cards.Count(id => id == 135), "Villentretenmerth");
            Assert.That(deck.Cards, Has.No.Member(CardIds.BovineDefenseForce));
            CollectionAssert.IsEmpty(DeckRules.Validate(deck, TestBoard.Db));
        }

        [Test]
        public void SanitizeDropsUnknownCardsAndFixesTheLeader()
        {
            Deck deck = DefaultDeck();
            deck.Cards.Add(9999);
            deck.Leader = LeaderIds.EredinTheTreacherous;
            DeckRules.Sanitize(deck, TestBoard.Db);
            Assert.That(deck.Cards, Has.No.Member(9999));
            Assert.AreEqual(LeaderIds.FoltestKingOfTemeria, deck.Leader);
        }

        [Test]
        public void HandsAndRowsAreInTheWitcher3Order()
        {
            // Special cards first (by id), then units by printed strength, then by id
            int[] cards = { 47, CardIds.Scorch, 1, 30, CardIds.Decoy, 7, 27 };
            CollectionAssert.AreEqual(new[] { CardIds.Decoy, CardIds.Scorch, 1, 7, 30, 47, 27 }, CardOrder.Sorted(cards, TestBoard.Db));
        }

        [Test]
        public void ListsSortByStrengthWithSpecialsLastEitherWay()
        {
            Assert.AreEqual(new[] { 27, 30, 47, 1, 7, CardIds.Decoy, CardIds.Scorch }, SortedIds(CardSortOrder.StrongestFirst));
            Assert.AreEqual(new[] { 1, 7, 30, 47, 27, CardIds.Decoy, CardIds.Scorch }, SortedIds(CardSortOrder.WeakestFirst));
        }

        [Test]
        public void ListsSortByTheNamesShown()
        {
            Dictionary<int, string> names = new Dictionary<int, string>
            {
                { 47, "Ébano" }, { CardIds.Scorch, "zafiro" }, { 1, "Fuego" }, { 30, "ébano" }, { CardIds.Decoy, "Dado" }, { 7, "Ámbar" }, { 27, "ancla" },
            };
            CollectionAssert.AreEqual(new[] { 7, 27, CardIds.Decoy, 30, 47, 1, CardIds.Scorch }, SortedIds(CardSortOrder.Name, card => names[card._id]));
        }

        private static Deck CodedDeck()
        {
            return new Deck
            {
                Faction = Faction.Monsters, Name = "Nekkers & co, пять", Leader = LeaderIds.ByFaction[Faction.Monsters][2],
                Cards = new List<int> { 47, 1, 30, 27, CardIds.Scorch, CardIds.Decoy, CardIds.Decoy, CardIds.Decoy, 208 },
            };
        }

        [Test]
        public void ADeckCodeGivesTheSameDeckBack()
        {
            Deck deck = CodedDeck();
            string code = DeckCode.Write(deck);
            StringAssert.IsMatch("^GL1-[A-Za-z0-9_-]+$", code);
            DeckCode.Problem problem;
            Deck read = DeckCode.Read("My deck: " + code + " , have fun!\n", out problem);
            Assert.AreEqual(DeckCode.Problem.None, problem);
            Assert.AreEqual(deck.Faction, read.Faction);
            Assert.AreEqual(deck.Leader, read.Leader);
            Assert.AreEqual(deck.Name, read.Name);
            CollectionAssert.AreEquivalent(deck.Cards, read.Cards);
            Assert.AreEqual(code, DeckCode.Write(read), "whatever the order of its cards, a deck has one code");
            deck.Cards = Enumerable.Repeat(5, 20).ToList();
            CollectionAssert.AreEqual(deck.Cards, DeckCode.Read(DeckCode.Write(deck), out problem).Cards, "more copies than an entry holds");
            deck.Cards.Clear();
            Assert.AreEqual(0, DeckCode.Read(DeckCode.Write(deck), out problem).Cards.Count, "an empty deck");
        }

        [Test]
        public void ADamagedDeckCodeIsRefused()
        {
            string code = DeckCode.Write(CodedDeck());
            DeckCode.Problem problem;
            for (int i = DeckCode.Prefix.Length; i < code.Length; i++)
            {
                Assert.IsNull(DeckCode.Read(code.Substring(0, i), out problem), "cut at " + i);
                char other = code[i] == 'A' ? 'Q' : 'A';
                Assert.IsNull(DeckCode.Read(code.Substring(0, i) + other + code.Substring(i + 1), out problem) , "letter " + i + " changed");
            }
            foreach (string text in new[] { null, "", "hello", "GL1", "GL1-", "XGL1-AAAA", new string('A', 100000) })
            {
                Assert.IsNull(DeckCode.Read(text, out problem));
                Assert.AreEqual(DeckCode.Problem.NoCode, problem);
            }
            Assert.IsNull(DeckCode.Read("GL2-AAAA", out problem));
            Assert.AreEqual(DeckCode.Problem.Newer, problem);
            System.Random random = new System.Random(1);
            for (int i = 0; i < 2000; i++) // whatever it holds: a deck or a refusal, never an exception
            {
                byte[] junk = new byte[random.Next(1, 60)];
                random.NextBytes(junk);
                DeckCode.Read("GL1-" + Convert.ToBase64String(junk).TrimEnd('=').Replace('+', '-').Replace('/', '_'), out problem);
            }
        }

        private class Owning : ICardSupply
        {
            public int Leader;
            public int Copies(Card card) { return card.IsLeader ? (card._id == Leader ? 1 : 0) : Math.Min(1, DeckRules.MaxCopies(card)); }
        }

        [Test]
        public void ADeckFromACodeKeepsWhatItsFactionAndTheCollectionAllow()
        {
            const int BlueStripes = 7; // Northern Realms
            Deck deck = CodedDeck();
            deck.Cards = new List<int> { 47, 47, 47, 47, 47, 47, 47, BlueStripes, 99999, CardIds.Mardroeme, CardIds.Decoy, CardIds.Decoy };
            int fiends = DeckRules.MaxCopies(TestBoard.Db.Get(47));
            Assert.AreEqual(12 - fiends - 2, DeckCode.Fit(deck, TestBoard.Db));
            CollectionAssert.AreEquivalent(Enumerable.Repeat(47, fiends).Concat(new[] { CardIds.Decoy, CardIds.Decoy }), deck.Cards);
            Assert.AreEqual(LeaderIds.ByFaction[Faction.Monsters][2], deck.Leader);

            int owned = LeaderIds.ByFaction[Faction.Monsters][1];
            DeckCode.Fit(deck, TestBoard.Db, new Owning { Leader = owned });
            CollectionAssert.AreEquivalent(new[] { 47, CardIds.Decoy }, deck.Cards, "in the story, the copies owned");
            Assert.AreEqual(owned, deck.Leader, "... and a leader owned");
        }

        [Test]
        public void ADeckTellsTheUnitsItLacksAndTheSpecialsItHasOver()
        {
            Deck deck = new Deck { Faction = Faction.Monsters, Cards = Enumerable.Repeat(47, 18).Concat(Enumerable.Repeat(CardIds.Decoy, 12)).ToList() };
            Assert.AreEqual(4, DeckRules.UnitsMissing(deck, TestBoard.Db));
            Assert.AreEqual(2, DeckRules.SpecialsOver(deck, TestBoard.Db));
            deck.Cards = Enumerable.Repeat(47, 25).ToList();
            Assert.AreEqual(0, DeckRules.UnitsMissing(deck, TestBoard.Db));
            Assert.AreEqual(0, DeckRules.SpecialsOver(deck, TestBoard.Db));
        }

        private static List<int> SortedIds(CardSortOrder order, Func<Card, string> name = null)
        {
            int[] cards = { 47, CardIds.Scorch, 1, 30, CardIds.Decoy, 7, 27 };
            return CardSort.Sorted(cards.Select(TestBoard.Db.Get), order, name ?? (card => card.DisplayName)).Select(card => card._id).ToList();
        }

        [TestCase("nek", "Nekker", "", true)]
        [TestCase("EKK", "Nekker", "", true)]
        [TestCase("  geralt   rivia ", "Geralt of Rivia", "", true)]
        [TestCase("geralt cintra", "Geralt of Rivia", "", false)]
        [TestCase("medico", "Yennefer", "Médico Elige una carta", true)]
        [TestCase("avallac\u2019h", "Avallac'h", "", true)]
        [TestCase("шпион", "Стефан", "Шпион", true)]
        [TestCase("yennefer medic", "Yennefer of Vengerberg", "Medic Choose one card", true)]
        [TestCase("edic", "Yennefer", "Medic", false)] // an ability's words by their beginning only
        [TestCase("me", "Yennefer", "Medic", false)]   // and not by a letter or two
        [TestCase("", "Nekker", "", true)]
        [TestCase("猎魔", "年轻的猎魔人", "", true)] // Chinese: no spaces between the words
        [TestCase("间谍", "古雷特的雷索", "放置于对方半场的间谍", true)]
        [TestCase("牌组", "丹德里恩", "随后从己方牌组中抽2张牌", true)]
        [TestCase("抽", "丹德里恩", "随后从己方牌组中抽2张牌", false)] // one character of a long text says too little
        [TestCase("医生", "丹德里恩", "随后从己方牌组中抽2张牌", false)]
        public void ASearchFindsNamesAndAbilities(string query, string name, string ability, bool found)
        {
            Assert.AreEqual(found, CardSearch.Matches(query, name, ability));
        }

        [TestCase("nek", "Nekker", "[Nek]ker")]
        [TestCase("e", "Médico", "M[é]dico")]
        [TestCase("雷索", "古雷特的雷索", "古雷特的[雷索]")]
        [TestCase("anna na", "Anna", "[Anna]")]
        [TestCase("medic", "Yennefer", "Yennefer")]
        public void AMatchIsMarkedInTheName(string query, string name, string marked)
        {
            Assert.AreEqual(marked, CardSearch.Highlight(name, query, "[", "]"));
        }

        [Test]
        public void DisplayNamesDropOnlyTheCopyNumber()
        {
            Assert.AreEqual("Nekker", Card.DisplayNameOf("Nekker 3"));
            Assert.AreEqual("Foltest the Steel-Forged", Card.DisplayNameOf("Foltest the Steel-Forged"));
            Assert.AreEqual("Geralt of Rivia", Card.DisplayNameOf("Geralt of Rivia"));
            Assert.AreEqual("Catapult", Card.DisplayNameOf("Catapult 1"));
        }
    }
}
