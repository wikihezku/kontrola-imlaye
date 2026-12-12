using System;
using System.IO;

namespace KurdiSpell.Core.Checking
{
    /// <summary>Per-user files under %APPDATA%\KurdiSpell.</summary>
    public static class UserPaths
    {
        public static string Directory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KurdiSpell");

        public static string UserDictionary => Path.Combine(Directory, "ferhenga-min.txt");

        public static string Settings => Path.Combine(Directory, "settings.ini");
    }
}
