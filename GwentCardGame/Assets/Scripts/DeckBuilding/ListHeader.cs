using System;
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
    // What stands over a card list of the deck builder (CardGrid makes one for each column): its title, with a magnifier
    // that turns it into a search box, and under it the line saying what is listed and in which order ("All Cards,
    // strongest first"), which opens the menu of orders. Also what the list says when a search finds nothing in the tab.
    // Each column has its own order and its own search.
    public class ListHeader : MonoBehaviour
    {
        private const float ColumnWidth = 650;
        private const float SearchWidth = 590; // clear of the faction's ability, between the columns
        private const float SearchDelay = 0.12f; // after the last letter typed: the list is made anew once, not per letter
        private const int MaxQueryLength = 40;

        private static readonly CardSortOrder[] Orders = { CardSortOrder.StrongestFirst, CardSortOrder.WeakestFirst, CardSortOrder.Name };
        private static readonly string[] OrderNames = { "deck.sort_strongest", "deck.sort_weakest", "deck.sort_name" };

        public Button SortButton { get; private set; }
        public Button SearchButton { get; private set; }
        public Button CloseSearchButton { get; private set; }
        public Button ShowAllButton { get; private set; }
        public TMP_InputField SearchField { get; private set; }

        // The menu of orders while it is open, its entries in the order they show
        public IReadOnlyList<Button> SortEntries { get { return menu != null ? menu.Entries : Array.Empty<Button>(); } }
        public bool SortMenuOpen { get { return menu != null && DropMenu.Current == menu; } }
        public bool SearchOpen { get { return SearchField != null && SearchField.gameObject.activeSelf; } }

        // What the list is searched for ("" for nothing)
        public string Query { get; private set; } = "";
        public CardSortOrder Order { get; private set; }

        private CardGrid grid;
        private bool deck;
        private GameObject title;
        private TextMeshProUGUI titleText;
        private string placedBy;            // the title the magnifier stands beside
        private TextMeshProUGUI line;       // the scene's subtitle
        private RectTransform chevron;
        private DropMenu menu;
        private RectTransform note;         // over the empty list: no matches
        private TextMeshProUGUI noteText;
        private float searchAt = -1;

        private static float Touch(float mouse, float finger) { return GameInput.IsTouch ? finger : mouse; }

        public static ListHeader On(CardGrid grid)
        {
            ListHeader header = grid.gameObject.AddComponent<ListHeader>();
            header.grid = grid;
            header.deck = grid.CompareTag("Player");
            header.Order = header.deck ? GameSettings.DeckOrder : GameSettings.CollectionOrder;
            header.title = grid.transform.Find("Title").gameObject;
            header.titleText = header.title.GetComponent<TextMeshProUGUI>();
            header.AddSortLine();
            header.AddMagnifier();
            return header;
        }

        private void Update()
        {
            if (placedBy != titleText.text)
                PlaceMagnifier();
            if (searchAt >= 0 && Time.unscaledTime >= searchAt)
                Search(SearchField.text);
        }

        private void OnDestroy()
        {
            CloseSortMenu();
        }

        //----------------------------------------The order----------------------------------------//
        private void AddSortLine()
        {
            UITheme theme = UITheme.Current;
            line = grid.subtitle;
            RectTransform text = line.rectTransform;
            Image fill = UIKit.NewImage(text.parent, "SortLine", theme.panelSprite, Color.clear, true);
            RectTransform rect = fill.rectTransform;
            rect.SetSiblingIndex(text.GetSiblingIndex());
            rect.Place(new Vector2(0.5f, 0.5f), text.anchoredPosition, new Vector2(ColumnWidth, Touch(40, 50)));
            text.SetParent(rect, false);
            text.Stretch(16, 44);
            line.alignment = TextAlignmentOptions.Midline;
            line.raycastTarget = false;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.enableAutoSizing = true; // a long tab and order, in another language
            line.fontSizeMax = line.fontSize;
            line.fontSizeMin = 18;

            Image arrow = UIKit.NewImage(rect, "Chevron", theme.chevronRight, theme.goldBright);
            arrow.preserveAspect = true;
            chevron = arrow.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(26, 26));
            PointChevron(false);

            SortButton = fill.gameObject.AddComponent<Button>();
            SortButton.transition = Selectable.Transition.None;
            SortButton.navigation = new Navigation { mode = Navigation.Mode.None };
            UIStateColors states = fill.gameObject.AddComponent<UIStateColors>();
            states.Add(fill, UITheme.WithAlpha(theme.gold, 0), UITheme.WithAlpha(theme.gold, 0.14f), UITheme.WithAlpha(theme.gold, 0.24f));
            SortButton.onClick.AddListener(() =>
            {
                GameAudio.PlaySfx("ui_click");
                OpenSortMenu();
            });
        }

        // "All Cards, strongest first", as wide as its words
        public void Describe(string tab)
        {
            string order = Loc.T(Loc.UI, OrderNames[(int)Order]);
            order = char.ToLower(order[0], Loc.Culture) + order.Substring(1);
            line.text = Loc.T(Loc.UI, "deck.sort_line", tab, "<color=#" + ColorUtility.ToHtmlStringRGB(UITheme.Current.goldBright) + ">" + order + "</color>");
            RectTransform rect = (RectTransform)SortButton.transform;
            line.fontSize = line.fontSizeMax;
            rect.sizeDelta = new Vector2(Mathf.Min(ColumnWidth, line.GetPreferredValues(line.text, float.PositiveInfinity, 0).x + 64), rect.sizeDelta.y);
        }

        // The orders under the line, the one in use checked
        public void OpenSortMenu()
        {
            if (SortMenuOpen)
                return;
            menu = DropMenu.Open((RectTransform)grid.GetComponentInParent<Canvas>().rootCanvas.transform, (RectTransform)SortButton.transform,
                Orders.Select(order => new DropMenu.Choice { Name = Loc.T(Loc.UI, OrderNames[(int)order]), Chosen = () => Choose(order) }).ToList(),
                Array.IndexOf(Orders, Order), () => PointChevron(false));
            PointChevron(true);
        }

        public void CloseSortMenu()
        {
            if (menu != null)
                menu.Close();
        }

        // Down while the menu is closed, up while it is open
        private void PointChevron(bool up)
        {
            if (chevron != null)
                chevron.localRotation = Quaternion.Euler(0, 0, up ? 90 : -90);
        }

        private void Choose(CardSortOrder order)
        {
            if (order == Order)
                return;
            Order = order;
            if (deck)
                GameSettings.DeckOrder = order;
            else
                GameSettings.CollectionOrder = order;
            GameLog.Event(LogCategory.Deck, "sorted", "list", deck ? "deck" : "collection", "order", order);
            grid.Select(grid.selectedTab);
        }

        //----------------------------------------The search----------------------------------------//
        private Vector2 TitlePlace { get { return ((RectTransform)title.transform).anchoredPosition; } }

        private void AddMagnifier()
        {
            float size = Touch(44, 56);
            SearchButton = UIKit.RoundButton(title.transform.parent, "SearchBtn", null, UITheme.Current.iconSearch, OpenSearch, size);
            SearchButton.navigation = new Navigation { mode = Navigation.Mode.None };
            SearchButton.gameObject.AddComponent<UITooltip>().text = () => Loc.T(Loc.UI, deck ? "deck.search_deck" : "deck.search_collection");
        }

        // Beside the title's words, which the deck builder translates as the scene starts
        private void PlaceMagnifier()
        {
            placedBy = titleText.text;
            float size = Touch(44, 56), words = titleText.GetPreferredValues().x;
            ((RectTransform)SearchButton.transform).Place(new Vector2(0.5f, 0.5f),
                TitlePlace + new Vector2(Mathf.Min(words / 2 + 20 + size / 2, (SearchWidth - size) / 2), 0), new Vector2(size, size));
        }

        // The title gives way to the search box, ready to type in
        public void OpenSearch()
        {
            if (SearchField == null)
                MakeSearchField();
            title.SetActive(false);
            SearchButton.gameObject.SetActive(false);
            SearchField.gameObject.SetActive(true);
            UIKit.Focus(SearchField);
            SearchField.ActivateInputField();
        }

        // The title back, and the whole tab listed again
        public void CloseSearch()
        {
            if (!SearchOpen)
                return;
            SearchField.DeactivateInputField();
            SearchField.SetTextWithoutNotify("");
            SearchField.gameObject.SetActive(false);
            title.SetActive(true);
            SearchButton.gameObject.SetActive(true);
            Search("");
        }

        private void Search(string query)
        {
            searchAt = -1;
            if (query == Query)
                return;
            Query = query;
            grid.Select(grid.selectedTab);
        }

        private void MakeSearchField()
        {
            UITheme theme = UITheme.Current;
            float height = Touch(52, 60), close_size = Touch(36, 48);
            SearchField = UIKit.InputField(title.transform.parent, "SearchBox", Loc.T(Loc.UI, "deck.search_hint"), 28, 56, close_size + 20);
            SearchField.characterLimit = MaxQueryLength;
            RectTransform box = ((RectTransform)SearchField.transform).Place(new Vector2(0.5f, 0.5f), TitlePlace, new Vector2(SearchWidth, height));
            box.SetSiblingIndex(title.transform.GetSiblingIndex() + 1);
            Image glass = UIKit.NewImage(box, "Icon", theme.iconSearch, theme.textMuted);
            glass.preserveAspect = true;
            glass.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(34, 34));
            SearchField.onValueChanged.AddListener(_ => searchAt = Time.unscaledTime + SearchDelay);

            CloseSearchButton = UIKit.RoundButton(box, "Close", "\u00D7", null, CloseSearch, close_size);
            CloseSearchButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)CloseSearchButton.transform).Place(new Vector2(1, 0.5f), new Vector2(-close_size / 2 - 8, 0), new Vector2(close_size, close_size));
        }

        //----------------------------------------Nothing found----------------------------------------//
        // Over a list a search left empty: that the tab has no match, with a button to the ones elsewhere (in_all: how many
        // all cards have; 0: none at all). found: the list has cards, the note goes.
        public void ShowMatches(bool found, string tab, int in_all)
        {
            if (note != null)
                Destroy(note.gameObject);
            note = null;
            ShowAllButton = null;
            if (found || CardSearch.IsEmpty(Query))
                return;
            RectTransform view = (RectTransform)grid.cardsArea.GetComponentInParent<ScrollRect>().transform;
            note = UIKit.Rect("NoMatches", view.parent).Place(new Vector2(0.5f, 0.5f), view.anchoredPosition, new Vector2(ColumnWidth, 200));
            noteText = UIKit.Text(note, in_all > 0 ? Loc.T(Loc.UI, "deck.search_none_tab", tab) : Loc.T(Loc.UI, "deck.search_none", Query.Trim()),
                UIKit.TextStyle.Label, TextAlignmentOptions.Midline);
            noteText.richText = false; // what was typed, as it was
            noteText.textWrappingMode = TextWrappingModes.Normal;
            noteText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 46), new Vector2(ColumnWidth - 60, 90));
            if (in_all <= 0)
                return;
            string label = Loc.T(Loc.UI, "deck.search_show_all", in_all);
            ShowAllButton = UIKit.Button(note, label, UIKit.ButtonStyle.Secondary, () => grid.HandleClick(0));
            TextMeshProUGUI words = ShowAllButton.GetComponentInChildren<TextMeshProUGUI>();
            words.fontSize = 24;
            ((RectTransform)ShowAllButton.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -36),
                new Vector2(Mathf.Min(ColumnWidth - 40, words.GetPreferredValues(label).x + 60), Touch(56, 68)));
        }
    }
}
