using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace LifeLessonsHskAddon;
// Learning-tab fixes for defects of Life Lessons 2.1.2 itself.
internal static class UiGuards
{
    private static Type Type(string name) => ApiBridges.Dependency.Assembly.GetType("LifeLessons." + name)!;
    internal static void Install(Harmony harmony)
    {
        var window = Type("ClassConfigWindow");
        harmony.Patch(AccessTools.Method(window, "DrawSchedule") ?? throw new MissingMethodException("ClassConfigWindow.DrawSchedule"),
            transpiler: new HarmonyMethod(typeof(UiGuards), nameof(ScheduleMenuTranspiler)));
        var unassign = UnassignScheduleLambda() ?? throw new MissingMethodException("TeachingManagerComp no-schedule option");
        harmony.Patch(unassign, prefix: new HarmonyMethod(typeof(UiGuards), nameof(HasScheduleToRemove)));
        harmony.Patch(AccessTools.Method(window, "DoWindowContents") ?? throw new MissingMethodException("ClassConfigWindow.DoWindowContents"),
            prefix: new HarmonyMethod(typeof(UiGuards), nameof(MarkDropBeforeContents)));
        draggedPawn = AccessTools.Field(window, "draggedPawn") ?? throw new MissingFieldException("ClassConfigWindow.draggedPawn");
        droppedPawn = AccessTools.Field(window, "droppedPawn") ?? throw new MissingFieldException("ClassConfigWindow.droppedPawn");
    }

    private static FieldInfo draggedPawn = null!;
    private static FieldInfo droppedPawn = null!;

    // Life Lessons marks a pawn drop in ExtraOnGUI, which Unity ran before the window contents of the same
    // MouseUp. Waylith runs it after them, so the drop was seen one pass later at a different mouse position
    // and silently discarded: teachers and students could not be assigned. Mark it before the contents.
    private static void MarkDropBeforeContents()
    {
        var e = UnityEngine.Event.current;
        if (e != null && (e.type == UnityEngine.EventType.MouseUp || e.rawType == UnityEngine.EventType.MouseUp) && draggedPawn.GetValue(null) != null)
            droppedPawn.SetValue(null, true);
    }

    // The schedule dropdown tests the lesson-plan list instead of the schedule list, so with no plans
    // the saved schedules can never be reopened for editing. Gate it on schedules.
    private static IEnumerable<CodeInstruction> ScheduleMenuTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var plans = AccessTools.PropertyGetter(Type("ClassConfigWindow"), "Plans");
        bool done = false;
        foreach (var instruction in instructions)
        {
            if (!done && instruction.Calls(plans))
            {
                done = true;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UiGuards), nameof(ScheduleMenuGate))).WithLabels(instruction.labels);
                continue;
            }
            yield return instruction;
        }
        if (!done) throw new InvalidOperationException("ClassConfigWindow.DrawSchedule: Plans call not found");
    }

    // Returned in place of Plans: null opens the menu, an empty list keeps it closed.
    private static object? ScheduleMenuGate(object window)
        => AccessTools.PropertyGetter(window.GetType(), "Schedules").Invoke(window, null) is IList { Count: > 0 } ? null : new List<object>();

    // "No schedule" on a teacher's desk without a schedule calls DeregisterBuilding on null.
    private static MethodInfo? UnassignScheduleLambda()
    {
        var comp = Type("TeachingManagerComp");
        var deregister = AccessTools.Method(Type("ClassSchedule"), "DeregisterBuilding");
        foreach (var type in new[] { comp }.Concat(comp.GetNestedTypes(AccessTools.all)))
            foreach (var method in type.GetMethods(AccessTools.allDeclared))
                if (method.Name.Contains("CompGetGizmosExtra") && PatchProcessor.ReadMethodBody(method).Any(p => p.Value is MethodInfo m && m == deregister))
                    return method;
        return null;
    }

    private static bool HasScheduleToRemove(object __instance)
    {
        var comp = __instance.GetType() == Type("TeachingManagerComp") ? __instance : StateGuards.Read(__instance, "<>4__this");
        return StateGuards.Read(comp, "schedule") is not null;
    }
}
