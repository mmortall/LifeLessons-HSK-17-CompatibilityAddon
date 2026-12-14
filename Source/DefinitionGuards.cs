using System.Reflection;
using System.Xml;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;
internal static class DefinitionGuards
{
    private static string originalRoot = "";
    private static readonly HashSet<string> skipped = [];
    internal static void Install(Harmony harmony, string root)
    {
        LocalizationPatches.Install(harmony);
        CacheScanGuards.Install(harmony);
        harmony.Patch(AccessTools.Method(typeof(RimWorld.CompUseEffect), nameof(RimWorld.CompUseEffect.CanBeUsedBy)), postfix: new HarmonyMethod(typeof(DefinitionGuards), nameof(UseQualification)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.ProficiencyComp"), "GainXp"), prefix: new HarmonyMethod(typeof(GameplayRouting), nameof(GameplayRouting.ScaleRecipeXp)));
        originalRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        harmony.Patch(AccessTools.Method(typeof(PatchOperation), nameof(PatchOperation.Apply)), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(Apply)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.LifeLessons"), "Initialize"), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(DetachComponents)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.Util"), "MechanicalLike", [typeof(ThingDef)]), prefix: new HarmonyMethod(typeof(DefinitionGuards), nameof(NonPawn)));
    }
    private static void UseQualification(RimWorld.CompUseEffect __instance, Pawn __0, ref AcceptanceReport __result)
    {
        if (!__result.Accepted || __instance.GetType().Assembly != ApiBridges.Dependency.Assembly) return;
        var legacy = AccessTools.Method(__instance.GetType(), "CanBeUsedBy", [typeof(Pawn), typeof(string).MakeByRefType()]);
        if (legacy is null) return;
        object?[] arguments = [__0, null];
        if (!(bool)legacy.Invoke(__instance, arguments)!) __result = new AcceptanceReport(arguments[1] as string ?? "MissingProficiency".Translate().ToString());
    }
    private static bool Apply(PatchOperation __instance, XmlDocument __0, ref bool __result)
    {
        if (__instance is not PatchOperationAddModExtension || string.IsNullOrEmpty(__instance.sourceFile)) return true;
        if (!Path.GetFullPath(__instance.sourceFile).StartsWith(originalRoot, StringComparison.OrdinalIgnoreCase)) return true;
        string? xpath = AccessTools.Field(__instance.GetType(), "xpath")?.GetValue(__instance) as string;
        if (string.IsNullOrWhiteSpace(xpath) || __0.SelectSingleNode(xpath) is not null) return true;
        // Missing optional 1.4 targets are equivalent to an explicit XPath conditional.
        if (skipped.Add(xpath)) Log.Message("[LL-HSK] Optional upstream definition absent: " + xpath);
        AccessTools.Field(typeof(PatchOperation), "neverSucceeded").SetValue(__instance, false);
        __result = true;
        return false;
    }
    private static void DetachComponents()
    {
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            if (def.comps is not null) def.comps = new List<CompProperties>(def.comps);
    }
    private static bool NonPawn(ThingDef __0, ref bool __result)
    {
        if (__0.thingClass is null || typeof(Pawn).IsAssignableFrom(__0.thingClass)) return true;
        __result = true; return false;
    }
}
