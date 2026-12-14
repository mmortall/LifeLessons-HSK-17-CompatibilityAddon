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
    internal static bool SkillBasedKnowledgeEnabled { get; set; } = true;
    private static Type Type(string name) => dependency.GetType("LifeLessons." + name)!;
    private static object? Read(object? instance,string name) => instance is null ? null : AccessTools.Field(instance.GetType(),name)?.GetValue(instance);
    private static void Write(object instance,string name,object? value) => AccessTools.Field(instance.GetType(),name).SetValue(instance,value);
    // Per-skill minimum, never additive. The alternate subject is used only on smaller trees.
    private static readonly (string Skill, int Level, string Subject, float Share, string? Alternate, float AlternateShare)[] floors =
    [
        ("Construction",5,"Construction",1,null,0), ("Construction",10,"AdvancedConstruction",.5f,null,0),
        ("Construction",15,"AdvancedConstruction",1,null,0), ("Construction",20,"Engineering",1,null,0),
        ("Crafting",5,"BasicFabrication",1,null,0), ("Crafting",10,"Smithing",1,null,0),
        ("Crafting",15,"AdvancedFabrication",1,null,0), ("Crafting",20,"Machining",1,"Mechanics",1),
        ("Mining",5,"Geology",1,null,0), ("Mining",10,"Mineralogy",1,null,0),
        ("Mining",15,"AdvancedGeology",1,null,0), ("Mining",20,"Hydrogeology",.5f,null,0),
        ("Plants",5,"PlantCare",1,null,0), ("Plants",10,"Cultivation",1,"Biology",.25f),
        ("Plants",15,"Fertilization",1,"Biology",.5f), ("Plants",20,"Hydroponics",.5f,"Biology",.75f),
        ("Animals",5,"Ecology",.5f,"Biology",.125f), ("Animals",10,"Ecology",1,"Biology",.25f),
        ("Animals",15,"Biology",.5f,null,0), ("Animals",20,"Biology",.75f,null,0),
        ("Medicine",5,"FirstAid",1,null,0), ("Medicine",10,"AdvancedFirstAid",1,"Medical",.5f),
        ("Medicine",15,"Medical",1,null,0), ("Medicine",20,"GeneralSurgery",.5f,null,0),
        ("Cooking",5,"Cooking",1,null,0), ("Cooking",10,"SkilledCooking",1,null,0),
        ("Cooking",15,"Baking",1,null,0), ("Cooking",20,"PressureCooking",.5f,null,0),
        ("Intellectual",5,"BasicMathematics",1,null,0), ("Intellectual",10,"BasicScience",1,null,0),
        ("Intellectual",15,"AdvancedMathematics",1,null,0), ("Intellectual",20,"AdvancedScience",1,null,0),
        ("Social",5,"Speaking",1,null,0),
        ("Artistic",5,"BasicFabrication",.5f,null,0), ("Artistic",10,"Artisan",1,"BasicFabrication",1),
        ("Artistic",15,"Glassworking",.5f,null,0)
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
        if (!SkillBasedKnowledgeEnabled || __instance.Level <= __state) return;
        if (Read(__instance,"pawn") is Pawn pawn && Component(pawn) is {} component) ApplySkillFloor(pawn,component);
    }
    internal static object? Component(Pawn pawn) => pawn.AllComps.FirstOrDefault(c=>c.GetType() == Type("ProficiencyComp"));
    private static IEnumerable<Def> Definitions => ((IEnumerable)typeof(DefDatabase<>).MakeGenericType(Type("ProficiencyDef")).GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>();
    private static bool Resolve(Pawn __0, object __1)
    {
        AssignBackgrounds(__0,__1,rolls:!states.GetOrCreateValue(__1).Loaded);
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
                    int count = (int)Read(roll,"rolls")!;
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
        if (!SkillBasedKnowledgeEnabled || pawn.skills is null || !pawn.RaceProps.Humanlike) return;
        var definitions = Definitions.ToDictionary(d=>d.defName);
        var minimum = new Dictionary<Def,float>();
        void Include(string name, float share)
        {
            if (definitions.TryGetValue(name,out var def))
                minimum[def] = Math.Max(share,minimum.GetValueOrDefault(def));
        }
        if (QualifiesForLiteracy(pawn)) Include("ReadingWriting",1);
        foreach (var skill in pawn.skills.skills)
        {
            if (skill.Level < 5 || skill.TotallyDisabled) continue;
            if (skill.def.defName is "Melee" or "Shooting")
            {
                // Both combat skills overlap. Neither produces a trained medic.
                Include("FirstAid",Math.Min(4,skill.Level / 5) * .125f);
                continue;
            }
            foreach (var floor in floors)
            {
                if (skill.def.defName != floor.Skill || skill.Level < floor.Level) continue;
                if (definitions.ContainsKey(floor.Subject)) Include(floor.Subject,floor.Share);
                else if (floor.Alternate != null) Include(floor.Alternate,floor.AlternateShare);
            }
        }
        foreach (var pair in minimum) Grant(component,pair.Key,pair.Value);
    }
    internal static bool QualifiesForLiteracy(Pawn pawn) => pawn.RaceProps.Humanlike && pawn.skills is not null &&
        (pawn.skills.skills.Any(s=>s.def == SkillDefOf.Intellectual && s.Level >= 5 && !s.TotallyDisabled) ||
         pawn.ageTracker.AgeBiologicalYears >= 18 && pawn.skills.skills.Any(s=>!s.TotallyDisabled && (s.Level >= 10 || s.Level >= 6 && s.passion != Passion.None)));
    private static void Grant(object component, Def definition, float? share=null)
    {
        if (share is null)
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
        if (share == 1) { AccessTools.Property(record.GetType(),"Complete").SetValue(record,true); return; }
        if (AccessTools.Property(record.GetType(),"Complete").GetValue(record) is true) return;
        foreach(var pair in new[]{("practicalXpEarned","costPractical"),("theoreticalXpEarned","costTheoretical")})
        {
            float current = (float)Read(record,pair.Item1)!;
            float minimum = Convert.ToSingle(Read(definition,pair.Item2)) * share.Value;
            if(current < minimum) Write(record,pair.Item1,minimum);
        }
    }
}
