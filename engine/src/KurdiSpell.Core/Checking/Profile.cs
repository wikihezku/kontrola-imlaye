using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>A user's preferences and personal dictionary in one file (.kurdispell), to take to another computer
    /// or to share with a team: the Tercîh settings, then the dictionary's lines with their word types.</summary>
    /// <remarks>
    /// The file is UTF-8 text:
    /// <code>
    /// # KurdiSpell
    /// [tercîh]
    /// source=mezopotamya
    /// rulesOff=Correction.Iy
    /// [ferheng]
    /// pîqîn	noun:f	verb:pîq/pîqî
    /// </code>
    /// </remarks>
    public sealed class Profile
    {
        public const string Extension = ".kurdispell";
        private const string Header = "# KurdiSpell";
        private const string SettingsSection = "[tercîh]";
        private const string DictionarySection = "[ferheng]";

        public Profile(SpellSettings settings, IEnumerable<UserEntry> words)
        {
            Settings = settings;
            Words = words.ToList();
        }

        public SpellSettings Settings { get; }
        public IReadOnlyList<UserEntry> Words { get; }

        public static void Export(string path, SpellSettings settings, UserDictionary dictionary)
        {
            var lines = new List<string> { Header, SettingsSection };
            lines.AddRange(settings.ToLines());
            lines.Add(DictionarySection);
            lines.AddRange(dictionary.Entries.OrderBy(e => e.Word, StringComparer.Ordinal).Select(e => e.ToLine()));
            File.WriteAllText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine, new UTF8Encoding(false));
        }

        /// <summary>Reads a profile; throws InvalidDataException for a file that is no profile.</summary>
        public static Profile Read(string path)
        {
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0 || lines[0].Trim().Trim('\uFEFF') != Header)
            {
                throw new InvalidDataException("No KurdiSpell profile.");
            }
            var settings = new List<string>();
            var words = new List<UserEntry>();
            var section = "";
            foreach (var line in lines.Skip(1))
            {
                var trimmed = line.Trim();
                if (trimmed == SettingsSection || trimmed == DictionarySection)
                {
                    section = trimmed;
                }
                else if (section == SettingsSection)
                {
                    settings.Add(line);
                }
                else if (section == DictionarySection && UserDictionary.ParseLine(line) is UserEntry entry)
                {
                    words.Add(entry);
                }
            }
            return new Profile(SpellSettings.FromLines(settings), words);
        }

        /// <summary>Takes the profile's settings and adds its words to the dictionary; words already there keep
        /// theirs and gain the profile's types. Returns the number of words that were new.</summary>
        public int ApplyTo(SpellSettings settings, UserDictionary dictionary)
        {
            settings.CopyFrom(Settings);
            var added = 0;
            foreach (var entry in Words)
            {
                if (dictionary.EntryFor(entry.Word) == null)
                {
                    added++;
                }
                dictionary.Add(entry);
            }
            return added;
        }
    }
}
