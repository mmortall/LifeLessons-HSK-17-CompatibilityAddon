using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace LifeLessonsHskAddon;

// A lesson is studied sitting down, not on the spot where it lies: the colonist picks it up and carries it to
// the best free seat within reach, the way books are read. The place gives a small bonus to what is learned:
//   +5% on a seat, +5% more with a table or desk beside it,
//   +15% more in a study room: one with a research bench, school desk, blackboard, teacher's desk,
//   bookcase or file cabinet, or a laboratory, classroom or library.
// With no free seat the colonist studies where they stand, without the bonus.
public class JobDriver_HSKStudyLesson : JobDriver
{
    const float SeatBonus = 0.05f, TableBonus = 0.05f, RoomBonus = 0.15f, SearchRadius = 60f;

    int useDuration = -1;
    float bonus;

    Thing Lesson => job.GetTarget(TargetIndex.A).Thing;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref useDuration, "useDuration", 2500);
        Scribe_Values.Look(ref bonus, "studyBonus", 0f);
    }

    public override void Notify_Starting()
    {
        base.Notify_Starting();
        job.count = 1;
        useDuration = Lesson?.TryGetComp<CompUsable>()?.Props.useDuration ?? 2500;
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, 1, null, errorOnFailed);

    public override string GetReport()
    {
        string s = base.GetReport();
        return bonus > 0f ? s + " (+" + Mathf.RoundToInt(bonus * 100f) + "%)" : s;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnIncapable(PawnCapacityDefOf.Manipulation);
        this.FailOn(() => Lesson?.TryGetComp<CompUsable>() is not { } u || !u.CanBeUsedBy(pawn, ignoreReserveAndReachable: true).Accepted);
        AddFinishAction(cond =>
        {
            // A kit that survived the study, or an interrupted one, is put down for the next reader.
            if (pawn.carryTracker?.CarriedThing is { } c && c == Lesson)
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
        });
        if (pawn.carryTracker?.CarriedThing != Lesson)
        {
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch).FailOnDespawnedNullOrForbidden(TargetIndex.A).FailOnSomeonePhysicallyInteracting(TargetIndex.A);
            yield return Toils_Haul.StartCarryThing(TargetIndex.A, putRemainderInQueue: false, subtractNumTakenFromJobCount: false, failIfStackCountLessThanJobCount: false, reserve: true, canTakeFromInventory: true);
        }
        yield return GoToStudySpot();
        yield return FaceSurface();
        Toil study = Toils_General.Wait(useDuration);
        study.debugName = "StudyLesson";
        study.WithProgressBarToilDelay(TargetIndex.C);
        study.FailOnDestroyedOrNull(TargetIndex.A);
        study.handlingFacing = true;
        study.initAction = () => pawn.pather.StopDead();
        study.tickIntervalAction = delta =>
        {
            if (job.GetTarget(TargetIndex.B).IsValid) pawn.rotationTracker.FaceCell(job.GetTarget(TargetIndex.B).Cell);
            pawn.GainComfortFromCellIfPossible(delta);
        };
        yield return study;
        Toil use = ToilMaker.MakeToil("UseLesson");
        use.initAction = () =>
        {
            if (Lesson?.TryGetComp<CompUsable>() is not { } u) return;
            Teachers.StudyBonus = bonus;
            try { u.UsedBy(pawn); }
            finally { Teachers.StudyBonus = 0f; }
        };
        use.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return use;
    }

    Toil GoToStudySpot()
    {
        Toil toil = ToilMaker.MakeToil("GoToStudySpot");
        toil.initAction = () =>
        {
            IntVec3 cell = FindStudySeat(pawn, out bonus);
            if (!cell.IsValid)
            {
                bonus = 0f;
                job.SetTarget(TargetIndex.C, pawn.Position);
                pawn.pather.StartPath(pawn.Position, PathEndMode.OnCell);
                return;
            }
            job.SetTarget(TargetIndex.C, cell);
            pawn.ReserveSittableOrSpot(cell, job);
            pawn.Map.pawnDestinationReservationManager.Reserve(pawn, job, cell);
            pawn.pather.StartPath(cell, PathEndMode.OnCell);
        };
        toil.defaultCompleteMode = ToilCompleteMode.PatherArrival;
        toil.FailOnDestroyedOrNull(TargetIndex.A);
        return toil;
    }

    Toil FaceSurface()
    {
        Toil toil = ToilMaker.MakeToil("FaceStudySurface");
        toil.initAction = () =>
        {
            if (TableNear(pawn.Position, pawn.Map) is { } c) job.SetTarget(TargetIndex.B, c);
            else if (pawn.Position.GetFirstThing<Building>(pawn.Map) is { } seat && IsSeat(seat))
                job.SetTarget(TargetIndex.B, pawn.Position + seat.Rotation.FacingCell);
        };
        toil.defaultCompleteMode = ToilCompleteMode.Instant;
        return toil;
    }

    static bool IsSeat(Thing t) => t.def.building is { isSittable: true };

    static IntVec3? TableNear(IntVec3 pos, Map map)
    {
        for (int i = 0; i < 4; i++)
        {
            IntVec3 c = pos + new Rot4(i).FacingCell;
            if (c.InBounds(map) && c.GetSurfaceType(map) != SurfaceType.None) return c;
        }
        return null;
    }

    public static bool IsStudyBuilding(Thing t)
    {
        if (t is Building_ResearchBench || t is Building_Bookcase) return true;
        string n = t.def.defName;
        return n.Contains("SchoolDesk") || n.Contains("Blackboard") || n == "TeachersDesk" || n.Contains("Bookcase")
            || n.Contains("BookCase") || n == "FileCabinet";
    }

    public static bool IsStudyRoom(Room? room)
    {
        if (room == null || room.PsychologicallyOutdoors) return false;
        string role = room.Role?.defName ?? "";
        if (role.Contains("Laboratory") || role.Contains("Classroom") || role.Contains("School") || role.Contains("Library")) return true;
        foreach (Thing t in room.ContainedAndAdjacentThings)
            if (t.def.category == ThingCategory.Building && IsStudyBuilding(t)) return true;
        return false;
    }

    // The bonus a seat cell gives; also used by the tests.
    public static float BonusAt(IntVec3 cell, Map map)
    {
        float b = SeatBonus;
        if (TableNear(cell, map) != null) b += TableBonus;
        if (IsStudyRoom(cell.GetRoom(map))) b += RoomBonus;
        return b;
    }

    public static IntVec3 FindStudySeat(Pawn pawn, out float bonus)
    {
        bonus = 0f;
        Map map = pawn.Map;
        IntVec3 best = IntVec3.Invalid;
        float bestScore = float.MinValue;
        foreach (Building b in map.listerBuildings.allBuildingsColonist)
        {
            if (!IsSeat(b) || b.Fogged() || b.IsForbidden(pawn) || b.IsBurning() || !b.IsSociallyProper(pawn)) continue;
            if ((b.Position - pawn.Position).LengthHorizontalSquared > SearchRadius * SearchRadius) continue;
            foreach (IntVec3 c in b.OccupiedRect())
            {
                if (c.Fogged(map) || c.IsBuildingInteractionCell(map) || !pawn.CanReserveSittableOrSpot(c)) continue;
                if (c.GetDangerFor(pawn, map) != Danger.None) continue;
                float bon = BonusAt(c, map);
                bool roofed = c.Roofed(map);
                // Bonus first, roof second, then the nearer seat; a seat outdoors without a roof comes last.
                float score = bon * 1000f + (roofed ? 100f : -500f) - (c - pawn.Position).LengthHorizontal;
                if (score <= bestScore || !pawn.CanReach(c, PathEndMode.OnCell, Danger.Some)) continue;
                best = c; bestScore = score; bonus = bon;
            }
        }
        return best;
    }
}
