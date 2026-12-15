using HarmonyLib;
using RimWorld;
using Verse;

namespace LifeLessonsHskAddon;

internal static class StartKnowledge
{
    internal record Rule(string Role, string[] Subjects, string? Research = null);
    // A role is filled by one selected founder. Explicit empty entries are reviewed starts.
    internal static readonly Dictionary<string,Rule[]> Rules = new()
    {
        ["Crashlanded"] = [],
        ["Tutorial"] = [],
        ["LostTribe"] = [new("Crafting",["BasicFabrication"]),new("Plants",["PlantCare"])],
        ["TheRichExplorer"] = [new("Intellectual",["Computers","BasicMathematics"])],
        ["NakedBrutality"] = [],
        ["Mechanitor"] = [new("Intellectual",["Programming","Electronics","Biology","AdvancedConstruction"],"BasicMechtech")],
        ["Sanguophage"] = [new("Construction",["AdvancedConstruction"],"Deathrest")],
        ["TheAnomaly"] = [new("Intellectual",["BasicScience","Computers"])],
        ["TheGravship"] = [new("Intellectual",["Piloting"],"BasicGravtech"),new("Crafting",["Mechanics"],"OrbitalTech")],
        ["Expedition"] = [],
        ["BloodthirstyTribe"] = [],
        ["NovaScenario"] = [new("Construction",["Construction"])],
        ["TwoTails"] = [],
        ["Crashlanded_Nuclear_Fallout"] = [new("Crafting",["AdvancedFabrication"],"Stones_C1")],
        ["MoonFall"] = [new("Crafting",["BasicFabrication"]),new("Plants",["PlantCare"])],
        ["BadTrip"] = [],
        ["ArchoCultist"] = [new("Intellectual",["ReadingWriting","BasicMathematics"])],
        ["DesertersConquest"] = [new("Medicine",["FirstAid","AdvancedFirstAid"])],
        ["ChJAndroidResistance"] = [],
        ["ChjAndroidRunner"] = [new("Intellectual",["Robotics","Programming","AdvancedScience","AdvancedMathematics"],"Droids_E2")],
        ["ChjAndroidTheMechanist"] = [new("Crafting",["Robotics","Programming","AdvancedConstruction","Engineering"],"Droids_D2")],
        ["NorbaliusMechanicus_HMC"] = [new("Social",["Speaking","ReadingWriting"]),new("Crafting",["Mechanics","Electronics"],"MicroTurrets_HMC")],
        ["HMC_LostHomunculus"] = [],
        ["RevengeAsari"] = []
    };
    internal static string? Match(Scenario scenario)
    {
        var all=DefDatabase<ScenarioDef>.AllDefsListForReading;
        var direct=all.FirstOrDefault(d=>ReferenceEquals(d.scenario,scenario));
        if(direct!=null) return direct.defName;
        if(string.IsNullOrEmpty(scenario.name) || !string.IsNullOrEmpty(scenario.fileName)) return null;
        var matches=all.Where(d=>d.scenario?.name==scenario.name).Take(2).ToList();
        return matches.Count==1 ? matches[0].defName : null;
    }
    private static bool Eligible(Pawn p) => p.RaceProps.Humanlike && !p.Dead && !p.IsMutant && !p.DevelopmentalStage.Baby() &&
        p.skills!=null && KnowledgeCompatibility.Component(p)!=null;
    internal static Pawn? SelectFounder(IReadOnlyCollection<Pawn> founders,string id,string skillName,HashSet<Pawn>? assigned=null)
    {
        var skill=DefDatabase<SkillDef>.GetNamed(skillName);
        var eligible=founders.Where(Eligible);
        if(id=="DesertersConquest") eligible=eligible.Where(p=>p.kindDef.defName=="Player_DeserterMedic");
        if(id=="Mechanitor") eligible=eligible.Where(p=>p.kindDef.defName=="Mechanitor" || p.mechanitor!=null);
        var candidates=eligible.ToList();
        if(candidates.Count==1 && founders.Count==1) return candidates[0];
        return candidates.Where(p=>!p.skills.GetSkill(skill).TotallyDisabled)
            .OrderByDescending(p=>p.skills.GetSkill(skill).Level)
            .ThenBy(p=>assigned?.Contains(p)==true)
            .ThenByDescending(p=>p.skills.GetSkill(skill).passion).FirstOrDefault();
    }
    internal static void Apply(Scenario scenario,List<Pawn> founders,Action<string,Pawn>? onGrant=null)
    {
        var settings=KnowledgeCompatibility.Options;
        if(!settings.Context || !(settings.Starts || settings.ShareResearch)) return;
        var projects=scenario.AllParts.OfType<ScenPart_StartingResearch>()
            .Select(p=>StateGuards.Read(p,"project")).OfType<ResearchProjectDef>().Distinct().ToList();
        if(settings.ShareResearch)
        {
            var required=projects.SelectMany(p=>p.modExtensions ?? [])
                .Where(e=>e.GetType().FullName=="LifeLessons.ResearchProficiencyExtension")
                .SelectMany(e=>(StateGuards.Read(e,"requirements") as IEnumerable<Def>) ?? [])
                .Select(d=>d.defName).Distinct().ToArray();
            if(required.Length>0)
                foreach(var founder in founders.Where(Eligible))
                    KnowledgeCompatibility.GrantStartingSubjects(founder,required);
        }
        if(!settings.Starts || Match(scenario) is not {} id || !Rules.TryGetValue(id,out var rules)) return;
        var assigned=new HashSet<Pawn>();
        foreach(var rule in rules)
        {
            if(rule.Research!=null && !projects.Any(p=>p.defName==rule.Research)) continue;
            var pawn=SelectFounder(founders,id,rule.Role,assigned);
            if(pawn==null) continue;
            var granted=KnowledgeCompatibility.GrantStartingSubjects(pawn,rule.Subjects);
            if(granted.Length==0) continue;
            assigned.Add(pawn);
            onGrant?.Invoke(rule.Role,pawn);
            Log.Message($"[LL-HSK] Start {id} / {pawn.ThingID}: {string.Join(", ",granted)}");
        }
    }

