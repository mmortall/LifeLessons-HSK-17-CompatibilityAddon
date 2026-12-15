using System.Reflection;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;
internal static class OriginalPatchRouting
{
    private static Assembly dependency = null!;
    internal static void Install(Harmony harmony, Assembly original)
    {
        dependency = original;
        harmony.Patch(AccessTools.Method(typeof(Harmony), nameof(Harmony.PatchAll), [typeof(Assembly)]), prefix: new HarmonyMethod(typeof(OriginalPatchRouting), nameof(PatchAll)));
        harmony.Patch(AccessTools.Method(typeof(Harmony), nameof(Harmony.Patch)), prefix: new HarmonyMethod(typeof(OriginalPatchRouting), nameof(PatchOne)));
    }
    private static bool PatchAll(Harmony __instance, Assembly assembly)
    {
        if (__instance.Id != "lifelessons" || assembly != dependency) return true;
        Type[] types;
        try { types = assembly.GetTypes(); } catch(ReflectionTypeLoadException exception) { types = exception.Types.Where(t=>t is not null).Cast<Type>().ToArray(); }
        foreach (var type in types)
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
            if (type.FullName?.Contains("MainTabWindow_Research_DrawRightRect") == true || type.Name == "MainTabWindowResearch_DrawResearchPrereqs_Patch") continue;
            if (type.Name == "GenConstruct_CanConstruct_Patch")
            {
                __instance.Patch(AccessTools.Method(typeof(RimWorld.GenConstruct), "CanConstruct", [typeof(Thing), typeof(Pawn), typeof(bool), typeof(bool), typeof(JobDef)]), postfix: new HarmonyMethod(AccessTools.Method(type, "Postfix"))); continue;
            }
            if (type.Name == "GenRecipe_PostProcessProduct_Patch")
            {
                __instance.Patch(AccessTools.Method(typeof(GenRecipe), "PostProcessProduct"), transpiler: new HarmonyMethod(typeof(GameplayRouting), nameof(GameplayRouting.Quality))); continue;
            }
            try { __instance.CreateClassProcessor(type).Patch(); }
            catch (Exception exception) { CompatibilityAddon.Failures.Add(type.FullName+": "+exception.GetBaseException().Message); Log.Error("[LL-HSK] Original patch requires adaptation: "+type.FullName+": "+exception.GetBaseException().Message); }
        }
        return false;
    }
    private static bool PatchOne(Harmony __instance, ref MethodBase? original, ref HarmonyMethod? prefix, ref HarmonyMethod? postfix, ref HarmonyMethod? transpiler)
    {
        if (__instance.Id != "lifelessons") return true;
        string? patch = transpiler?.method?.DeclaringType?.Name ?? postfix?.method?.DeclaringType?.Name;
        if (patch == "ToilsRecipe_DoRecipeWork_Patch")
        {
            original = typeof(Verse.AI.Toils_Recipe).GetNestedTypes(AccessTools.all).SelectMany(AccessTools.GetDeclaredMethods).Single(m => m.Name.StartsWith("<DoRecipeWork>") && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(int));
            transpiler = new HarmonyMethod(typeof(GameplayRouting), nameof(GameplayRouting.RecipeWork));
        }
        if (patch == "ToilsRecipe_FinishRecipeAndStartStoringProduct_Patch")
        {
            original = typeof(Verse.AI.Toils_Recipe).GetNestedTypes(AccessTools.all).SelectMany(AccessTools.GetDeclaredMethods)
                .Single(m=>m.Name.StartsWith("<FinishRecipeAndStartStoringProduct>") && PatchProcessor.GetOriginalInstructions(m).Any(i=>i.operand is MethodInfo called && called.Name=="CalculateDominantIngredient"));
            transpiler = new HarmonyMethod(typeof(GameplayRouting), nameof(GameplayRouting.FinishRecipe));
        }
        if (patch == "Node_Draw_Patch")
        {
            original = AccessTools.Method(AccessTools.TypeByName("ResearchTreeSK.NodeDrawer"), "Draw");
            postfix = new HarmonyMethod(typeof(GameplayRouting), nameof(GameplayRouting.ResearchNode));
        }
        if(original is not null)return true;
        throw new MissingMethodException($"Life Lessons patch target changed: {prefix?.method?.DeclaringType?.FullName ?? postfix?.method?.DeclaringType?.FullName ?? transpiler?.method?.DeclaringType?.FullName}");
    }
}
