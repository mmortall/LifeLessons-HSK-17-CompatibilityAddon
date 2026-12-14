using System.Collections;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LifeLessonsHskAddon;
internal static class RuntimeBehaviorChecks
{
    private static Type Type(string name) => ApiBridges.Dependency.Assembly.GetType("LifeLessons." + name)!;
    private static object? Call(object target, string method, params object?[] args) => AccessTools.Method(target.GetType(), method).Invoke(target,args);
    private static void Require(bool result, string check) { if(!result) throw new InvalidOperationException("Runtime check failed: " + check); Log.Message("[LL-HSK-QA] PASS " + check); }
    internal static void BeforeSave(Pawn pawn, IEnumerable<Def> definitions)
    {
        object schedule = Activator.CreateInstance(Type("ClassSchedule"))!;
        StateGuards.Write(schedule,"assignedBuildings",null);
        var building = new Building();
        Call(schedule,"RegisterBuilding",building); Call(schedule,"RegisterBuilding",building);
        Require(((IList)StateGuards.Read(schedule,"assignedBuildings")!).Count == 1,"schedule registration is idempotent");
        Call(schedule,"DeregisterBuilding",building); Call(schedule,"Cleanup");
        Require(((IList)StateGuards.Read(schedule,"assignedBuildings")!).Count == 0,"schedule deregistration and empty cleanup");
        var util = Type("Util");
        foreach(var method in util.GetMethods(AccessTools.all).Where(m=>m.Name == "AnyColonistWithProficiencies"))
        {
            var requirements = Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("ProficiencyDef")))!;
            object?[] args = method.GetParameters().Length == 3 ? [requirements,pawn.Map,null] : [requirements,null];
            Require(method.Invoke(null,args)!.ToString() == "AtleastOne","research qualification overload " + args.Length);
        }
        var component = pawn.AllComps.Single(c=>c.GetType() == Type("ProficiencyComp"));
        var pioneer = Activator.CreateInstance(Type("PioneeringComp"),pawn)!;
        StateGuards.Write(component,"pioneering",pioneer);
        var subject = definitions.First(d=>StateGuards.Read(d,"canBePioneered") is true);
        Call(pioneer,"SetPioneeringProficiency",subject);
        var lists = new[]{"theoreticalLearningActivities","practicalLearningActivities","preferredLearningActivities"};
        var activity = lists.SelectMany(n=>(StateGuards.Read(pioneer,n) as IEnumerable)?.Cast<object>() ?? []).First(a=>(int)StateGuards.Read(StateGuards.Read(a,"def"),"dailyRepetitionsUntilExhausted")! > 0);
        int limit = (int)StateGuards.Read(StateGuards.Read(activity,"def"),"dailyRepetitionsUntilExhausted")!;
        for(int i=0;i<limit;i++) Call(pioneer,"TryExhaustActivity",activity);
        Require((int)Call(pioneer,"ActivityRepetitionsToday",activity)! == limit,"daily activity completion count");
        Require(!((IEnumerable)Call(pioneer,"GetUnexhaustedActivities")!).Cast<object>().Contains(activity),"exhausted activity excluded from selection");
        Call(pioneer,"UnexhaustActivities");
        Require((int)Call(pioneer,"ActivityRepetitionsToday",activity)! == 0,"daily activity reset");
        StateGuards.Write(pioneer,"currentActivity",activity);
        Call(pioneer,"SetPioneeringProficiency",new object?[]{null});
        Require(StateGuards.Read(pioneer,"currentActivity") is null,"changing study subject cancels activity");
        Call(pioneer,"SetPioneeringProficiency",subject);
        activity = lists.SelectMany(n=>(StateGuards.Read(pioneer,n) as IEnumerable)?.Cast<object>() ?? []).First();
        StateGuards.Write(activity,"completedTicks",123);
        StateGuards.Write(pioneer,"currentActivity",activity);
        var marker = new[]{(string)AccessTools.Property(activity.GetType(),"Id").GetValue(activity)!,pawn.ThingID};
        File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"llhsk-study-marker.txt"),marker);
        Log.Message("[LL-HSK-QA] Prepared real pawn activity reference and progress for save/reload.");
    }
    internal static void AfterLoad()
    {
        var marker = File.ReadAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"llhsk-study-marker.txt"));
        var pawn = PawnsFinder.AllMaps_FreeColonistsSpawned.Single(p=>p.ThingID == marker[1]);
        var component = pawn.AllComps.Single(c=>c.GetType() == Type("ProficiencyComp"));
        var activity = StateGuards.Read(StateGuards.Read(component,"pioneering"),"currentActivity");
        Require(activity is not null && (string)AccessTools.Property(activity.GetType(),"Id").GetValue(activity)! == marker[0],"current study activity restored after reload");
        Require((int)StateGuards.Read(activity,"completedTicks")! == 123,"study progress restored after reload");
    }
}
