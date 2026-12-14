using System.Collections;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LifeLessonsHskAddon;
internal static class KnowledgeChecks
{
    private static void Require(bool value,string label) { if(!value) throw new InvalidOperationException("Knowledge check failed: "+label); Log.Message("[LL-HSK-KNOWLEDGE] PASS "+label); }
    private static object? Record(object component,string name) => ((IEnumerable)AccessTools.Property(component.GetType(),"Proficiencies").GetValue(component)!).Cast<object>().FirstOrDefault(r=>StateGuards.Read(r,"def") is Def d && d.defName==name);
    internal static bool Complete(object component,string name) => Record(component,name) is {} record && AccessTools.Property(record.GetType(),"Complete").GetValue(record) is true;
    private static object Reset(Pawn pawn,int construction)
    {
        var component=KnowledgeCompatibility.Component(pawn)!;
        StateGuards.Write(component,"proficiencies",null);
        var stateField=AccessTools.Field(typeof(KnowledgeCompatibility),"states");
        var states=stateField.GetValue(null)!;
        states.GetType().GetMethod("Remove",[typeof(object)])!.Invoke(states,[component]);
        foreach(var skill in pawn.skills.skills) { skill.Level=0; skill.passion=Passion.None; }
        pawn.skills.GetSkill(SkillDefOf.Construction).Level=construction;
        return component;
    }
    private static void CheckBackstoryOnly(Pawn pawn, BackstoryDef known, BackstoryDef unknownChild, BackstoryDef unknownAdult)
    {
        var enabled = KnowledgeCompatibility.SkillBasedKnowledgeEnabled;
        KnowledgeCompatibility.SkillBasedKnowledgeEnabled = false;
        try
        {
            var knownAdult = new BackstoryDef
            {
                defName = "LLHSK_QA_KnownAdult",
                slot = BackstorySlot.Adulthood,
                modExtensions = known.modExtensions
            };
            foreach (var (childhood, adulthood, hasTemplate) in new[]
            {
                (known, unknownAdult, true),
                (unknownChild, knownAdult, true),
                (known, knownAdult, true),
                (unknownChild, unknownAdult, false)
            })
            {
                pawn.story.Childhood = childhood;
                pawn.story.Adulthood = adulthood;
                var component = Reset(pawn, 9);
                AccessTools.Method(component.GetType(), "Initialize").Invoke(component, null);
                Require(Complete(component, "Speaking") == hasTemplate && Complete(component, "ReadingWriting") == hasTemplate,
                    $"backstory-only mode handles {childhood.defName} and {adulthood.defName}");
                Require(Record(component, "Construction") is null, "backstory-only mode skips starting skill credit");

                var construction = pawn.skills.GetSkill(SkillDefOf.Construction);
                construction.xpSinceLastLevel = construction.XpRequiredForLevelUp - 1;
                construction.Learn(1000f, direct: true);
                Require(construction.Level >= 10 && Record(component, "AdvancedConstruction") is null,
                    "backstory-only mode skips skill level-up credit");
                Require(Complete(component, "ReadingWriting") == hasTemplate,
                    "backstory-only mode skips literacy on skill level-up");
            }
        }
        finally
        {
            pawn.story.Childhood = unknownChild;
            pawn.story.Adulthood = unknownAdult;
            KnowledgeCompatibility.SkillBasedKnowledgeEnabled = enabled;
        }
    }

