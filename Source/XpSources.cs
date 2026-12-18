using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// The Life Lessons 2.1.2 knowledge viewer has an "earned by crafting" section that it never calls, so a player
// cannot see which work trains a subject. This adds the list after "Used by": only recipes and buildings the
// colony can already make, a count of those still behind unresearched technology, the missing basics and who
// can learn the subject now. Reached by reflection like the rest of the addon.
internal static class XpSources
{
    private const float Row = 26f;
    private static FieldInfo selected = null!, prerequisites = null!;
    private static MethodInfo recipesOf = null!, buildingsOf = null!, canLearn = null!;
    private static PropertyInfo completed = null!;
    private static Type comp = null!;

    internal static void Install(Harmony harmony, Assembly dependency)
    {
        Type Need(string name) => dependency.GetType(name) ?? throw new InvalidOperationException("Life Lessons type missing: " + name);
        var viewer = Need("LifeLessons.ProficiencyViewerWindow");
        var util = Need("LifeLessons.Util");
        comp = Need("LifeLessons.ProficiencyComp");
        selected = AccessTools.Field(viewer, "selectedProficiency");
        prerequisites = AccessTools.Field(Need("LifeLessons.ProficiencyDef"), "prerequisites");
        recipesOf = AccessTools.Method(util, "GetAllGrantingRecipes");
        buildingsOf = AccessTools.Method(util, "GetAllGrantingBuildings");
        canLearn = AccessTools.Method(comp, "CanLearn");
        completed = AccessTools.Property(comp, "CompletedProficiencies");
        var usedBy = AccessTools.Method(viewer, "DrawUsedBy");
        if (new object?[] { selected, prerequisites, recipesOf, buildingsOf, canLearn, completed, usedBy }.Any(m => m is null))
            throw new InvalidOperationException("Life Lessons viewer API changed");
        harmony.Patch(usedBy, postfix: new HarmonyMethod(typeof(XpSources), nameof(Postfix)));
    }

    private static string T(string key, params NamedArgument[] args) => ("LL17" + key).Translate(args);

    private static bool Researched(BuildableDef d) => d.researchPrerequisites == null || d.researchPrerequisites.All(r => r.IsFinished);

    // A bench counts when its research is done; pawns, races and other non-buildings always count.
    private static IEnumerable<ThingDef> KnownBenches(RecipeDef r) => r.AllRecipeUsers.Where(u => u.category != ThingCategory.Building || Researched(u));

    internal static bool IsKnown(RecipeDef r) => r.AvailableNow && KnownBenches(r).Any();

    internal static void Sources(Def def, out List<RecipeDef> recipes, out List<ThingDef> buildings, out int unknown)
    {
        var all = (recipesOf.Invoke(null, [def]) as IEnumerable)?.Cast<RecipeDef>().ToList() ?? [];
        var allBuildings = (buildingsOf.Invoke(null, [def]) as IEnumerable)?.Cast<ThingDef>().ToList() ?? [];
        recipes = all.Where(IsKnown).OrderBy(r => r.label).ToList();
        buildings = allBuildings.Where(b => b.BuildableByPlayer && Researched(b)).OrderBy(b => b.label).ToList();
        // Only what research would open: not recipes without any user, not buildings the player can never build.
        unknown = all.Count(r => !IsKnown(r) && r.AllRecipeUsers.Any()) + allBuildings.Count(b => b.BuildableByPlayer && !Researched(b));
    }

    private static object? CompOf(Pawn p) => p.AllComps?.FirstOrDefault(comp.IsInstanceOfType);

    private static void Postfix(object __instance, Rect displayRect, ref float __result)
    {
        if (!KnowledgeCompatibility.Options.XpSourcesPanel || selected.GetValue(__instance) is not Def def) return;
        Sources(def, out var recipes, out var buildings, out int unknown);
        float y = __result + 10f;
        var colonists = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(p => CompOf(p) != null).ToList();
        var pre = (prerequisites.GetValue(def) as IEnumerable)?.Cast<Def>().ToList() ?? [];
        var learners = colonists.Where(p => (bool)canLearn.Invoke(CompOf(p), [def])!).Select(p => p.LabelShort).ToList();
        var lacking = colonists.Where(p => LockedKnowledge.Locked(CompOf(p)!, def)).ToList();
        if (pre.Count > 0) Label(displayRect, ref y, T("XpNeedsFirst", string.Join(", ", pre.Select(d => d.label))));
        if (colonists.Count > 0) Label(displayRect, ref y, learners.Count > 0 ? T("XpCanLearn", string.Join(", ", learners)) : T("XpNobody"));
        if (lacking.Count > 0 && KnowledgeCompatibility.Options.BankLockedXp) Label(displayRect, ref y, T("XpBanking"));
        if (recipes.Count + buildings.Count + unknown > 0)
        {
            Label(displayRect, ref y, T("XpHeader"));
            foreach (var r in recipes)
            {
                string benches = string.Join(", ", KnownBenches(r).Select(b => b.label).Distinct());
                string tip = r.LabelCap + "\n" + string.Join(" + ", r.ingredients.Select(i => i.Summary));
                Entry(displayRect, ref y, r, (Def?)r.ProducedThingDef ?? KnownBenches(r).FirstOrDefault(), $"{r.LabelCap} — {benches}", tip);
            }
            foreach (var b in buildings) Entry(displayRect, ref y, b, b, T("XpBuild", b.LabelCap), b.LabelCap);
            if (recipes.Count + buildings.Count == 0) Label(displayRect, ref y, T("XpNone"));
            if (unknown > 0) Label(displayRect, ref y, T("XpUnknown", unknown));
        }
        __result = y;
    }

    private static void Label(Rect area, ref float y, string text)
    {
        var r = new Rect(area.x, area.y + y, area.width, 0f);
        Widgets.LabelCacheHeight(ref r, text);
        y += r.height + 2f;
    }

    // Vanilla widgets only: Life Lessons' own icon helpers take UnityEngine.CoreModule types this 1.7 build cannot reference.
    private static void Entry(Rect area, ref float y, Def def, Def? iconDef, string text, string tip)
    {
        var iconRect = new Rect(area.x, area.y + y, Row - 2f, Row - 2f);
        if (iconDef != null) Widgets.DefIcon(iconRect, iconDef);
        float h = Mathf.Max(Row, Text.CalcHeight(text, area.width - Row - 4f));
        var textRect = new Rect(area.x + Row + 4f, area.y + y, area.width - Row - 4f, h);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(textRect, text);
        Text.Anchor = TextAnchor.UpperLeft;
        var whole = new Rect(area.x, area.y + y, area.width, h);
        Widgets.DrawHighlightIfMouseover(whole);
        TooltipHandler.TipRegion(whole, tip + "\n\n" + T("XpClick"));
        if (Widgets.ButtonInvisible(whole)) Find.WindowStack.Add(new Dialog_InfoCard(def));
        y += h + 2f;
    }
}
