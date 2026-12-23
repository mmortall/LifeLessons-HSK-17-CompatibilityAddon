using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// Teachers and knowledge trade for Life Lessons.
// - Every settlement sells 1-3 textbooks; half of them also have a local who sells 1-2 lessons.
// - A lesson is an item a colonist studies for an hour: theory and practice in one topic of the teacher's field,
//   more the better the colonist's related skill, plus some of that skill.
// - Half of the trade caravans bring a wandering teacher; a teachers' caravan comes once or twice a year.
// - Now and then a rumour names a nearby friendly settlement with a sage, who sells lessons there for 40 days.
// - The faction's tech level caps the lesson tier and the textbook depth.
// Life Lessons is reached by reflection like the rest of the addon.

public class LessonExtension : DefModExtension { public string teacher = ""; public int tier = 1; }

public class Teacher
{
    public string key = "";
    public string noun => ("LL17Teacher_" + key).Translate().Resolve();
    public SkillDef skill = null!;
    // Life Lessons ProficiencyDefs.
    public List<Def> topics = [];
}

[StaticConstructorOnStartup]
internal static class TeachersStartup
{
    static TeachersStartup() => Teachers.Init();
}

public static class Teachers
{
    public static readonly List<Teacher> All = [];
    public static TraderKindDef? TeacherCaravan;
    public static bool Enabled { get; private set; }
    public static int Tier(int t) => Mathf.Clamp(t, 1, 3);
    public static string TierName(int t) => ("LL17TeacherTier" + Tier(t)).Translate().Resolve();
    public static string Title(Teacher t, int tier) => "LL17TeacherTitle".Translate(t.noun, TierName(tier)).Resolve();
    static readonly int[] MaxDepth = [0, 2, 4, 99];
    static readonly float[] BaseXp = [0, 120, 200, 320];
    // Skill xp per kit, before passion and learning factor: about half of what an hour of real work gives (~250).
    static readonly float[] SkillXp = [0, 100, 140, 180];
    static readonly Dictionary<Def, int> depth = [];
    static readonly Dictionary<Def, Teacher> owner = [];

    // Life Lessons members, by reflection.
    static Type profDefType = null!;
    static FieldInfo? category, prerequisites, costPractical, costTheoretical;
    static MethodInfo? tryGetRecord;
    static float dailyCap = 1000f;

