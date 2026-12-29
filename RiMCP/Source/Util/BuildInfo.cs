using System;
using System.Linq;
using System.Reflection;
using RiMCP.Read;
using RimWorld;
using Verse;

namespace RiMCP.Util
{
    // The game this mod was built against (the Assembly-CSharp reference recorded at compile time)
    // and the game running now. A different build is not necessarily a problem, but private members
    // the mod reads may have moved, so it is reported where an agent will see it.
    internal static class BuildInfo
    {
        public static Version BuiltAgainst
        {
            get
            {
                AssemblyName reference = typeof(BuildInfo).Assembly.GetReferencedAssemblies().FirstOrDefault(name => name.Name == "Assembly-CSharp");
                return reference == null ? null : reference.Version;
            }
        }

        public static Version Running
        {
            get { return typeof(Game).Assembly.GetName().Version; }
        }

        public static string ModVersion
        {
            get { return typeof(BuildInfo).Assembly.GetName().Version.ToString(); }
        }

        public static bool Mismatch
        {
            get { return BuiltAgainst != null && Running != null && BuiltAgainst != Running; }
        }

        public static string Note()
        {
            if (!Mismatch)
            {
                return null;
            }
            bool sameMinor = BuiltAgainst.Major == Running.Major && BuiltAgainst.Minor == Running.Minor;
            return "RimMCP " + ModVersion + " was built against RimWorld assembly " + BuiltAgainst + " and the game running is " + Running + " (" + VersionControl.CurrentVersionStringWithRev + "). "
                + (sameMinor ? "Same release line, a different build: most tools work, but anything reading the game's private members may fail; rebuild the mod against this game to be sure." : "A different release: expect failures; use a RimMCP built for this version.");
        }

        public static object Describe()
        {
            return Dto.Obj(
                Dto.Field("game", VersionControl.CurrentVersionStringWithRev),
                Dto.Field("gameAssembly", Running == null ? null : Running.ToString()),
                Dto.Field("mod", ModVersion),
                Dto.Field("builtAgainstAssembly", BuiltAgainst == null ? null : BuiltAgainst.ToString()),
                Dto.Field("mismatch", Mismatch),
                Dto.Field("note", Note()));
        }

        public static void LogAtStartup()
        {
            try
            {
                string note = Note();
                if (note != null)
                {
                    Log.Warning("[RimMCP] " + note);
                }
                else
                {
                    Log.Message("[RimMCP] " + ModVersion + " running on RimWorld " + VersionControl.CurrentVersionStringWithRev + ", the build it was compiled against.");
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
