using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Gwent.Battle;
using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gwent.DeckBuilding
{
    public class DeckSummary : MonoBehaviour
    {
        public DeckBuilder deckBuilder;
        public CardGrid deckCollection;
        public GameObject leaderGo;
        public RectTransform deckTile; // where the scene has the deck's tile (DeckTile makes it there)
        [System.NonSerialized] public Deck loadedDeck;
        [System.NonSerialized] public List<Card> deckCards;
        public List<TextMeshProUGUI> deckInfo;

        [System.NonSerialized] public List<Deck> myDecks = new List<Deck>();
        public List<string> myPaths = new List<string>();

        private DeckTile tile;
        public DeckTile Tile { get { return tile != null ? tile : tile = DeckTile.On(deckTile, deckBuilder); } }

        private async UniTaskVoid Start()
        {
            // DeckBuilder loads everything in Awake; this only guards against a disabled controller
            if (!deckBuilder.IsReady)
                await UniTask.WaitUntil(() => deckBuilder.IsReady, cancellationToken: destroyCancellationToken);
            string selected_path = deckBuilder.currentDeckPath;
            InitializeDeck();
            LoadDecks(false);
            // Keep the deck that was selected last time instead of jumping to the first one
            SelectDeckPath(selected_path);
        }

        // Updates the deck UI and Leader from deckBuilder.my_deck
        public void InitializeDeck()
        {
            loadedDeck = deckBuilder.my_deck;
            deckCards = deckBuilder.GetCardsFromDeck(loadedDeck);
            UIUpdateDeckInfo();
            UIUpdateLeader();
        }

        // Reads the decks of the faction shown (the player's, then the presets) and shows the first one.
        // select_for_battle: the shown deck becomes the battle deck (if valid). False when another deck gets selected right after.
        public void LoadDecks(bool select_for_battle = true)
        {
            deckBuilder.StopNaming(); // another deck, another faction: the name being typed goes
            myDecks.Clear();
            myPaths.Clear();

            int skipped = 0;
            foreach (string path in PathsOf(deckBuilder, deckBuilder.my_deck.Faction)) // unreadable files are skipped
            {
                Deck auxdeck = deckBuilder.LoadDeckFromPath(path);
                if (auxdeck == null)
                {
                    skipped++;
                    continue;
                }
                myDecks.Add(auxdeck);
                myPaths.Add(path);
            }
            if (skipped > 0)
                UIOverlay.Toast(Loc.T(Loc.UI, "deck.skipped", skipped));

            // Reload the first deck just in case
            if (myDecks.Count > 0)
                deckCollection.OnDeckChange(myDecks[0], myPaths[0], select_for_battle);
            else
            {
                // Clear the collection (my_deck is empty at this point: Cleared from UpdateSelectedFaction)
                deckCollection.OnDeckChange(deckBuilder.my_deck, DeckBuilder.EmptyDeckResourcePath, select_for_battle);
            }
            InitializeDeck();
        }

        // The player's decks of a faction, then its presets (the AI's decks: not in the story, whose decks hold the cards owned)
        public static List<string> PathsOf(DeckBuilder builder, Faction faction)
        {
            List<string> paths = new List<string>(builder.DeckPathsOf(faction));
            if (!DeckContext.InStory)
                paths.AddRange(OpponentDecks.PresetPaths(faction));
            return paths;
        }

        // Shows a deck of the faction's by its file's path; false when it has none there
        public bool SelectDeckPath(string path, bool select_for_battle = true)
        {
            int index = myPaths.FindIndex(p => DeckStorage.SamePath(p, path));
            if (index < 0)
                return false;
            deckCollection.OnDeckChange(myDecks[index], myPaths[index], select_for_battle);
            InitializeDeck();
            return true;
        }

        // Sets the leader stats and ui
        public void UIUpdateLeader()
        {
            Card leader_card = deckBuilder.GetCard(loadedDeck.Leader);
            CardRef stats = leaderGo.GetComponent<CardRef>();
            stats.Card = leader_card;

            CardArt.Show(leaderGo.GetComponent<Image>(), loadedDeck.Leader);
            leaderGo.transform.Find("Name").GetComponent<TextMeshProUGUI>().text = leader_card.LocalName();
        }

        // Updates the middle info numbers
        public void UIUpdateDeckInfo()
        {
            int helperNumber;

            // Total number of cards
            deckInfo[0].text = loadedDeck.Cards.Count.ToString();

            // Unit Cards number (Minimum: 22)
            helperNumber = deckBuilder.GetUnitCards(deckCards, null, null, false).Count;
            if (helperNumber < DeckRules.MinUnits)
            {
                deckInfo[1].color = UITheme.Current.danger;
                deckInfo[1].text = helperNumber.ToString() + "/" + DeckRules.MinUnits;
            }
            else
            {
                deckInfo[1].color = UITheme.Current.gold;
                deckInfo[1].text = helperNumber.ToString();
            }

            // Special Cards number (Maximum: 10)
            helperNumber = deckBuilder.GetSpecialCards(deckCards).Count;
            deckInfo[2].text = helperNumber.ToString() + "/" + DeckRules.MaxSpecials;

            // Total Strengths
            deckInfo[3].text = deckBuilder.GetUnitsStrength(deckBuilder.GetUnitCards(deckCards, null, null, false)).ToString();

            // Hero Cards number
            deckInfo[4].text = deckBuilder.GetUnitCards(deckCards, null, null, true).Count.ToString();
        }

    }
}
