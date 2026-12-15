using HarmonyLib;
using RimWorld;
using System.Collections;
using System.Reflection;
using System.Text.Json;
using Verse;

namespace LifeLessonsHskAddon;
public sealed class RuntimeChecks : GameComponent
{
    private bool finished;
    private static bool reloadRequested;
    private static readonly Dictionary<string,string> roleIds=new();
    private static string? activeStart;
    private static readonly bool Enabled = EnableProbe(Environment.GetCommandLineArgs());
    internal static bool EnableProbe(string[] args) =>
        args.Contains("-llhskqa") && args.Contains("-quicktest") &&
        args.Any(s=>s.StartsWith("-savedatafolder=",StringComparison.OrdinalIgnoreCase) &&
            Path.IsPathFullyQualified(s.Substring("-savedatafolder=".Length)));
    public RuntimeChecks(Game game) { if(Enabled) Log.Message("[LL-HSK-QA] Game component created."); }
    internal static void InstallFixture(Harmony harmony)
    {
        if(Enabled && Environment.GetCommandLineArgs().Contains("-quicktest") && Target!=null)
            harmony.Patch(AccessTools.PropertySetter(typeof(Game),"Scenario"),prefix:new HarmonyMethod(typeof(RuntimeChecks),nameof(Choose)));
    }
    private static string? Target => Environment.GetCommandLineArgs().FirstOrDefault(s=>s.StartsWith("-llstart="))?.Substring(9);
    private static void Choose(ref Scenario __0)
    {
        if(!reloadRequested && __0!=null && ReferenceEquals(__0,ScenarioDefOf.Crashlanded.scenario))
            __0=DefDatabase<ScenarioDef>.GetNamed(Target!).scenario;
    }
    public override void StartedNewGame()
    {
        var data=Current.Game.InitData;
        if(data?.startingAndOptionalPawns==null || Find.Scenario==null) return;
        var founders=data.startingAndOptionalPawns.Take(data.startingPawnCount).ToList();
        if(Enabled) Log.Message($"[LL-HSK-QA] Start {StartKnowledge.Match(Find.Scenario)} selected={founders.Count} candidates={data.startingAndOptionalPawns.Count}");
        if(Enabled)
        {
            activeStart=StartKnowledge.Match(Find.Scenario);
            roleIds.Clear();
        }
        StartKnowledge.Apply(Find.Scenario,founders,Enabled ? (role,pawn)=>roleIds[role]=pawn.ThingID : null);
    }
    internal readonly HashSet<Pawn> PendingSkills=new();
    public override void GameComponentTick()
    {
        if(PendingSkills.Count==0) return;
        var pending=PendingSkills.ToArray();
        PendingSkills.Clear();
        foreach(var pawn in pending)
            if(!pawn.Dead && !pawn.Destroyed && KnowledgeCompatibility.Component(pawn) is {} comp)
                KnowledgeCompatibility.ApplySkillFloor(pawn,comp);
    }
    private bool unpaused;
    private DateTime nextDiagnostic;
    public override void GameComponentUpdate()
    {
        if (!Enabled || finished || Find.Maps.Count == 0) return;
        if (!unpaused) { Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast; unpaused = true; Log.Message("[LL-HSK-QA] Map update reached; waiting for spawned colonists."); }
        if (!PawnsFinder.AllMaps_FreeColonistsSpawned.Any())
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
            if(DateTime.UtcNow >= nextDiagnostic)
            {
                nextDiagnostic = DateTime.UtcNow.AddSeconds(10);
                var windows = Find.WindowStack.Windows.Select(w=>w.GetType().FullName).ToArray();
                Log.Message($"[LL-HSK-QA] Waiting: tick={Find.TickManager.TicksGame}; colonists={PawnsFinder.AllMaps_FreeColonists.Count}; spawned={PawnsFinder.AllMaps_FreeColonistsSpawned.Count}; windows={string.Join(",",windows)}");
                foreach(var window in Find.WindowStack.Windows.ToArray())
                    if(window.GetType().Name is "Dialog_MessageBox" or "Dialog_NewColonyIntro") { Log.Message("[LL-HSK-QA] Closing test startup dialog: " + window.GetType().FullName); window.Close(doCloseSound:false); }
            }
            return;
        }
        if (LongEventHandler.AnyEventNowOrWaiting) return;
        finished = true;
        try
        {
            var assembly = ApiBridges.Dependency.Assembly;
            var proficiencyType = assembly.GetType("LifeLessons.ProficiencyDef")!;
            var database = typeof(DefDatabase<>).MakeGenericType(proficiencyType);
            var definitions = ((IEnumerable)database.GetProperty("AllDefsListForReading")!.GetValue(null)!).Cast<Def>().ToList();
            var pawns = PawnsFinder.AllMaps_FreeColonistsSpawned;
            int invalid = DefDatabase<ThingDef>.AllDefs.Count(d => d.comps?.Any(c=>c.compClass?.FullName == "LifeLessons.ProficiencyComp") == true && !typeof(Pawn).IsAssignableFrom(d.thingClass));
            int qualifiedComponents = pawns.Count(p=>p.AllComps.Any(c=>c.GetType().FullName == "LifeLessons.ProficiencyComp"));
            object plan = Activator.CreateInstance(assembly.GetType("LifeLessons.LessonPlan")!)!;
            object schedule = Activator.CreateInstance(assembly.GetType("LifeLessons.ClassSchedule")!)!;
            var report = new
            {
                MapCount = Find.Maps.Count, Colonists = pawns.Count, ProficiencyComponents = qualifiedComponents,
                InvalidComponentDefinitions = invalid, ProficiencyDefinitions = definitions.Count,
                RussianProficiencyLabels = definitions.Count(d=>d.label?.Any(c=>c >= '\u0410' && c <= '\u044f') == true),
                GeneratedBooks = DefDatabase<ThingDef>.AllDefs.Count(d=>d.defName.StartsWith("LLTextbook_")),
                Plan = plan.GetType().GetField("planName")!.GetValue(plan),
                Schedule = schedule.GetType().GetField("name")!.GetValue(schedule),
                Unresolved = CompatibilityAddon.Failures.ToArray(),
                OriginalHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(assembly.Location)))
            };
            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions{WriteIndented=true});
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"llhsk-runtime.json"), json);
            Log.Message("[LL-HSK-QA] " + json);
            if(invalid != 0 || qualifiedComponents != pawns.Count || definitions.Count == 0 || CompatibilityAddon.Failures.Count != 0) throw new InvalidOperationException("Runtime acceptance probe failed");
            if(Target!=null)
            {
                if(Target=="Mechanitor")
                {
                    var provider=(WorkGiver)Activator.CreateInstance(assembly.GetType("LifeLessons.WorkGiver_Pioneering")!)!;
                    var machines=Find.CurrentMap.mapPawns.AllPawnsSpawned.Where(p=>p.RaceProps.IsMechanoid && p.Faction==Faction.OfPlayer && KnowledgeCompatibility.Component(p)==null).ToList();
                    if(machines.Count==0 || machines.Any(p=>provider.NonScanJob(p)!=null))
                        throw new Exception("Pioneering provider check failed for starter mechs");
                    foreach(var mech in machines)
                        AccessTools.Method(assembly.GetType("LifeLessons.Patches.BookUtility_CanReadEver_Patch"),"Postfix").Invoke(null,[mech,true]);
                    Log.Message("[LL-HSK-QA] PASS excluded mechs from study tasks: "+machines.Count);
                }
                if(activeStart!=Target) throw new Exception("Unexpected scenario "+activeStart);
                foreach(var rule in StartKnowledge.Rules[Target])
                {
                    if(!roleIds.TryGetValue(rule.Role,out var roleId))
                    {
                        if(StartKnowledge.SelectFounder(pawns,Target,rule.Role)!=null) throw new Exception("Missing role "+rule.Role);
                        Log.Message("[LL-HSK-QA] No eligible founder for "+rule.Role);
                        continue;
                    }
                    var selected=pawns.FirstOrDefault(p=>p.ThingID==roleId) ?? throw new Exception("Missing founder "+roleId);
                    foreach(var name in rule.Subjects)
                        if(!KnowledgeChecks.Complete(KnowledgeCompatibility.Component(selected)!,KnowledgeCompatibility.Subject(name))) throw new Exception("Missing start subject "+name);
                }
                Log.Message("[LL-HSK-QA] Verified start "+Target+" reload="+reloadRequested);
            }
            if(Environment.GetCommandLineArgs().Contains("-llbooks")) BookChecks.Audit(definitions,reloadRequested);
            if (reloadRequested)
            {
                RuntimeBehaviorChecks.AfterLoad();
                KnowledgeChecks.AfterLoad();
                File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"llhsk-reload-passed.txt"),"PASS" );
                Log.Message("[LL-HSK-QA] Save/reload acceptance passed.");
            }
            else
            {
                KnowledgeChecks.BeforeSave();
                RuntimeBehaviorChecks.BeforeSave(pawns[0],definitions);
                GameDataSaveLoader.SaveGame("LL-HSK-addon-runtime");
                if(!File.Exists(GenFilePaths.FilePathForSavedGame("LL-HSK-addon-runtime"))) throw new IOException("QA save was not created");
                reloadRequested = true;
                GameDataSaveLoader.LoadGame("LL-HSK-addon-runtime");
            }
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Log.Message("[LL-HSK-QA] Runtime probe passed; isolated save requested.");
        }
        catch(Exception exception) { Log.Error("[LL-HSK-QA] " + exception); }
    }
}
