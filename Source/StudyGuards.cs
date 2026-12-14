using HarmonyLib;
using Verse;
using Verse.AI;

namespace LifeLessonsHskAddon;
internal static class StudyGuards
{
    internal static void Install(Harmony harmony)
    {
        var target = ApiBridges.Dependency.Assembly.GetType("LifeLessons.JobDriver_Activity")!;
        var finish = target.GetMethods(AccessTools.allDeclared).Where(m=>m.Name.StartsWith("<FinishActivity>") && m.ReturnType == typeof(void) && m.GetParameters().Length == 0).ToArray();
        if(finish.Length != 1) throw new InvalidOperationException("Activity completion callback changed");
        harmony.Patch(finish[0], prefix: new HarmonyMethod(typeof(StudyGuards), nameof(Completed)));
        var drop = AccessTools.Method(typeof(Pawn_CarryTracker),nameof(Pawn_CarryTracker.TryDropCarriedThing),[typeof(IntVec3),typeof(ThingPlaceMode),typeof(Thing).MakeByRefType(),typeof(Action<Thing,int>)]);
        harmony.Patch(drop, prefix: new HarmonyMethod(typeof(StudyGuards),nameof(RecordMaterials)){priority=Priority.Last});
    }
    private static bool Completed(object __instance)
    {
        var activity = StateGuards.Read(__instance,"activity");
        if(activity is null || !ReferenceEquals(StateGuards.Read(StateGuards.Read(__instance,"parentComp"),"currentActivity"),activity)) return false;
        return (int)StateGuards.Read(activity,"completedTicks")! >= (int)StateGuards.Read(StateGuards.Read(activity,"def"),"baseTickLength")!;
    }
    private static void RecordMaterials(Pawn_CarryTracker __instance, ref Action<Thing,int>? __3)
    {
        Job? job = __instance.pawn.CurJob;
        var driver = __instance.pawn.jobs?.curDriver;
        var activityType = ApiBridges.Dependency.Assembly.GetType("LifeLessons.JobDriver_Activity")!;
        if(job is null || driver is null || !activityType.IsInstanceOfType(driver)) return;
        var previous = __3;
        __3 = (thing,count) =>
        {
            int Recorded() => job.placedThings?.Where(p=>p.thing == thing).Sum(p=>p.Count) ?? 0;
            int before = Recorded();
            previous?.Invoke(thing,count);
            int missing = before + count - Recorded();
            if(missing > 0) HaulAIUtility.UpdateJobWithPlacedThings(job,thing,missing);
        };
    }
}