    private static void CheckPolicies(Pawn pawn, BackstoryDef known, BackstoryDef child, BackstoryDef adult)
    {
        var settings=KnowledgeCompatibility.Options;
        object Start(int level)
        {
            var comp=Reset(pawn,level);
            AccessTools.Method(comp.GetType(),"Initialize").Invoke(comp,null);
            return comp;
        }
        pawn.story.Childhood=known;
        pawn.story.Adulthood=adult;
        settings.Preset=KnowledgePreset.Original;
        var comp=Start(15);
        Require(!Complete(comp,"Speaking") && !Complete(comp,"Construction"),"strict missing pair");
        settings.Preset=KnowledgePreset.Extended;
        comp=Start(15);
        Require(Complete(comp,"Speaking") && !Complete(comp,"Construction"),"extended preserves known story");
        settings.Preset=KnowledgePreset.Custom;
        comp=Start(10);
        Require(Complete(comp,"Construction") && Record(comp,"AdvancedConstruction")==null,"default excludes partial XP");
        settings.Original=false;
        Require(!Complete(Start(0),"Speaking"),"original template toggle");
        settings.Original=true;
        settings.Policy=SkillPolicy.Replace;
        comp=Start(5);
        Require(!Complete(comp,"Speaking") && Complete(comp,"Construction"),"replace skips story");
        settings.Policy=SkillPolicy.Missing;
        pawn.story.Adulthood=null;
        Require(!Complete(Start(5),"Construction"),"complete coverage excludes fallback");
        pawn.story.Childhood=child;
        pawn.story.Adulthood=adult;
        settings.Levels[0]=7;
        Require(!Complete(Start(6),"Construction") && Complete(Start(7),"Construction"),"custom tier");
        settings.Levels[0]=5;
        comp=Start(10);
        var record=Record(comp,"AdvancedConstruction")!;
        var cost=Convert.ToSingle(StateGuards.Read(StateGuards.Read(record,"def")!,"costPractical"));
        settings.Policy=SkillPolicy.Add;
        pawn.skills.GetSkill(SkillDefOf.Construction).Level=0;
        comp=Start(0);
        var records=(IList)AccessTools.Property(comp.GetType(),"Proficiencies").GetValue(comp)!;
        records.Add(record);
        StateGuards.Write(record,"practicalXpEarned",cost*.2f);
        StateGuards.Write(record,"theoreticalXpEarned",0f);
        pawn.skills.GetSkill(SkillDefOf.Construction).Level=10;
        KnowledgeCompatibility.ApplySkillFloor(pawn,comp);
        KnowledgeCompatibility.ApplySkillFloor(pawn,comp);
        Require(cost>0 && Math.Abs((float)StateGuards.Read(record,"practicalXpEarned")!-cost*.7f)<.01f,"add once over earned progress");
        Require(KnowledgeCompatibility.Credited(comp,"AdvancedConstruction")==.5f,"partial credit ledger");
        settings.Preset=KnowledgePreset.Extended;
        var stories=DefDatabase<BackstoryDef>.AllDefsListForReading;
        var missing=stories.Where(b=>KnowledgeCompatibility.Template(b)==null).ToList();
        Require(missing.Count==Scenarios.Rules.Count && missing.All(b=>Scenarios.Rules.ContainsKey(b.defName)),"full profile coverage "+missing.Count);
        var elder=KnowledgeCompatibility.ElderComp(pawn)!;
        Require(elder!=null,"elderhood component");
        foreach(var pair in Scenarios.Supplements)
        {
            var b=DefDatabase<BackstoryDef>.GetNamed(pair.Key);
            pawn.story.Childhood=b.slot==BackstorySlot.Childhood?b:child;
            pawn.story.Adulthood=b.slot==BackstorySlot.Adulthood?b:adult;
            comp=Start(0);
            Require(pair.Value.All(name=>Complete(comp,name)),"supplement "+b.defName);
        }
        foreach(var b in missing)
        {
            bool old=b.defName.StartsWith("Elderhood_");
            StateGuards.Write(elder!,"elderhood",old?b:null);
            pawn.story.Childhood=!old && b.slot==BackstorySlot.Childhood?b:child;
            pawn.story.Adulthood=!old && b.slot==BackstorySlot.Adulthood?b:adult;
            comp=Start(0);
            var expected=Scenarios.Rules[b.defName];
            Require(expected.All(name=>Complete(comp,name)) && (expected.Length>0 ||
                ((IList)AccessTools.Property(comp.GetType(),"Proficiencies").GetValue(comp)!).Count==0),"scenario "+b.defName);
        }
        StateGuards.Write(elder!,"elderhood",null);
        pawn.story.Childhood=DefDatabase<BackstoryDef>.GetNamed("ZCB_Farmhand");
        pawn.story.Adulthood=adult;
        settings.Preset=KnowledgePreset.Custom;
        settings.Policy=SkillPolicy.Unlock;
        settings.Hsk=false;
        Require(!Complete(Start(0),"PlantCare"),"HSK scenarios disabled");
        settings.Hsk=true;
        Require(Complete(Start(0),"PlantCare"),"HSK scenarios enabled");
        settings.Intellectual=8;
        settings.Ordinary=12;
        settings.Passion=9;
        settings.Age=31;
        comp=Start(10);
        Require(!Complete(comp,"ReadingWriting"),"custom literacy restrictions");
        settings.Intellectual=5;
        settings.Ordinary=10;
        settings.Passion=6;
        settings.Age=18;
        pawn.story.Childhood=child;
        pawn.story.Adulthood=adult;
        settings.Preset=KnowledgePreset.Custom;
        settings.Policy=SkillPolicy.Missing;
    }

