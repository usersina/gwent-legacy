using System;
using System.Globalization;
using System.Text;

namespace Gwent.Rules
{
    // The deck builder's search: every word typed must be in the card's name (anywhere) or begin a word of its ability's
    // name or text. Letter case and accents don't matter ("medico" finds "Médico"). Chinese has no spaces between its words: there,
    // a word of the ability may begin anywhere.
    public static class CardSearch
    {
        // Ability texts are long: a word shorter than this would be in nearly all of them
        public const int MinAbilityLetters = 3;

        // A Chinese word says as much in two characters
        public const int MinAbilityCharacters = 2;

        public static bool Matches(string query, string name, string ability)
        {
            string folded_name = Fold(name), folded_ability = Fold(ability);
            foreach (string word in Words(query))
                if (folded_name.IndexOf(word, StringComparison.Ordinal) < 0
                    && (word.Length < (IsChinese(word[0]) ? MinAbilityCharacters : MinAbilityLetters) || !BeginsAWord(folded_ability, word)))
                    return false;
            return true;
        }

        public static bool IsEmpty(string query)
        {
            return Words(query).Length == 0;
        }

        // The name with the parts the query found in it between the two marks
        public static string Highlight(string name, string query, string open, string close)
        {
            if (string.IsNullOrEmpty(name))
                return name;
            string folded = Fold(name);
            bool[] found = new bool[name.Length];
            foreach (string word in Words(query))
                for (int at = folded.IndexOf(word, StringComparison.Ordinal); at >= 0; at = folded.IndexOf(word, at + 1, StringComparison.Ordinal))
                    for (int i = 0; i < word.Length; i++)
                        found[at + i] = true;
            StringBuilder marked = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (found[i] && (i == 0 || !found[i - 1]))
                    marked.Append(open);
                marked.Append(name[i]);
                if (found[i] && (i == name.Length - 1 || !found[i + 1]))
                    marked.Append(close);
            }
            return marked.ToString();
        }

        // Small letters without their accents, one for each letter of the text (a match is at the same place in both)
        public static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            char[] folded = text.ToCharArray();
            for (int i = 0; i < folded.Length; i++)
            {
                char c = char.ToLowerInvariant(folded[i]);
                if (c == '\u2019')
                    c = '\'';
                else if (c > 127 && c != '\u0439' && !char.IsSurrogate(c)) // the Russian short i is a letter of its own
                {
                    string parts = c.ToString().Normalize(NormalizationForm.FormD);
                    if (CharUnicodeInfo.GetUnicodeCategory(parts[0]) != UnicodeCategory.NonSpacingMark)
                        c = parts[0];
                }
                folded[i] = c;
            }
            return new string(folded);
        }

        private static string[] Words(string query)
        {
            return Fold(query).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool BeginsAWord(string text, string word)
        {
            for (int at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
                if (at == 0 || !char.IsLetterOrDigit(text[at - 1]) || IsChinese(word[0]) || IsChinese(text[at - 1]))
                    return true;
            return false;
        }

        // The CJK ideographs in common use
        private static bool IsChinese(char c)
        {
            return c >= '\u3400' && c <= '\u9FFF';
        }
    }
}
