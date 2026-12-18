using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// Floating "+12 Basic Chemistry" text over a pawn when knowledge xp comes in, like vanilla motes. Work gives xp
// in tiny pieces every tick, so gains are summed per pawn and topic and shown at most every 600 ticks per pawn.
// Banked xp (basics missing) is shown grey with the missing basics; once banking has nearly stopped, an orange
// "learn the basics" line shows at most once a day per pawn and topic. A gain that finishes a topic is left to the letter.
internal static class XpPopups
{
    private const float MinShown = 5f;
    private const int Interval = 600;
    private static readonly Dictionary<(int pawn, Def def), float> pending = [];
    private static readonly Dictionary<int, int> lastShown = [];
    private static readonly Dictionary<(int pawn, Def def), int> lastStalled = [];
    // Banking counts as stalled below a fifth of the starting share, i.e. past 60% of the bar (it stops at 75%).
    private const float StalledShare = 0.2f;
    private static Game? game;

    internal static void Install(Harmony harmony, Assembly dependency)
    {
        var gain = AccessTools.Method(dependency.GetType("LifeLessons.ProficiencyComp"), "TryGainXp")
            ?? throw new InvalidOperationException("Life Lessons xp API changed");
        harmony.Patch(gain, prefix: new HarmonyMethod(typeof(XpPopups), nameof(Before)) { priority = Priority.First },
            postfix: new HarmonyMethod(typeof(XpPopups), nameof(After)));
    }

    private static void Before(object __instance, object[] __args, out float __state) =>
        __state = __args[1] is { } def ? LockedKnowledge.Earned(__instance, def) : 0f;

    private static void After(object __instance, object[] __args, float __state)
    {
        if (!KnowledgeCompatibility.Options.XpPopups || __args[1] is not Def def || ((ThingComp)__instance).parent is not Pawn pawn
            || !pawn.Spawned || pawn.Map == null || !pawn.IsColonist) return;
        if (LockedKnowledge.RecordComplete(__instance, def)) { pending.Remove((pawn.thingIDNumber, def)); return; }
        float gained = LockedKnowledge.Earned(__instance, def) - __state;
        if (Current.Game != game) { game = Current.Game; pending.Clear(); lastShown.Clear(); lastStalled.Clear(); }
        var key = (pawn.thingIDNumber, def);
        int now = Find.TickManager.TicksGame;
        bool banked = !LockedKnowledge.CanLearn(__instance, def);
        if (banked && LockedKnowledge.Locked(__instance, def) && LockedKnowledge.BankRateNow(__instance, def, __args[2]) < StalledShare * KnowledgeCompatibility.Options.BankedXpRate
            && (!lastStalled.TryGetValue(key, out int stalled) || now - stalled >= GenDate.TicksPerDay || now < stalled))
        {
            lastStalled[key] = now;
            lastShown[pawn.thingIDNumber] = now;
            MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.4f), pawn.Map,
                "LL17XpPopupStalled".Translate(def.label, LockedKnowledge.MissingBasics(__instance, def)), new Color(1f, 0.65f, 0.2f), 6f);
            return;
        }
        if (gained <= 0f) return;
        float sum = pending.TryGetValue(key, out float had) ? had + gained : gained;
        if (sum < MinShown || lastShown.TryGetValue(pawn.thingIDNumber, out int last) && now - last < Interval && now >= last)
        {
            pending[key] = sum;
            return;
        }
        pending.Remove(key);
        lastShown[pawn.thingIDNumber] = now;
        string text = banked
            ? "LL17XpPopupBanked".Translate(sum.ToString("0"), def.label, LockedKnowledge.MissingBasics(__instance, def))
            : "LL17XpPopup".Translate(sum.ToString("0"), def.label);
        MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.4f), pawn.Map, text, banked ? Color.gray : new Color(0.6f, 0.85f, 1f), 3.5f);
    }
}