    internal static void Install(Harmony harmony,Type component)
    {
        harmony.Patch(AccessTools.Method(component,"GetLearningMod"),postfix:new HarmonyMethod(typeof(StartKnowledge),nameof(Learning)));
    }
    internal static string? Domain(string subject) => subject switch
    {
        "Construction" or "BasicConstruction" or "AdvancedConstruction" or "Carpentry" or "Masonry" => "Construction",
        "BasicFabrication" or "AdvancedFabrication" or "Smithing" or "Machining" or "Blacksmithing" or
            "PrinciplesWoodworking" or "WoodWorking" or "MetalWorking" or "Tailoring" or "Mechanics" or
            "MechanicalAssembly" or "ElectricalAssembly" or "RoboticsAssembly" or "Glassblowing" or "Glassworking"
            => "Crafting",
        "Biology" or "PlantCare" or "Cultivation" or "Phytology" or "FoundationsBiology" or "Hydroponics" or
            "SoilScience" or "Forestry" or "Fertilization" => "Plants",
        "Ecology" => "Animals",
        "Geology" or "Mineralogy" or "FoundationsGeology" or "AdvancedGeology" or "PetroleumGeology" or "Geophysics"
            or "Petrology" or "Hydrogeology" => "Mining",
        "Cooking" or "SkilledCooking" or "Baking" or "Boiling" or "Grilling" or "Braising" or "CheeseMaking" or
            "Brewing" or "Fermentation" or "DeepFrying" or "Basting" or "Caramelization" or "PanFrying" or
            "Poaching" or "PressureCooking" or "Roasting" or "Sauteing" or "Searing" or "Simmering" or "SousVide" or
            "Stew" or "StirFrying" => "Cooking",
        "FirstAid" or "AdvancedFirstAid" or "Medical" or "Anatomy" or "Pharmacology" or "MedicineCompounding" or
            "Orthopedics" or "Neurosurgery" or "CardiothoracicSurgery" or "GeneralSurgery" or "PlasticSurgery" or
            "TraumaSurgery" or "TransplantSurgery" => "Medicine",
        "Artisan" or "Carving" => "Artistic",
        "Speaking" => "Social",
        "Programming" or "BasicMathematics" or "SimpleMathematics" or "BasicScience" or "Computers" or
            "AdvancedMathematics" or "Algebra" or "Calculus" or "AdvancedScience" or "Robotics" or "Engineering" or
            "MechanicalEngineering" or "ElectricalEngineering" or "Electronics" or "FoundationPhysics" or
            "FoundationChemistry" or "Physics" or "Chemistry" or "AdvancedChemistry" or "Bioelectronics" =>
            "Intellectual",
        _ => null
    };
    internal static bool Supports(string meme,string subject) => meme switch
    {
        "Transhumanist" => subject is "Bionics" or "BionicsAssembly" or "Electronics" or "Bioelectronics" or
            "NeuralInterfacing" or "Robotics" or "RoboticsAssembly" or "Microbionics",
        "NaturePrimacy" => subject is "PlantCare" or "Phytology" or "Ecology" or "Cultivation" or "FoundationsBiology",
        "Rancher" => subject=="Ecology",
        "HumanPrimacy" => subject is "Artisan" or "Carving" or "BasicFabrication" or "PrinciplesWoodworking",
        _ => false
    };
    internal static bool RaceSpecialty(ThingDef race,string? skill)
    {
        string? stat=skill switch
        {
            "Plants"=>"PlantHarvestYield", "Mining"=>"MiningYield", "Medicine"=>"MedicalTendQuality",
            "Construction"=>"ConstructionSpeed", "Crafting"=>"GeneralLaborSpeed", "Intellectual"=>"ResearchSpeed",
            _=>null
        };
        return stat!=null && race.statBases?.Any(m=>m.stat.defName==stat && m.value>1f)==true;
    }
    internal static float Bonus(bool ideology,bool aptitude,bool specialty) => ideology || aptitude || specialty ? 1.1f : 1f;
    private static void Learning(ThingComp __instance,Def __0,ref float __result)
    {
        var settings=KnowledgeCompatibility.Options;
        if(!settings.Context || __result<=0 || __instance.parent is not Pawn pawn || __0==null) return;
        // The original already multiplies job XP by racial GlobalLearningFactor.
        bool ideology=settings.Beliefs && ModsConfig.IdeologyActive && pawn.Ideo?.memes?.Any(m=>Supports(m.defName,__0.defName))==true;
        var domain=Domain(__0.defName);
        bool aptitude=settings.Talents && domain is {} name && pawn.skills?.GetSkill(DefDatabase<SkillDef>.GetNamed(name)) is {TotallyDisabled:false,Aptitude:>0};
        __result*=Bonus(ideology,aptitude,settings.Specialties && RaceSpecialty(pawn.def,domain));
    }
}
