using System.Collections.Generic;
using System.Linq;
using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gwent.DeckBuilding
{
    // The deck library, over the deck builder: a faction's decks (the crests at the top change it; it opens on the one
    // shown), the player's own first, then the presets. A click on a deck shows it in the builder; its "..." renames,
    // duplicates, shares or deletes it. "New deck" makes an empty one and names it in the builder; "Paste a code" adds a
    // deck someone shared (DeckCodeBox). The x, Escape or a right click close it, a menu or a name being typed first.
    public class DeckLibrary : MonoBehaviour
    {
        private const float Gap = 16, Margin = 40, HeaderHeight = 108, SectionHeight = 52, TileHeight = 150, MinTileWidth = 400, MaxWidth = 1640;

        public static DeckLibrary Current { get; private set; }

        public Faction Faction { get; private set; }
        public Button CloseButton { get; private set; }
        public Button NewButton { get; private set; }
        public Button PasteButton { get; private set; }

        // A deck on show, for the tools too
        public class Entry
        {
            public string Path, State;
            public Deck Deck;
            public Button Tile, More;
            public TextMeshProUGUI Title;
        }

        public IReadOnlyList<Entry> Entries { get { return entries; } }
        public IReadOnlyList<Button> Crests { get { return crests; } }
        public TMP_InputField NameField { get; private set; } // while a deck is renamed

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Button> crests = new List<Button>();
        private DeckBuilder builder;
        private RectTransform root, panel, content;
        private ScrollRect scroll;
        private Entry renamed;
        private int renameEnded = -1; // the frame: the Escape that left the name is spent

        public static void Open(DeckBuilder builder)
        {
            if (Current != null)
                return;
            builder.StopNaming();
            RectTransform root = UIKit.Rect("DeckLibrary", UIOverlay.Root).Stretch();
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.82f);
            DeckLibrary library = root.gameObject.AddComponent<DeckLibrary>();
            Current = library;
            library.root = root;
            library.builder = builder;
            library.Faction = builder.my_deck.Faction;
            Canvas.ForceUpdateCanvases(); // the overlay may just have been made: its size
            library.Build();
            UIOverlay.PushModal(root.gameObject, null, true, library.MayClose);
            library.List();
            Entry shown = library.entries.FirstOrDefault(entry => DeckStorage.SamePath(entry.Path, builder.currentDeckPath));
            UIKit.Focus(shown != null ? shown.Tile : library.NewButton);
        }

        public void Close()
        {
            EndRename();
            UIOverlay.CloseModal(gameObject);
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        // Escape and the right click go back one step at a time
        private bool MayClose()
        {
            if (DropMenu.Current != null)
            {
                DropMenu.CloseCurrent();
                return false;
            }
            if (renamed != null)
            {
                EndRename();
                return false;
            }
            return DropMenu.ClosedFrame != Time.frameCount && renameEnded != Time.frameCount;
        }

        //----------------------------------------The page----------------------------------------//
        private void Build()
        {
            UITheme theme = UITheme.Current;
            panel = UIKit.Panel(root, "Panel");
            Vector2 screen = root.rect.size;
            panel.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(MaxWidth, screen.x - 60), screen.y - 50));

            float crest = GameInput.IsTouch ? 76 : 68, step = crest + 14, close = GameInput.IsTouch ? 60 : 46;
            Faction[] factions = CardGrid.HeaderFactions;
            TextMeshProUGUI title = UIKit.Text(panel, Loc.T(Loc.UI, "deck.library"), UIKit.TextStyle.Heading, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(Margin, -HeaderHeight / 2), new Vector2(panel.sizeDelta.x / 2 - factions.Length * step / 2 - Margin - 20, 64), new Vector2(0, 0.5f));
            title.enableAutoSizing = true;
            title.fontSizeMax = title.fontSize;
            title.fontSizeMin = 24;

            for (int i = 0; i < factions.Length; i++)
            {
                Faction faction = factions[i];
                Image back = UIKit.NewImage(panel, "Crest " + faction.Code(), theme.panelSprite, Color.clear, true);
                back.rectTransform.Place(new Vector2(0.5f, 1), new Vector2((i - (factions.Length - 1) / 2f) * step, -HeaderHeight / 2), new Vector2(crest, crest + 8));
                Image shield = UIKit.NewImage(back.transform, "Shield", SpriteCache.Load("Stats/faction/" + faction.Code()), Color.white);
                shield.preserveAspect = true;
                shield.rectTransform.Stretch(5, 5, 5, 5);
                Image chosen = UIKit.NewImage(back.transform, "Chosen", theme.panelOutline, theme.goldBright);
                chosen.rectTransform.Stretch();
                Button button = back.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                UIStateColors states = back.gameObject.AddComponent<UIStateColors>();
                states.Add(back, UITheme.WithAlpha(theme.gold, 0), UITheme.WithAlpha(theme.gold, 0.2f), UITheme.WithAlpha(theme.gold, 0.3f));
                button.onClick.AddListener(() =>
                {
                    GameAudio.PlaySfx("ui_click");
                    ShowFaction(faction);
                });
                back.gameObject.AddComponent<UITooltip>().text = () => faction.LocalName();
                crests.Add(button);
            }

            CloseButton = UIKit.RoundButton(panel, "Close", "\u00D7", null, Close, close);
            ((RectTransform)CloseButton.transform).Place(new Vector2(1, 1), new Vector2(-Margin - close / 2, -HeaderHeight / 2), new Vector2(close, close));
            UIKit.Divider(panel, -HeaderHeight, Margin);

            RectTransform view = UIKit.Rect("Decks", panel).Stretch(Margin, Margin, HeaderHeight + 8, 24);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear; // drags and the wheel between the decks too
            content = UIKit.Rect("Content", view);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = GameInput.IsTouch ? ScrollRect.MovementType.Elastic : ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            Scrollbar bar = UIKit.VerticalScrollbar(panel, "Scrollbar");
            RectTransform bar_rect = (RectTransform)bar.transform;
            bar_rect.anchorMin = new Vector2(1, 0);
            bar_rect.anchorMax = new Vector2(1, 1);
            bar_rect.pivot = new Vector2(1, 0.5f);
            bar_rect.offsetMin = new Vector2(-12 - UIKit.ScrollbarWidth, 24);
            bar_rect.offsetMax = new Vector2(-12, -HeaderHeight - 8);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        public void ShowFaction(Faction faction)
        {
            if (faction == Faction)
                return;
            EndRename();
            Faction = faction;
            content.anchoredPosition = Vector2.zero;
            List();
        }

        // The faction's decks, read again
        private void List()
        {
            EndRename();
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                GameObject old = content.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            entries.Clear();
            Faction[] factions = CardGrid.HeaderFactions;
            for (int i = 0; i < crests.Count; i++)
            {
                crests[i].transform.Find("Chosen").gameObject.SetActive(factions[i] == Faction);
                crests[i].transform.Find("Shield").GetComponent<Image>().color = new Color(1, 1, 1, factions[i] == Faction ? 1 : 0.5f);
            }

            float width = panel.sizeDelta.x - 2 * Margin, y = 0;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width + Gap) / (MinTileWidth + Gap)));
            Vector2 size = new Vector2((width - (columns - 1) * Gap) / columns, TileHeight);
            List<string> paths = DeckSummary.PathsOf(builder, Faction);

            Section(Faction.LocalName(), ref y);
            // The first place: a new deck, or one from a code
            RectTransform first = Cell("New", 0, columns, size, y);
            float half = (TileHeight - 10) / 2;
            NewButton = NewDeckButton(first, "deck.new", half, 0, MakeNew);
            PasteButton = NewDeckButton(first, "deck.paste", half, half + 10, () => DeckCodeBox.Open(builder));
            int place = 1;
            foreach (string path in paths.Where(path => !OpponentDecks.IsPreset(path)))
                if (AddTile(path, place, columns, size, y))
                    place++;
            y += Mathf.Ceil(place / (float)columns) * (TileHeight + Gap);

            place = 0;
            if (paths.Any(OpponentDecks.IsPreset))
            {
                Section(Loc.T(Loc.UI, "deck.presets"), ref y);
                foreach (string path in paths.Where(OpponentDecks.IsPreset))
                    if (AddTile(path, place, columns, size, y))
                        place++;
                y += Mathf.Ceil(place / (float)columns) * (TileHeight + Gap);
            }
            content.sizeDelta = new Vector2(0, y);
        }

        private void Section(string name, ref float y)
        {
            TextMeshProUGUI text = UIKit.Text(content, name, UIKit.TextStyle.Label, TextAlignmentOptions.MidlineLeft);
            text.fontSize = 25;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -y);
            rect.sizeDelta = new Vector2(0, SectionHeight - 6);
            y += SectionHeight;
        }

        private RectTransform Cell(string name, int place, int columns, Vector2 size, float top)
        {
            return UIKit.Rect(name, content).Place(new Vector2(0, 1),
                new Vector2(place % columns * (size.x + Gap), -top - place / columns * (size.y + Gap)), size, new Vector2(0, 1));
        }

        private static Button NewDeckButton(RectTransform cell, string key, float height, float top, System.Action pressed)
        {
            Button button = UIKit.Button(cell, Loc.T(Loc.UI, key), UIKit.ButtonStyle.Secondary, pressed);
            ((RectTransform)button.transform).Place(new Vector2(0.5f, 1), new Vector2(0, -top), new Vector2(cell.sizeDelta.x, height), new Vector2(0.5f, 1));
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMax = 26;
            label.fontSizeMin = 16;
            return button;
        }

        // A deck: its leader, name, cards and how it stands, the one shown in the builder outlined; false when its file can't
        // be read
        private bool AddTile(string path, int place, int columns, Vector2 size, float top)
        {
            Deck deck = builder.LoadDeckFromPath(path);
            if (deck == null)
                return false;
            UITheme theme = UITheme.Current;
            RectTransform tile = Cell("Deck " + deck.Name, place, columns, size, top);
            Image fill = tile.gameObject.AddComponent<Image>();
            fill.sprite = theme.panelSprite;
            fill.type = Image.Type.Sliced;
            bool shown = DeckStorage.SamePath(path, builder.currentDeckPath);
            Image outline = UIKit.NewImage(tile, "Outline", theme.panelOutline, theme.line);
            outline.rectTransform.Stretch();
            LeaderArt(tile, deck.Leader, new Vector2(12, -12), new Vector2(98, TileHeight - 24));

            float more = GameInput.IsTouch ? 60 : 44;
            const float left = 126;
            TextMeshProUGUI title = Line(tile, deck.Name, UIKit.TextStyle.Body, 28, left, more + 20, 14, 40);
            title.color = theme.textBright;
            Line(tile, Loc.T(Loc.UI, "deck.cards", deck.Cards.Count), UIKit.TextStyle.Caption, 23, left, 16, 58, 32);
            Color color;
            string state = DeckTile.StateOf(builder, deck, path, out color);
            Line(tile, state, UIKit.TextStyle.Caption, 23, left, 16, 98, 34).color = color;

            Button button = tile.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            UIStateColors states = tile.gameObject.AddComponent<UIStateColors>();
            states.Add(fill, theme.panelRaised, UITheme.Shade(theme.panelRaised, 1.35f), UITheme.Shade(theme.panelRaised, 1.6f));
            states.Add(outline, shown ? theme.goldBright : theme.line, shown ? theme.goldBright : theme.gold, theme.goldBright);
            Entry entry = new Entry { Path = path, Deck = deck, State = state, Tile = button, Title = title };
            button.onClick.AddListener(() => Pick(entry));
            entry.More = UIKit.RoundButton(tile, "More", "\u2026", null, () => OpenMenu(entry), more);
            ((RectTransform)entry.More.transform).Place(new Vector2(1, 1), new Vector2(-10, -10), new Vector2(more, more), new Vector2(1, 1));
            entry.More.gameObject.AddComponent<UITooltip>().text = () => Loc.T(Loc.UI, "deck.more");
            entries.Add(entry);
            return true;
        }

        private static TextMeshProUGUI Line(RectTransform tile, string text, UIKit.TextStyle style, float size, float left, float right, float top, float height)
        {
            TextMeshProUGUI line = UIKit.Text(tile, "", style, TextAlignmentOptions.MidlineLeft);
            line.richText = false; // a deck's name is what was typed, or came with a code
            line.text = text;
            line.enableAutoSizing = true;
            line.fontSizeMax = size;
            line.fontSizeMin = 15;
            line.overflowMode = TextOverflowModes.Ellipsis;
            line.rectTransform.Stretch(left, right, top, tile.sizeDelta.y - top - height);
            return line;
        }

        // The upper part of a leader's card, without its name's strip
        public static void LeaderArt(RectTransform parent, int leader, Vector2 top_left, Vector2 size)
        {
            RectTransform window = UIKit.Rect("Leader", parent).Place(new Vector2(0, 1), top_left, size, new Vector2(0, 1));
            window.gameObject.AddComponent<RectMask2D>();
            Image art = UIKit.NewImage(window, "Art", null, Color.white);
            float width = Mathf.Max(size.x, size.y / 1.2f); // the strip starts there
            art.rectTransform.Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(width, width * 1.54f), new Vector2(0.5f, 1));
            CardArt.Show(art, leader);
        }

        //----------------------------------------What the decks do----------------------------------------//
        private void Pick(Entry entry)
        {
            if (renamed != null)
            {
                EndRename();
                return;
            }
            GameAudio.PlaySfx("deck_select");
            Close();
            builder.ShowDeck(entry.Path, Faction);
        }

        private void MakeNew()
        {
            string path = builder.NewDeck(Faction);
            if (path == null)
                return;
            Close();
            builder.ShowDeck(path, Faction, true);
        }

        private void OpenMenu(Entry entry)
        {
            EndRename();
            bool own = !OpponentDecks.IsPreset(entry.Path);
            List<DropMenu.Choice> choices = new List<DropMenu.Choice>();
            if (own)
                choices.Add(new DropMenu.Choice { Name = Loc.T(Loc.UI, "deck.do_rename"), Chosen = () => StartRename(entry) });
            choices.Add(new DropMenu.Choice { Name = Loc.T(Loc.UI, "deck.do_duplicate"), Chosen = () => Duplicate(entry) });
            choices.Add(new DropMenu.Choice { Name = Loc.T(Loc.UI, "deck.do_share"), Chosen = () => Share(entry) });
            if (own)
                choices.Add(new DropMenu.Choice { Name = Loc.T(Loc.UI, "deck.do_delete"), Chosen = () => builder.AskDelete(entry.Path, entry.Deck.Name, Refresh), Danger = true });
            DropMenu.Open(root, (RectTransform)entry.More.transform, choices);
        }

        private void Refresh()
        {
            if (this != null)
                List();
        }

        private void Duplicate(Entry entry)
        {
            string path = builder.Duplicate(entry.Path);
            if (path == null)
                return;
            List();
            Entry copy = entries.FirstOrDefault(each => DeckStorage.SamePath(each.Path, path));
            if (copy == null)
                return;
            UIOverlay.Toast(Loc.T(Loc.UI, "deck.duplicated", copy.Deck.Name));
            Reveal((RectTransform)copy.Tile.transform);
            UIKit.Focus(copy.Tile);
        }

        private void Share(Entry entry)
        {
            string code = DeckCode.Write(entry.Deck);
            Clipboard.Copy(code, Loc.T(Loc.UI, "deck.code_prompt_copy"));
            GameLog.Event(LogCategory.Deck, "deck_shared", "path", entry.Path);
            UIOverlay.Toast(Loc.T(Loc.UI, "deck.code_copied", entry.Deck.Name, Loc.T(Loc.UI, "deck.paste")), 4f);
        }

        // Scrolls just enough for a deck to be seen whole
        private void Reveal(RectTransform tile)
        {
            float view = scroll.viewport.rect.height, tile_top = -tile.anchoredPosition.y;
            float at = Mathf.Clamp(content.anchoredPosition.y, tile_top + tile.sizeDelta.y - view, tile_top);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(at, 0, Mathf.Max(0, content.sizeDelta.y - view)));
        }

        //----------------------------------------A deck's name----------------------------------------//
        // Typed over the name on its tile: Enter (a phone's Done, a click elsewhere) keeps it, Escape leaves it
        private void StartRename(Entry entry)
        {
            RectTransform tile = (RectTransform)entry.Tile.transform;
            Reveal(tile);
            renamed = entry;
            entry.Title.gameObject.SetActive(false);
            entry.More.gameObject.SetActive(false);
            NameField = UIKit.InputField(tile, "Name", Loc.T(Loc.UI, "deck.name"), 26, 12, 12);
            ((RectTransform)NameField.transform).Stretch(116, 10, 8, TileHeight - 8 - 50);
            NameField.characterLimit = DeckRules.MaxNameLength;
            NameField.text = entry.Deck.Name;
            NameField.onFocusSelectAll = true;
            NameField.gameObject.SetActive(true);
            TMP_InputField field = NameField;
            field.onEndEdit.AddListener(typed =>
            {
                if (renamed != entry || field != NameField)
                    return;
                bool keep = !field.wasCanceled && DeckRules.NormalizeDisplayName(typed) != entry.Deck.Name;
                EndRename();
                if (keep && builder.Rename(entry.Path, typed))
                    ListSoon();
            });
            UIKit.Focus(NameField);
            NameField.ActivateInputField();
        }

        private void EndRename()
        {
            if (renamed == null)
                return;
            Entry entry = renamed;
            TMP_InputField field = NameField;
            renamed = null;
            NameField = null;
            renameEnded = Time.frameCount;
            entry.Title.gameObject.SetActive(true);
            entry.More.gameObject.SetActive(true);
            Destroy(field.gameObject); // at the frame's end: this may run inside the field's own events
        }

        // The next frame, the field that asked for it being gone by then
        private bool listSoon;

        private void ListSoon() { listSoon = true; }

        private void Update()
        {
            if (!listSoon)
                return;
            listSoon = false;
            List();
        }
    }
}