    private static void CheckExceptions(Pawn pawn, BackstoryDef child, BackstoryDef adult)
    {
        var settings=KnowledgeCompatibility.Options;
        settings.Policy=SkillPolicy.Unlock;
        object Check(string childhood,string skill,int level, string? adulthood=null)
        {
            pawn.story.Childhood=DefDatabase<BackstoryDef>.GetNamed(childhood);
            pawn.story.Adulthood=adulthood==null?adult:DefDatabase<BackstoryDef>.GetNamed(adulthood);
            pawn.Notify_DisabledWorkTypesChanged();
            var comp=Reset(pawn,0);
            pawn.skills.GetSkill(DefDatabase<SkillDef>.GetNamed(skill)).Level=level;
            AccessTools.Method(comp.GetType(),"Initialize").Invoke(comp,null);
            return comp;
        }
        var comp=Check("TribeChild40","Crafting",20);
        Require(!Complete(comp,"ReadingWriting") && !Complete(comp,"Mechanics") && Complete(comp,"BasicFabrication"),"tribal training excludes inferred literacy and mechanics only");
        Require(Complete(Check("TribeChild40","Intellectual",10,"Novelist7"),"ReadingWriting"),"later education wins");
        settings.Policy=SkillPolicy.Replace;
        Require(Complete(Check("TribeChild40","Construction",12),"ReadingWriting"),"skills only ignores narrative");
        settings.Policy=SkillPolicy.Unlock;
        Require(!Complete(Check("ZCB_TribalDreamer","Social",15),"Speaking"),"social exception");
        foreach(var id in new[]{"ZCB_BuddingArtist","ZCB_TribalArtist2"})
        {
            Require(!Complete(Check(id,"Artistic",18),"BasicFabrication"),"no inferred trade "+id);
            Require(Complete(Check(id,"Crafting",8),"BasicFabrication"),"independent trade "+id);
        }
        settings.Policy=SkillPolicy.Add;
        foreach(var id in new[]{"ZCB_ChildSuperSoldier","ZCB_SerialKiller"})
            Require(Record(Check(id,"Shooting",20),"FirstAid")==null,"no inferred aid "+id);
        settings.Preset=KnowledgePreset.Extended;
        Require(Complete(Check("MedievalSlave49","Intellectual",0),"ReadingWriting"),"reading after nine");
        pawn.ageTracker.AgeBiologicalTicks=8L*GenDate.TicksPerYear;
        Require(!Complete(Check("MedievalSlave49","Intellectual",0),"ReadingWriting"),"no early literacy");
        pawn.ageTracker.AgeBiologicalTicks=30L*GenDate.TicksPerYear;
        settings.Preset=KnowledgePreset.Original;
        Require(!Complete(Check("MedievalSlave49","Intellectual",0,"CaveBuilder81"),"ReadingWriting"),"original skips corrections");
        pawn.story.Childhood=child;
        pawn.story.Adulthood=adult;
        pawn.Notify_DisabledWorkTypesChanged();
        settings.Preset=KnowledgePreset.Custom;
        settings.Policy=SkillPolicy.Missing;
    }
    private static string? creditPawn;
    private static void PrepareCreditSave()
    {
        foreach(var pawn in PawnsFinder.AllMaps_FreeColonistsSpawned)
        {
            var comp=KnowledgeCompatibility.Component(pawn)!;
            var skill=pawn.skills.GetSkill(SkillDefOf.Construction);
            if(skill.TotallyDisabled || Complete(comp,"AdvancedConstruction")) continue;
            skill.Level=10;
            KnowledgeCompatibility.Options.Policy=SkillPolicy.Add;
            KnowledgeCompatibility.ApplySkillFloor(pawn,comp);
            creditPawn=pawn.ThingID;
            Require(KnowledgeCompatibility.Credited(comp,"AdvancedConstruction")==.5f,"credit before save");
            return;
        }
        Log.Message("[LL-HSK-QA] No eligible colonist for partial credit save test");
    }

