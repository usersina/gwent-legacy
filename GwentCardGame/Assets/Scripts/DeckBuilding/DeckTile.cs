using System.Linq;
using Gwent.Core;
using Gwent.Rules;
using Gwent.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gwent.DeckBuilding
{
    // The deck shown, in the middle column: its name and how it stands (used in battle, ready, what it still needs). A click
    // opens the deck library (DeckLibrary).
    public class DeckTile : MonoBehaviour
    {
        private const float Height = 84, IconSide = 78;

        public Button Button { get; private set; }
        public string NameShown { get { return title.text; } }
        public string StateShown { get { return state.text; } }

        private DeckBuilder builder;
        private TextMeshProUGUI title, state;

        public static DeckTile On(RectTransform place, DeckBuilder builder)
        {
            UITheme theme = UITheme.Current;
            DeckTile tile = place.gameObject.AddComponent<DeckTile>();
            tile.builder = builder;
            place.sizeDelta = new Vector2(place.sizeDelta.x, Height);
            Image fill = place.gameObject.AddComponent<Image>();
            fill.sprite = theme.panelSprite;
            fill.type = Image.Type.Sliced;
            Image outline = UIKit.NewImage(place, "Outline", theme.panelOutline, theme.line);
            outline.rectTransform.Stretch();
            tile.title = UIKit.Text(place, "", UIKit.TextStyle.Body, TextAlignmentOptions.BottomLeft);
            tile.title.rectTransform.Stretch(16, IconSide, 6, 38);
            tile.state = UIKit.Text(place, "", UIKit.TextStyle.Caption, TextAlignmentOptions.TopLeft);
            tile.state.rectTransform.Stretch(16, IconSide, 48, 6);
            foreach ((TextMeshProUGUI text, float size) in new[] { (tile.title, 27f), (tile.state, 21f) })
            {
                text.richText = false; // the name is what was typed, or came with a code
                text.enableAutoSizing = true;
                text.fontSizeMax = size;
                text.fontSizeMin = 13;
                text.overflowMode = TextOverflowModes.Ellipsis;
            }
            // What it opens: the decks
            Image icon = UIKit.NewImage(place, "Icon", theme.iconDeck, theme.gold);
            icon.preserveAspect = true;
            icon.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-IconSide / 2, 11), new Vector2(38, 38));
            TextMeshProUGUI decks = UIKit.Text(place, Loc.T(Loc.UI, "deck.decks"), UIKit.TextStyle.Caption, TextAlignmentOptions.Center);
            decks.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-IconSide / 2, -22), new Vector2(IconSide - 10, 24));
            decks.enableAutoSizing = true;
            decks.fontSizeMax = 19;
            decks.fontSizeMin = 12;

            tile.Button = place.gameObject.AddComponent<Button>();
            tile.Button.transition = Selectable.Transition.None;
            tile.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            UIStateColors states = place.gameObject.AddComponent<UIStateColors>();
            states.Add(fill, theme.panelRaised, UITheme.Shade(theme.panelRaised, 1.35f), UITheme.Shade(theme.panelRaised, 1.6f));
            states.Add(outline, UITheme.WithAlpha(theme.gold, 0.7f), theme.goldBright, theme.goldBright);
            states.Add(icon, theme.gold, theme.goldBright, theme.goldBright);
            states.Add(decks, theme.gold, theme.goldBright, theme.goldBright);
            tile.Button.onClick.AddListener(() =>
            {
                GameAudio.PlaySfx("ui_click");
                DeckLibrary.Open(builder);
            });
            place.gameObject.AddComponent<UITooltip>().text = () => Loc.T(Loc.UI, "deck.decks_open");
            return tile;
        }

        public void Show()
        {
            if (!builder.HasDeck)
            {
                title.text = Loc.T(Loc.UI, "deck.none");
                state.text = Loc.T(Loc.UI, "deck.none_hint");
                state.color = UITheme.Current.textMuted;
                return;
            }
            title.text = builder.my_deck.Name;
            Color color;
            string stands = StateOf(builder, builder.my_deck, builder.currentDeckPath, out color);
            state.text = builder.ShowsPreset ? Loc.T(Loc.UI, "deck.preset") + " · " + stands : stands;
            state.color = color;
        }

        // How a deck stands, in a few words and their colour: used in battle, ready, or what it needs first (path: null for a
        // deck not saved yet)
        public static string StateOf(DeckBuilder builder, Deck deck, string path, out Color color)
        {
            UITheme theme = UITheme.Current;
            if (builder.IsDeckValid(deck))
            {
                bool used = DeckStorage.SamePath(DeckStorage.BattleDeckPath, path);
                color = used ? theme.goldBright : theme.ready;
                return Loc.T(Loc.UI, used ? "deck.state_used" : "deck.state_ready");
            }
            color = theme.danger;
            int units = DeckRules.UnitsMissing(deck, builder.Db), specials = DeckRules.SpecialsOver(deck, builder.Db);
            if (units > 0)
                return units == 1 ? Loc.T(Loc.UI, "deck.state_unit") : Loc.T(Loc.UI, "deck.state_units", units);
            if (specials > 0)
                return Loc.T(Loc.UI, "deck.state_specials", specials);
            return DeckRules.Validate(deck, builder.Db).FirstOrDefault() ?? DeckContext.Story.DeckProblem(deck);
        }
    }
}
