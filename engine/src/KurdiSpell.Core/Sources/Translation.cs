namespace KurdiSpell.Core.Sources
{
    /// <summary>One Weqf entry's translations (bajar: şehir, city, شهر).</summary>
    public sealed class Translation
    {
        public Translation(string turkish, string english, string persian = "", string type = "")
        {
            Turkish = turkish;
            English = english;
            Persian = persian;
            var parts = type.Split(':');
            PartOfSpeech = parts[0];
            Gender = parts.Length > 1 ? parts[1] : "";
        }

        public string Turkish { get; }
        public string English { get; }
        public string Persian { get; }

        /// <summary>The Weqf's word type: noun, adj, verb, adv, num, adp, pron, conj, intj, particle, or "".</summary>
        public string PartOfSpeech { get; }

        /// <summary>For a noun: "f", "m", "fm" (both), or "".</summary>
        public string Gender { get; }
    }
}
