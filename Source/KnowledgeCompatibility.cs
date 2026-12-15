using System.Collections;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LifeLessonsHskAddon;

// Own compatibility policy; original dependency remains unchanged on disk.
internal static class KnowledgeCompatibility
{
    private sealed class AssignmentState { public int Version; public bool Loaded, Legacy; public Dictionary<string,float>? Paid; }
    private static readonly ConditionalWeakTable<object, AssignmentState> states = new();
    private static System.Reflection.Assembly dependency = null!;
    internal static float Credited(object component,string name) =>
        states.GetOrCreateValue(component).Paid?.GetValueOrDefault(name) ?? 0;
    internal static KnowledgeSettings Options = new();
    internal static bool SkillBasedKnowledgeEnabled
    {
        get => Options.Skills;
        set => Options.SkillBasedKnowledge = value;
    }
    internal static object? Template(BackstoryDef b) =>
        Read(b.modExtensions?.FirstOrDefault(e=>e.GetType()==Type("BackstoryProficiencyExtension")),"package");
    private static bool Missing(BackstoryDef b) => Template(b) != null ? !Options.Templates :
        !Options.Scenarios || !Scenarios.Rules.ContainsKey(b.defName);
    internal static ThingComp? ElderComp(Pawn pawn) =>
        pawn.AllComps.FirstOrDefault(c=>c.GetType().FullName=="ElderhoodBackstory.CompElderhoodBackstory");
    private static IEnumerable<BackstoryDef> Stories(Pawn pawn)
    {
        foreach(var b in pawn.story.AllBackstories) yield return b;
        if(Options.Scenarios && Read(ElderComp(pawn),"elderhood") is BackstoryDef elder &&
            !pawn.story.AllBackstories.Contains(elder)) yield return elder;
    }
    private static void ElderChanged(ThingComp __instance)
    {
        if (!Options.Scenarios || Scribe.mode!=LoadSaveMode.Inactive ||
            __instance.parent is not Pawn pawn || Component(pawn) is not {} comp ||
            states.GetOrCreateValue(comp).Version<2 || Read(__instance,"elderhood") is not BackstoryDef elder) return;
        GrantScenario(comp,elder);
    }
    internal static string Subject(string id) => DefinitionGuards.Expanded ? id : id switch
    {
        "AdvancedScience" => "FoundationPhysics", "BasicScience" => "FoundationPhysics",
        "Robotics" => "RoboticsAssembly",
        "Construction" => "BasicConstruction", "AdvancedConstruction" => "Carpentry",
        "BasicFabrication" => "PrinciplesWoodworking", "AdvancedFabrication" => "MetalWorking",
        "Engineering" => "MechanicalEngineering", "Smithing" => "Blacksmithing",
        "Mechanics" => "MechanicalAssembly", "Geology" => "FoundationsGeology",
        "AdvancedGeology" => "Geophysics", "PetroleumGeology" => "Petrology",
        "PlantCare" => "Phytology", "Biology" => "FoundationsBiology",
        "FirstAid" or "AdvancedFirstAid" or "Medical" => "Anatomy", "BasicMathematics" => "SimpleMathematics",
        "AdvancedMathematics" => "Algebra", "Physics" => "FoundationPhysics",
        "Chemistry" => "FoundationChemistry", "Astronomy" => "FoundationsAstronomy",
        "Bionics" => "BionicsAssembly", "Nuclear" => "NuclearPhysics",
        "Artisan" => "Carving", "Glassworking" => "Glassblowing",
        "PharmaceuticalChemistry" => "Pharmacology",
        _ => id
    };
    internal static string[] GrantStartingSubjects(Pawn pawn,string[] subjects)
    {
        if(Component(pawn) is not {} comp) return [];
        var names=subjects.Select(Subject).ToHashSet();
        var defs=Definitions.Where(d=>names.Contains(d.defName)).ToList();
        foreach(var def in defs) Grant(comp,def);
        return defs.Select(d=>d.defName).ToArray();
    }
    private static void GrantScenario(object component,BackstoryDef story)
    {
        if (Options.Scenarios && Template(story)==null && Scenarios.Rules.TryGetValue(story.defName,out var names))
        {
            var direct=names.Select(Subject).ToHashSet();
            if(!DefinitionGuards.Expanded && story.defName=="Backstories_Adulthood_Architect") direct.Add("Masonry");
            foreach(var def in Definitions.Where(d=>direct.Contains(d.defName))) Grant(component,def);
        }
    }
    private static bool HasGap(Pawn pawn) => pawn.story is null || !Stories(pawn).Any() ||
        Stories(pawn).Any(Missing);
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
        StartKnowledge.Install(harmony,Type("ProficiencyComp"));
        RuntimeChecks.InstallFixture(harmony);
        var elder=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="ElderhoodBackstory")
            ?.GetType("ElderhoodBackstory.CompElderhoodBackstory")?.GetProperty("Elderhood")?.SetMethod;
        if(elder!=null) harmony.Patch(elder,postfix:new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(ElderChanged)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyResolver"),"ResolveForPawn"), prefix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Resolve)), postfix:new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Resolved)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyComp"),"Initialize",[typeof(bool),typeof(bool)]), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Initialized)));
        harmony.Patch(AccessTools.Method(Type("ProficiencyComp"),"PostExposeData"), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(Expose)));
        if(ModsConfig.BiotechActive && AccessTools.Method(typeof(Pawn_GeneTracker),"Notify_GenesChanged") is {} changed)
            harmony.Patch(changed,postfix:new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(GenesChanged)));
        harmony.Patch(AccessTools.Method(typeof(SkillRecord),nameof(SkillRecord.Learn)), prefix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(BeforeLearning)), postfix: new HarmonyMethod(typeof(KnowledgeCompatibility),nameof(AfterLearning)));
    }
    private static void GenesChanged(Pawn_GeneTracker __instance)
    {
        // Wait for the complete gene replacement, not intermediate aptitude values.
        if (Scribe.mode!=LoadSaveMode.Inactive || !SkillBasedKnowledgeEnabled ||
            __instance.pawn is not { Spawned:true, Dead:false } pawn || Component(pawn) is not {} comp ||
            !states.TryGetValue(comp,out var state) || state.Version<2) return;
        Current.Game?.GetComponent<RuntimeChecks>()?.PendingSkills.Add(pawn);
    }
    private static void BeforeLearning(SkillRecord __instance, out int __state) => __state = __instance.Level;
    private static void AfterLearning(SkillRecord __instance, int __state)
    {
        if (!SkillBasedKnowledgeEnabled || __instance.Level <= __state) return;
        if (Read(__instance,"pawn") is Pawn pawn && Component(pawn) is {} component) ApplySkillFloor(pawn,component);
    }
    internal static object? Component(Pawn pawn) => pawn.AllComps.FirstOrDefault(c=>c.GetType() == Type("ProficiencyComp"));
    private static IEnumerable<Def> Definitions => ((IEnumerable)typeof(DefDatabase<>).MakeGenericType(Type("ProficiencyDef")).GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>();
    private static bool Resolve(Pawn __0, object __1, ref bool __2)
    {
        var state=states.GetOrCreateValue(__1);
        state.Version=3;
        if(!Options.Templates || state.Loaded || __0.story==null) return false;
        if(Options.Preset==KnowledgePreset.Original && HasGap(__0)) return false;
        __2=true;
        return true;
    }
    private static void Resolved(Pawn __0, object __1)
    {
        AssignBackgrounds(__0,__1,states.GetOrCreateValue(__1).Loaded);
    }
    private static void Initialized(object __instance)
    {
        if (__instance is not ThingComp { parent: Pawn pawn }) return;
        if (pawn.story is null)
        {
            ApplySkillFloor(pawn,__instance);
            return;
        }
        var state = states.GetOrCreateValue(__instance);
        if (state.Version < 2)
        {
            // Old saves recover guaranteed background grants, without rerolling old random grants.
            if(state.Loaded) AssignBackgrounds(pawn,__instance,true);
            else AccessTools.Method(Type("ProficiencyResolver"),"ResolveForPawn").Invoke(null,[pawn,__instance,false]);
            state.Version = 3;
        }
        else if (state.Version == 2)
        {
            // Migrate only new awards. Never replay a previous template or remove learned subjects.
            foreach(var story in Stories(pawn))
            {
                if (Template(story)!=null) Supplement(pawn,__instance,story);
                else if (Options.Scenarios && story.defName=="ZCB_AspiringChef")
                    foreach(var def in Definitions.Where(d=>d.defName=="ReadingWriting")) Grant(__instance,def,1);
            }
            state.Version = 3;
        }
        ApplySkillFloor(pawn,__instance);
    }
    private static void Expose(object __instance)
    {
        var state = states.GetOrCreateValue(__instance);
        if (Scribe.mode == LoadSaveMode.LoadingVars) state.Loaded = true;
        Scribe_Values.Look(ref state.Version,"hskAddonKnowledgeVersion",0);
        if(Scribe.mode==LoadSaveMode.LoadingVars) state.Legacy=state.Version<2;
        Scribe_Collections.Look(ref state.Paid,"llHskSkillCredit",LookMode.Value,LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            RepairStudyState(__instance);
            Initialized(__instance);
            state.Legacy=false;
        }
    }
    // A removed subject can leave a null key in an expiring learning modifier.
    // Keep every resolved record, including knowledge unavailable in the current settings.
    internal static int RepairStudyState(object component)
    {
        int lost=0;
        foreach(var (field,key) in new[]{("learningMods","proficiency"),("proficiencies","def")})
        {
            if(Read(component,field) is not IList entries) continue;
            for(int i=entries.Count-1;i>=0;i--)
                if(entries[i] is not {} entry || Read(entry,key) is not Def)
                {
                    entries.RemoveAt(i);
                    lost++;
                }
        }
        if(lost>0) (Read(component,"learningModsCache") as IDictionary)?.Clear();
        return lost;
    }
    private static void Supplement(Pawn pawn, object component, BackstoryDef story)
    {
        if (!Options.Scenarios || !Options.Templates ||
            !Scenarios.Supplements.TryGetValue(story.defName,out var subjects)) return;
        if (story.defName=="MedievalSlave49" && pawn.ageTracker.AgeBiologicalYears<9) return;
        foreach(var definition in Definitions.Where(d=>subjects.Select(Subject).Contains(d.defName)))
            Grant(component,definition,1);
    }
    private static void AssignBackgrounds(Pawn pawn, object component, bool recover)
    {
        if (pawn.story is null || Options.IgnoreStories) return;
        if (Options.Preset == KnowledgePreset.Original && HasGap(pawn)) return;
        foreach (var background in Stories(pawn))
        {
            var template = Template(background);
            if (template is null)
            {
                GrantScenario(component,background);
                continue;
            }
            if (!Options.Templates) continue;
            Supplement(pawn,component,background);
            if(recover)
                foreach (var definition in (Read(template,"proficiencies") as IEnumerable)?.Cast<Def>() ?? []) Grant(component,definition);
        }
    }
    // Only inferred skill grants are filtered. A later template or actual study can teach the subject.
    private static bool ExcludesInference(Pawn pawn,string skill,string subject)
    {
        if (!Options.Scenarios) return false;
        return pawn.story?.Childhood?.defName switch
        {
            "TribeChild40" => subject is "ReadingWriting" or "Mechanics" or "Machining",
            "ZCB_TribalDreamer" => subject=="Speaking",
            "ZCB_BuddingArtist" or "ZCB_TribalArtist2" => skill=="Artistic",
            "ZCB_SerialKiller" or "ZCB_ChildSuperSoldier" => (skill is "Melee" or "Shooting") && subject=="FirstAid",
            _ => false
        };
    }
    internal static void ApplySkillFloor(Pawn pawn, object component)
    {
        if (!SkillBasedKnowledgeEnabled || pawn.skills is null || !pawn.RaceProps.Humanlike) return;
        if (Options.Policy == SkillPolicy.Missing && !HasGap(pawn)) return;
        var definitions = Definitions.ToDictionary(d=>d.defName);
        var minimum = new Dictionary<Def,float>();
        void Include(string name, float share, string source)
        {
            if (ExcludesInference(pawn,source,name)) return;
            if (definitions.TryGetValue(Subject(name),out var def))
                minimum[def] = Math.Max(share,minimum.GetValueOrDefault(def));
        }
        if (QualifiesForLiteracy(pawn)) Include("ReadingWriting",1,"Literacy");
        foreach (var skill in pawn.skills.skills)
        {
            if (skill.Level < Options.Levels[0] || skill.TotallyDisabled) continue;
            int tier = Options.Levels.Count(level=>skill.Level>=level);
            if (skill.def.defName is "Melee" or "Shooting")
            {
                // Both combat skills overlap. Neither produces a trained medic.
                Include("FirstAid",tier * .125f,skill.def.defName);
                continue;
            }
            foreach (var floor in floors)
            {
                if (skill.def.defName != floor.Skill || tier * 5 < floor.Level) continue;
                if (definitions.ContainsKey(Subject(floor.Subject))) Include(floor.Subject,floor.Share,floor.Skill);
                else if (floor.Alternate != null) Include(floor.Alternate,floor.AlternateShare,floor.Skill);
            }
        }
        foreach (var pair in minimum)
            if (pair.Value >= 1 || Options.Policy != SkillPolicy.Unlock)
                Grant(component,pair.Key,pair.Value);
    }
    internal static bool QualifiesForLiteracy(Pawn pawn) => !ExcludesInference(pawn,"Literacy","ReadingWriting") && pawn.RaceProps.Humanlike && pawn.skills is not null &&
        (pawn.skills.skills.Any(s=>s.def == SkillDefOf.Intellectual && s.Level >= Options.Intellectual && !s.TotallyDisabled) ||
         pawn.ageTracker.AgeBiologicalYears >= Options.Age && pawn.skills.skills.Any(s=>!s.TotallyDisabled && (s.Level >= Options.Ordinary || s.Level >= Options.Passion && s.passion != Passion.None)));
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
        if (AccessTools.Property(record.GetType(),"Complete").GetValue(record) is true) return;
        if (share == 1) { AccessTools.Property(record.GetType(),"Complete").SetValue(record,true); return; }
        var state=states.GetOrCreateValue(component);
        float prior=Credited(component,definition.defName);
        var paid=state.Paid ??= new();
        // A pre-ledger save may already include the entire original skill floor.
        bool additive=Options.Policy==SkillPolicy.Add && (!state.Loaded || paid.ContainsKey(definition.defName) || !state.Legacy);
        paid[definition.defName]=Math.Max(prior,share.Value);
        bool complete=true;
        foreach(var pair in new[]{("practicalXpEarned","costPractical"),("theoreticalXpEarned","costTheoretical")})
        {
            float current = (float)Read(record,pair.Item1)!;
            float cost = Convert.ToSingle(Read(definition,pair.Item2));
            float minimum = additive ? Math.Min(cost,current+cost*Math.Max(0,share.Value-prior)) : cost*share.Value;
            if(current < minimum) Write(record,pair.Item1,minimum);
            if(Math.Max(current,minimum)<cost) complete=false;
        }
        if(complete) AccessTools.Property(record.GetType(),"Complete").SetValue(record,true);
    }
}
