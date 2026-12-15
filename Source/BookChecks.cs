using HarmonyLib;
using RimWorld;
using Verse.AI;
using Verse.AI.Group;
using Verse;
using System.Collections;
using System.Text.Json;

namespace LifeLessonsHskAddon;

internal static class BookChecks
{
    private static void Classroom(List<Def> subjects)
    {
        var pawn=PawnsFinder.AllMaps_FreeColonistsSpawned.First(p=>p.health.capacities.CapableOf(PawnCapacityDefOf.Sight) && !p.Downed);
        var comp=KnowledgeCompatibility.Component(pawn)!;
        var list=(IList)AccessTools.Property(comp.GetType(),"Proficiencies").GetValue(comp)!;
        var original=list.Cast<object>().ToArray();
        var assembly=ApiBridges.Dependency.Assembly;
        var teacher=ThingDef.Named("TeachersDesk");
        var desk=(ThingWithComps)ThingMaker.MakeThing(teacher,GenStuff.DefaultStuffFor(teacher));
        var manager=desk.AllComps.Single(c=>c.GetType().Name=="TeachingManagerComp");
        var job=Activator.CreateInstance(assembly.GetType("LifeLessons.LordJob_AttendClass")!)!;
        var lord=new Lord();
        StateGuards.Write(lord,"curJob",job);
        var giver=Activator.CreateInstance(assembly.GetType("LifeLessons.JobGiver_AttendClass")!)!;
        var duty=new PawnDuty {spectateRect=CellRect.SingleCell(pawn.Position)};
        var book=ThingMaker.MakeThing(ThingDef.Named("LLTextbook_Hydrogeology"));
        bool Found() => ((List<Thing>)AccessTools.Method(giver.GetType(),"FindRelevantBooks").Invoke(giver,[pawn,duty,desk])!).Contains(book);
        try
        {
            var cell=GenRadial.RadialCellsAround(pawn.Position,6,true).First(c=>c.InBounds(pawn.Map) && c.Standable(pawn.Map) && c.GetFirstItem(pawn.Map)==null);
            GenSpawn.Spawn(book,cell,pawn.Map);
            book.SetForbidden(false,false);
            StateGuards.Write(job,"teachingProficiency",subjects.Single(d=>d.defName=="Hydrogeology"));
            StateGuards.Write(manager,"activeClass",lord);
            list.Clear();
            if(Found()) throw new Exception("Illiterate student selected textbook");
            KnowledgeCompatibility.GrantStartingSubjects(pawn,["ReadingWriting"]);
            if(!Found()) throw new Exception("Student failed to find matching textbook");
            book.SetForbidden(true,false);
            if(Found()) throw new Exception("Student took a forbidden textbook");
            book.SetForbidden(false,false);
            StateGuards.Write(job,"teachingProficiency",subjects.Single(d=>d.defName=="ReadingWriting"));
            if(Found()) throw new Exception("Wrong textbook selected");
            StateGuards.Write(manager,"activeClass",null);
            if(Found()) throw new Exception("Cancelled lesson selected a textbook");
            Log.Message("[LL-HSK-QA] PASS classroom book search: literacy, matching, forbidden, unrelated, cancelled");
        }
        finally
        {
            list.Clear();
            foreach(var item in original) list.Add(item);
            if(book.Spawned) book.Destroy();
        }
    }

