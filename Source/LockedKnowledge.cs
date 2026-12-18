using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// Life Lessons drops every bit of xp for a knowledge whose prerequisites a pawn has not finished:
// a cook makes tinctures for years and learns no chemistry at all. With this setting the xp is kept
// on the record, capped below completion, and the knowledge opens once the prerequisites are done.
// Reached by reflection like the rest of the addon.
internal static class LockedKnowledge
{
    private static MethodInfo canLearn = null!, conditionsMet = null!, record = null!, learningMod = null!, addXp = null!, gainXp = null!;
    private static PropertyInfo completed = null!, proficiencies = null!, complete = null!, practical = null!, theoretical = null!;
    private static FieldInfo prerequisites = null!, conditions = null!, costPractical = null!, costTheoretical = null!, completeField = null!,
        earnedToday = null!, lastTick = null!, totalToday = null!, recordDef = null!;
    private static ConstructorInfo newRecord = null!;
    private static object practicalType = null!;
    [ThreadStatic] private static int promoting;

    internal static void Install(Harmony harmony, Assembly dependency)
    {
        Type Need(string name) => dependency.GetType(name) ?? throw new InvalidOperationException("Life Lessons type missing: " + name);
        var comp = Need("LifeLessons.ProficiencyComp");
        var rec = Need("LifeLessons.ProficiencyRecord");
        var def = Need("LifeLessons.ProficiencyDef");
        CompType = comp;
        practicalType = Enum.Parse(Need("LifeLessons.ExperienceType"), "Practical");
        canLearn = AccessTools.Method(comp, "CanLearn");
        conditionsMet = AccessTools.Method(comp, "LearningConditionsMet");
        record = AccessTools.Method(comp, "TryGetProficiency");
        learningMod = AccessTools.Method(comp, "GetLearningMod");
        gainXp = AccessTools.Method(comp, "TryGainXp");
        completed = AccessTools.Property(comp, "CompletedProficiencies");
        proficiencies = AccessTools.Property(comp, "Proficiencies");
        totalToday = AccessTools.Field(comp, "totalXpEarnedToday");
        addXp = AccessTools.Method(rec, "AddXp");
        complete = AccessTools.Property(rec, "Complete");
        practical = AccessTools.Property(rec, "PracticalXpEarned");
        theoretical = AccessTools.Property(rec, "TheoreticalXpEarned");
        completeField = AccessTools.Field(rec, "complete");
        earnedToday = AccessTools.Field(rec, "xpEarnedToday");
        lastTick = AccessTools.Field(rec, "lastEarnedTick");
        recordDef = AccessTools.Field(rec, "def");
        newRecord = AccessTools.Constructor(rec, [def, typeof(bool)]);
        prerequisites = AccessTools.Field(def, "prerequisites");
        conditions = AccessTools.Field(def, "conditions");
        costPractical = AccessTools.Field(def, "costPractical");
        costTheoretical = AccessTools.Field(def, "costTheoretical");
        var gainProficiency = AccessTools.Method(comp, "TryGainProficiency");
        if (new object?[] { canLearn, conditionsMet, record, learningMod, gainXp, completed, proficiencies, totalToday, addXp, complete, practical, theoretical,
                completeField, earnedToday, lastTick, recordDef, newRecord, prerequisites, conditions, costPractical, costTheoretical, gainProficiency }.Any(m => m is null))
            throw new InvalidOperationException("Life Lessons xp API changed");
        harmony.Patch(gainXp, prefix: new HarmonyMethod(typeof(LockedKnowledge), nameof(Bank)), postfix: new HarmonyMethod(typeof(LockedKnowledge), nameof(Promote)));
        harmony.Patch(gainProficiency, prefix: new HarmonyMethod(typeof(LockedKnowledge), nameof(Before)), postfix: new HarmonyMethod(typeof(LockedKnowledge), nameof(Promote)));
    }

    // Small helpers for the other modules (talks, popups), on the same reflected Life Lessons API.
    internal static Type CompType = null!;
    internal static object? CompOf(Pawn p) => p.AllComps?.FirstOrDefault(CompType.IsInstanceOfType);
    internal static bool Done(object comp, object def) => ((IList)completed.GetValue(comp)!).Contains(def);
    internal static bool CanLearn(object comp, object def) => (bool)canLearn.Invoke(comp, [def])!;
    internal static float Earned(object comp, object def) => record.Invoke(comp, [def]) is { } rec ? (float)practical.GetValue(rec)! + (float)theoretical.GetValue(rec)! : 0f;
    internal static bool RecordComplete(object comp, object def) => IsComplete(comp, def);
    internal static void Gain(object comp, object def, float xp, string type) => gainXp.Invoke(comp, [xp, def, Enum.Parse(practicalType.GetType(), type)]);
    internal static IEnumerable<Def> Completed(object comp) => ((IList)completed.GetValue(comp)!).Cast<Def>();
    // Theory still missing before the topic's theoretical bar is full.
    internal static float TheoryLeft(object comp, object def) =>
        (int)costTheoretical.GetValue(def)! - (record.Invoke(comp, [def]) is { } rec ? (float)theoretical.GetValue(rec)! : 0f);

    // Not finished, learnable by its conditions, but some prerequisite is missing.
    internal static bool Locked(object comp, object def)
    {
        var done = (IList)completed.GetValue(comp)!;
        if (done.Contains(def) || !(bool)conditionsMet.Invoke(comp, [conditions.GetValue(def)])!) return false;
        return prerequisites.GetValue(def) is IList pre && pre.Cast<object>().Any(p => !done.Contains(p));
    }

