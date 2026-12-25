using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Gwent.DeckBuilding
{
    // Deck builder: owns the card database, the deck files and the currently edited deck
    public class DeckBuilder : MonoBehaviour
    {
        public const string EmptyDeckResourcePath = "resource://Decks/__empty__";

        public static DeckBuilder Instance { get; private set; }

        public TextAsset CardsDatabase;
        public DeckSummary deckSummary;
        public CardGrid deckCollection;

        public string currentDeckPath;

        // A list of deck paths for each faction
        public List<string> NRDecks;
        public List<string> NFDecks;
        public List<string> SCDecks;
        public List<string> MDecks;
        public List<string> SKDecks;

        // Runtime state, never saved with the scene: every card (each card has unique stats), the deck being edited
        [System.NonSerialized] public List<Card> allCards;
        [System.NonSerialized] public Deck my_deck;

        public bool IsReady { get; private set; }
        public CardDatabase Db { get; private set; }

        private TextMeshProUGUI battleDeckStatus;

        // The line telling which deck is used in battle (and why the edited one isn't)
        public string BattleDeckStatus { get { return battleDeckStatus != null ? battleDeckStatus.text : ""; } }

        // Loads card data and the selected deck before any other deck builder script starts
        private void Awake()
        {
            Instance = this;
            Db = CardLibrary.Get(CardsDatabase);
            // Every card; in the story, those owned (DeckContext)
            allCards = DeckContext.InStory ? Db.All.Where(card => DeckContext.Supply.Copies(card) > 0).ToList() : Db.All;

            DeckStorage.EnsureDirectories();

            // Get Player Deck
            currentDeckPath = EmptyDeckResourcePath;
            if (DeckStorage.Exists(DeckStorage.BattleDeckPath)) // a deck file, or a preset
                currentDeckPath = DeckStorage.BattleDeckPath;
            GameLog.Event(LogCategory.Deck, "builder_open", "deck", currentDeckPath);

            my_deck = LoadDeckFromPath(currentDeckPath);
            if (my_deck == null)
            {
                currentDeckPath = EmptyDeckResourcePath;
                my_deck = LoadDeckFromPath(EmptyDeckResourcePath);
            }
            PopulateDeckAssets();
            OpenOnDeckFaction();
            IsReady = true;
        }

        // The builder opens on the faction of the deck it shows: its header panel and both card lists (they start set up
        // for the first faction, the header only places itself in its Start)
        private void OpenOnDeckFaction()
        {
            foreach (CardGrid collection in FindObjectsByType<CardGrid>())
                collection.OpenOn(my_deck.Faction);
        }

        // The scene's fixed labels (Deck.unity) say their English in the scene itself; no script owns them, so they are found
        // by those words and given the player's language here, rather than editing the scene by hand
        private static readonly Dictionary<string, string> SceneLabels = new Dictionary<string, string>
        {
            { "Total Units Strength", "deck.lbl_units_strength" },
            { "Hero Cards", "deck.lbl_hero_cards" },
            { "Number of Unit Cards", "deck.lbl_unit_cards" },
            { "Enter deck name...", "deck.lbl_name_placeholder" },
            { "FACTION ABILITY", "deck.lbl_faction_ability" },
            { "Total cards in deck", "deck.lbl_total_cards" },
            { "Leader", "deck.lbl_leader" },
            { "Special Cards", "deck.lbl_special_cards" },
            { "Card Collection", "deck.lbl_collection" },
            { "Cards in Deck", "deck.lbl_deck" },
            { "Show neutrals", "deck.lbl_show_neutrals" },
            { "All Cards", "deck.tab_all" },
        };

        private static void TranslateSceneLabels()
        {
            foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string key;
                if (SceneLabels.TryGetValue(text.text, out key))
                    text.text = Loc.T(Loc.UI, key);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            GameAudio.PlayDeckMusic();
            TranslateSceneLabels(); // before the layout: it measures the words
            ConfigureMobileDeckBuilder();
            LayOutDeckControls(); // after the touch sizes
            AddTooltips();
            UpdateBattleDeckStatus();
            UIOverlay.SetEscapeAction(OnEscape);
        }

        // Escape (and Android's Back button) goes back to the main menu, unless something of the builder's own was open the
        // frame before: then that press closes it, one thing at a time. A card's details; a list's menu of orders; the name being typed (its field
        // cancels the name itself while it has the keyboard, so only a field left open without it is closed here); a list's
        // search. The dialogs over the builder, the leaders and the deck library too, take the press before this.
        private bool escapeCloses;
        private bool detailsOpen, nameTyped;
        private ListHeader sorting, searching; // the list whose menu, or whose search, is open
        private CardGrid[] grids;

        private void LateUpdate()
        {
            detailsOpen = deckCollection.cardDetails != null && deckCollection.cardDetails.activeInHierarchy;
            nameTyped = nameField != null && nameField.isFocused;
            if (grids == null)
                grids = FindObjectsByType<CardGrid>();
            sorting = searching = null;
            foreach (CardGrid grid in grids)
            {
                if (grid.Header.SortMenuOpen)
                    sorting = grid.Header;
                // With both lists searched, the one being typed in goes first
                if (grid.Header.SearchOpen && (searching == null || grid.Header.SearchField.isFocused))
                    searching = grid.Header;
            }
            escapeCloses = naming || detailsOpen || sorting != null || searching != null;
        }

        private void OnEscape()
        {
            if (!escapeCloses)
                ToMainMenu();
            else if (detailsOpen)
                deckCollection.cardDetails.SetActive(false);
            else if (sorting != null)
                sorting.CloseSortMenu();
            else if (searching != null && searching.SearchField.isFocused)
                searching.CloseSearch();
            else if (naming)
            {
                if (!nameTyped)
                    StopNaming();
            }
            else if (searching != null)
                searching.CloseSearch();
        }

        // What the icon buttons do, when the pointer rests on them (or a finger is held on them)
        private void AddTooltips()
        {
            string escape = GameInput.IsTouch ? "" : " (Esc)";
            Tooltip("BackBtn", () => Loc.T(Loc.UI, DeckContext.InStory ? "pause.back_map" : "deck.back_menu") + escape);
            Tooltip("RenameBtn", () => Loc.T(Loc.UI, naming ? "deck.keep_name" : ShowsPreset ? "deck.name_copy" : "deck.rename"));
            Tooltip("DeleteBtn", () => Loc.T(Loc.UI, naming ? "deck.leave_name" : ShowsPreset ? "deck.preset_no_delete" : "deck.delete"));
        }

        private static void Tooltip(string control, System.Func<string> text)
        {
            GameObject button = GameObject.Find(control);
            if (button != null)
                button.AddComponent<UITooltip>().text = text;
        }

        private void ConfigureMobileDeckBuilder()
        {
            if (!GameInput.IsTouch)
                return;

            if (EventSystem.current != null)
                EventSystem.current.pixelDragThreshold = Mathf.Max(EventSystem.current.pixelDragThreshold, 20);

            foreach (TMP_InputField input in FindObjectsByType<TMP_InputField>())
            {
                input.shouldHideMobileInput = false;
                input.shouldHideSoftKeyboard = false;
                input.onSelect.AddListener(delegate { input.ActivateInputField(); });
            }

            ExpandTouchTarget("RenameBtn", 52f, 52f);
            ExpandTouchTarget("DeleteBtn", 52f, 52f);
        }

        private void ExpandTouchTarget(string objectName, float minimumWidth, float minimumHeight)
        {
            GameObject buttonObject = GameObject.Find(objectName);
            if (buttonObject == null)
                return;

            RectTransform rectTransform = buttonObject.GetComponent<RectTransform>();
            if (rectTransform == null)
                return;

            rectTransform.sizeDelta = new Vector2(
                Mathf.Max(rectTransform.sizeDelta.x, minimumWidth),
                Mathf.Max(rectTransform.sizeDelta.y, minimumHeight));
        }

        //-----------------------------------------------Decks----------------------------------------------------//
        // The deck shown is a preset (an AI deck): picked as it is, never renamed, deleted or changed
        public bool ShowsPreset { get { return OpponentDecks.IsPreset(currentDeckPath); } }

        // Null when the file cannot be read; unknown card ids are dropped
        public Deck LoadDeckFromPath(string path)
        {
            Deck deck;
            if (path == EmptyDeckResourcePath)
            {
                TextAsset deckAsset = Resources.Load<TextAsset>("Decks/__empty__");
                deck = deckAsset != null ? CardLibrary.ParseDeck(deckAsset.text, path) : null;
                if (deck == null)
                    deck = new Deck { Faction = Faction.NorthernRealms, Name = DeckRules.EmptyDeckName, Leader = LeaderIds.FoltestKingOfTemeria };
            }
            else
                deck = DeckStorage.Load(path);
            return DeckRules.Sanitize(deck, Db, DeckContext.Supply);
        }

        // Rescans the deck folders (call every time a deck is added, renamed or deleted)
        public void PopulateDeckAssets()
        {
            NRDecks = DeckStorage.DeckPaths(Faction.NorthernRealms);
            NFDecks = DeckStorage.DeckPaths(Faction.Nilfgaard);
            SCDecks = DeckStorage.DeckPaths(Faction.Scoiatael);
            MDecks = DeckStorage.DeckPaths(Faction.Monsters);
            SKDecks = DeckStorage.DeckPaths(Faction.Skellige);
        }

        public List<string> DeckPathsOf(Faction faction)
        {
            switch (faction)
            {
                case Faction.Nilfgaard: return NFDecks;
                case Faction.Scoiatael: return SCDecks;
                case Faction.Monsters: return MDecks;
                case Faction.Skellige: return SKDecks;
                default: return NRDecks;
            }
        }

        public Card GetCard(int card_id)
        {
            return Db.Get(card_id);
        }

        public List<Card> GetCardsFromDeck(Deck deck)
        {
            return Db.GetCards(deck.Cards.Where(Db.Contains));
        }

        //----------------------------------Card Fetching--------------------------------------//
        // The units of a list: of a faction (null: any), that can go on a row (null: any; agile units go on close and
        // ranged), heroes only if asked
        public List<Card> GetUnitCards(List<Card> cards_list, Faction? faction = null, Row? row = null, bool getUnique = false)
        {
            return cards_list.Where(card =>
                card.IsUnit
                && (faction == null || card.faction == faction)
                && (row == null || card.row == row || (card.row == Row.Agile && (row == Row.Close || row == Row.Range)))
                && (!getUnique || card.unique)).ToList();
        }

        // The special cards of a list, those a deck of the faction can hold if one is given (Mardroeme is Skellige's)
        public List<Card> GetSpecialCards(List<Card> cards_list, Faction? faction = null)
        {
            return cards_list.Where(card => card.IsSpecial && (faction == null || DeckRules.Fits(card, faction.Value))).ToList();
        }

        public List<Card> MergedList(params List<Card>[] lists)
        {
            List<Card> returned_list = new List<Card>(lists.Sum(list => list.Count));
            foreach (List<Card> list in lists)
                returned_list.AddRange(list);
            return returned_list;
        }

        public int GetUnitsStrength(List<Card> units_list)
        {
            return units_list.Sum(card => card.strength);
        }

        public int GetSpecialsOccurence(Deck deck)
        {
            return GetSpecialCards(GetCardsFromDeck(deck)).Count;
        }

        //------------------------------------The deck's name---------------------------------------------------//
        // The deck's row: its tile (DeckTile: a click opens the deck library), the pencil, the trash. The pencil names the
        // deck shown: the tile gives way to a field holding its name, chosen whole (typing replaces it); Enter or the pencil,
        // now a check, keeps the name; Escape or the trash, now a cross, leaves things as they were (clicking elsewhere leaves
        // the field open). Your own deck is renamed; a preset stays as it is and the name goes to your own copy of it (the
        // field offers a free "(copy)" name). A new deck opens the same field once it shows.
        private TMP_InputField nameField;
        private UnityEngine.UI.Image pencilIcon, trashIcon;
        private Sprite pencilSprite, trashSprite;
        private bool naming;
        private int namedFrame = -1; // Enter and the keyboard's Done may both end one edit

        public bool Naming { get { return naming; } }

        // The tile, the pencil and the trash on one row (the buttons at their touch size on a phone), the name field over the
        // tile, hidden until the pencil is pressed
        private void LayOutDeckControls()
        {
            RectTransform tile = deckSummary.deckTile;
            GameObject pencil = GameObject.Find("RenameBtn"), trash = GameObject.Find("DeleteBtn");
            nameField = FindAnyObjectByType<TMP_InputField>();
            if (pencil == null || trash == null || nameField == null)
                return;
            const float gap = 6, wider = 40; // the tile reaches further left than the scene's, for longer names
            RectTransform pencil_rect = (RectTransform)pencil.transform, trash_rect = (RectTransform)trash.transform;
            float left = tile.anchoredPosition.x - tile.sizeDelta.x / 2 - wider;
            pencil_rect.anchoredPosition = new Vector2(trash_rect.anchoredPosition.x - trash_rect.sizeDelta.x / 2 - gap - pencil_rect.sizeDelta.x / 2,
                trash_rect.anchoredPosition.y);
            float right = pencil_rect.anchoredPosition.x - pencil_rect.sizeDelta.x / 2 - gap;
            tile.sizeDelta = new Vector2(right - left, tile.sizeDelta.y);
            tile.anchoredPosition = new Vector2((left + right) / 2, tile.anchoredPosition.y);
            RectTransform field = (RectTransform)nameField.transform;
            field.anchoredPosition = tile.anchoredPosition;
            field.sizeDelta = new Vector2(tile.sizeDelta.x, 56);
            nameField.characterLimit = DeckRules.MaxNameLength;
            nameField.gameObject.SetActive(false);

            pencilIcon = pencil.GetComponent<UnityEngine.UI.Image>();
            trashIcon = trash.GetComponent<UnityEngine.UI.Image>();
            pencilSprite = pencilIcon.sprite;
            trashSprite = trashIcon.sprite;
            nameField.onSubmit.AddListener(_ => KeepName());
            nameField.onEndEdit.AddListener(_ =>
            {
                if (nameField.wasCanceled)
                    StopNaming();
                else if (GameInput.IsTouch && naming && namedFrame != Time.frameCount)
                    KeepName(); // the phone's keyboard closed: its Done
            });
        }

        // Reference: pencil button (named so in the scene): starts naming the deck, or keeps the name typed
        public void RenameDeck(TMP_InputField input)
        {
            if (naming)
                KeepName();
            else
                StartNaming();
        }

        private void StartNaming()
        {
            if (nameField == null || !HasDeck)
            {
                RejectName(Loc.T(Loc.UI, "deck.choose_first"));
                return;
            }
            naming = true;
            deckSummary.deckTile.gameObject.SetActive(false);
            nameField.gameObject.SetActive(true);
            if (nameField.placeholder is TMP_Text placeholder)
                placeholder.text = Loc.T(Loc.UI, ShowsPreset ? "deck.name_your_copy" : "deck.name");
            nameField.text = ShowsPreset ? FreeCopyName(my_deck) ?? "" : my_deck.Name;
            pencilIcon.sprite = UITheme.Current.iconCheck != null ? UITheme.Current.iconCheck : pencilSprite;
            trashIcon.sprite = UITheme.Current.iconClose != null ? UITheme.Current.iconClose : trashSprite;
            UpdateDeckActions();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(nameField.gameObject);
            nameField.ActivateInputField();
            GameAudio.PlaySfx("ui_click");
        }

        // Keeps the name typed: the deck renamed, or the preset's copy made (an unchanged name of your own deck: nothing to
        // do); a name that cannot be had says why and stays to be changed
        private void KeepName()
        {
            if (!naming)
                return;
            namedFrame = Time.frameCount;
            if (!ShowsPreset && DeckRules.NormalizeDisplayName(nameField.text) == my_deck.Name)
            {
                StopNaming();
                return;
            }
            if (NameDeck(nameField.text))
                StopNaming();
            else
                nameField.ActivateInputField();
        }

        // Back to the deck's tile, nothing named. The field goes a frame later: this may run inside the field's own events.
        public void StopNaming()
        {
            if (!naming)
                return;
            naming = false;
            deckSummary.deckTile.gameObject.SetActive(true);
            pencilIcon.sprite = pencilSprite;
            trashIcon.sprite = trashSprite;
            UpdateDeckActions();
            HideNameField().Forget();
        }

        private async Cysharp.Threading.Tasks.UniTaskVoid HideNameField()
        {
            await Cysharp.Threading.Tasks.UniTask.Yield(destroyCancellationToken);
            if (!naming && nameField != null)
            {
                nameField.DeactivateInputField();
                nameField.gameObject.SetActive(false);
            }
        }

        // Names the deck shown: your own deck is renamed; a preset gives its cards to your own copy under that name (the
        // preset stays as it was), the deck shown from then on. False, saying why, when the name cannot be had.
        public bool NameDeck(string typed)
        {
            if (!HasDeck)
            {
                RejectName(Loc.T(Loc.UI, "deck.choose_first"));
                return false;
            }
            if (!ShowsPreset)
                return Rename(currentDeckPath, typed);
            string name = FreeOf(typed, my_deck.Faction, null);
            if (name == null || !SaveCopy(name))
                return false;
            UIOverlay.Toast(Loc.T(Loc.UI, "deck.saved_copy", name), 4f);
            return true;
        }

        // A name typed, tidied; null, saying why, when a deck of the faction cannot have it
        private string FreeOf(string typed, Faction faction, string own_path)
        {
            string name = DeckRules.NormalizeDisplayName(typed);
            if (DeckRules.ToFileName(name) == null)
            {
                RejectName(Loc.T(Loc.UI, "deck.name_needs_letter"));
                return null;
            }
            if (System.Array.IndexOf(Factions.Playable, faction) < 0)
                return null; // a hand-edited faction must not choose the folder the deck goes to
            if (NameTaken(name, faction, own_path))
            {
                RejectName(Loc.T(Loc.UI, "deck.name_taken", name));
                return null;
            }
            return name;
        }

        // Renames one of the player's decks, the one shown or another. False, saying why, when the name cannot be had.
        public bool Rename(string path, string typed)
        {
            bool shown = DeckStorage.SamePath(path, currentDeckPath);
            Deck deck = shown ? my_deck : LoadDeckFromPath(path);
            if (deck == null || DeckStorage.IsResource(path))
                return false;
            string name = FreeOf(typed, deck.Faction, path);
            if (name == null)
                return false;
            string renamed_path = DeckStorage.PathFor(deck.Faction, DeckRules.ToFileName(name));
            Deck renamed = new Deck { Faction = deck.Faction, Name = name, Leader = deck.Leader, Cards = new List<int>(deck.Cards) };

            // Write the new file first, then remove the old one: a failure never loses the deck
            if (!DeckStorage.Save(renamed, renamed_path))
            {
                RejectName(Loc.T(Loc.UI, "deck.rename_failed"));
                return false;
            }
            if (!DeckStorage.SamePath(path, renamed_path))
                DeckStorage.Delete(path);
            if (DeckStorage.SamePath(DeckStorage.SavedBattleDeck, path))
                SetBattleDeck(renamed_path);

            GameLog.Event(LogCategory.Deck, "deck_renamed", "from", path, "to", renamed_path);
            GameAudio.PlaySfx("deck_save");
            DecksChanged(shown ? renamed_path : currentDeckPath);
            return true;
        }

        //------------------------------------The deck library's------------------------------------------------//
        // A deck of the player's own is shown, or a preset (not the empty stand-in of a faction with none)
        public bool HasDeck { get { return currentDeckPath != EmptyDeckResourcePath && my_deck.Name != DeckRules.EmptyDeckName; } }

        // The deck files changed: the decks of the faction shown read again, that one shown (the one on show staying, it is
        // not chosen for battle by that)
        private void DecksChanged(string shown)
        {
            bool another = !DeckStorage.SamePath(shown, currentDeckPath);
            PopulateDeckAssets();
            deckSummary.LoadDecks(false);
            deckSummary.SelectDeckPath(shown, another);
        }

        private string wanted;        // the deck to show once the header has reached its faction
        private bool nameWanted;      // ... and to name then (a new one)

        // Shows a deck, of any faction: the header goes to its faction first. name_it: its name's field opens then.
        public void ShowDeck(string path, Faction faction, bool name_it = false)
        {
            int panel = System.Array.IndexOf(CardGrid.HeaderFactions, faction);
            if (panel < 0)
                return;
            wanted = path;
            nameWanted = name_it;
            bool here = my_deck.Faction == faction && deckCollection.header.CurrentPanel == panel;
            deckCollection.header.GoToPanel(panel);
            if (here)
                ShowFactionDecks();
        }

        // The faction shown changed: the deck asked for (ShowDeck), or its first one
        public void ShowFactionDecks()
        {
            string path = wanted;
            bool name_it = nameWanted;
            wanted = null;
            nameWanted = false;
            deckSummary.LoadDecks(path == null);
            if (path == null)
                return;
            if (!deckSummary.SelectDeckPath(path))
                deckSummary.LoadDecks(); // gone, or the header was sent elsewhere meanwhile
            else if (name_it)
                StartNaming();
        }

        // A new deck with no cards, under a free "New deck" name; its path (null, saying why, when it can't be saved)
        public string NewDeck(Faction faction)
        {
            Card leader = my_deck.Faction == faction ? Db.Get(my_deck.Leader) : null; // the one on show, when it can lead it
            return Add(new Deck
            {
                Faction = faction,
                Name = "New deck",
                Leader = leader != null && LeaderIds.BelongsTo(leader._id, faction) && DeckContext.Supply.Copies(leader) > 0
                    ? leader._id : DeckRules.DefaultLeader(faction, Db, DeckContext.Supply),
            }, n => n == 1 ? "New deck" : "New deck " + n);
        }

        // The player's own copy of a deck or a preset; its path (null, saying why, when it can't be made)
        public string Duplicate(string path)
        {
            Deck deck = DeckStorage.SamePath(path, currentDeckPath) ? my_deck : LoadDeckFromPath(path);
            return deck != null ? Add(deck, n => DeckRules.CopyName(deck.Name, n)) : null;
        }

        // A deck come from a code, under its own name when that is free
        public string AddShared(Deck deck)
        {
            string name = DeckRules.ToFileName(deck.Name) != null ? deck.Name : "New deck";
            return Add(deck, n => n == 1 ? name : DeckRules.CopyName(name, n - 1));
        }

        private string Add(Deck deck, System.Func<int, string> names)
        {
            string name = System.Array.IndexOf(Factions.Playable, deck.Faction) >= 0 ? FirstFree(names, deck.Faction) : null;
            if (name == null)
            {
                RejectName(Loc.T(Loc.UI, "deck.too_many_copies"));
                return null;
            }
            string path = DeckStorage.PathFor(deck.Faction, DeckRules.ToFileName(name));
            if (!DeckStorage.Save(new Deck { Faction = deck.Faction, Name = name, Leader = deck.Leader, Cards = new List<int>(deck.Cards) }, path))
            {
                RejectName(Loc.T(Loc.UI, "deck.save_failed"));
                return null;
            }
            GameLog.Event(LogCategory.Deck, "deck_added", "path", path);
            GameAudio.PlaySfx("deck_save");
            if (deck.Faction == my_deck.Faction)
                DecksChanged(currentDeckPath);
            else
                PopulateDeckAssets();
            return path;
        }

        // The first of the names (the 1st, the 2nd...) no deck of the faction has (null: too many)
        private string FirstFree(System.Func<int, string> names, Faction faction)
        {
            for (int n = 1; n <= MaxCopies; n++)
                if (!NameTaken(names(n), faction, null))
                    return names(n);
            return null;
        }

        // The pencil (the deck's name: a preset's too, for a copy) and the trash (your own deck; the cross while naming)
        private void UpdateDeckActions()
        {
            bool deck = HasDeck;
            foreach ((string control, bool on) in new[] { ("RenameBtn", deck), ("DeleteBtn", naming || deck && !ShowsPreset) })
            {
                GameObject button = GameObject.Find(control);
                if (button != null && button.GetComponent<UnityEngine.UI.Button>() != null)
                    button.GetComponent<UnityEngine.UI.Button>().interactable = on;
            }
        }

        // Reference: trash button (asks for confirmation first); while naming, the cross: back, nothing named
        public void DeleteDeck()
        {
            if (naming)
            {
                StopNaming();
                return;
            }
            if (!HasDeck)
                return;
            if (ShowsPreset)
            {
                GameAudio.PlaySfx("invalid");
                UIOverlay.Toast(Loc.T(Loc.UI, "deck.preset_no_delete"));
                return;
            }

            AskDelete(currentDeckPath, my_deck.Name);
        }

        // Asks, then deletes one of the player's decks
        public void AskDelete(string filePath, string name, System.Action deleted = null)
        {
            UIOverlay.Confirm(Loc.T(Loc.UI, "deck.delete_ask", name), Loc.T(Loc.UI, "replays.delete"), Loc.T(Loc.UI, "deck.cancel"), () =>
            {
                ConfirmDelete(filePath);
                if (deleted != null)
                    deleted();
            });
        }

        public void ConfirmDelete(string filePath)
        {
            if (!DeckStorage.Delete(filePath))
            {
                UIOverlay.Toast(Loc.T(Loc.UI, "deck.delete_failed"));
                return;
            }
            GameAudio.PlaySfx("deck_remove");
            GameLog.Event(LogCategory.Deck, "deck_deleted", "path", filePath);
            if (DeckStorage.SamePath(DeckStorage.SavedBattleDeck, filePath))
                SetBattleDeck(null);

            if (DeckStorage.SamePath(filePath, currentDeckPath))
            {
                PopulateDeckAssets();
                deckCollection.UpdateSelectedFaction(); // the faction's first deck, or none
            }
            else
                DecksChanged(currentDeckPath);
        }

        private const int MaxCopies = 99;

        // A preset is never changed: its first edit (already made to the deck shown) is saved as the player's own copy,
        // "The Monster Horde (copy)", which is the deck shown and edited from then on
        public void KeepPresetEdit()
        {
            if (!ShowsPreset)
                return;
            string name = FreeCopyName(my_deck);
            if (name == null)
            {
                RejectName(Loc.T(Loc.UI, "deck.too_many_copies"));
                return;
            }
            if (SaveCopy(name))
                UIOverlay.Toast(Loc.T(Loc.UI, "deck.preset_changes", name), 4f);
        }

        // The first "(copy)" name of a deck that no deck of its faction has (null: too many)
        private string FreeCopyName(Deck deck)
        {
            return FirstFree(n => DeckRules.CopyName(deck.Name, n), deck.Faction);
        }

        // The deck shown, saved as the player's own under that name, and shown from then on (a preset's copy)
        private bool SaveCopy(string name)
        {
            Deck copy = new Deck { Faction = my_deck.Faction, Name = name, Leader = my_deck.Leader, Cards = new List<int>(my_deck.Cards) };
            string path = DeckStorage.PathFor(copy.Faction, DeckRules.ToFileName(name));
            if (!DeckStorage.Save(copy, path))
            {
                RejectName(Loc.T(Loc.UI, "deck.save_failed"));
                return false;
            }
            GameLog.Event(LogCategory.Deck, "preset_copied", "path", path);
            GameAudio.PlaySfx("deck_save");
            DecksChanged(path);
            return true;
        }

        // Same display name (ignoring case/spaces) or same file name as another deck of the faction
        private bool NameTaken(string name, Faction faction, string ignored_path)
        {
            string file_name = DeckRules.ToFileName(name);
            foreach (string path in DeckPathsOf(faction))
            {
                if (ignored_path != null && DeckStorage.SamePath(path, ignored_path))
                    continue;
                if (Path.GetFileNameWithoutExtension(path) == file_name)
                    return true;
                Deck other = DeckStorage.Load(path);
                if (other != null && DeckRules.NamesCollide(name, other.Name))
                    return true;
            }
            return false;
        }

        private static void RejectName(string message)
        {
            GameAudio.PlaySfx("invalid");
            UIOverlay.Toast(message);
        }

        //----------------------Battle deck (the deck used when pressing Play)---------------------//
        // Called whenever the edited deck changes: a valid deck becomes the battle deck, an invalid one stops being it
        public void UpdateBattleDeck()
        {
            bool real_deck = HasDeck;
            if (real_deck && IsDeckValid(my_deck))
                SetBattleDeck(currentDeckPath);
            else if (real_deck && DeckStorage.SamePath(DeckStorage.SavedBattleDeck, currentDeckPath))
                SetBattleDeck(null);
            UpdateBattleDeckStatus();
        }

        private void SetBattleDeck(string path)
        {
            string current = DeckStorage.BattleDeckPath;
            if (string.IsNullOrEmpty(path) ? current == null : DeckStorage.SamePath(current, path))
                return; // already it: no settings write (a whole file on Android, the browser's storage on the web) per edit
            DeckStorage.SaveBattleDeck(path);
            GameLog.Event(LogCategory.Deck, "battle_deck_chosen", "path", path ?? "default");
        }

        // Line at the bottom of the screen telling which deck will be used in battle
        public void UpdateBattleDeckStatus()
        {
            if (battleDeckStatus == null)
            {
                // Fits between the two "Show neutrals" toggles; long messages shrink instead of overlapping them
                battleDeckStatus = UIOverlay.CreateText(UIOverlay.FixedRoot, "", 26, new Vector2(0.5f, 0f), new Vector2(0, 42), new Vector2(560, 72));
                battleDeckStatus.textWrappingMode = TextWrappingModes.Normal;
                battleDeckStatus.enableAutoSizing = true;
                battleDeckStatus.fontSizeMin = 14;
                battleDeckStatus.fontSizeMax = 26;
            }

            string battle_path = DeckStorage.BattleDeckPath;
            Deck battle_deck = DeckStorage.Exists(battle_path) ? DeckStorage.Load(battle_path) : null;
            string battle_name = battle_deck == null ? Loc.T(Loc.UI, DeckContext.InStory ? "deck.starter" : "deck.default_nr")
                : battle_deck.Name + (OpponentDecks.IsPreset(battle_path) ? " " + Loc.T(Loc.UI, "deck.preset_tag") : "");

            if (HasDeck && !IsDeckValid(my_deck))
            {
                string problem = DeckRules.Validate(my_deck, Db).FirstOrDefault() ?? (DeckContext.InStory ? DeckContext.Story.DeckProblem(my_deck) : null);
                battleDeckStatus.text = Loc.T(Loc.UI, "deck.not_ready", problem, battle_name);
                battleDeckStatus.color = UITheme.Current.danger;
            }
            else
            {
                battleDeckStatus.text = Loc.T(Loc.UI, "deck.battle_deck", battle_name);
                battleDeckStatus.color = UIOverlay.Gold;
            }
            if (ShowsPreset)
                battleDeckStatus.text += "\n" + Loc.T(Loc.UI, "deck.preset_note");
            UpdateDeckActions();
            deckSummary.Tile.Show();
        }

        //----------------------Helper Methods---------------------//
        public void WriteDeckToFile(Deck deck, string file_path)
        {
            if (DeckStorage.IsResource(file_path))
            {
                Debug.LogWarning("Skipping write to a deck of the game's own: " + file_path);
                return;
            }

            if (DeckStorage.Save(deck, file_path))
                GameLog.Event(LogCategory.Deck, "deck_saved", "path", file_path, "cards", deck.Cards.Count, "leader", Db.Get(deck.Leader).name);
            else
                UIOverlay.Toast(Loc.T(Loc.UI, "deck.save_failed"));
        }

        // Valid by the rules (in the story, made of the cards owned)
        public bool IsDeckValid(Deck deck)
        {
            return DeckRules.IsValid(deck, Db) && (!DeckContext.InStory || DeckContext.Story.DeckProblem(deck) == null);
        }

        //--------To Main Menu
        // Back to the main menu, or the story's map
        public void ToMainMenu()
        {
            GameAudio.PlaySfx("ui_click");
            LoadingScreen.Load(DeckContext.InStory ? SceneNames.Story : SceneNames.Menu);
        }
    }
}
