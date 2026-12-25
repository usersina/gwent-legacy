using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Gwent.Rules
{
    // A deck as a short text to share ("GL1-AAUz..."): its faction, leader, cards and name. After the version's prefix,
    // base64 with - and _ (safe in a chat or a link) of: the faction (its place in Factions.Playable), the leader, the number
    // of card entries, each entry (the step from the card id before, and its copies), the name (UTF-8, its length first), and
    // a checksum, so that a code cut short or mistyped is refused rather than read as another deck. Numbers take 7 bits a
    // byte. A code is someone else's text: whatever it holds, reading it only ever gives a deck or a reason why not.
    public static class DeckCode
    {
        public const string Prefix = "GL1-";

        public enum Problem { None, NoCode, Damaged, Newer }

        private const int CopiesBits = 3;                // an entry's low bits: its copies less one (more: another entry)
        private const int MaxPerEntry = 1 << CopiesBits;
        private const int MaxCards = 500;                // no deck comes near; a made-up code can't ask for millions
        private const int MaxNameBytes = DeckRules.MaxNameLength * 4;
        private const int MaxLength = 4000;

        // Found anywhere in what was pasted: a chat message may have words around it
        private static readonly Regex Pattern = new Regex(@"(?<![A-Za-z0-9_-])GL(\d{1,4})-([A-Za-z0-9_-]+)", RegexOptions.CultureInvariant);

        public static string Write(Deck deck)
        {
            List<byte> bytes = new List<byte>();
            Put(bytes, Array.IndexOf(Factions.Playable, deck.Faction));
            Put(bytes, deck.Leader);
            List<int> entries = new List<int>();
            int previous = 0;
            foreach (IGrouping<int, int> group in deck.Cards.GroupBy(id => id).OrderBy(group => group.Key))
                for (int left = group.Count(); left > 0; left -= MaxPerEntry)
                {
                    entries.Add((group.Key - previous) << CopiesBits | (Math.Min(left, MaxPerEntry) - 1));
                    previous = group.Key;
                }
            Put(bytes, entries.Count);
            foreach (int entry in entries)
                Put(bytes, entry);
            byte[] name = Encoding.UTF8.GetBytes(DeckRules.NormalizeDisplayName(deck.Name));
            Put(bytes, name.Length);
            bytes.AddRange(name);
            int sum = Checksum(bytes, bytes.Count);
            bytes.Add((byte)(sum >> 8));
            bytes.Add((byte)sum);
            return Prefix + Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        // The deck of the first code in a text, as the code tells it (Fit makes it one the deck builder can hold); null, and
        // why, when there is none
        public static Deck Read(string text, out Problem problem)
        {
            problem = Problem.NoCode;
            if (string.IsNullOrEmpty(text) || text.Length > MaxLength)
                return null;
            System.Text.RegularExpressions.Match code = Pattern.Match(text);
            if (!code.Success)
                return null;
            if (code.Groups[1].Value != "1")
            {
                problem = Problem.Newer;
                return null;
            }
            problem = Problem.Damaged;
            byte[] bytes;
            try
            {
                string body = code.Groups[2].Value.Replace('-', '+').Replace('_', '/');
                bytes = Convert.FromBase64String(body.PadRight((body.Length + 3) / 4 * 4, '='));
            }
            catch (FormatException)
            {
                return null;
            }
            int end = bytes.Length - 2; // the checksum
            if (end < 0 || (bytes[end] << 8 | bytes[end + 1]) != Checksum(bytes, end))
                return null;

            int at = 0, faction, leader, count, length;
            if (!Take(bytes, end, ref at, out faction) || faction >= Factions.Playable.Length || !Take(bytes, end, ref at, out leader)
                || !Take(bytes, end, ref at, out count) || count > MaxCards)
                return null;
            Deck deck = new Deck { Faction = Factions.Playable[faction], Leader = leader };
            long id = 0;
            for (int i = 0; i < count; i++)
            {
                int entry;
                if (!Take(bytes, end, ref at, out entry))
                    return null;
                id += entry >> CopiesBits;
                int copies = (entry & MaxPerEntry - 1) + 1;
                if (id > int.MaxValue || deck.Cards.Count + copies > MaxCards)
                    return null;
                deck.Cards.AddRange(Enumerable.Repeat((int)id, copies));
            }
            if (!Take(bytes, end, ref at, out length) || length > MaxNameBytes || at + length != end)
                return null;
            deck.Name = DeckRules.NormalizeDisplayName(Encoding.UTF8.GetString(bytes, at, length));
            problem = Problem.None;
            return deck;
        }

        // Makes a deck read from a code one that can be kept: without the cards that are not its faction's, unknown here, or
        // beyond the copies there are (in the story, those owned), and with a leader that can lead it. How many cards went.
        public static int Fit(Deck deck, CardDatabase db, ICardSupply supply = null)
        {
            int before = deck.Cards.Count;
            Card card;
            deck.Cards = deck.Cards.Where(id => db.TryGet(id, out card) && DeckRules.Fits(card, deck.Faction)).ToList();
            DeckRules.Sanitize(deck, db, supply);
            return before - deck.Cards.Count;
        }

        private static void Put(List<byte> bytes, int number)
        {
            for (uint left = (uint)Math.Max(0, number); ; left >>= 7)
            {
                bytes.Add((byte)(left < 128 ? left : left & 127 | 128));
                if (left < 128)
                    return;
            }
        }

        private static bool Take(byte[] bytes, int end, ref int at, out int number)
        {
            number = 0;
            for (int shift = 0; shift < 28 && at < end; shift += 7)
            {
                byte next = bytes[at++];
                number |= (next & 127) << shift;
                if (next < 128)
                    return true;
            }
            return false;
        }

        // CRC-16 (CCITT)
        private static int Checksum(IReadOnlyList<byte> bytes, int count)
        {
            int sum = 0xFFFF;
            for (int i = 0; i < count; i++)
            {
                sum ^= bytes[i] << 8;
                for (int bit = 0; bit < 8; bit++)
                    sum = ((sum & 0x8000) != 0 ? sum << 1 ^ 0x1021 : sum << 1) & 0xFFFF;
            }
            return sum;
        }
    }
}