    static Teachers()
    {
        if (LockedKnowledge.CompType is not { } comp) return;
        var asm = comp.Assembly;
        profDefType = asm.GetType("LifeLessons.ProficiencyDef")!;
        if (profDefType is null) return;
        category = AccessTools.Field(profDefType, "category");
        prerequisites = AccessTools.Field(profDefType, "prerequisites");
        costPractical = AccessTools.Field(profDefType, "costPractical");
        costTheoretical = AccessTools.Field(profDefType, "costTheoretical");
        tryGetRecord = AccessTools.Method(comp, "TryGetProficiency");
        if ((AccessTools.Field(comp, "DailyTotalXpCap")?.GetValue(null) ?? AccessTools.Property(comp, "DailyTotalXpCap")?.GetValue(null)) is { } cap) dailyCap = Convert.ToSingle(cap);
        if (category is null || prerequisites is null || costPractical is null || costTheoretical is null || tryGetRecord is null)
        {
            Log.Warning("[LL-HSK] Teachers off: Life Lessons knowledge API changed");
            return;
        }

        Add("chemist", SkillDefOf.Intellectual, ["KnowledgeChemistry", "KnowledgeChemistryAdvanced"], ["Chemistry", "AdvancedChemistry"], null);
        Add("scholar", SkillDefOf.Intellectual, ["Knowledge", "KnowledgeGeology", "KnowledgeGeologyAdvanced", "KnowledgePhysics", "KnowledgeExoticPhysics", "AdvancedCapability"], ["ReadingWriting", "Computers"], ["Chemistry", "AdvancedChemistry"]);
        Add("mechanic", SkillDefOf.Construction, ["Construction", "FabricationAdvanced", "Engineering"], null, null);
        Add("craftsman", SkillDefOf.Crafting, ["Fabrication"], null, null);
        Add("doctor", SkillDefOf.Medicine, ["Medical"], null, null);
        Add("agronomist", SkillDefOf.Plants, ["Biology", "PlantCare"], ["PlantCare", "Forestry"], null);
        Add("cook", SkillDefOf.Cooking, ["Cooking", "CookingAdvanced"], ["Cooking", "SkilledCooking"], null);
        Add("artist", SkillDefOf.Artistic, null, ["Artisan", "Glassworking", "WoodWorking", "Tailoring"], null);
        TeacherCaravan = DefDatabase<TraderKindDef>.GetNamedSilentFail("HSK_Caravan_Teacher");

        Enabled = KnowledgeCompatibility.Options.TeachersTrade && All.Count > 0;
        if (!Enabled) return;
        // Settlement kinds come from the factions themselves: HSK also uses names without the Base_ prefix.
        var settlementKinds = DefDatabase<FactionDef>.AllDefs.Where(f => !f.isPlayer && f.baseTraderKinds != null).SelectMany(f => f.baseTraderKinds)
            .Concat(DefDatabase<TraderKindDef>.AllDefs.Where(k => k.defName.StartsWith("Base_"))).Where(k => k != null).Distinct().ToList();
        foreach (TraderKindDef k in settlementKinds)
        {
            Append(k, new StockGenerator_HSKTextbooks { countRange = new IntRange(1, 3) });
            // Without any rumour, half of the settlements have a local who teaches a little: 1-2 lessons of one
            // random field, a tier below what the faction's sage would give. A rumoured sage is the sure thing.
            Append(k, new StockGenerator_HSKLessons { chance = 0.5f, countRange = new IntRange(1, 2), teacherCount = new IntRange(1, 1), tierDrop = 1 });
        }
        // Half of all trade caravans bring a wandering teacher along: 2-4 lessons of one field.
        foreach (TraderKindDef k in DefDatabase<FactionDef>.AllDefs.Where(f => !f.isPlayer && f.caravanTraderKinds != null).SelectMany(f => f.caravanTraderKinds).Distinct().Where(k => k != null && k != TeacherCaravan && !settlementKinds.Contains(k)).ToList())
        {
            Append(k, new StockGenerator_HSKLessons { chance = 0.5f, countRange = new IntRange(2, 4), teacherCount = new IntRange(1, 1) });
        }
        var harmony = new Harmony("mmortall.lifelessons.hsk17.teachers");
        harmony.Patch(AccessTools.Method(typeof(Settlement_TraderTracker), "RegenerateStock"), postfix: new HarmonyMethod(typeof(Teachers), nameof(AfterRegenerate)));
        harmony.Patch(AccessTools.Method(typeof(TradeUtility), nameof(TradeUtility.GetPricePlayerBuy)), postfix: new HarmonyMethod(typeof(Teachers), nameof(TeacherMarkup)));
        harmony.Patch(AccessTools.Method(typeof(Thing), nameof(Thing.SpawnSetup)), prefix: new HarmonyMethod(typeof(Teachers), nameof(SplitOldKitStack)));
        harmony.Patch(AccessTools.Method(typeof(ThingWithComps), nameof(ThingWithComps.SpawnSetup)), postfix: new HarmonyMethod(typeof(Teachers), nameof(PlaceSplitKits)));
        TextbookTheory.Install(harmony, asm);
    }

    // Kits stacked up to 10 before they started to wear (stack limit now 1). Vanilla truncates an over-limit
    // stack when it spawns, so an old save would lose them: keep one in the stack and put the rest down
    // beside it as single kits (after the map has loaded, when loading).
    static readonly Dictionary<Thing, int> splitKits = new();

    static void SplitOldKitStack(Thing __instance)
    {
        if (__instance.stackCount <= __instance.def.stackLimit || !__instance.def.defName.StartsWith("HSK_Lesson_")) return;
        splitKits[__instance] = __instance.stackCount - __instance.def.stackLimit;
        __instance.stackCount = __instance.def.stackLimit;
    }

    static void PlaceSplitKits(ThingWithComps __instance, Map map)
    {
        if (!splitKits.TryGetValue(__instance, out int extra)) return;
        splitKits.Remove(__instance);
        ThingDef def = __instance.def;
        IntVec3 at = __instance.Position;
        void Place() { for (int i = 0; i < extra; i++) GenPlace.TryPlaceThing(ThingMaker.MakeThing(def), at, map, ThingPlaceMode.Near); }
        if (Current.ProgramState == ProgramState.Playing) Place();
        else LongEventHandler.ExecuteWhenFinished(Place);
    }