    internal static void Audit(List<Def> subjects,bool reload)
    {
        if(!reload)
        {
            if(RuntimeChecks.EnableProbe(["-llhskqa","-quicktest"]) || RuntimeChecks.EnableProbe(["-llhskqa","-savedatafolder=relative"]))
                throw new InvalidOperationException("Unsafe QA activation");
            Classroom(subjects);
        }
        var books=DefDatabase<ThingDef>.AllDefs.Where(d=>d.thingClass?.FullName=="LifeLessons.Textbook").ToList();
        var traders=DefDatabase<TraderKindDef>.AllDefsListForReading;
        var factions=DefDatabase<FactionDef>.AllDefsListForReading;
        var stock=new Dictionary<string,Dictionary<string,int>>();
        var sources=new Dictionary<string,string[]>();
        Rand.PushState(1729);
        try
        {
            foreach(var trader in traders)
            {
                var generators=trader.stockGenerators.OfType<StockGenerator_Tag>().Where(g=>books.Any(g.HandlesThingDef)).ToList();
                if(generators.Count==0) continue;
                var users=factions.Where(f=>f.caravanTraderKinds?.Contains(trader)==true || f.baseTraderKinds?.Contains(trader)==true ||
                    f.orbitalTraderKinds?.Contains(trader)==true || f.visitorTraderKinds?.Contains(trader)==true).ToArray();
                var faction=Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f=>users.Contains(f.def) && !f.defeated && !f.IsPlayer);
                sources[trader.defName]=users.Select(f=>f.defName).ToArray();
                var counts=stock[trader.defName]=new();
                foreach(var generator in generators)
                for(int i=0;i<384;i++)
                    foreach(var item in generator.GenerateThings(Find.CurrentMap.Tile,faction))
                        if(books.Contains(item.def)) counts[item.def.defName]=counts.GetValueOrDefault(item.def.defName)+item.stackCount;
            }
        }
        finally { Rand.PopState(); }
        var type=ApiBridges.Dependency.Assembly.GetType("LifeLessons.LearningActivityDef")!;
        var activities=((IEnumerable)typeof(DefDatabase<>).MakeGenericType(type).GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>().ToList();
        var items=books.Select(book=>{
            var mod=book.comps.FirstOrDefault(c=>c.GetType().Name=="CompProperties_ProficiencyLearningModifier");
            var targets=((StateGuards.Read(mod,"modifiers") as IEnumerable)?.Cast<object>() ?? [])
                .Select(m=>StateGuards.Read(m,"proficiency")).OfType<Def>().Select(d=>d.defName).Distinct().ToArray();
            var usable=activities.Where(d=>d.defName.StartsWith("LLTextbook_") && StateGuards.Read(d,"fixedIngredientFilter") is ThingFilter filter && filter.Allows(book)).Select(d=>d.defName).ToArray();
            var vendors=stock.Where(p=>p.Value.ContainsKey(book.defName)).Select(p=>p.Key).ToArray();
            return new {book.defName,book.label,tags=book.tradeTags,price=book.BaseMarketValue,book.PlayerAcquirable,targets,usable,vendors};
        }).ToArray();
        var missing=subjects.Where(s=>!items.Any(b=>b.targets.Contains(s.defName))).Select(s=>new {s.defName,s.label,pioneer=StateGuards.Read(s,"canBePioneered")}).ToArray();
        var loot=new Dictionary<string,string[]>();
        var checkedPools=new List<string>();
        foreach(var maker in DefDatabase<ThingSetMakerDef>.AllDefs.Where(d=>d.root!=null && System.Text.RegularExpressions.Regex.IsMatch(d.defName,"Ruin|Ancient|Reward|Cache|Treasure|Loot|Quest",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
        {
            checkedPools.Add(maker.defName);
            var allowed=maker.root.AllGeneratableThingsDebug().Where(books.Contains).Select(d=>d.defName).Distinct().ToArray();
            if(allowed.Length>0) loot[maker.defName]=allowed;
        }
        var language=LanguageDatabase.activeLanguage;
        var errors=((IEnumerable)StateGuards.Read(language,"defInjections")!).Cast<object>()
            .SelectMany(p=>(StateGuards.Read(p,"loadErrors") as IEnumerable)?.Cast<string>() ?? [])
            .Concat(language.loadErrors).ToList();
        var sample=new[]{"LL17NewPlan","LL17NewSchedule","LL17Founders","LL17PolicyUnlock","TextbookItemLabel","TextbookItemDescription"}
            .ToDictionary(k=>k,k=>k.Translate().ToString());
        var output=new {sample,languageErrors=errors.Count,related=errors.Where(e=>e.Contains("LifeLessons") || e.Contains("LL17") || e.Contains("LLTextbook")),checkedPools,loot,subjects=subjects.Select(d=>new {d.defName,d.label,pioneer=StateGuards.Read(d,"canBePioneered")}),language=LanguageDatabase.activeLanguage.LegacyFolderName,items,missing,sources,stock};
        var file=Path.Combine(GenFilePaths.SaveDataFolderPath,"ll-books"+(reload?"-reload":"")+".json");
        File.WriteAllText(file,JsonSerializer.Serialize(output));
        if(items.Select(i=>i.label).Distinct().Count()!=items.Length)
            throw new InvalidOperationException("Ambiguous textbook titles: "+string.Join(", ",items.GroupBy(i=>i.label).Where(g=>g.Count()>1).Select(g=>g.Key)));
        if(items.Length==0 || items.Any(b=>b.targets.Length==0 || b.vendors.Length==0 || !b.PlayerAcquirable || b.price<=0))
            throw new InvalidOperationException("Book with no subject, acquisition route or price");
        foreach(var subject in subjects.Where(d=>d.defName!="ReadingWriting" && StateGuards.Read(d,"canBePioneered") is true))
            if(!items.Any(b=>b.usable.Contains("LLTextbook_"+subject.defName)))
                throw new InvalidOperationException("Missing self-study book: "+subject.defName);
        if(reload)
        {
            var previous=File.ReadAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"ll-books.json"));
            using var json=JsonDocument.Parse(previous);
            if(json.RootElement.GetProperty("items").GetRawText()!=JsonSerializer.Serialize(items))
                throw new InvalidOperationException("Book list or trade routes changed across save");
        }
        Log.Message($"[LL-HSK-QA] Textbooks {items.Length}, missing subjects {missing.Length}, unsold {items.Count(b=>b.vendors.Length==0)}, no activity {items.Count(b=>b.usable.Length==0)}");
    }
}
