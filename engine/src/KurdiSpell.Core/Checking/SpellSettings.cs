using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Settings kept between sessions, stored as key=value lines.</summary>
    public sealed class SpellSettings
    {
        public string SourceId { get; set; } = Sources.SourceCatalog.DefaultSourceId;
        public bool IgnoreAllCaps { get; set; } = true;
        public bool IgnoreWordsWithDigits { get; set; } = true;

        /// <summary>Rules the user turned off, as "Style.Quotes" or "Correction.Iy".</summary>
        public HashSet<string> RulesOff { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Rules that are off until the user turns them on (the standard da, ra, ve).</summary>
        public static readonly IReadOnlyCollection<string> OffByDefault = new HashSet<string>(StringComparer.Ordinal)
            { Key(StyleRule.Circumposition) };

        /// <summary>Rules of OffByDefault the user turned on.</summary>
        public HashSet<string> RulesOn { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Numbers inflect as feminine (1990ê, 2yê) instead of masculine (1990î, 2yan); the guide accepts both.</summary>
        public bool FeminineNumbers { get; set; }

        public bool IsOn(string key) => OffByDefault.Contains(key) ? RulesOn.Contains(key) : !RulesOff.Contains(key);

        /// <summary>Turns a rule on or off; true if that changed it.</summary>
        public bool SetOn(string key, bool on)
        {
            if (OffByDefault.Contains(key))
            {
                return on ? RulesOn.Add(key) : RulesOn.Remove(key);
            }
            return on ? RulesOff.Remove(key) : RulesOff.Add(key);
        }

        public static string Key(StyleRule rule) => "Style." + rule;

        public static string Key(Sources.CorrectionRule rule) => "Correction." + rule;

        public bool IsOn(StyleRule rule) => IsOn(Key(rule));

        public bool IsOn(Sources.CorrectionRule rule) => IsOn(Key(rule));

        /// <summary>Reads settings; missing file or unknown keys give defaults.</summary>
        public static SpellSettings Load(string path) =>
            File.Exists(path) ? FromLines(File.ReadAllLines(path, Encoding.UTF8)) : new SpellSettings();

        /// <summary>Reads settings from key=value lines; unknown keys give defaults.</summary>
        public static SpellSettings FromLines(IEnumerable<string> lines)
        {
            var settings = new SpellSettings();
            foreach (var line in lines)
            {
                var eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim();
                switch (key)
                {
                    case "source" when value.Length > 0:
                        settings.SourceId = value;
                        break;
                    case "ignoreAllCaps" when bool.TryParse(value, out var caps):
                        settings.IgnoreAllCaps = caps;
                        break;
                    case "ignoreWordsWithDigits" when bool.TryParse(value, out var digits):
                        settings.IgnoreWordsWithDigits = digits;
                        break;
                    case "rulesOff":
                        foreach (var rule in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            settings.RulesOff.Add(rule.Trim());
                        }
                        break;
                    case "rulesOn":
                        foreach (var rule in value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            settings.RulesOn.Add(rule.Trim());
                        }
                        break;
                    case "numbers":
                        settings.FeminineNumbers = value == "feminine";
                        break;
                }
            }
            return settings;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, string.Join(Environment.NewLine, ToLines()) + Environment.NewLine, new UTF8Encoding(false));
        }

        /// <summary>Takes over every setting of another settings object (an imported profile).</summary>
        public void CopyFrom(SpellSettings other)
        {
            SourceId = other.SourceId;
            IgnoreAllCaps = other.IgnoreAllCaps;
            IgnoreWordsWithDigits = other.IgnoreWordsWithDigits;
            FeminineNumbers = other.FeminineNumbers;
            RulesOff.Clear();
            RulesOff.UnionWith(other.RulesOff);
            RulesOn.Clear();
            RulesOn.UnionWith(other.RulesOn);
        }

        public List<string> ToLines()
        {
            return new List<string>
            {
                "source=" + SourceId,
                "ignoreAllCaps=" + IgnoreAllCaps.ToString().ToLowerInvariant(),
                "ignoreWordsWithDigits=" + IgnoreWordsWithDigits.ToString().ToLowerInvariant(),
                "rulesOff=" + string.Join(",", RulesOff.OrderBy(r => r, StringComparer.Ordinal)),
                "rulesOn=" + string.Join(",", RulesOn.OrderBy(r => r, StringComparer.Ordinal)),
                "numbers=" + (FeminineNumbers ? "feminine" : "masculine"),
            };
        }
    }
}