    // Runs the static constructor once the defs are loaded.
    internal static void Init() { }

    static void Add(string key, SkillDef skill, string[]? categories, string[]? extra, string[]? exclude)
    {
        var t = new Teacher { key = key, skill = skill };
        foreach (Def d in GenDefDatabase.GetAllDefsInDatabaseForDef(profDefType))
        {
            string? cat = (category!.GetValue(d) as Def)?.defName;
            bool inCat = categories != null && cat != null && categories.Any(c => cat == "ProficiencyCategory_" + c);
            bool inExtra = extra != null && extra.Contains(d.defName);
            if ((inCat || inExtra) && (exclude == null || !exclude.Contains(d.defName)))
            {
                t.topics.Add(d);
                // A topic named outright belongs to this teacher even if another one's category holds it.
                if (inExtra || !owner.ContainsKey(d)) owner[d] = t;
            }
        }
        // A knowledge tree without this field (another Life Lessons version) gets no such teacher.
        if (t.topics.Count > 0) All.Add(t);
    }

    public static void Append(TraderKindDef k, StockGenerator g)
    {
        g.ResolveReferences(k);
        k.stockGenerators.Add(g);
    }

    public static Teacher? Get(string? key) => All.FirstOrDefault(t => t.key == key);

    public static ThingDef? LessonDef(Teacher t, int tier) => DefDatabase<ThingDef>.GetNamedSilentFail($"HSK_Lesson_{t.key}_{tier}");

    // Neolithic sages are tier 1 (adept), medieval and industrial tier 2 (master), spacer and above tier 3 (luminary).
    public static int MaxTier(Faction? f)
    {
        TechLevel t = f?.def.techLevel ?? TechLevel.Neolithic;
        return t <= TechLevel.Neolithic ? 1 : t <= TechLevel.Industrial ? 2 : 3;
    }

    public static Def? Proficiency(string defName) => GenDefDatabase.GetDefSilentFail(profDefType, defName, false);

    public static int Depth(Def d)
    {
        if (depth.TryGetValue(d, out int v)) return v;
        depth[d] = 0;
        var pre = (prerequisites!.GetValue(d) as IList)?.Cast<Def>().ToList();
        v = pre == null || pre.Count == 0 ? 0 : 1 + pre.Max(Depth);
        depth[d] = v;
        return v;
    }

    static object? Member(object? o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        if (AccessTools.Field(t, name) is { } f) return f.GetValue(o);
        return AccessTools.Property(t, name)?.GetValue(o);
    }

    static object? Record(object comp, Def d) => tryGetRecord!.Invoke(comp, [d]);
    static float RecFloat(object? rec, string name) => rec == null ? 0f : Convert.ToSingle(Member(rec, name));
    static float Cost(Def d) => (int)costPractical!.GetValue(d)! + (int)costTheoretical!.GetValue(d)!;

    // Deterministic so the use check and the effect agree: the pawn's pioneering topic first, then the
    // topic closest to completion.
    public static Def? PickTopic(Pawn? p, LessonExtension? e)
    {
        Teacher? t = Get(e?.teacher);
        object? comp = p == null ? null : LockedKnowledge.CompOf(p);
        if (t == null || comp == null) return null;
        var cands = t.topics.Where(d => Depth(d) <= MaxDepth[Tier(e!.tier)] && LockedKnowledge.CanLearn(comp, d)).ToList();
        if (cands.Count == 0) return null;
        if (Member(Member(comp, "Pioneering"), "proficiency") is Def pion && cands.Contains(pion)) return pion;
        return cands.OrderByDescending(d => RecFloat(Record(comp, d), "PercentComplete")).ThenBy(Depth).ThenBy(d => d.defName).First();
    }

