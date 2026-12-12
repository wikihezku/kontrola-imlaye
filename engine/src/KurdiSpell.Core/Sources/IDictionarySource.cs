using System.Collections.Generic;

namespace KurdiSpell.Core.Sources
{
    /// <summary>A word source that supplies a Hunspell dictionary and suggestions.</summary>
    public interface IDictionarySource
    {
        /// <summary>Stable id stored in settings, e.g. "wikiferheng".</summary>
        string Id { get; }

        /// <summary>Name shown in the ribbon dropdown.</summary>
        string DisplayName { get; }

        /// <summary>False when the source has no data yet; the UI disables it.</summary>
        bool IsConfigured { get; }

        /// <summary>Text shown when the source is not configured.</summary>
        string? NotConfiguredReason { get; }

        /// <summary>True if the word is known to this source.</summary>
        bool Check(string word);

        /// <summary>Replacement candidates for an unknown word, best first.</summary>
        IReadOnlyList<string> Suggest(string word);
    }
}
