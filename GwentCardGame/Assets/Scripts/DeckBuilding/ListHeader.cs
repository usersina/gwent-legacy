using System;
using System.Collections.Generic;
using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        public IReadOnlyList<Button> SortEntries { get { return entries; } }
        public bool SortMenuOpen { get { return menu != null; } }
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
        private GameObject menu;
        private readonly List<Button> entries = new List<Button>();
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

        // The orders under the line, the one in use checked; a click anywhere else (or Escape) closes them. Over the whole
        // screen's other controls, so that such a click does nothing more.
        public void OpenSortMenu()
        {
            if (SortMenuOpen)
                return;
            UITheme theme = UITheme.Current;
            RectTransform canvas = (RectTransform)grid.GetComponentInParent<Canvas>().rootCanvas.transform;
            Image shield = UIKit.NewImage(canvas, "SortMenu", null, Color.clear, true);
            shield.rectTransform.Stretch();
            shield.gameObject.AddComponent<PressToClose>().close = CloseSortMenu;
            menu = shield.gameObject;

            RectTransform panel = UIKit.Panel(shield.transform, "Panel", true);
            float height = Touch(52, 68), width = 0;
            const float pad = 8;
            for (int i = 0; i < Orders.Length; i++)
            {
                CardSortOrder order = Orders[i];
                Image fill = UIKit.NewImage(panel, "Order " + order, theme.panelSprite, Color.clear, true);
                RectTransform row = fill.rectTransform;
                row.anchorMin = new Vector2(0, 1);
                row.anchorMax = new Vector2(1, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -pad - i * height);
                row.sizeDelta = new Vector2(-2 * pad, height);
                bool chosen = order == Order;
                TextMeshProUGUI label = UIKit.Text(row, Loc.T(Loc.UI, OrderNames[(int)order]), UIKit.TextStyle.Body, TextAlignmentOptions.MidlineLeft);
                label.fontSize = Touch(28, 32);
                label.rectTransform.Stretch(56, 20, 0, 2);
                width = Mathf.Max(width, label.GetPreferredValues(label.text).x + 56 + 20 + 2 * pad + 8);
                if (chosen)
                {
                    Image check = UIKit.NewImage(row, "Check", theme.iconCheck, theme.goldBright);
                    check.preserveAspect = true;
                    check.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(32, 32));
                }
                Button entry = fill.gameObject.AddComponent<Button>();
                entry.transition = Selectable.Transition.None;
                UIStateColors states = fill.gameObject.AddComponent<UIStateColors>();
                states.Add(fill, UITheme.WithAlpha(theme.gold, 0), UITheme.WithAlpha(theme.gold, 0.16f), UITheme.WithAlpha(theme.gold, 0.28f));
                states.Add(label, chosen ? theme.goldBright : theme.text, theme.goldBright, theme.goldBright);
                entry.onClick.AddListener(() => Choose(order));
                entries.Add(entry);
            }
            // The arrow keys go through the entries, and Enter takes one
            for (int i = 0; i < entries.Count; i++)
                entries[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = entries[(i + entries.Count - 1) % entries.Count],
                    selectOnDown = entries[(i + 1) % entries.Count],
                };
            Vector3[] corners = new Vector3[4];
            ((RectTransform)SortButton.transform).GetWorldCorners(corners);
            Vector2 under = canvas.InverseTransformPoint((corners[0] + corners[3]) / 2);
            panel.Place(new Vector2(0.5f, 0.5f), under - canvas.rect.center - new Vector2(0, 6), new Vector2(Mathf.Max(width, 300), Orders.Length * height + 2 * pad), new Vector2(0.5f, 1));
            PointChevron(true);
            UIKit.Focus(entries[Array.IndexOf(Orders, Order)]);
        }

        public void CloseSortMenu()
        {
            if (menu == null)
                return;
            Destroy(menu);
            menu = null;
            entries.Clear();
            PointChevron(false);
        }

        // Down while the menu is closed, up while it is open
        private void PointChevron(bool up)
        {
            if (chevron != null)
                chevron.localRotation = Quaternion.Euler(0, 0, up ? 90 : -90);
        }

        private void Choose(CardSortOrder order)
        {
            GameAudio.PlaySfx("ui_click");
            CloseSortMenu();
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

        // Takes the press itself (left or right), whatever is under the pointer
        private class PressToClose : MonoBehaviour, IPointerDownHandler
        {
            public Action close;
            public void OnPointerDown(PointerEventData eventData) { close(); }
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
            RectTransform box = UIKit.Rect("SearchBox", title.transform.parent)
                .Place(new Vector2(0.5f, 0.5f), TitlePlace, new Vector2(SearchWidth, height));
            box.gameObject.SetActive(false); // set up before it wakes
            box.SetSiblingIndex(title.transform.GetSiblingIndex() + 1);
            Image fill = box.gameObject.AddComponent<Image>();
            fill.sprite = theme.panelSprite;
            fill.type = Image.Type.Sliced;
            fill.color = new Color(0.04f, 0.03f, 0.02f, 0.85f);
            UIKit.NewImage(box, "Outline", theme.panelOutline, theme.gold).rectTransform.Stretch();
            Image glass = UIKit.NewImage(box, "Icon", theme.iconSearch, theme.textMuted);
            glass.preserveAspect = true;
            glass.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(34, 34));

            RectTransform area = UIKit.Rect("Text Area", box).Stretch(56, close_size + 20, 4, 4);
            area.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI hint = UIKit.Text(area, Loc.T(Loc.UI, "deck.search_hint"), UIKit.TextStyle.Body, TextAlignmentOptions.MidlineLeft);
            hint.color = theme.textMuted;
            TextMeshProUGUI text = UIKit.Text(area, "", UIKit.TextStyle.Body, TextAlignmentOptions.MidlineLeft);
            text.color = theme.textBright;
            text.richText = false;
            hint.fontSize = text.fontSize = 28;
            hint.rectTransform.Stretch();
            text.rectTransform.Stretch();

            SearchField = box.gameObject.AddComponent<TMP_InputField>();
            SearchField.textViewport = area;
            SearchField.textComponent = text;
            SearchField.placeholder = hint;
            SearchField.fontAsset = text.font;
            SearchField.pointSize = 28;
            SearchField.richText = false;
            SearchField.lineType = TMP_InputField.LineType.SingleLine;
            SearchField.characterLimit = MaxQueryLength;
            SearchField.customCaretColor = true;
            SearchField.caretColor = theme.goldBright;
            SearchField.caretWidth = 2;
            SearchField.selectionColor = UITheme.WithAlpha(theme.gold, 0.35f);
            SearchField.navigation = new Navigation { mode = Navigation.Mode.None };
            SearchField.shouldHideMobileInput = false;
            SearchField.shouldHideSoftKeyboard = false;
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