    // Gives xp to a topic as theory and practice, half each, but only into what the topic still lacks: a topic
    // with no theory (First Aid) or with its theory done takes it all as practice, and the other way round.
    // Life Lessons cuts any gain to a fifth once the topic's daily xp passes 20% of its cost; a paid lesson
    // (paid) is not cut, though it still counts toward that daily xp. Returns the xp actually given.
    public static float GainSplit(object comp, Def topic, float total, bool paid)
    {
        if (total <= 0f) return 0f;
        object? rec = Record(comp, topic);
        if (rec == null) { LockedKnowledge.Gain(comp, topic, 0f, "Practical"); rec = Record(comp, topic); }
        if (rec == null || Member(rec, "Complete") is true) return 0f;
        float needT = Mathf.Max(0f, (int)costTheoretical!.GetValue(topic)! - RecFloat(rec, "TheoreticalXpEarned"));
        float needP = Mathf.Max(0f, (int)costPractical!.GetValue(topic)! - RecFloat(rec, "PracticalXpEarned"));
        float th = needT <= 0f ? 0f : needP <= 0f ? total : total / 2f;
        if (th > needT) th = needT;
        float pr = total - th;
        if (pr > needP && needT > th) { float more = Mathf.Min(pr - needP, needT - th); th += more; pr -= more; }
        FieldInfo? recToday = AccessTools.Field(rec.GetType(), "xpEarnedToday"), compToday = AccessTools.Field(comp.GetType(), "totalXpEarnedToday");
        float oldRec = 0f, oldComp = 0f;
        if (paid && recToday != null && compToday != null)
        {
            oldRec = (float)recToday.GetValue(rec)!; oldComp = (float)compToday.GetValue(comp)!;
            recToday.SetValue(rec, 0f); compToday.SetValue(comp, 0f);
        }
        float t0 = RecFloat(rec, "TheoreticalXpEarned"), p0 = RecFloat(rec, "PracticalXpEarned");
        try
        {
            if (th > 0f) LockedKnowledge.Gain(comp, topic, th, "Theoretical");
            if (pr > 0f) LockedKnowledge.Gain(comp, topic, pr, "Practical");
        }
        finally
        {
            if (paid && recToday != null && compToday != null)
            {
                recToday.SetValue(rec, oldRec + (float)recToday.GetValue(rec)!);
                compToday.SetValue(comp, oldComp + (float)compToday.GetValue(comp)!);
            }
        }
        object? after = Record(comp, topic);
        return RecFloat(after, "TheoreticalXpEarned") - t0 + RecFloat(after, "PracticalXpEarned") - p0;
    }

    public static bool AtDailyCap(Pawn p, Def topic)
    {
        if (LockedKnowledge.CompOf(p) is not { } comp) return true;
        if (Convert.ToSingle(Member(comp, "totalXpEarnedToday")) >= dailyCap) return true;
        return Record(comp, topic) is { } rec && RecFloat(rec, "xpEarnedToday") >= Cost(topic) * 0.2f;
    }

    public static float Mult(Pawn p, Teacher t) => Mathf.Clamp(0.5f + 0.1f * (p.skills?.GetSkill(t.skill)?.Level ?? 0), 0.5f, 2.5f);

    // Set by JobDriver_HSKStudyLesson while the lesson takes effect: the study place's bonus, 0.25 = +25%.
    public static float StudyBonus;

    public static void Teach(Pawn p, LessonExtension? e)
    {
        Teacher? t = Get(e?.teacher);
        Def? topic = PickTopic(p, e);
        if (t == null || topic == null || LockedKnowledge.CompOf(p) is not { } comp) return;
        object? old = Record(comp, topic);
        float t0 = RecFloat(old, "TheoreticalXpEarned"), p0 = RecFloat(old, "PracticalXpEarned");
        float place = Mathf.Max(0f, StudyBonus);
        float xp = BaseXp[Tier(e!.tier)] * Mult(p, t) * (1f + place);
        GainSplit(comp, topic, 2f * xp, paid: true);
        float skillXp = SkillXp[Tier(e.tier)] * (1f + place);
        SkillRecord? sk = p.skills?.GetSkill(t.skill);
        if (sk != null && !sk.TotallyDisabled)
        {
            float rate = sk.LearnRateFactor();
            sk.Learn(skillXp);
            skillXp *= rate;
        }
        else skillXp = 0f;
        object? rec = Record(comp, topic);
        string state = rec == null ? "" : Member(rec, "Complete") is true ? " - " + "LL17LessonLearned".Translate().Resolve()
            : " " + "LL17LessonProgress".Translate(RecFloat(rec, "PercentComplete").ToString("P0")).Resolve();
        if (place > 0f) state += " " + "LL17StudyPlaceBonus".Translate(Mathf.RoundToInt(place * 100f)).Resolve();
        float dt = rec == null ? xp : RecFloat(rec, "TheoreticalXpEarned") - t0, dp = rec == null ? xp : RecFloat(rec, "PracticalXpEarned") - p0;
        Messages.Message("LL17LessonDone".Translate(p.LabelShort, t.noun, topic.LabelCap, dt.ToString("0"), dp.ToString("0"), state, t.skill.LabelCap, skillXp.ToString("0")).Resolve(), p, MessageTypeDefOf.PositiveEvent);
    }