    internal static void BeforeSave()
    {
        var original=KnowledgeCompatibility.Options;
        KnowledgeCompatibility.Options=new();
        var pawn=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        try
        {
        pawn.ageTracker.AgeBiologicalTicks=30L*GenDate.TicksPerYear;
        // Synthetic unsupported background checks compatibility without copying upstream definitions.
        var unknown=new BackstoryDef {defName="LLHSK_QA_Unknown",slot=BackstorySlot.Adulthood};
        pawn.story.Adulthood=unknown;
        pawn.story.Childhood=DefDatabase<BackstoryDef>.GetNamed("UrbworldCriminal6");
        var component=Reset(pawn,0);
        // A lazy getter before initialization used to prevent all starting grants.
        _=AccessTools.Property(component.GetType(),"Proficiencies").GetValue(component);
        AccessTools.Method(component.GetType(),"Initialize").Invoke(component,null);
        Require(Complete(component,"Speaking") && Complete(component,"ReadingWriting"),"known childhood survives unknown adulthood and early getter");
        var unknownChild = new BackstoryDef {defName="LLHSK_QA_UnknownChild",slot=BackstorySlot.Childhood,spawnCategories=[]};
        pawn.story.traits.allTraits.Clear();
        pawn.Notify_DisabledWorkTypesChanged();
        CheckBackstoryOnly(pawn, pawn.story.Childhood!, unknownChild, unknown);
        CheckPolicies(pawn,DefDatabase<BackstoryDef>.GetNamed("UrbworldCriminal6"),unknownChild,unknown);
        CheckExceptions(pawn,unknownChild,unknown);
        foreach(int level in new[]{0,4,5,9,10,14,15,19,20})
        {
            component=Reset(pawn,level);
            AccessTools.Method(component.GetType(),"Initialize").Invoke(component,null);
            Require(Complete(component,"ReadingWriting")== (level>=10),"construction literacy follows actual skill rule at level "+level);
            Require(Complete(component,"Construction")== (level>=5),"Construction floor at level "+level);
            Require(Complete(component,"AdvancedConstruction")== (level>=15),"AdvancedConstruction completion at level "+level);
            if(level>=10 && level<15)
            {
                var record=Record(component,"AdvancedConstruction")!;
                var definition=StateGuards.Read(record,"def")!;
                Require((float)StateGuards.Read(record,"practicalXpEarned")! == Convert.ToSingle(StateGuards.Read(definition,"costPractical"))*0.5f,"advanced practical half-credit at level "+level);
                Require((float)StateGuards.Read(record,"theoreticalXpEarned")! == Convert.ToSingle(StateGuards.Read(definition,"costTheoretical"))*0.5f,"advanced theory half-credit at level "+level);
            }
        }
        foreach(var example in new[]{(4,5,Passion.Major,30,false),(5,0,Passion.None,30,true),(0,6,Passion.Minor,30,true),(0,6,Passion.None,30,false),(0,9,Passion.None,30,false),(0,10,Passion.None,30,true),(0,6,Passion.Major,17,false),(0,10,Passion.None,17,false)})
        {
            component=Reset(pawn,example.Item2);
            pawn.ageTracker.AgeBiologicalTicks=(long)example.Item4*GenDate.TicksPerYear;
            pawn.skills.GetSkill(SkillDefOf.Construction).passion=example.Item3;
            pawn.skills.GetSkill(SkillDefOf.Intellectual).Level=example.Item1;
            AccessTools.Method(component.GetType(),"Initialize").Invoke(component,null);
            Require(Complete(component,"ReadingWriting")==example.Item5,$"literacy intellect={example.Item1}, skill={example.Item2}, passion={example.Item3}, age={example.Item4}");
        }
        pawn.ageTracker.AgeBiologicalTicks=30L*GenDate.TicksPerYear;
        foreach (var (skill,subject) in new (string,string)[] {
            ("Plants","PlantCare"), ("Mining","Geology"), ("Medicine","FirstAid"),
            ("Social","Speaking"), ("Crafting","BasicFabrication"), ("Cooking","Cooking"),
            ("Intellectual","BasicMathematics"), ("Artistic","BasicFabrication"),
            ("Animals","Biology"), ("Melee","FirstAid"), ("Shooting","FirstAid") })
        {
            component=Reset(pawn,0);
            var active=pawn.skills.GetSkill(DefDatabase<SkillDef>.GetNamed(skill));
            active.Level=20;
            KnowledgeCompatibility.ApplySkillFloor(pawn,component);
            Require(Record(component,subject)!=null,skill+" has relevant knowledge");
            if(skill is "Shooting" or "Melee" or "Animals")
                Require(!Complete(component,subject),skill+" alone cannot qualify specialist");
            if(skill=="Plants") Require(!Complete(component,"Hydroponics"),"farmer needs separate hydroponics study");
            if(skill=="Medicine") Require(!Complete(component,"GeneralSurgery"),"doctor needs separate surgery study");
        }
        component=Reset(pawn,0);
        pawn.skills.GetSkill(SkillDefOf.Melee).Level=20;
        pawn.skills.GetSkill(SkillDefOf.Shooting).Level=20;
        KnowledgeCompatibility.ApplySkillFloor(pawn,component);
        var aid=Record(component,"FirstAid")!;
        Require(Math.Abs((float)AccessTools.Property(aid.GetType(),"PercentComplete").GetValue(aid)!-.5f)<.001f,"overlapping combat credit capped at half");
        pawn.skills.GetSkill(SkillDefOf.Medicine).Level=5;
        KnowledgeCompatibility.ApplySkillFloor(pawn,component);
        Require(Complete(component,"FirstAid"),"medicine overrides overlapping partial credit");
        component=Reset(pawn,9);
        AccessTools.Method(component.GetType(),"Initialize").Invoke(component,null);
        var construction=pawn.skills.GetSkill(SkillDefOf.Construction);
        construction.xpSinceLastLevel=construction.XpRequiredForLevelUp-1;
        construction.Learn(1000f,direct:true);
        Require(construction.Level>=10 && Record(component,"AdvancedConstruction") is not null,"crossing skill threshold updates existing pawn");
        int count=((IList)AccessTools.Property(component.GetType(),"Proficiencies").GetValue(component)!).Count;
        AccessTools.Method(component.GetType(),"Initialize").Invoke(component,null);
        Require(((IList)AccessTools.Property(component.GetType(),"Proficiencies").GetValue(component)!).Count==count,"initialization is idempotent");
        var assembly=component.GetType().Assembly;
        var proficiencyType=assembly.GetType("LifeLessons.ProficiencyDef")!;
        var extension=(DefModExtension)Activator.CreateInstance(assembly.GetType("LifeLessons.BackstoryProficiencyExtension")!)!;
        var template=Activator.CreateInstance(assembly.GetType("LifeLessons.BackstoryTemplate")!)!;
        var roll=Activator.CreateInstance(assembly.GetType("LifeLessons.ProficiencyRoll")!)!;
        var weights=(IDictionary)StateGuards.Read(roll,"weightedOptions")!;
        foreach(string name in new[]{"Speaking","ReadingWriting"})
            weights.Add(Record(component,name) is {} rec ? StateGuards.Read(rec,"def")! : typeof(DefDatabase<>).MakeGenericType(proficiencyType).GetMethod("GetNamedSilentFail")!.Invoke(null,[name])!,1);
        StateGuards.Write(roll,"rolls",5);
        var rollList=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(roll.GetType()))!;
        rollList.Add(roll);
        StateGuards.Write(template,"conditionalProficiencies",rollList);
        StateGuards.Write(extension,"template",template);
        unknown.modExtensions=[extension];
        var resolver=AccessTools.Method(assembly.GetType("LifeLessons.ProficiencyResolver"),"ResolveForPawn");
        resolver.Invoke(null,[pawn,component]); resolver.Invoke(null,[pawn,component]);
        Require(weights.Count==2,"random assignment preserves shared choices across repeated pawns");
        weights.Clear(); resolver.Invoke(null,[pawn,component]);
        Require(weights.Count==0,"empty random choices are safe");
        PrepareCreditSave();
        foreach(var colonist in PawnsFinder.AllMaps_FreeColonistsSpawned)
        {
            component=KnowledgeCompatibility.Component(colonist)!;
            if(KnowledgeCompatibility.QualifiesForLiteracy(colonist)) Require(Complete(component,"ReadingWriting"),"adult literacy "+colonist.ThingID);
            if(colonist.skills.GetSkill(SkillDefOf.Construction) is { Level: >=5, TotallyDisabled:false }) Require(Complete(component,"Construction"),"saved colonist Construction "+colonist.ThingID);
        }
        }
        finally
        {
            KnowledgeCompatibility.Options=original;
            // Pawn generation registers temporary pawns with WorkTab. Never save a dangling QA reference.
            var manager=AccessTools.TypeByName("WorkTab.PriorityManager");
            if(manager is not null) AccessTools.Method(manager,"Reset",[typeof(Pawn)]).Invoke(null,[pawn]);
        }
    }
    internal static void AfterLoad()
    {
        if(creditPawn!=null)
        {
            var saved=PawnsFinder.AllMaps_FreeColonistsSpawned.Single(p=>p.ThingID==creditPawn);
            var comp=KnowledgeCompatibility.Component(saved)!;
            Require(KnowledgeCompatibility.Credited(comp,"AdvancedConstruction")==.5f,"saved credit survives reload");
            var record=Record(comp,"AdvancedConstruction")!;
            float xp=(float)StateGuards.Read(record,"practicalXpEarned")!;
            var previous=KnowledgeCompatibility.Options;
            try
            {
                KnowledgeCompatibility.Options=new(){ Policy=SkillPolicy.Add };
                KnowledgeCompatibility.ApplySkillFloor(saved,comp);
                Require((float)StateGuards.Read(record,"practicalXpEarned")! == xp,"no repeat credit after reload");
            }
            finally { KnowledgeCompatibility.Options=previous; }
        }
        foreach(var pawn in PawnsFinder.AllMaps_FreeColonistsSpawned)
        {
            var component=KnowledgeCompatibility.Component(pawn)!;
            if(KnowledgeCompatibility.QualifiesForLiteracy(pawn)) Require(Complete(component,"ReadingWriting"),"literacy survives reload "+pawn.ThingID);
            if(pawn.skills.GetSkill(SkillDefOf.Construction) is { Level: >=5, TotallyDisabled:false }) Require(Complete(component,"Construction"),"Construction survives reload "+pawn.ThingID);
        }
    }
}
