using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KurdiSpell.Core.Sources
{
    /// <summary>The sources offered in the ribbon dropdown, in display order.</summary>
    public sealed class SourceCatalog
    {
        public const string NotReadyReason = "Hê ne amade ye";

        private readonly string _dataDirectory;
        private readonly Dictionary<string, Lazy<IDictionarySource>> _sources;
        private readonly Lazy<Checking.Definitions> _definitions;

        /// <param name="dataDirectory">Folder that holds one subfolder of dictionary files per source.</param>
        public SourceCatalog(string dataDirectory)
        {
            _dataDirectory = dataDirectory;
            _definitions = new Lazy<Checking.Definitions>(
                () => Checking.Definitions.FromFile(Path.Combine(dataDirectory, "wikiferheng", Checking.Definitions.FileName)));
            _sources = new Dictionary<string, Lazy<IDictionarySource>>
            {
                [WikiferhengSource.SourceId] = new Lazy<IDictionarySource>(
                    () => WikiferhengSource.FromDirectory(Path.Combine(dataDirectory, "wikiferheng"))),
                [MezopotamyaSource.SourceId] = new Lazy<IDictionarySource>(
                    () => MezopotamyaSource.FromDirectory(MezopotamyaDirectory)),
            };
        }

        public const string DefaultSourceId = WikiferhengSource.SourceId;

        /// <summary>The source of a new user: the Weqf dictionary when it is installed, else Wîkîferheng.</summary>
        public string PreferredSourceId =>
            Describe(MezopotamyaSource.SourceId).Configured ? MezopotamyaSource.SourceId : DefaultSourceId;

        /// <summary>Wîkîferheng's short definitions, shown for both sources; loaded on first use.</summary>
        public Checking.Definitions Definitions => _definitions.Value;

        public IReadOnlyList<string> Ids => _sources.Keys.ToList();

        private string MezopotamyaDirectory => Path.Combine(_dataDirectory, "mezopotamya");

        /// <summary>Display name and availability without loading the dictionary files.</summary>
        /// <remarks>The Weqf dictionary is offered only when its files are installed.</remarks>
        public (string Name, bool Configured, string? Reason) Describe(string id) => id switch
        {
            WikiferhengSource.SourceId => ("Wîkîferheng", true, null),
            MezopotamyaSource.SourceId => MezopotamyaSource.FilesExist(MezopotamyaDirectory)
                ? (MezopotamyaSource.Name, true, (string?)null)
                : (MezopotamyaSource.Name, false, NotReadyReason),
            _ => (id, false, null),
        };

        /// <summary>The source with this id; loads its files on first use.</summary>
        public IDictionarySource Get(string id) =>
            Describe(id).Configured && _sources.TryGetValue(id, out var source) ? source.Value : _sources[DefaultSourceId].Value;
    }
}