    public static void AddLessons(Settlement_TraderTracker? tracker, Sage sage)
    {
        ThingOwner? stock = tracker?.GetDirectlyHeldThings();
        Teacher? t = Get(sage.teacher);
        if (stock == null || t == null) return;
        int n = Rand.RangeInclusive(3, 5);
        for (int i = 0; i < n; i++)
        {
            int tier = i < n - 1 ? sage.tier : Rand.RangeInclusive(1, sage.tier);
            if (LessonDef(t, tier) is { } d) stock.TryAdd(ThingMaker.MakeThing(d));
        }
    }

    // The teachers' own caravan asks 30% more for knowledge: lessons, textbooks, books and neurotrainers.
    public static bool IsKnowledge(ThingDef d) => d.HasModExtension<LessonExtension>() || d.defName.StartsWith("LLTextbook_")
        || (d.thingCategories?.Any(c => c.defName == "LLNeurotrainers" || c.defName == "NeurotrainersSkill" || c.defName == "Books") ?? false);

    static void TeacherMarkup(Thing thing, ref float __result)
    {
        if (TeacherCaravan != null && TradeSession.trader?.TraderKind == TeacherCaravan && thing != null && IsKnowledge(thing.def)) __result *= 1.3f;
    }

    // The teacher whose field holds the topic, for the skill that scales what a pawn takes from it.
    public static SkillDef SkillFor(Def? d) => d != null && owner.TryGetValue(d, out Teacher? t) ? t.skill : SkillDefOf.Intellectual;

    public static int TierMaxDepth(int tier) => MaxDepth[Tier(tier)];
    public static float LessonXp(int tier) => BaseXp[Tier(tier)];

    static void AfterRegenerate(Settlement_TraderTracker __instance)
    {
        if (Current.Game?.GetComponent<GameComponent_HSKSages>() is not { } comp) return;
        foreach (Sage s in comp.sages.Where(s => s.settlement == __instance.settlement)) AddLessons(__instance, s);
    }
}

public class CompUseEffect_HSKLesson : CompUseEffect
{
    LessonExtension? Ext => parent.def.GetModExtension<LessonExtension>();

    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        AcceptanceReport r = base.CanBeUsedBy(p);
        if (!r.Accepted) return r;
        if (LockedKnowledge.CompType == null || LockedKnowledge.CompOf(p) == null) return "LL17CannotLearn".Translate().Resolve();
        // The use job re-checks this every tick for an hour: work it out once a second per pawn.
        int now = Find.TickManager.TicksGame;
        if (p != cachedPawn || now - cachedTick >= 60 || now < cachedTick)
        {
            cachedPawn = p; cachedTick = now;
            Def? topic = Teachers.PickTopic(p, Ext);
            cached = topic == null ? "LL17NothingToTeach".Translate().Resolve()
                : Teachers.AtDailyCap(p, topic) ? "LL17DailyCapTopic".Translate(topic.label).Resolve() : null;
        }
        return cached == null ? true : (AcceptanceReport)cached;
    }

    Pawn? cachedPawn;
    int cachedTick = -9999;
    string? cached;

    public override void DoEffect(Pawn usedBy)
    {
        base.DoEffect(usedBy);
        Teachers.Teach(usedBy, Ext);
        Wear(usedBy);
    }

    // Each study wears the kit by a random 20-33% of its hit points, so it lasts 3-5 studies
    // (fewer if it already decayed), then falls apart into trash.
    void Wear(Pawn by)
    {
        parent.HitPoints -= Mathf.CeilToInt(parent.MaxHitPoints * Rand.Range(0.2f, 0.334f));
        if (parent.HitPoints > 0) return;
        Map? map = by.MapHeld;
        IntVec3 at = by.PositionHeld;
        string label = parent.LabelNoCount;
        parent.Destroy();
        // Trash wants a cell whose terrain takes it (bare soil does not); use the nearest such cell,
        // else put it under the colonist anyway, so the kit always leaves trash behind.
        if (map != null && DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Trash") is { } trash
            && !GenRadial.RadialCellsAround(at, 2.9f, true).Any(c => c.InBounds(map) && FilthMaker.TryMakeFilth(c, map, trash, 2))
            && at.InBounds(map) && at.Walkable(map))
            GenSpawn.Spawn(ThingMaker.MakeThing(trash), at, map);
        Messages.Message("LL17KitWornOut".Translate(by.LabelShort, label).Resolve(), new LookTargets(at, map), MessageTypeDefOf.NeutralEvent);
    }

    public override string? CompInspectStringExtra()
    {
        if (Teachers.Get(Ext?.teacher) is not { } t) return null;
        return "LL17LessonInspect".Translate(t.noun, Teachers.TierName(Ext!.tier), t.skill.LabelCap).Resolve();
    }
}

