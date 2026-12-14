using System.Reflection;
using HarmonyLib;

namespace LifeLessonsHskAddon;
internal static class CacheScanGuards
{
    internal static void Install(Harmony harmony)
    {
        var owner = AccessTools.TypeByName("SK.VanillaPatches");
        if(owner is null) return;
        var candidates = owner.GetNestedTypes(AccessTools.all).SelectMany(t=>t.GetMethods(AccessTools.allDeclared))
            .Where(m=>m.Name.StartsWith("<GetClearingMethods>") && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(MethodInfo)).ToArray();
        if(candidates.Length != 1) throw new MissingMethodException("HSK cache-clear method scanner changed");
        harmony.Patch(candidates[0],prefix:new HarmonyMethod(typeof(CacheScanGuards),nameof(ExcludeLegacyDebugMethods)));
    }
    private static bool ExcludeLegacyDebugMethods(MethodInfo __0, ref bool __result)
    {
        if(__0.Module != ApiBridges.Dependency || __0.DeclaringType?.FullName != "LifeLessons.DebugMenuTools") return true;
        // DebugActionAttribute was removed in 1.7. These developer actions are not cache-clear hooks.
        __result = false;
        return false;
    }
}
