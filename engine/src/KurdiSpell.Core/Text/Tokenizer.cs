using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KurdiSpell.Core.Text
{
    /// <summary>Splits Kurmancî text into words, skipping URLs, e-mail addresses and numbers.</summary>
    public static class Tokenizer
    {
        public const char Apostrophe = '\'';
        public const char TypographicApostrophe = '’';

        // Spans that are never words.
        internal static readonly Regex Skipped = new Regex(
            @"(?:\b(?:https?|ftp)://|\bwww\.)[^\s<>""]+" +
            @"|[\p{L}\p{N}._%+-]+@[\p{L}\p{N}-]+(?:\.[\p{L}\p{N}-]+)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly char[] SentenceEnd = { '.', '!', '?', '…', '؟' };

        /// <summary>Characters that may sit inside a word without breaking it and are not part of the word.</summary>
        public static bool IsInvisible(char c) =>
            c == '\u001F'          // Word optional hyphen
            || c == '­'       // soft hyphen
            || c == '​' || c == '‌' || c == '‍' || c == '⁠' || c == '﻿';

        private static bool IsLetter(char c)
        {
            if (char.IsLetter(c))
            {
                return true;
            }
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            return cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark;
        }

        private static bool IsApostrophe(char c) => c == Apostrophe || c == TypographicApostrophe;

        /// <summary>All words of the text, in order.</summary>
        public static IEnumerable<Token> Tokenize(string text)
        {
            var skip = new bool[text.Length];
            foreach (Match m in Skipped.Matches(text))
            {
                for (var k = m.Index; k < m.Index + m.Length; k++)
                {
                    skip[k] = true;
                }
            }

            var sentenceStart = true;
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (skip[i])
                {
                    sentenceStart = false;
                    i++;
                    continue;
                }
                if (!IsLetter(c) && !char.IsDigit(c))
                {
                    if (System.Array.IndexOf(SentenceEnd, c) >= 0)
                    {
                        sentenceStart = true;
                    }
                    i++;
                    continue;
                }

                var start = i;
                var end = ScanWord(text, skip, i);
                var token = MakeToken(text, start, end, sentenceStart);
                sentenceStart = false;
                i = end;
                if (token != null)
                {
                    yield return token;
                }
            }
        }

        // Returns the index after the word that starts at i.
        private static int ScanWord(string text, bool[] skip, int i)
        {
            var end = i;
            while (end < text.Length && !skip[end])
            {
                var c = text[end];
                if (IsLetter(c) || char.IsDigit(c))
                {
                    end++;
                }
                else if ((IsApostrophe(c) || IsInvisible(c)) && end + 1 < text.Length && !skip[end + 1]
                         && NextVisibleIsLetter(text, end + 1) && end > i)
                {
                    end++;
                }
                else
                {
                    break;
                }
            }
            return end;
        }

        private static bool NextVisibleIsLetter(string text, int i)
        {
            while (i < text.Length && IsInvisible(text[i]))
            {
                i++;
            }
            return i < text.Length && (IsLetter(text[i]) || char.IsDigit(text[i]));
        }

        private static Token? MakeToken(string text, int start, int end, bool sentenceStart)
        {
            var sb = new StringBuilder(end - start);
            bool hasLetter = false, hasDigit = false, hasLatin = false;
            for (var k = start; k < end; k++)
            {
                var c = text[k];
                if (IsInvisible(c))
                {
                    continue;
                }
                if (c == TypographicApostrophe)
                {
                    c = Apostrophe;
                }
                if (char.IsDigit(c))
                {
                    hasDigit = true;
                }
                else if (char.IsLetter(c))
                {
                    hasLetter = true;
                    hasLatin |= IsLatin(c);
                }
                sb.Append(c);
            }
            // Numbers and words in other scripts are not checked.
            if (!hasLetter || !hasLatin)
            {
                return null;
            }
            var word = sb.ToString().Normalize(NormalizationForm.FormC);
            return new Token(start, end - start, word, sentenceStart, hasDigit);
        }

        /// <summary>A word as the checker compares it: invisible characters removed, ’ as ', NFC.</summary>
        public static string NormalizeWord(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (var c in text)
            {
                if (!IsInvisible(c))
                {
                    sb.Append(c == TypographicApostrophe ? Apostrophe : c);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static bool IsLatin(char c) => c < 'ɐ' || (c >= 'Ḁ' && c <= 'ỿ');
    }
}