public class StockGenerator_HSKTextbooks : StockGenerator
{
    static List<ThingDef>? books;
    static List<ThingDef> Books => books ??= DefDatabase<ThingDef>.AllDefs.Where(d => d.defName.StartsWith("LLTextbook_")).ToList();

    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction? faction = null)
    {
        int n = countRange.RandomInRange;
        // No textbooks deeper than the seller's tech level allows, same cap as for lessons (tribe: basics only).
        int maxDepth = faction == null ? 99 : Teachers.TierMaxDepth(Teachers.MaxTier(faction));
        var pool = Books.Where(d => Teachers.Proficiency(d.defName.Substring("LLTextbook_".Length)) is not { } pd || Teachers.Depth(pd) <= maxDepth).ToList();
        if (pool.Count == 0) pool = Books;
        for (int i = 0; i < n && pool.Count > 0; i++) yield return ThingMaker.MakeThing(pool.RandomElement());
    }

    public override bool HandlesThingDef(ThingDef thingDef) => thingDef.defName.StartsWith("LLTextbook_");
}

public class StockGenerator_HSKLessons : StockGenerator
{
    public IntRange teacherCount = new(2, 3);
    public float chance = 1f;
    public int tierDrop;

    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction? faction = null)
    {
        if (!Rand.Chance(chance)) yield break;
        int n = countRange.RandomInRange;
        if (n <= 0 || Teachers.All.Count == 0) yield break;
        int max = Mathf.Max(1, Teachers.MaxTier(faction) - tierDrop);
        var picked = Teachers.All.InRandomOrder().Take(teacherCount.RandomInRange).ToList();
        if (picked.Count == 0) yield break;
        for (int i = 0; i < n; i++)
        {
            int tier = Rand.Chance(0.6f) ? max : Rand.RangeInclusive(1, max);
            if (Teachers.LessonDef(picked.RandomElement(), tier) is { } d) yield return ThingMaker.MakeThing(d);
        }
    }

    public override bool HandlesThingDef(ThingDef thingDef) => thingDef.HasModExtension<LessonExtension>();
}

// Random picks from a list of categories and defs: neurotrainers, art supplies, lab chemicals, books.
// Names, not def references: a category or item missing from this mod list is skipped quietly.
public class StockGenerator_HSKPick : StockGenerator
{
    public List<string> categories = [];
    public List<string> thingDefs = [];
    public IntRange stackRange = new(1, 1);
    public float maxValue = 99999f;
    List<ThingDef>? pool;
    HashSet<ThingDef>? poolSet;

    List<ThingDef> Pool => pool ??= thingDefs.Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d => d != null)
        .Concat(categories.Select(n => DefDatabase<ThingCategoryDef>.GetNamedSilentFail(n)).Where(c => c != null).SelectMany(c => c.DescendantThingDefs))
        .Where(d => d.tradeability != Tradeability.None && d.BaseMarketValue > 0f && d.BaseMarketValue <= maxValue).Distinct().ToList();

    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction? faction = null)
    {
        int n = countRange.RandomInRange;
        for (int i = 0; i < n && Pool.Count > 0; i++)
        {
            ThingDef d = Pool.RandomElement();
            foreach (Thing t in StockGeneratorUtility.TryMakeForStock(d, Mathf.Min(stackRange.RandomInRange, d.stackLimit), faction)) yield return t;
        }
    }

    public override bool HandlesThingDef(ThingDef thingDef) => (poolSet ??= [.. Pool]).Contains(thingDef);
}

