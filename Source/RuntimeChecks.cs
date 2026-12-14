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
    private static readonly bool Enabled = Environment.GetCommandLineArgs().Contains("-llhskqa");
    public RuntimeChecks(Game game) { if(Enabled) Log.Message("[LL-HSK-QA] Game component created."); }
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
