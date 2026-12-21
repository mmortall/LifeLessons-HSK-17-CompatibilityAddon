using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace LifeLessonsHskAddon;
internal static class ResearchGuards
{
    private static MethodInfo qualified = null!;
    private static Type resultType = null!;
    internal static void Install(Harmony harmony)
    {
        var util = ApiBridges.Dependency.Assembly.GetType("LifeLessons.Util")!;
        qualified = util.GetMethods(AccessTools.all).Single(m=>m.Name == "Qualification" && m.GetParameters().Length == 6);
        var methods = util.GetMethods(AccessTools.all).Where(m=>m.Name == "AnyColonistWithProficiencies").ToArray();
        resultType = methods[0].ReturnType;
        if(!resultType.IsEnum || Enum.GetUnderlyingType(resultType) != typeof(int)) throw new InvalidOperationException("Unsupported qualification result type");
        foreach(var method in methods) harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ResearchGuards), nameof(ChooseAcrossMaps)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.ThinkNode_IsTeacher"), "Satisfied"), prefix: new HarmonyMethod(typeof(ResearchGuards), nameof(Teacher)));
        harmony.Patch(AccessTools.Method(ApiBridges.Dependency.Assembly.GetType("LifeLessons.Alert_UnqualifiedResearch"), "GetReport"), prefix: new HarmonyMethod(typeof(ResearchGuards), nameof(NoProject)));
    }
    private static int Result(string name) => Convert.ToInt32(Enum.Parse(resultType,name));
    private static int Qualified(object requirements, Map? map, WorkTypeDef? work)
    {
        var maps = map is null ? Find.Maps.Where(m=>m.IsPlayerHome) : new[]{map};
        bool available = false;
        foreach(var pawn in maps.SelectMany(m=>m.mapPawns.FreeColonists))
        {
            var result=qualified.Invoke(null,[pawn,requirements,true,false,work,null])!;
            if (!(bool)AccessTools.Method(result.GetType(),"Allowed").Invoke(result,[true])!) continue;
            if(work is null) return Result("AtleastOne");
            available = true;
            if(pawn.workSettings?.WorkIsActive(work) == true) return Result("Assigned");
        }
        return Result(available ? "Unassigned" : "None");
    }
    private static IEnumerable<CodeInstruction> ChooseAcrossMaps(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var parameters = __originalMethod.GetParameters();
        if(parameters.Length is not (2 or 3)) throw new InvalidOperationException("Qualification API changed");
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(parameters.Length == 3 ? OpCodes.Ldarg_1 : OpCodes.Ldnull);
        yield return new CodeInstruction(parameters.Length == 3 ? OpCodes.Ldarg_2 : OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ResearchGuards),nameof(Qualified)));
        yield return new CodeInstruction(OpCodes.Ret);
    }
    private static bool Teacher(Pawn __0, ref bool __result)
    {
        var lesson = __0.GetLord()?.LordJob;
        __result = lesson?.GetType().FullName == "LifeLessons.LordJob_AttendClass" && ReferenceEquals(StateGuards.Read(StateGuards.Read(lesson,"lessonPlan"),"teacher"),__0);
        return false;
    }
    private static bool NoProject(ref AlertReport __result)
    {
        if(Find.ResearchManager.GetProject() is not null) return true;
        __result = AlertReport.Inactive; return false;
    }
    internal static void RefreshNode(object node)
    {
        if(StateGuards.Read(node,"Research") is not ResearchProjectDef project) return;
        var data = ApiBridges.Dependency.Assembly.GetType("LifeLessons.LifeLessonsData")!;
        // Node_Draw_Patch adds to both caches when the first lacks the key; clearing only one makes the
        // second Add throw a duplicate key every frame (ResearchTreeSK, e.g. PsychoidBrewing).
        foreach(var name in new[]{"qualifiedResearchCache","qualifiedResearcherCache"})
            if(AccessTools.Field(data,name)?.GetValue(null) is IDictionary cache) cache.Remove(project.defName);
    }
}