public class Sage : IExposable
{
    public Settlement? settlement;
    public string teacher = "";
    public int tier = 1, expires;

    public void ExposeData()
    {
        Scribe_References.Look(ref settlement, "settlement");
        Scribe_Values.Look(ref teacher!, "teacher");
        Scribe_Values.Look(ref tier, "tier", 1);
        Scribe_Values.Look(ref expires, "expires");
    }
}

public class GameComponent_HSKSages : GameComponent
{
    public List<Sage> sages = [];
    public int nextRumor = -1, nextTeacherCaravan = -1;
    const int Days = GenDate.TicksPerDay;

    public GameComponent_HSKSages(Game game) { }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref sages, "sages", LookMode.Deep);
        Scribe_Values.Look(ref nextRumor, "nextRumor", -1);
        Scribe_Values.Look(ref nextTeacherCaravan, "nextTeacherCaravan", -1);
        bool kitIdsFixed = Scribe.mode == LoadSaveMode.Saving;
        Scribe_Values.Look(ref kitIdsFixed, "kitIdsFixed");
        if (Scribe.mode == LoadSaveMode.LoadingVars) KitIds.renumber = !kitIdsFixed;
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            sages ??= [];
            sages.RemoveAll(s => s?.settlement == null);
        }
    }

    public override void FinalizeInit() => KitIds.renumber = false;

    public override void GameComponentTick()
    {
        if (!Teachers.Enabled) return;
        int now = Find.TickManager.TicksGame;
        if (now % 2500 != 0) return;
        sages.RemoveAll(s => s.settlement == null || s.settlement.Destroyed || now > s.expires);
        // The teachers' own caravan is rare: every 30-60 days, so once or twice a year.
        if (nextTeacherCaravan < 0) nextTeacherCaravan = now + Days * Rand.RangeInclusive(10, 30);
        else if (now >= nextTeacherCaravan) nextTeacherCaravan = now + Days * (TrySendTeacherCaravan() ? Rand.RangeInclusive(30, 60) : 1);
        if (nextRumor < 0) { nextRumor = now + Days * Rand.RangeInclusive(5, 15); return; }
        if (now < nextRumor) return;
        // Rumors are rare: every 18-40 days. A working radio or comms console hears them more often and from farther away.
        bool radio = HasRadio();
        nextRumor = now + Days * (radio ? Rand.RangeInclusive(12, 26) : Rand.RangeInclusive(18, 40));
        if (sages.Count < 2) TryRumor(radio ? RadioRadius : BaseRadius);
    }

    public const float BaseRadius = 40f, RadioRadius = 100f;
    static List<ThingDef>? radioDefs;

    /// Buildings that can pick up news: comms consoles and anything named radio / receiver / antenna.
    public static List<ThingDef> RadioDefs => radioDefs ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.category == ThingCategory.Building
        && !d.IsFrame && !d.isUnfinishedThing && !d.defName.StartsWith("Ancient")
        && (typeof(Building_CommsConsole).IsAssignableFrom(d.thingClass) || Regex.IsMatch(d.defName, "radio(?!active|isotope)|receiver|antenna", RegexOptions.IgnoreCase))).ToList();

    public static bool HasRadio() => Find.Maps.Where(m => m.IsPlayerHome).Any(m => RadioDefs.Any(d => m.listerBuildings.AllBuildingsColonistOfDef(d).Any(b => b.GetComp<CompPowerTrader>() is not CompPowerTrader pw || pw.PowerOn)));

    public bool TrySendTeacherCaravan()
    {
        Map? map = Find.Maps.Where(m => m.IsPlayerHome).RandomElementWithFallback();
        if (map == null || Teachers.TeacherCaravan == null || map.mapPawns.FreeColonistsSpawnedCount == 0) return false;
        IncidentDef inc = IncidentDefOf.TraderCaravanArrival;
        var factions = Find.FactionManager.AllFactions.Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer) && !f.def.caravanTraderKinds.NullOrEmpty()).InRandomOrder().ToList();
        foreach (Faction f in factions)
        {
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(inc.category, map);
            parms.faction = f;
            parms.traderKind = Teachers.TeacherCaravan;
            parms.forced = true;
            if (inc.Worker.TryExecute(parms)) return true;
        }
        return false;
    }

    public Sage? TryRumor(float radius = BaseRadius)
    {
        var homes = Find.Maps.Where(m => m.IsPlayerHome).Select(m => m.Tile).ToList();
        if (homes.Count == 0 || Teachers.All.Count == 0) return null;
        float Dist(Settlement s) => homes.Min(h => Find.WorldGrid.ApproxDistanceInTiles(h, s.Tile));
        var cands = Find.WorldObjects.Settlements.Where(s => s.Faction != null && !s.Faction.IsPlayer && !s.Faction.Hidden && !s.Faction.HostileTo(Faction.OfPlayer)
            && s.trader != null && s.TraderKind != null && sages.All(x => x.settlement != s) && homes.All(h => h.Layer == s.Tile.Layer) && Dist(s) <= radius).ToList();
        if (!cands.TryRandomElementByWeight(s => 1f / (3f + Dist(s)), out Settlement st)) return null;
        Teacher t = Teachers.All.RandomElement();
        var sage = new Sage { settlement = st, teacher = t.key, tier = Teachers.MaxTier(st.Faction), expires = Find.TickManager.TicksGame + Days * 40 };
        sages.Add(sage);
        Teachers.AddLessons(st.trader, sage);
        string text = "LL17RumorText".Translate((radius > BaseRadius ? "LL17RumorRadio".Translate().Resolve() : "LL17RumorTravelers".Translate().Resolve()), st.LabelCap, st.Faction!.Name, Dist(st).ToString("0"), Teachers.Title(t, sage.tier), t.skill.LabelCap).Resolve();
        Find.LetterStack.ReceiveLetter("LL17RumorLabel".Translate(t.noun, st.LabelCap).Resolve(), text, LetterDefOf.NeutralEvent, new LookTargets(st));
        return sage;
    }
}

