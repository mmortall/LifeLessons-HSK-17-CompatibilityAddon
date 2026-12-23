using System.Text.RegularExpressions;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;

/// Study kit defs end in a digit (HSK_Lesson_doctor_2). The game reads a thing's number back as "all digits at the
/// end of its ID", so every load glued the kit's tier onto its number until numbers were shared or overflowed to 0.
internal static class KitIds
{
    const string Prefix = "HSK_Lesson_";
    static readonly Regex KitId = new(@"^HSK_Lesson_[a-z]+_\d(\d+)$", RegexOptions.CultureInvariant);

    /// True while a save written before this fix is loading: its kits get new numbers, once.
    internal static bool renumber;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(Thing), nameof(Thing.IDNumberFromThingID)), prefix: new HarmonyMethod(typeof(KitIds), nameof(ReadNumber)));

    static bool ReadNumber(string thingID, ref int __result)
    {
        if (thingID == null || !thingID.StartsWith(Prefix, System.StringComparison.Ordinal)) return true;
        Match m = KitId.Match(thingID);
        if (!m.Success) return true;
        // Later load passes read the ID again and must get the number given in the first one.
        if (renumber && Scribe.mode == LoadSaveMode.LoadingVars && Current.Game?.uniqueIDsManager != null)
        {
            __result = Find.UniqueIDsManager.GetNextThingID();
            return false;
        }
        return !int.TryParse(m.Groups[1].Value, out __result);
    }
}
