using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>The user's own words: a UTF-8 file with one word per line, optionally followed by its types
    /// after tabs (see <see cref="UserEntry"/>).</summary>
    /// <remarks>Case works as in Hunspell: "sêv" also accepts "Sêv" and "SÊV"; "Amed" also accepts "AMED".</remarks>
    public sealed class UserDictionary
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private readonly HashSet<string> _words = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, UserEntry> _entries = new Dictionary<string, UserEntry>(StringComparer.Ordinal);

        public UserDictionary(string path)
        {
            Path = path;
            Reload();
        }

        public string Path { get; }

        public IReadOnlyCollection<string> Words => _words;

        /// <summary>Every word with its types, in no order.</summary>
        public IEnumerable<UserEntry> Entries => _words.Select(w => _entries.TryGetValue(w, out var e) ? e : new UserEntry(w));

        /// <summary>The word's entry with its types, or null if the word is not in the dictionary.</summary>
        public UserEntry? EntryFor(string word)
        {
            word = Normalize(word);
            return _entries.TryGetValue(word, out var entry) ? entry : _words.Contains(word) ? new UserEntry(word) : null;
        }

        /// <summary>Raised after a word is added, so sources can offer it as a suggestion.</summary>
        public event Action<string>? WordAdded;

        /// <summary>Raised after a word or its types are added, so sources accept its forms.</summary>
        public event Action<UserEntry>? EntryAdded;

        /// <summary>Reads the file again, e.g. after the user edited it.</summary>
        public void Reload()
        {
            _words.Clear();
            _entries.Clear();
            if (!File.Exists(Path))
            {
                return;
            }
            foreach (var line in File.ReadAllLines(Path, Encoding.UTF8))
            {
                var entry = ParseLine(line);
                if (entry != null)
                {
                    Keep(entry);
                }
            }
        }

        public bool Contains(string word)
        {
            word = Normalize(word);
            if (_words.Contains(word))
            {
                return true;
            }
            var lower = word.ToLowerInvariant();
            if (WordCase.IsAllCaps(word))
            {
                return _words.Contains(lower) || _words.Contains(WordCase.Title(word));
            }
            return word == WordCase.UpperFirst(WordCase.LowerFirst(word)) && _words.Contains(WordCase.LowerFirst(word));
        }

        /// <summary>Adds a word and appends it to the file.</summary>
        public void Add(string word)
        {
            word = Normalize(word);
            if (word.Length == 0 || !_words.Add(word))
            {
                return;
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            var prefix = NeedsNewLine() ? Environment.NewLine : string.Empty;
            File.AppendAllText(Path, prefix + word + Environment.NewLine, Utf8);
            WordAdded?.Invoke(word);
            EntryAdded?.Invoke(new UserEntry(word));
        }

        /// <summary>Adds a word with its types; a word already in the file gets the new types on its line.</summary>
        public void Add(UserEntry entry)
        {
            var word = Normalize(entry.Word);
            if (word.Length == 0)
            {
                return;
            }
            if (!_words.Contains(word))
            {
                Add(word);
                if (!entry.HasTypes)
                {
                    return;
                }
            }
            var current = EntryFor(word)!;
            var merged = UserEntry.Parse(word, current.Tags());
            merged.Merge(entry);
            if (merged.ToLine() == current.ToLine())
            {
                return;
            }
            _entries[word] = merged;
            RewriteLine(word, merged.ToLine());
            EntryAdded?.Invoke(merged);
        }

        /// <summary>A line of the file as an entry, or null for an empty line.</summary>
        public static UserEntry? ParseLine(string line)
        {
            var parts = line.Split('\t');
            var word = Normalize(parts[0]);
            return word.Length == 0 ? null : UserEntry.Parse(word, parts.Skip(1));
        }

        private void Keep(UserEntry entry)
        {
            _words.Add(entry.Word);
            if (entry.HasTypes)
            {
                if (_entries.TryGetValue(entry.Word, out var earlier))
                {
                    earlier.Merge(entry);
                }
                else
                {
                    _entries[entry.Word] = entry;
                }
            }
        }

        // Puts the word's line in its place in the file; other lines stay as the user wrote them.
        private void RewriteLine(string word, string line)
        {
            var lines = File.Exists(Path) ? File.ReadAllLines(Path, Encoding.UTF8).ToList() : new List<string>();
            var at = lines.FindIndex(l => Normalize(l.Split('\t')[0]) == word);
            if (at >= 0)
            {
                lines[at] = line;
            }
            else
            {
                lines.Add(line);
            }
            File.WriteAllText(Path, string.Join(Environment.NewLine, lines) + Environment.NewLine, Utf8);
        }

        /// <summary>Creates an empty file if there is none, for opening in an editor.</summary>
        public void EnsureFileExists()
        {
            if (!File.Exists(Path))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
                File.WriteAllText(Path, string.Empty, Utf8);
            }
        }

        private bool NeedsNewLine()
        {
            if (!File.Exists(Path))
            {
                return false;
            }
            var text = File.ReadAllText(Path, Encoding.UTF8);
            return text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal);
        }

        private static string Normalize(string word) =>
            word.Trim().Trim('﻿').Replace('’', '\'').Normalize(NormalizationForm.FormC);
    }
}
