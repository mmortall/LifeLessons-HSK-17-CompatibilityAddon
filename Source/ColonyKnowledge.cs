using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// HSK house rules, each behind its own setting:
// - construction checks what the free colonists on the map know between them, not one builder,
//   and the build panel lists only the knowledge none of them has;
// - an idle researcher self-studies knowledge that a player blueprint is still missing;
// - a colonist button shows and changes the current self-study subject.
// Own code over the public Life Lessons API, reached by reflection like the rest of the addon.
internal static class ColonyKnowledge
{
    [ThreadStatic] private static int scope;
    private static Type comp = null!;
    private static MethodInfo extensionOf = null!, completed = null!, canLearn = null!, record = null!, pioneeringOf = null!, setSubject = null!, resolved = null!;
    private static readonly Dictionary<Map, (int tick, HashSet<object> known)> cache = [];

    internal static void Install(Harmony harmony, Assembly dependency)
    {
        Type Need(string name) => dependency.GetType(name) ?? throw new InvalidOperationException("Life Lessons type missing: " + name);
        var util = Need("LifeLessons.Util");
        comp = Need("LifeLessons.ProficiencyComp");
        extensionOf = AccessTools.Method(util, "GetExtensionFromConstruction", [typeof(ThingDef)]);
        completed = AccessTools.PropertyGetter(comp, "CompletedProficiencies");
        canLearn = AccessTools.Method(comp, "CanLearn");
        record = AccessTools.Method(comp, "TryGetProficiency");
        pioneeringOf = AccessTools.PropertyGetter(comp, "Pioneering");
        setSubject = AccessTools.Method(Need("LifeLessons.PioneeringComp"), "SetPioneeringProficiency");
        resolved = AccessTools.GetDeclaredMethods(Need("LifeLessons.ExtensionHelper")).FirstOrDefault(m => m.Name == "ResolvedRequirements" && m.GetParameters() is { Length: 2 } p && p[1].ParameterType == typeof(StuffCategoryDef))!;
        if (new MethodInfo?[] { extensionOf, completed, canLearn, record, pioneeringOf, setSubject, resolved }.Any(m => m is null))
            throw new InvalidOperationException("Life Lessons knowledge API changed");

        var qualification = util.GetMethods(AccessTools.all).Single(m => m.Name == "Qualification" && m.GetParameters().Length == 6);
        harmony.Patch(qualification, transpiler: new HarmonyMethod(typeof(ColonyKnowledge), nameof(AskColony)));
        var enter = new HarmonyMethod(typeof(ColonyKnowledge), nameof(Enter));
        var exit = new HarmonyMethod(typeof(ColonyKnowledge), nameof(Exit));
        foreach (var (type, method) in new[]
        {
            ("LifeLessons.Patches.GenConstruct_CanConstruct_Patch", "Postfix"),
            ("LifeLessons.Patches.JobDriver_ConstructFinishFrame_MakeNewToils_Patch", "ModifyWorkSpeed"),
            ("LifeLessons.Patches.JobDriver_ConstructFinishFrame_MakeNewToils_Patch", "ModifySuccessChance"),
            ("LifeLessons.Alert_UnqualifiedBlueprint", "GetReport"),
            ("LifeLessons.Patches.UIPatches+DesignatorBuild_DrawPanelReadout_Patch", "AddRenderingSteps"),
        })
            harmony.Patch(AccessTools.Method(Need(type), method) ?? throw new InvalidOperationException($"Life Lessons method missing: {type}.{method}"), prefix: enter, finalizer: exit);
        harmony.Patch(AccessTools.Method(Need("LifeLessons.Patches.UIPatches+DesignatorBuild_DrawPanelReadout_Patch"), "AddRenderingSteps"),
            prefix: new HarmonyMethod(typeof(ColonyKnowledge), nameof(AnythingMissing)),
            transpiler: new HarmonyMethod(typeof(ColonyKnowledge), nameof(ListMissingOnly)));
        harmony.Patch(AccessTools.Method(comp, "UnqualifiedJobMessage") ?? throw new InvalidOperationException("Life Lessons method missing: UnqualifiedJobMessage"),
            prefix: new HarmonyMethod(typeof(ColonyKnowledge), nameof(NameMissingOnly)));
        harmony.Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.GetGizmos)), postfix: new HarmonyMethod(typeof(ColonyKnowledge), nameof(SelfStudyButton)));
    }

    // Life Lessons asks about each pawn while it walks map.mapPawns.FreeColonists. That getter refills one
    // shared list, so reading it inside the walk throws "Collection was modified": fill the cache beforehand.
    private static void Enter()
    {
        scope++;
        if (scope == 1 && KnowledgeCompatibility.Options.SharedBuildKnowledge)
            foreach (var map in Find.Maps) Known(map);
    }
    private static Exception? Exit(Exception? __exception) { scope--; return __exception; }

    // Qualification(pawn, requirements, ...) starts with requirements = Remaining(pawn, requirements):
    // an empty list is exempt, so the builder passes once the colony covers every requirement.
    private static IEnumerable<CodeInstruction> AskColony(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var list = __originalMethod.GetParameters()[1].ParameterType;
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ColonyKnowledge), nameof(Remaining)));
        yield return new CodeInstruction(OpCodes.Castclass, list);
        yield return new CodeInstruction(OpCodes.Starg_S, (byte)1);
        foreach (var instruction in instructions) yield return instruction;
    }

    // Build panel: no line at all once the colony knows everything the building needs.
    private static bool AnythingMissing(Designator_Build instance, BuildableDef thing)
    {
        if (!KnowledgeCompatibility.Options.SharedBuildKnowledge || thing is not ThingDef def || extensionOf.Invoke(null, [def]) is not { } extension) return true;
        var categories = instance.StuffDef?.stuffProps?.categories;
        return MissingHere(resolved.Invoke(null, [extension, categories is { Count: > 0 } ? categories[0] : null])) is IList { Count: > 0 };
    }

    // The panel takes its text and color from one resolved list: keep only what the colony lacks.
    private static IEnumerable<CodeInstruction> ListMissingOnly(IEnumerable<CodeInstruction> instructions)
    {
        int lists = 0, labels = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.Calls(resolved))
            {
                lists++;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ColonyKnowledge), nameof(MissingHere)));
                yield return new CodeInstruction(OpCodes.Castclass, resolved.ReturnType);
            }
            else if (instruction.opcode == OpCodes.Ldstr && instruction.operand is "RequiredProficiencies")
            {
                labels++;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ColonyKnowledge), nameof(PanelLabel)));
            }
        }
        if (lists != 1 || labels != 1) throw new InvalidOperationException("Life Lessons build panel changed");
    }

    private static string PanelLabel(string key) => KnowledgeCompatibility.Options.SharedBuildKnowledge ? "LL17MissingKnowledge" : key;

    private static object? MissingHere(object? requirements) =>
        KnowledgeCompatibility.Options.SharedBuildKnowledge && requirements is IList { Count: > 0 } list && Find.CurrentMap is { } map ? Unknown(map, list) : requirements;

    // "Cannot build/make X: ..." in the right-click menu: Life Lessons lists every requirement, known or not.
    // Name only what stops the job: for shared construction what the colony lacks, otherwise what this pawn lacks.
    private static bool NameMissingOnly(ThingComp __instance, object requirements, bool strict, ref string __result)
    {
        if (__instance.parent is not Pawn pawn || Remaining(pawn, requirements) is not IList list) return true;
        var known = completed.Invoke(__instance, null) is IEnumerable done ? done.Cast<object>().ToHashSet() : [];
        var missing = list.OfType<Def>().Where(d => !known.Contains(d)).ToList();
        if (missing.Count == 0) return true;
        __result = (scope > 0 && KnowledgeCompatibility.Options.SharedBuildKnowledge ? "LL17MissingKnowledge" : "LL17PawnMissingKnowledge").Translate(string.Join(", ", missing.Select(d => d.label)));
        // Work that only asks to be able to learn the knowledge: name what this pawn must know first.
        if (!strict)
        {
            var first = missing.SelectMany(d => StateGuards.Read(d, "prerequisites") is IEnumerable needs ? needs.OfType<Def>() : []).Where(d => !known.Contains(d)).Distinct().Select(d => d.label).ToList();
            if (first.Count > 0) __result += "\n" + "PrerequisiteRequirements".Translate(string.Join(", ", first));
        }
        return false;
    }

    private static object? Remaining(Pawn? pawn, object? requirements)
    {
        if (scope == 0 || !KnowledgeCompatibility.Options.SharedBuildKnowledge || requirements is not IList list || list.Count == 0) return requirements;
        if (pawn?.MapHeld is not Map map || pawn.Faction != Faction.OfPlayer && !pawn.IsSlaveOfColony) return requirements;
        return Unknown(map, list);
    }

    private static IList Unknown(Map map, IList requirements)
    {
        var known = Known(map);
        var rest = (IList)Activator.CreateInstance(requirements.GetType())!;
        foreach (var item in requirements) if (!known.Contains(item)) rest.Add(item);
        return rest.Count == requirements.Count ? requirements : rest;
    }

    internal static object? Comp(Pawn pawn)
    {
        foreach (var c in pawn.AllComps) if (comp.IsInstanceOfType(c)) return c;
        return null;
    }

    internal static HashSet<object> Known(Map map)
    {
        int tick = Find.TickManager.TicksGame;
        if (cache.TryGetValue(map, out var hit) && hit.tick == tick) return hit.known;
        var known = new HashSet<object>();
        foreach (var pawn in map.mapPawns.FreeColonists)
            if (Comp(pawn) is { } c && completed.Invoke(c, null) is IEnumerable done)
                foreach (var def in done) known.Add(def);
        foreach (var gone in cache.Keys.Where(m => !Find.Maps.Contains(m)).ToList()) cache.Remove(gone);
        cache[map] = (tick, known);
        return known;
    }

    internal static IEnumerable<Def> Requirements(Thing thing)
    {
        var extension = extensionOf.Invoke(null, [thing.def]);
        if (extension is null || AccessTools.Method(extension.GetType(), "AnyRequirements") is { } any && !(bool)any.Invoke(extension, null)!) return [];
        var resolve = AccessTools.Method(extension.GetType(), "ResolvedRequirements", [typeof(Thing)]);
        var found = resolve?.Invoke(extension, [thing]) ?? StateGuards.Read(extension, "requirements");
        return found is IEnumerable defs ? defs.OfType<Def>() : [];
    }

    internal static object? Subject(object pioneering) => StateGuards.Read(pioneering, "proficiency");
    internal static object? Pioneering(object proficiencyComp) => pioneeringOf.Invoke(proficiencyComp, null);
    internal static bool CanLearn(object proficiencyComp, Def def) => (bool)canLearn.Invoke(proficiencyComp, [def])!;
    internal static void Study(object pioneering, Def? def) => setSubject.Invoke(pioneering, [def]);
    internal static bool Pioneerable(Def def) => StateGuards.Read(def, "canBePioneered") is true;
    internal static IEnumerable<Def> Prerequisites(Def def) => AccessTools.Property(def.GetType(), "AllPrequisites")?.GetValue(def) is IEnumerable all ? all.OfType<Def>() : [];

    private static float Percent(object proficiencyComp, Def def) =>
        record.Invoke(proficiencyComp, [def]) is { } rec && AccessTools.Property(rec.GetType(), "PercentComplete")?.GetValue(rec) is float value ? value : 0f;

    private static IEnumerable<Gizmo> SelfStudyButton(IEnumerable<Gizmo> __result, Pawn __instance)
    {
        foreach (var gizmo in __result) yield return gizmo;
        if (!KnowledgeCompatibility.Options.SelfStudyButton || !__instance.IsColonistPlayerControlled || Comp(__instance) is not { } c || Pioneering(c) is not { } pioneering) yield break;
        var current = Subject(pioneering) as Def;
        yield return new Command_Action
        {
            defaultLabel = current is null ? "LL17SelfStudyNone".Translate().ToString() : "LL17SelfStudyLabel".Translate(current.LabelCap, (Percent(c, current) * 100f).ToString("0")).ToString(),
            defaultDesc = "LL17SelfStudyDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("Icons/Bulb", false) ?? BaseContent.BadTex,
            action = () =>
            {
                var options = new List<FloatMenuOption>();
                if (Subject(pioneering) is not null) options.Add(new FloatMenuOption("LL17SelfStudyStop".Translate(), () => Study(pioneering, null)));
                foreach (var def in GenDefDatabase.GetAllDefsInDatabaseForDef(comp.Assembly.GetType("LifeLessons.ProficiencyDef")!).Where(d => Pioneerable(d) && CanLearn(c, d)).OrderBy(d => d.label))
                {
                    float done = Percent(c, def);
                    options.Add(new FloatMenuOption(def.LabelCap + (done > 0f ? $" ({done * 100f:0}%)" : ""), () => Study(pioneering, def)));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
        };
    }
}

// When a player blueprint or frame needs knowledge nobody in the colony has, give it to an idle
// researcher as a self-study subject, through a prerequisite when needed. A colonist who already
// self-studies keeps its choice; Life Lessons clears the subject once it is learned.
public sealed class AutoSelfStudy(Map map) : MapComponent(map)
{
    private const int Interval = 2500, Offset = 113;

    public override void MapComponentTick()
    {
        if (Find.TickManager.TicksGame % Interval != Offset || !KnowledgeCompatibility.Options.AutoSelfStudy || !map.IsPlayerHome) return;
        try { Assign(); }
        catch (Exception exception) { Log.ErrorOnce("[LL-HSK] auto self-study failed: " + exception, 0x4C4C4150); }
    }

    private void Assign()
    {
        var known = ColonyKnowledge.Known(map);
        var wanted = new Dictionary<Def, Thing>();
        foreach (var group in new[] { ThingRequestGroup.Blueprint, ThingRequestGroup.BuildingFrame })
            foreach (var thing in map.listerThings.ThingsInGroup(group))
                if (thing.Faction == Faction.OfPlayer && thing is not Blueprint_Install)
                    foreach (var need in ColonyKnowledge.Requirements(thing))
                        if (!known.Contains(need)) wanted.TryAdd(need, thing);
        if (wanted.Count == 0) return;
        var researchers = map.mapPawns.FreeColonistsSpawned
            .Where(p => !p.Downed && !p.InMentalState && p.workSettings is not null && !p.WorkTypeIsDisabled(WorkTypeDefOf.Research) && p.workSettings.WorkIsActive(WorkTypeDefOf.Research))
            .Select(p => (pawn: p, comp: ColonyKnowledge.Comp(p)))
            .Where(r => r.comp is not null && ColonyKnowledge.Pioneering(r.comp) is not null)
            .OrderByDescending(r => r.pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0)
            .ToList();
        var studied = new HashSet<Def>(map.mapPawns.FreeColonists.Select(ColonyKnowledge.Comp).Where(c => c is not null)
            .Select(c => ColonyKnowledge.Pioneering(c!)).Where(p => p is not null).Select(p => ColonyKnowledge.Subject(p!)).OfType<Def>());
        foreach (var (goal, thing) in wanted)
        {
            if (!ColonyKnowledge.Pioneerable(goal) || studied.Contains(goal) || ColonyKnowledge.Prerequisites(goal).Any(studied.Contains)) continue;
            // Prefer someone who can start the goal itself; else someone who must first learn a prerequisite.
            (Pawn pawn, object pioneering, Def target)? pick = null;
            foreach (bool direct in new[] { true, false })
            {
                foreach (var (pawn, c) in researchers)
                {
                    var pioneering = ColonyKnowledge.Pioneering(c!)!;
                    if (ColonyKnowledge.Subject(pioneering) is not null) continue;
                    var target = ColonyKnowledge.CanLearn(c!, goal) ? goal
                        : direct ? null : ColonyKnowledge.Prerequisites(goal).FirstOrDefault(p => ColonyKnowledge.Pioneerable(p) && ColonyKnowledge.CanLearn(c!, p));
                    if (target is not null) { pick = (pawn, pioneering, target); break; }
                }
                if (pick is not null) break;
            }
            if (pick is not { } chosen) continue;
            ColonyKnowledge.Study(chosen.pioneering, chosen.target);
            studied.Add(chosen.target);
            var building = thing.def.entityDefToBuild?.label ?? thing.def.label;
            Messages.Message("LL17AutoSelfStudyMessage".Translate(chosen.pawn.LabelShort, chosen.target.label, building), chosen.pawn, MessageTypeDefOf.NeutralEvent, historical: false);
        }
    }
}
