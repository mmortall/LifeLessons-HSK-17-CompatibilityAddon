using HarmonyLib;
using Verse;
using Verse.AI;

namespace LifeLessonsHskAddon;
internal static class StudyGuards
{
    internal static void Install(Harmony harmony)
    {
        var dependency=ApiBridges.Dependency.Assembly;
        // The upstream postfix dereferences the reader even when its component is absent.
        harmony.Patch(AccessTools.Method(dependency.GetType("LifeLessons.Patches.BookUtility_CanReadEver_Patch"),"Postfix"),
            prefix:new HarmonyMethod(typeof(StudyGuards),nameof(HasReader)));
        harmony.Patch(AccessTools.Method(dependency.GetType("LifeLessons.JobGiver_AttendClass"),"FindRelevantBooks"),
            prefix:new HarmonyMethod(typeof(StudyGuards),nameof(ValidLesson)));
        // HSK can query NonScanJob before running the provider's eligibility check.
        var provider=ApiBridges.Dependency.Assembly.GetType("LifeLessons.WorkGiver_Pioneering")!;
        harmony.Patch(AccessTools.Method(provider,"NonScanJob"),prefix:new HarmonyMethod(typeof(StudyGuards),nameof(CanStudy)));
        var target = ApiBridges.Dependency.Assembly.GetType("LifeLessons.JobDriver_Activity")!;
        var finish = target.GetMethods(AccessTools.allDeclared).Where(m=>m.Name.StartsWith("<FinishActivity>") && m.ReturnType == typeof(void) && m.GetParameters().Length == 0).ToArray();
        if(finish.Length != 1) throw new InvalidOperationException("Activity completion callback changed");
        harmony.Patch(finish[0], prefix: new HarmonyMethod(typeof(StudyGuards), nameof(Completed)));
        var drop = AccessTools.Method(typeof(Pawn_CarryTracker),nameof(Pawn_CarryTracker.TryDropCarriedThing),[typeof(IntVec3),typeof(ThingPlaceMode),typeof(Thing).MakeByRefType(),typeof(Action<Thing,int>)]);
        harmony.Patch(drop, prefix: new HarmonyMethod(typeof(StudyGuards),nameof(RecordMaterials)){priority=Priority.Last});
    }
    private static bool HasReader(Pawn __0) => __0!=null && KnowledgeCompatibility.Component(__0)!=null;
    private static bool ValidLesson(Pawn __0,Thing __2,ref List<Thing> __result)
    {
        if(HasReader(__0) && __0.Spawned && __2 is ThingWithComps {Destroyed:false} desk)
        {
            var manager=desk.AllComps.FirstOrDefault(c=>c.GetType().FullName=="LifeLessons.TeachingManagerComp");
            if(StateGuards.Read(manager,"activeClass") is Verse.AI.Group.Lord lord &&
                lord.LordJob?.GetType().FullName=="LifeLessons.LordJob_AttendClass" &&
                StateGuards.Read(lord.LordJob,"teachingProficiency") is Def) return true;
        }
        __result=[];
        return false;
    }
    private static bool CanStudy(RimWorld.WorkGiver __instance,Pawn __0) =>
        __0!=null && !__instance.ShouldSkip(__0,false);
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
