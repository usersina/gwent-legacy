using System;
using System.Collections.Generic;

namespace Gwent.Rules
{
    // How a list of the deck builder is sorted (the player's choice, for each list)
    public enum CardSortOrder { StrongestFirst, WeakestFirst, Name }

    public static class CardSort
    {
        // The cards in that order. By strength, the cards without any (special cards) come last either way, and equal cards
        // go by id, which keeps a family together. name: a card's name as the player reads it.
        public static List<Card> Sorted(IEnumerable<Card> cards, CardSortOrder order, Func<Card, string> name)
        {
            List<Card> sorted = new List<Card>(cards);
            if (order == CardSortOrder.Name)
            {
                Dictionary<int, string> names = new Dictionary<int, string>(); // read once a card, not once a comparison
                foreach (Card card in sorted)
                    names[card._id] = CardSearch.Fold(name(card));
                sorted.Sort((a, b) =>
                {
                    int by_name = string.CompareOrdinal(names[a._id], names[b._id]);
                    return by_name != 0 ? by_name : a._id.CompareTo(b._id);
                });
                return sorted;
            }
            int direction = order == CardSortOrder.StrongestFirst ? -1 : 1;
            sorted.Sort((a, b) =>
            {
                if (a.IsUnit != b.IsUnit)
                    return a.IsUnit ? -1 : 1;
                int by_strength = a.IsUnit ? direction * a.strength.CompareTo(b.strength) : 0;
                return by_strength != 0 ? by_strength : a._id.CompareTo(b._id);
            });
            return sorted;
        }
    }
}
