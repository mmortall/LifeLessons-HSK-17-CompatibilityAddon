using System.Collections;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace LifeLessonsHskAddon;
internal static class StateGuards
{
    internal static object? Read(object? instance, string name) => instance is null ? null : AccessTools.Field(instance.GetType(), name)?.GetValue(instance);
    internal static void Write(object instance, string name, object? value) => AccessTools.Field(instance.GetType(), name).SetValue(instance, value);
    private static Type Type(string name) => ApiBridges.Dependency.Assembly.GetType("LifeLessons." + name)!;
    internal static void Install(Harmony harmony)
    {
        void Prefix(string owner, string method, string patch) => harmony.Patch(AccessTools.Method(Type(owner), method) ?? throw new MissingMethodException(owner + "." + method), prefix: new HarmonyMethod(typeof(StateGuards), patch));
        Prefix("PioneeringComp", "SetPioneeringProficiency", nameof(ChangingSubject));
        Prefix("PioneeringComp", "TryExhaustActivity", nameof(CountActivity));
        Prefix("PioneeringComp", "EndActivity", nameof(HasActivity));
        Prefix("ClassSchedule", "RegisterBuilding", nameof(RegisterBuilding));
        Prefix("ClassSchedule", "DeregisterBuilding", nameof(EnsureBuildings));
        Prefix("ClassSchedule", "Cleanup", nameof(EnsureBuildings));
        harmony.Patch(AccessTools.Method(Type("ClassSchedule"),"Cleanup"), prefix: new HarmonyMethod(typeof(StateGuards), nameof(DeletingSchedule)), finalizer: new HarmonyMethod(typeof(StateGuards), nameof(FinishedDeletingSchedule)));
        Prefix("LessonPlan", "PurgeLessonPlan", nameof(EndClasses));
        Prefix("TeachingManagerComp", "Notify_ScheduleDeleted", nameof(ScheduleDeleted));
        harmony.Patch(AccessTools.Method(Type("LearningActivity"), "CanStartNow"), prefix: new HarmonyMethod(typeof(StateGuards), nameof(WithinHours)));
        harmony.Patch(AccessTools.Method(typeof(LordJob), "get_LostImportantReferenceDuringLoading"), postfix: new HarmonyMethod(typeof(StateGuards), nameof(InvalidClass)));
        harmony.Patch(AccessTools.Method(typeof(LordJob), nameof(LordJob.EndPawnJobOnCleanup)), postfix: new HarmonyMethod(typeof(StateGuards), nameof(EndClassJob)));
        harmony.Patch(AccessTools.Method(Type("PioneeringComp"), "PostExposeData"), postfix: new HarmonyMethod(typeof(StateGuards), nameof(CurrentActivityReference)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyComp"), "PostExposeData"), postfix: new HarmonyMethod(typeof(StateGuards), nameof(RepairSubcomponents)));
        foreach(var method in new[]{"GetLearningActivity","GetUnexhaustedActivities","GetUnexhaustedPreferredActivities"})
            harmony.Patch(AccessTools.Method(Type("PioneeringComp"),method), prefix: new HarmonyMethod(typeof(StateGuards), nameof(FilterActivities)), finalizer: new HarmonyMethod(typeof(StateGuards), nameof(RestoreActivities)));
    }
    // Saves from the 1.7 port keep subcomponent data inside a <pioneering> node that 2.1.2 does not read,
    // so the owner links and the daily counters load as null and the day rollover throws.
    private static void RepairSubcomponents(ThingComp __instance)
    {
        if (Scribe.mode != LoadSaveMode.PostLoadInit || Read(__instance,"subcomponents") is not IList parts) return;
        foreach (var part in parts)
        {
            if (part is null) continue;
            if (Read(part,"parentPawn") is null && __instance.parent is Pawn pawn) Write(part,"parentPawn",pawn);
            if (Read(part,"parentComp") is null) Write(part,"parentComp",__instance);
            if (part.GetType() == Type("PioneeringComp")) AccessTools.Method(part.GetType(),"Initialize").Invoke(part,null);
            foreach (var name in new[]{"theoreticalLearningActivities","practicalLearningActivities","preferredLearningActivities"})
                if (AccessTools.Field(part.GetType(),name) is { } field && field.GetValue(part) is null) field.SetValue(part,Activator.CreateInstance(field.FieldType));
        }
    }
    private static void ChangingSubject(object __instance, object? __0)
    {
        if (__0 is not null && Read(__0,"canBePioneered") is false) return;
        object? activity = Read(__instance,"currentActivity");
        Write(__instance,"currentActivity",null);
        if (Read(__instance,"parentPawn") is Pawn pawn && activity is not null && ReferenceEquals(Read(pawn.jobs?.curDriver,"activity"),activity))
            pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob:false);
    }
    private static bool HasActivity(object __instance) => Read(__instance,"currentActivity") is not null;
    private static bool CountActivity(object __instance, object __0)
    {
        if(!ValidActivity(__0)) return false;
        var definition = Read(__0,"def");
        int limit = (int)Read(definition,"dailyRepetitionsUntilExhausted")!;
        if (limit <= 0) return false;
        var counts = Read(__instance,"activityRepetitionsToday") as IDictionary;
        if (counts is null) { counts = new Dictionary<string,int>(); Write(__instance,"activityRepetitionsToday",counts); }
        string id = (string)AccessTools.Property(__0.GetType(),"Id").GetValue(__0)!;
        counts[id] = counts.Contains(id) ? (int)counts[id]! + 1 : 1;
        if ((int)counts[id]! >= limit && Read(__instance,"exhaustedActivities") is IList exhausted && !exhausted.Contains(__0)) exhausted.Add(__0);
        return false;
    }
    private static void FilterActivities(object __instance, out Dictionary<string,object> __state)
    {
        __state = [];
        foreach(string name in new[]{"theoreticalLearningActivities","practicalLearningActivities","preferredLearningActivities"})
        {
            if(Read(__instance,name) is not IList source) continue;
            __state[name] = source;
            var filtered = (IList)Activator.CreateInstance(source.GetType())!;
            foreach(var activity in source)
            {
                if(!ValidActivity(activity)) continue;
                int limit = (int)Read(Read(activity,"def"),"dailyRepetitionsUntilExhausted")!;
                string id = (string)AccessTools.Property(activity.GetType(),"Id").GetValue(activity)!;
                var counts = Read(__instance,"activityRepetitionsToday") as IDictionary;
                int done = counts?.Contains(id) == true ? (int)counts[id]! : 0;
                if (limit <= 0 || done < limit) filtered.Add(activity);
            }
            Write(__instance,name,filtered);
        }
    }
    private static void RestoreActivities(object __instance, Dictionary<string,object>? __state)
    { if(__state is not null) foreach(var entry in __state) Write(__instance,entry.Key,entry.Value); }
    private static bool ValidActivity(object? activity) =>
        Read(activity,"def") is Def && Read(activity,"proficiency") is Def;

    internal static void RepairActivities(object component)
    {
        foreach(var name in new[]{"theoreticalLearningActivities","practicalLearningActivities","preferredLearningActivities","exhaustedActivities"})
            if(Read(component,name) is IList entries)
                for(int i=entries.Count-1;i>=0;i--)
                    if(!ValidActivity(entries[i])) entries.RemoveAt(i);
        if(Read(component,"currentActivity") is {} active && !ValidActivity(active))
            Write(component,"currentActivity",null);
    }

    private sealed class SavedActivity { public string? Id; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,SavedActivity> activityIds = new();
    private static void CurrentActivityReference(object __instance)
    {
        var saved = activityIds.GetOrCreateValue(__instance);
        if(Scribe.mode == LoadSaveMode.Saving)
            saved.Id = Read(__instance,"currentActivity") is {} current && ValidActivity(current) ? (string?)AccessTools.Property(current.GetType(),"Id").GetValue(current) : null;
        Scribe_Values.Look(ref saved.Id,"hskAddonCurrentActivity");
        if(Scribe.mode == LoadSaveMode.PostLoadInit) RepairActivities(__instance);
        if(Scribe.mode == LoadSaveMode.PostLoadInit && saved.Id is not null)
        {
            var activities = new[]{"theoreticalLearningActivities","practicalLearningActivities","preferredLearningActivities"}.SelectMany(name => (Read(__instance,name) as IEnumerable)?.Cast<object>() ?? []);
            Write(__instance,"currentActivity",activities.FirstOrDefault(a=>(string?)AccessTools.Property(a.GetType(),"Id").GetValue(a) == saved.Id));
        }
    }
    private static void EnsureBuildings(object __instance)
    { if(Read(__instance,"assignedBuildings") is null) Write(__instance,"assignedBuildings",new List<Building>()); }
    private static bool RegisterBuilding(object __instance, Building __0)
    { EnsureBuildings(__instance); return !((IList)Read(__instance,"assignedBuildings")!).Contains(__0); }
    private static void EndClasses(object __instance)
    {
        foreach(var map in Find.Maps)
            foreach(var lord in map.lordManager.lords.ToArray())
                if(ReferenceEquals(Read(lord.LordJob,"lessonPlan"),__instance)) map.lordManager.RemoveLord(lord);
    }
    [ThreadStatic] private static object? deletingSchedule;
    private static void DeletingSchedule(object __instance, out object? __state) { __state = deletingSchedule; deletingSchedule = __instance; }
    private static void FinishedDeletingSchedule(object? __state) { deletingSchedule = __state; }
    private static bool ScheduleDeleted(object __instance)
    {
        if (deletingSchedule is not null && !ReferenceEquals(Read(__instance,"schedule"),deletingSchedule)) return false;
        if(Read(__instance,"activeClass") is Lord lord) lord.Map.lordManager.RemoveLord(lord);
        return true;
    }
    private static void InvalidClass(LordJob __instance, ref bool __result)
    {
        if(__instance.GetType() == Type("LordJob_AttendClass") && (Read(__instance,"teacherDesk") is null || Read(Read(__instance,"lessonPlan"),"teacher") is null)) __result = true;
    }
    private static void EndClassJob(LordJob __instance, Pawn __0, ref bool __result)
    {
        if(__instance.GetType() == Type("LordJob_AttendClass") && __0.CurJobDef?.defName is "TeachClass" or "AttendClass") __result = true;
    }
    private static bool WithinHours(object __instance, Pawn __0, ref bool __result)
    {
        if(!ValidActivity(__instance)) { __result=false; return false; }
        object definition = Read(__instance,"def")!;
        var hours = (IntRange)Read(definition,"betweenHours")!;
        int start = hours.min * GenDate.TicksPerHour;
        int duration = (hours.max * GenDate.TicksPerHour - start + GenDate.TicksPerDay) % GenDate.TicksPerDay;
        int elapsed = (GenLocalDate.DayTick(__0) - start + GenDate.TicksPerDay) % GenDate.TicksPerDay;
        int remaining = Math.Max(0, (int)Read(definition,"baseTickLength")! - (int)Read(__instance,"completedTicks")!);
        __result = duration == 0 || elapsed < duration && remaining <= duration-elapsed;
        return false;
    }
}
