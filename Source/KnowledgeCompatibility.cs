using System.Collections;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LifeLessonsHskAddon;

// Own compatibility policy; original dependency remains unchanged on disk.
internal static class KnowledgeCompatibility
{
    private sealed class AssignmentState { public int Version; public bool Loaded; }
    private static readonly ConditionalWeakTable<object, AssignmentState> states = new();
    private static System.Reflection.Assembly dependency = null!;
    private static Type Type(string name) => dependency.GetType("LifeLessons." + name)!;
    private static object? Read(object? instance,string name) => instance is null ? null : AccessTools.Field(instance.GetType(),name)?.GetValue(instance);
    private static void Write(object instance,string name,object? value) => AccessTools.Field(instance.GetType(),name).SetValue(instance,value);
    private static readonly (string Skill, int Level, string Knowledge, bool Partial)[] floors =
    [
        ("Construction",5,"Construction",false), ("Construction",10,"AdvancedConstruction",true),
        ("Construction",15,"AdvancedConstruction",false), ("Construction",20,"Engineering",false),
        ("Crafting",5,"BasicFabrication",false), ("Crafting",10,"Smithing",false),
        ("Crafting",15,"AdvancedFabrication",false), ("Crafting",20,"Machining",false),
        ("Mining",5,"Geology",false), ("Mining",10,"Mineralogy",false),
        ("Mining",15,"AdvancedGeology",false),
        ("Plants",5,"PlantCare",false), ("Plants",10,"Cultivation",false),
        ("Plants",15,"Biology",false), ("Plants",20,"Hydroponics",false),
        ("Medicine",5,"FirstAid",false), ("Medicine",10,"AdvancedFirstAid",false),
        ("Medicine",15,"Medical",false), ("Medicine",20,"GeneralSurgery",false),
        ("Cooking",5,"Cooking",false), ("Cooking",10,"SkilledCooking",false),
        ("Cooking",15,"Baking",false), ("Cooking",20,"PressureCooking",false),
        ("Intellectual",5,"BasicMathematics",false), ("Intellectual",10,"BasicScience",false),
        ("Intellectual",15,"AdvancedMathematics",false), ("Intellectual",20,"AdvancedScience",false),
        ("Social",5,"Speaking",false), ("Artistic",5,"Artisan",false)
    ];
    internal static void Install(Harmony harmony, System.Reflection.Assembly assembly)
    {
        dependency = assembly;
        harmony.Patch(AccessTools.Method(Type("ProficiencyResolver"),"ResolveForPawn"), prefix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Resolve)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyComp"),"Initialize"), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Initialized)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyComp"),"PostExposeData"), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Expose)));
        harmony.Patch(AccessTools.Method(typeof(SkillRecord),nameof(SkillRecord.Learn)), prefix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(BeforeLearning)), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(AfterLearning)));
    }
    private static void BeforeLearning(SkillRecord __instance, out int __state) => __state = __instance.Level;
    private static void AfterLearning(SkillRecord __instance, int __state)
    {
        if (__instance.Level <= __state) return;
        if (Read(__instance,"pawn") is Pawn pawn && Component(pawn) is {} component) ApplySkillFloor(pawn,component);
    }
    internal static object? Component(Pawn pawn) => pawn.AllComps.FirstOrDefault(c=>c.GetType() == Type("ProficiencyComp"));
    private static IEnumerable<Def> Definitions => ((IEnumerable)typeof(DefDatabase<>).MakeGenericType(Type("ProficiencyDef")).GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>();
    private static bool Resolve(Pawn __0, object __1)
    {
        AssignBackgrounds(__0,__1,rolls:!states.GetOrCreateValue(__1).Loaded);
        ApplySkillFloor(__0,__1);
        states.GetOrCreateValue(__1).Version = 1;
        return false;
    }
    private static void Initialized(object __instance)
    {
        if (__instance is not ThingComp { parent: Pawn pawn } || pawn.story is null) return;
        var state = states.GetOrCreateValue(__instance);
        if (state.Version == 0)
        {
            // Old saves recover guaranteed background grants, without rerolling old random grants.
            AssignBackgrounds(pawn,__instance,rolls:!state.Loaded);
            state.Version = 1;
        }
        ApplySkillFloor(pawn,__instance);
    }
    private static void Expose(object __instance)
    {
        var state = states.GetOrCreateValue(__instance);
        if (Scribe.mode == LoadSaveMode.LoadingVars) state.Loaded = true;
        Scribe_Values.Look(ref state.Version,"hskAddonKnowledgeVersion",0);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) Initialized(__instance);
    }
    private static void AssignBackgrounds(Pawn pawn, object component, bool rolls)
    {
        if (pawn.story is null) return;
        foreach (var background in pawn.story.AllBackstories)
        {
            var extension = background.modExtensions?.FirstOrDefault(e=>e.GetType() == Type("BackstoryProficiencyExtension"));
            var template = Read(extension,"template");
            if (template is null) continue; // One unknown background must not suppress the other.
            foreach (var definition in (Read(template,"proficiencies") as IEnumerable)?.Cast<Def>() ?? []) Grant(component,definition);
            if (!rolls) continue;
            Rand.PushState(pawn.thingIDNumber ^ GenText.StableStringHash(background.defName));
            try
            {
                foreach (var roll in (Read(template,"conditionalProficiencies") as IEnumerable)?.Cast<object>() ?? [])
                {
                    var weights = Read(roll,"weightedOptions") as IDictionary;
                    var options = (weights?.Keys.Cast<object>() ?? []).OfType<Def>()
                        .Select(d=>(Definition:d,Weight:Convert.ToInt32(weights![d]))).Where(o=>o.Weight>0).ToList();
                    int count = Math.Min(Math.Max(0,(int)Read(roll,"rolls")!),options.Count);
                    for (int attempt=0;attempt<count && options.Count>0;attempt++)
                    {
                        if (!Rand.Chance((float)Read(roll,"chancePerRoll")!)) continue;
                        double draw = Rand.Value * options.Sum(o=>(double)o.Weight);
                        int index=0;
                        while(index<options.Count-1 && draw>=options[index].Weight) draw-=options[index++].Weight;
                        Grant(component,options[index].Definition);
                        options.RemoveAt(index); // Only this pawn's copy, never shared definition data.
                    }
                }
            }
            finally { Rand.PopState(); }
        }
    }
    internal static void ApplySkillFloor(Pawn pawn, object component)
    {
        var definitions = Definitions.ToDictionary(d=>d.defName);
        void Give(string name, bool partial=false) { if(definitions.TryGetValue(name,out var definition)) Grant(component,definition,partial,prerequisites:false); }
        if (QualifiesForLiteracy(pawn)) Give("ReadingWriting");
        if (pawn.skills is null) return;
        foreach (var floor in floors)
        {
            var skill = DefDatabase<SkillDef>.GetNamedSilentFail(floor.Skill);
            if (skill is not null && pawn.skills.GetSkill(skill).Level >= floor.Level) Give(floor.Knowledge,floor.Partial);
        }
    }
    internal static bool QualifiesForLiteracy(Pawn pawn) => pawn.RaceProps.Humanlike && pawn.skills is not null &&
        (pawn.skills.GetSkill(SkillDefOf.Intellectual).Level >= 5 ||
         pawn.ageTracker.AgeBiologicalYears >= 18 && pawn.skills.skills.Any(s=>s.Level >= 10 || s.Level >= 6 && s.passion != Passion.None));
    private static void Grant(object component, Def definition, bool partial=false, bool prerequisites=true)
    {
        if (!partial && prerequisites)
        {
            AccessTools.Method(component.GetType(),"TryGainProficiency").Invoke(component,[definition,true]);
            return;
        }
        var records = (IList)AccessTools.Property(component.GetType(),"Proficiencies").GetValue(component)!;
        var record = records.Cast<object>().FirstOrDefault(r=>ReferenceEquals(Read(r,"def"),definition));
        if (record is null)
        {
            record = Activator.CreateInstance(Type("ProficiencyRecord"),[definition,false])!;
            records.Add(record);
        }
        if (!partial) { AccessTools.Property(record.GetType(),"Complete").SetValue(record,true); return; }
        if (AccessTools.Property(record.GetType(),"Complete").GetValue(record) is true) return;
        foreach(var pair in new[]{("practicalXpEarned","costPractical"),("theoreticalXpEarned","costTheoretical")})
        {
            float current = (float)Read(record,pair.Item1)!;
            float minimum = Convert.ToSingle(Read(definition,pair.Item2)) * 0.5f;
            if(current < minimum) Write(record,pair.Item1,minimum);
        }
    }
}