    private static bool IsComplete(object comp, object def) => record.Invoke(comp, [def]) is { } rec && (bool)complete.GetValue(rec)!;

    private static void Before(object __instance, object[] __args, out bool __state) => __state = __args[0] is { } def && IsComplete(__instance, def);

    // The TryGainXp path (learning modifier, daily cap, AddXp) for a locked knowledge, with completion undone.
    private static bool Bank(object __instance, object[] __args, out bool __state)
    {
        __state = true;
        if (__args[1] is not { } def) return true;
        __state = IsComplete(__instance, def);
        if (!KnowledgeCompatibility.Options.BankLockedXp || __state || !Locked(__instance, def)) return true;
        var rec = record.Invoke(__instance, [def]);
        if (rec is null)
        {
            rec = newRecord.Invoke([def, false]);
            ((IList)proficiencies.GetValue(__instance)!).Add(rec);
        }
        float xp = (float)__args[0] * (float)learningMod.Invoke(__instance, [def])!;
        float cost = (int)costPractical.GetValue(def)! + (int)costTheoretical.GetValue(def)!;
        float today = (float)earnedToday.GetValue(rec)!, total = (float)totalToday.GetValue(__instance)!;
        if (today >= cost * 0.2f || total >= 1000f) xp *= 0.2f;
        // Diminishing: the set share at an empty bar, falling to nothing as the bar fills.
        bool isPractical = Equals(__args[2], practicalType);
        float barCost = (int)(isPractical ? costPractical : costTheoretical).GetValue(def)!;
        float barEarned = (float)(isPractical ? practical : theoretical).GetValue(rec)!;
        xp = BankedGain(barEarned, barCost, xp);
        float before = Earned(__instance, def);
        addXp.Invoke(rec, [xp, __args[2]]);
        completeField.SetValue(rec, false);
        // Only what the capped bars really took counts toward the daily limits: a full banked topic must not
        // eat the pawn's daily allowance while routine work keeps feeding it.
        float gained = Earned(__instance, def) - before;
        if (gained > 0f)
        {
            earnedToday.SetValue(rec, today + gained);
            totalToday.SetValue(__instance, total + gained);
            lastTick.SetValue(rec, Find.TickManager?.TicksGame ?? 0);
        }
        return false;
    }

    internal static float BankRate(float earned, float cost) =>
        cost <= 0f ? 0f : KnowledgeCompatibility.Options.BankedXpRate * Mathf.Clamp01(1f - earned / (cost * BankLimit));

    // Banking fades to nothing at this share of a bar.
    internal const float BankLimit = 0.75f;

    // What a gain of xp adds to a bar at earned of cost, with the rate falling along the way (de/dx = BankRate(e, cost)).
    // The result is the same however the xp is split, and banking alone brings a bar only toward BankLimit.
    internal static float BankedGain(float earned, float cost, float xp)
    {
        float limit = cost * BankLimit;
        if (limit <= 0f || xp <= 0f || earned >= limit) return 0f;
        return (limit - earned) * (1f - Mathf.Exp(-KnowledgeCompatibility.Options.BankedXpRate * xp / limit));
    }

    // The banked share the next gain of this type would get.
    internal static float BankRateNow(object comp, object def, object type)
    {
        bool isPractical = Equals(type, practicalType);
        float cost = (int)(isPractical ? costPractical : costTheoretical).GetValue(def)!;
        float earned = record.Invoke(comp, [def]) is { } rec ? (float)(isPractical ? practical : theoretical).GetValue(rec)! : 0f;
        return BankRate(earned, cost);
    }

    // Labels of the prerequisites the pawn has not finished.
    internal static string MissingBasics(object comp, object def)
    {
        var done = (IList)completed.GetValue(comp)!;
        return prerequisites.GetValue(def) is IList pre
            ? string.Join(", ", pre.Cast<Def>().Where(p => !done.Contains(p)).Select(p => p.label))
            : "";
    }

    internal static bool Full(object rec)
    {
        var def = recordDef.GetValue(rec)!;
        return (float)practical.GetValue(rec)! >= (int)costPractical.GetValue(def)! && (float)theoretical.GetValue(rec)! >= (int)costTheoretical.GetValue(def)!;
    }

    // When a knowledge has just been finished, banked knowledge that it unlocks opens through a token gain on the
    // original path, so Life Lessons sends its own letter. Chains (A opens B, B opens C) run in the same pass.
    private static void Promote(object __instance, object[] __args, bool __state)
    {
        if (promoting > 0 || __state || !KnowledgeCompatibility.Options.BankLockedXp) return;
        var def = __args[0] is float ? __args[1] : __args[0];
        if (def is null || !IsComplete(__instance, def)) return;
        promoting++;
        try
        {
            for (bool again = true; again;)
            {
                again = false;
                foreach (var rec in ((IList)proficiencies.GetValue(__instance)!).Cast<object>().ToList())
                {
                    if ((bool)complete.GetValue(rec)! || !Full(rec)) continue;
                    var locked = recordDef.GetValue(rec)!;
                    if (!(bool)canLearn.Invoke(__instance, [locked])!) continue;
                    gainXp.Invoke(__instance, [0.01f, locked, practicalType]);
                    again |= (bool)complete.GetValue(rec)!;
                }
            }
        }
        finally { promoting--; }
    }
}