// Life Lessons: studying a textbook only multiplies later learning in its subject; the reading itself gives no xp
// (its activity has xpPerTick 0 and type None). A finished reading now also gives theory in the book's subject,
// at the rate of the fastest theory activity (Draft, 0.0025 xp a tick).
// The activity keeps type None on purpose: its saved id contains the type, and Life Lessons finds a saved activity
// in the list of that type, so changing it would lose readings in progress from old saves.
internal static class TextbookTheory
{
    public const float XpPerTick = 0.0025f;
    static MethodInfo? effectiveness;

    internal static void Install(Harmony harmony, Assembly asm)
    {
        var learn = asm.GetType("LifeLessons.Util")?.GetMethods(AccessTools.all).FirstOrDefault(m => m.Name == "LearnFromActivity" && m.GetParameters().Length == 3);
        effectiveness = asm.GetType("LifeLessons.LearningUtil")?.GetMethods(AccessTools.all).FirstOrDefault(m => m.Name == "CalculatePawnEffectiveness" && m.GetParameters().Length == 3);
        if (learn == null || effectiveness == null || learn.GetParameters()[0].Name != "activity" || learn.GetParameters()[1].Name != "pawn" || learn.GetParameters()[2].Name != "completedTicks")
        {
            Log.Warning("[LL-HSK] Textbook theory off: Life Lessons reading API changed");
            return;
        }
        harmony.Patch(learn, postfix: new HarmonyMethod(typeof(TextbookTheory), nameof(Postfix)));
    }

    static object? Member(object? o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        if (AccessTools.Field(t, name) is { } f) return f.GetValue(o);
        return AccessTools.Property(t, name)?.GetValue(o);
    }

    static void Postfix(object activity, Pawn pawn, float completedTicks)
    {
        object? def = Member(activity, "def");
        if (def == null || Member(activity, "proficiency") is not Def prof || Member(def, "experienceType")?.ToString() != "None"
            || (Member(def, "activityJob") as Def)?.defName != "LLReadBookAt") return;
        if (pawn == null || LockedKnowledge.CompOf(pawn) is not { } comp) return;
        float eff = Convert.ToSingle(effectiveness!.Invoke(null, [null, prof, pawn]));
        LockedKnowledge.Gain(comp, prof, XpPerTick * completedTicks * eff, "Theoretical");
    }
}
