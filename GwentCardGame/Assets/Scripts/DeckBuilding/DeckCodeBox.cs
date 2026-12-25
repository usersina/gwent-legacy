using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gwent.DeckBuilding
{
    // A shared deck's code pasted (or typed) in the deck library: what deck it is, what of it can't be had here, and "Add to
    // your decks". Outside a browser it opens with the code on the clipboard, if there is one.
    public class DeckCodeBox : MonoBehaviour
    {
        private const float Width = 860, Height = 520, Margin = 40;

        public static DeckCodeBox Current { get; private set; }

        public TMP_InputField Field { get; private set; }
        public Button PasteButton { get; private set; }
        public Button AddButton { get; private set; }
        public Button CloseButton { get; private set; }
        public Deck Deck { get; private set; }   // what the code gives, as it would be added (null: nothing to add)
        public string Told { get { return note.text; } }

        private DeckBuilder builder;
        private RectTransform panel, preview;
        private TextMeshProUGUI note;

        public static void Open(DeckBuilder builder)
        {
            if (Current != null)
                return;
            RectTransform root = UIKit.Rect("DeckCodeBox", UIOverlay.Root).Stretch();
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
            DeckCodeBox box = root.gameObject.AddComponent<DeckCodeBox>();
            Current = box;
            box.builder = builder;
            box.Build(root);
            UIOverlay.PushModal(root.gameObject);
            box.Read("");
            UIKit.Focus(box.Field);
            box.Field.ActivateInputField();
            if (!GameSettings.IsWeb)
                Clipboard.Paste("", text =>
                {
                    DeckCode.Problem problem;
                    DeckCode.Read(text, out problem);
                    if (problem != DeckCode.Problem.NoCode)
                        box.Field.text = text.Trim();
                });
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        private void Close() { UIOverlay.CloseModal(gameObject); }

        private void Build(RectTransform root)
        {
            UITheme theme = UITheme.Current;
            panel = UIKit.Panel(root, "Panel", true).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, Height));
            float close = GameInput.IsTouch ? 60 : 46, row = GameInput.IsTouch ? 68 : 58;
            TextMeshProUGUI title = UIKit.Text(panel, Loc.T(Loc.UI, "deck.paste"), UIKit.TextStyle.Heading, TextAlignmentOptions.MidlineLeft);
            title.fontSize = 38;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(Margin, -56), new Vector2(Width - 2 * Margin - close - 20, 56), new Vector2(0, 0.5f));
            CloseButton = UIKit.RoundButton(panel, "Close", "\u00D7", null, Close, close);
            ((RectTransform)CloseButton.transform).Place(new Vector2(1, 1), new Vector2(-Margin - close / 2, -56), new Vector2(close, close));

            const float paste = 200;
            Field = UIKit.InputField(panel, "Code", Loc.T(Loc.UI, "deck.code_hint"), 24);
            ((RectTransform)Field.transform).Place(new Vector2(0, 1), new Vector2(Margin, -138), new Vector2(Width - 2 * Margin - paste - 14, row), new Vector2(0, 0.5f));
            Field.onValueChanged.AddListener(Read);
            Field.onSubmit.AddListener(_ => Add());
            Field.gameObject.SetActive(true);
            PasteButton = UIKit.Button(panel, Loc.T(Loc.UI, "deck.code_paste"), UIKit.ButtonStyle.Secondary, () =>
                Clipboard.Paste(Loc.T(Loc.UI, "deck.code_prompt_paste"), text =>
                {
                    if (this != null && !string.IsNullOrEmpty(text))
                        Field.text = text.Trim();
                }));
            ((RectTransform)PasteButton.transform).Place(new Vector2(1, 1), new Vector2(-Margin, -138), new Vector2(paste, row), new Vector2(1, 0.5f));

            preview = UIKit.Rect("Preview", panel).Place(new Vector2(0.5f, 1), new Vector2(0, -186), new Vector2(Width - 2 * Margin, 200), new Vector2(0.5f, 1));
            note = UIKit.Text(preview, "", UIKit.TextStyle.Caption, TextAlignmentOptions.TopLeft);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.enableAutoSizing = true;
            note.fontSizeMax = 24;
            note.fontSizeMin = 16;

            AddButton = UIKit.Button(panel, Loc.T(Loc.UI, "deck.code_add"), UIKit.ButtonStyle.Primary, Add);
            TextMeshProUGUI label = AddButton.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMax = 28;
            label.fontSizeMin = 16;
            ((RectTransform)AddButton.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 66), new Vector2(420, 68));
        }

        // What the text gives: the deck and what is left out of it, or why there is none
        private void Read(string text)
        {
            foreach (Transform child in preview)
                if (child != note.transform)
                    Destroy(child.gameObject);
            DeckCode.Problem problem;
            Deck deck = DeckCode.Read(text, out problem);
            Deck = null;
            note.color = UITheme.Current.textMuted;
            note.rectTransform.Stretch(0, 0, 14, 0);
            if (deck == null)
            {
                bool empty = string.IsNullOrWhiteSpace(text);
                note.text = Loc.T(Loc.UI, empty ? "deck.code_help" : problem == DeckCode.Problem.Newer ? "deck.code_newer"
                    : problem == DeckCode.Problem.Damaged ? "deck.code_damaged" : "deck.code_none");
                if (!empty)
                    note.color = UITheme.Current.danger;
            }
            else if (System.Array.IndexOf(CardGrid.HeaderFactions, deck.Faction) < 0)
            {
                note.text = Loc.T(Loc.UI, "deck.code_faction", deck.Faction.LocalName()); // the story: no leader of it owned yet
                note.color = UITheme.Current.danger;
            }
            else
                Preview(deck);
            AddButton.interactable = Deck != null;
        }

        private void Preview(Deck deck)
        {
            int leader = deck.Leader, left_out = DeckCode.Fit(deck, builder.Db, DeckContext.Supply);
            Deck = deck;
            const float left = 150;
            DeckLibrary.LeaderArt(preview, deck.Leader, new Vector2(0, -14), new Vector2(130, 176));
            TextMeshProUGUI title = UIKit.Text(preview, "", UIKit.TextStyle.Body, TextAlignmentOptions.MidlineLeft);
            title.richText = false; // someone else's words
            title.text = deck.Name;
            title.color = UITheme.Current.textBright;
            title.rectTransform.Stretch(left, 0, 10, 150);
            TextMeshProUGUI cards = UIKit.Text(preview, deck.Faction.LocalName() + " · " + Loc.T(Loc.UI, "deck.cards", deck.Cards.Count), UIKit.TextStyle.Caption, TextAlignmentOptions.MidlineLeft);
            cards.rectTransform.Stretch(left, 0, 52, 116);
            TextMeshProUGUI state = UIKit.Text(preview, "", UIKit.TextStyle.Caption, TextAlignmentOptions.MidlineLeft);
            Color color;
            state.text = DeckTile.StateOf(builder, deck, null, out color);
            state.color = color;
            state.rectTransform.Stretch(left, 0, 86, 82);
            note.rectTransform.Stretch(left, 0, 124, 0);
            note.text = (left_out > 0 ? Loc.T(Loc.UI, DeckContext.InStory ? "deck.code_left_out_story" : "deck.code_left_out", left_out) : "")
                + (left_out > 0 && leader != deck.Leader ? "\n" : "")
                + (leader != deck.Leader ? Loc.T(Loc.UI, DeckContext.InStory ? "deck.code_leader_story" : "deck.code_leader") : "");
        }

        private void Add()
        {
            if (Deck == null)
                return;
            Faction faction = Deck.Faction;
            string path = builder.AddShared(Deck);
            if (path == null)
                return;
            Close();
            if (DeckLibrary.Current != null)
                DeckLibrary.Current.Close();
            builder.ShowDeck(path, faction);
        }
    }
}
