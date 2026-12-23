using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LifeLessonsHskAddon;

// Colonists who chat sometimes talk shop: the speaker tells the listener about a knowledge the speaker has finished
// and the listener has not. The listener gains some theory. Topics the listener can study now come first; with
// "keep xp without the basics" on, a topic still behind missing basics is banked. Two such talks per listener a day.
internal static class KnowledgeTalks
{
    private const int PerListenerPerDay = 2;
    // 30, then 15 (2026-12-20), now 5 (2026-12-23): one self-study session gives 2.5-20 xp, so a free talk stays below that.
    private const float BaseXp = 5f;
    private static readonly Dictionary<int, int> talksToday = [];
    private static int day = -1;
    private static Game? game;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(Pawn_InteractionsTracker), nameof(Pawn_InteractionsTracker.TryInteractWith)),
            postfix: new HarmonyMethod(typeof(KnowledgeTalks), nameof(AfterInteract)));

    private static void AfterInteract(Pawn ___pawn, Pawn recipient, InteractionDef intDef, bool __result)
    {
        if (!__result || !KnowledgeCompatibility.Options.ColonistTalks || ___pawn?.Map == null || recipient == null
            || !___pawn.IsFreeColonist || !recipient.IsFreeColonist || intDef == null) return;
        float chance = intDef == InteractionDefOf.DeepTalk ? 0.35f : intDef == InteractionDefOf.Chitchat ? 0.2f : 0f;
        if (chance <= 0f || !Rand.Chance(chance)) return;
        // Either side may be the one who knows more.
        if (!TryTeach(___pawn, recipient)) TryTeach(recipient, ___pawn);
    }

    internal static bool TryTeach(Pawn speaker, Pawn listener)
    {
        if (LockedKnowledge.CompOf(speaker) is not { } sc || LockedKnowledge.CompOf(listener) is not { } lc) return false;
        if (GenDate.DaysPassed != day || Current.Game != game) { day = GenDate.DaysPassed; game = Current.Game; talksToday.Clear(); }
        if (talksToday.TryGetValue(listener.thingIDNumber, out int n) && n >= PerListenerPerDay) return false;
        // Talks give theory only, so a topic whose theory bar is already full has nothing to give.
        var topics = LockedKnowledge.Completed(sc).Where(d => !LockedKnowledge.Done(lc, d) && LockedKnowledge.TheoryLeft(lc, d) > 0f).ToList();
        var open = topics.Where(d => LockedKnowledge.CanLearn(lc, d)).ToList();
        var pool = open.Count > 0 ? open
            : KnowledgeCompatibility.Options.BankLockedXp ? topics.Where(d => LockedKnowledge.Locked(lc, d)).ToList() : [];
        if (pool.Count == 0) return false;
        // Rather what the listener has already started.
        var topic = pool.Where(d => LockedKnowledge.Earned(lc, d) > 0f).RandomElementWithFallback() ?? pool.RandomElement();
        float xp = BaseXp
            * Mathf.Clamp(0.5f + 0.1f * (listener.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0), 0.5f, 2.5f)
            * Mathf.Clamp(0.5f + 0.05f * (speaker.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0), 0.5f, 1.5f);
        float before = LockedKnowledge.Earned(lc, topic);
        LockedKnowledge.Gain(lc, topic, xp, "Theoretical");
        float gained = LockedKnowledge.Earned(lc, topic) - before;
        if (gained <= 0f && !LockedKnowledge.RecordComplete(lc, topic)) return false;
        talksToday[listener.thingIDNumber] = n + 1;
        Messages.Message("LL17TalkMessage".Translate(speaker.LabelShort, listener.LabelShort, topic.label, Mathf.Max(gained, 0f).ToString("0")),
            new LookTargets(speaker, listener), MessageTypeDefOf.SilentInput, historical: false);
        return true;
    }
}
