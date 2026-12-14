using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

internal static class ExplicitBridges
{
    internal static MethodInfo? Find(Type owner, string name, Type[] generic)
    {
        string? bridge = (owner.FullName, name) switch
        {
            ("Verse.GenCollection", "TryGetValue") => nameof(DictionaryValue),
            ("RimWorld.CompUseEffect", "CanBeUsedBy") => nameof(UseAllowed),
            ("RimWorld.PawnUtility", "GainComfortFromCellIfPossible") => nameof(Comfort),
            ("RimWorld.GameConditionManager", "get_ElectricityDisabled") => nameof(Electricity),
            ("Verse.Widgets", "CustomButtonText") => nameof(Button),
            ("Verse.Listing_Standard", "Label") => nameof(Label),
            ("Verse.ThingFilterUI", "DoThingFilterConfigWindow") => nameof(Filter),
            _ => null
        };
        if (bridge is null) return null;
        var method = AccessTools.Method(typeof(ExplicitBridges), bridge);
        return method.IsGenericMethodDefinition ? method.MakeGenericMethod(generic) : method;
    }
    private static void Filter(Rect rect, ThingFilterUI.UIState state, ThingFilter filter, ThingFilter parent, int openMask, IEnumerable<ThingDef> hidden, IEnumerable<SpecialThingFilterDef> hiddenSpecial, bool forceHidden, List<ThingDef> icons, Map map)
        => ThingFilterUI.DoThingFilterConfigWindow(rect, state, filter, parent, openMask, hidden, hiddenSpecial, forceHidden, false, false, icons, map);
    private static TValue DictionaryValue<TKey,TValue>(IDictionary<TKey,TValue> values, TKey key, TValue fallback)
        => values.TryGetValue(key, out var value) ? value : fallback;
    private static bool UseAllowed(CompUseEffect effect, Pawn pawn, out string? reason)
    {
        // Base use effects accept use; the dependency performs its own qualification check.
        reason = null;
        return true;
    }
    private static void Comfort(Pawn pawn, bool bed) => PawnUtility.GainComfortFromCellIfPossible(pawn, 1, bed);
    private static bool Electricity(GameConditionManager manager) => manager.ElectricityDisabled(manager.ownerMap);
    private static bool Button(ref Rect rect, string label, Color fill, Color text, Color border, bool drawBackground, int borderWidth, bool mouseover, bool active)
        => Widgets.CustomButtonText(ref rect, label, fill, text, border, default, drawBackground, borderWidth, mouseover, active);
    private static Rect Label(Listing_Standard listing, string label, float maxHeight, string tooltip) => listing.Label(new TaggedString(label), maxHeight, tooltip);
}
