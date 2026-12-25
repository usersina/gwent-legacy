using System;
using System.Collections.Generic;
using Gwent.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gwent.UI
{
    // A small menu of choices opened by a control, under it (above it when there is no room): the orders of the deck
    // builder's lists, what can be done with a deck. Over the whole canvas's other controls, so that a click elsewhere closes
    // it and does nothing more; the arrow keys go through the choices and Enter takes one. One is open at a time.
    public class DropMenu : MonoBehaviour, IPointerDownHandler
    {
        public class Choice
        {
            public string Name;
            public Action Chosen;
            public bool Danger; // deletes something: in the warning colour
        }

        private const float Pad = 8, MinWidth = 300, Gap = 6;

        public static DropMenu Current { get; private set; }

        // The frame a menu was closed on: the Escape or right click that closed it is spent
        public static int ClosedFrame { get; private set; } = -1;

        private readonly List<Button> entries = new List<Button>();
        private Action closed;

        public IReadOnlyList<Button> Entries { get { return entries; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            Current = null;
            ClosedFrame = -1;
        }

        // checked_one: the choice in use, marked (-1: none is, the choices are things to do)
        public static DropMenu Open(RectTransform canvas, RectTransform under, IReadOnlyList<Choice> choices, int checked_one = -1, Action closed = null)
        {
            CloseCurrent();
            UITheme theme = UITheme.Current;
            Image shield = UIKit.NewImage(canvas, "DropMenu", null, Color.clear, true);
            shield.rectTransform.Stretch();
            DropMenu menu = shield.gameObject.AddComponent<DropMenu>();
            menu.closed = closed;
            Current = menu;

            RectTransform panel = UIKit.Panel(shield.transform, "Panel", true);
            float height = GameInput.IsTouch ? 68 : 52, width = MinWidth, indent = checked_one >= 0 ? 56 : 24;
            for (int i = 0; i < choices.Count; i++)
            {
                Choice choice = choices[i];
                Image fill = UIKit.NewImage(panel, "Choice " + choice.Name, theme.panelSprite, Color.clear, true);
                RectTransform row = fill.rectTransform;
                row.anchorMin = new Vector2(0, 1);
                row.anchorMax = new Vector2(1, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.anchoredPosition = new Vector2(0, -Pad - i * height);
                row.sizeDelta = new Vector2(-2 * Pad, height);
                TextMeshProUGUI label = UIKit.Text(row, choice.Name, UIKit.TextStyle.Body, TextAlignmentOptions.MidlineLeft);
                label.fontSize = GameInput.IsTouch ? 32 : 28;
                label.rectTransform.Stretch(indent, 20, 0, 2);
                width = Mathf.Max(width, label.GetPreferredValues(label.text).x + indent + 20 + 2 * Pad + 8);
                if (i == checked_one)
                {
                    Image check = UIKit.NewImage(row, "Check", theme.iconCheck, theme.goldBright);
                    check.preserveAspect = true;
                    check.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(32, 32));
                }
                Button entry = fill.gameObject.AddComponent<Button>();
                entry.transition = Selectable.Transition.None;
                UIStateColors states = fill.gameObject.AddComponent<UIStateColors>();
                states.Add(fill, UITheme.WithAlpha(theme.gold, 0), UITheme.WithAlpha(theme.gold, 0.16f), UITheme.WithAlpha(theme.gold, 0.28f));
                Color lit = choice.Danger ? theme.danger : theme.goldBright;
                states.Add(label, choice.Danger || i == checked_one ? lit : theme.text, lit, lit);
                entry.onClick.AddListener(() =>
                {
                    GameAudio.PlaySfx("ui_click");
                    menu.Close();
                    choice.Chosen();
                });
                menu.entries.Add(entry);
            }
            for (int i = 0; i < choices.Count; i++)
                menu.entries[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = menu.entries[(i + choices.Count - 1) % choices.Count],
                    selectOnDown = menu.entries[(i + 1) % choices.Count],
                };

            Vector3[] corners = new Vector3[4];
            under.GetWorldCorners(corners);
            Vector2 low = (Vector2)canvas.InverseTransformPoint((corners[0] + corners[3]) / 2) - canvas.rect.center;
            Vector2 high = (Vector2)canvas.InverseTransformPoint((corners[1] + corners[2]) / 2) - canvas.rect.center;
            Vector2 size = new Vector2(width, choices.Count * height + 2 * Pad), half = canvas.rect.size / 2;
            bool above = low.y - Gap - size.y < -half.y && high.y + Gap + size.y <= half.y;
            float x = Mathf.Clamp(low.x, -half.x + size.x / 2 + Pad, half.x - size.x / 2 - Pad);
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(x, above ? high.y + Gap : low.y - Gap), size, new Vector2(0.5f, above ? 0 : 1));
            UIKit.Focus(menu.entries[Mathf.Max(0, checked_one)]);
            return menu;
        }

        public static void CloseCurrent()
        {
            if (Current != null)
                Current.Close();
        }

        public void Close()
        {
            if (Current != this)
                return;
            Current = null;
            ClosedFrame = Time.frameCount;
            Destroy(gameObject);
            if (closed != null)
                closed();
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null; // gone with its scene or the dialog it was over
        }

        // The press itself (left or right), whatever is under the pointer
        public void OnPointerDown(PointerEventData eventData) { Close(); }
    }
}
