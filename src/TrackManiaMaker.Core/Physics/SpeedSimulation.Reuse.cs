using System.Runtime.InteropServices;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// Reusing the last run on the same thread (task 11.5, decision 186): the generator simulates its track again for every
/// piece it tries, and all but the end of the line comes out the same. Each run keeps what it worked out per point, and
/// the next run takes over the part that cannot differ:
/// <list type="bullet">
/// <item>the backward pass is worked out from the end only until it meets the last run's values where nothing before
///   differs (each point's value depends only on the next one and its own inputs);</item>
/// <item>the forward pass resumes at the last step whose predecessors read only points before the first difference,
///   with the state saved there; each step notes the furthest point it read (a flight looks far ahead).</item>
/// </list>
/// Every value is then worked out by the same operations from the same inputs, so the run comes out bit for bit the same.
/// </summary>
public static partial class SpeedSimulation
{
    /// <summary>The last run on this thread, and the one before it, whose storage the next run fills.</summary>
    private sealed class KeptRuns
    {
        public RunState? Last, Spare;

        /// <summary>Nothing of the last run may be reused (its line's points are written over), only its storage.</summary>
        public void Forget() => (Last, Spare) = (null, Spare ?? Last);
    }

    /// <summary>The kept runs per <see cref="BoostCase"/> (the cases differ in their speeds, so each reuses its own last run).</summary>
    [ThreadStatic] private static KeptRuns[]? Kept;

    /// <summary>What the forward pass carries from one step to the next, as it was at a step's start.</summary>
    private readonly record struct ForwardState(double Time, double BoostUntil, double Boost, double? Coast, int Piece0, int Effect0, int Gate0,
        (double V0, double S0, double S1, double Keep)? OnWall, int StuckAt, int Flights, int Problems, int Grounded, int TooFast);

    /// <summary>What a flight found in the grid (the pieces' cells, the area walls): a later run reuses it only if the grid still says so.</summary>
    private sealed record FlightLookups(bool NoSolid, bool NoWalls, (bool Wall, GridCell Cell, int Found)[] Cells)
    {
        public bool Holds(IReadOnlyDictionary<GridCell, int>? solid, IReadOnlyDictionary<GridCell, int>? walls)
        {
            if (NoSolid != solid is null || NoWalls != walls is null)
                return false;
            foreach (var (wall, cell, found) in Cells)
                if (((wall ? walls : solid)!.TryGetValue(cell, out var now) ? now : -1) != found)
                    return false;
            return true;
        }
    }

    /// <summary>A piece as the passes read it.</summary>
    private readonly record struct PieceInput(CatalogBlock Block, PieceKind Kind, int First, bool Area, bool Shift, bool Higher, bool JumpFrom,
        string? EntryBlock, bool? Prefab)
    {
        public bool Same(in PieceInput o) =>
            ReferenceEquals(Block, o.Block) && Kind == o.Kind && First == o.First && Area == o.Area && Shift == o.Shift && Higher == o.Higher
            && JumpFrom == o.JumpFrom && EntryBlock == o.EntryBlock && Prefab == o.Prefab;
    }

    /// <summary>A run's inputs and what each round of it worked out.</summary>
    private sealed class RunState
    {
        public PhysicsTable? Physics;
        public double StartKmh;
        public int N;
        /// <summary>The line's points (the first <see cref="N"/>; not changed before the run after the next), and how many of them are copies of which line's.</summary>
        public LinePoint[] Points = [];
        public (LinePoint[]? From, int Count) SameAs;
        public double[] Limit = [], Stretch = [], Slower = [], Hold = [], KeepUp = [];
        /// <summary>Scratch of one run (nothing the next run reads).</summary>
        public double[] CrestMax = [];
        public bool[] NearWall = [], NoBrake = [];
        public int[] Before = [], After = [];
        public List<PieceInput> Pieces = [];
        public List<(int Piece, int First, int Last)> Gates = [];
        public List<(int Piece, int First, int Last, double Below, double Above)> Rings = [];
        public List<RoundState> Rounds = [];
        public int RoundCount;

        /// <summary>Room for <paramref name="n"/> points.</summary>
        public void Ensure(int n)
        {
            if (Limit.Length >= n)
                return;
            var size = Math.Max(n, Limit.Length * 2);
            (Limit, Stretch, Slower, CrestMax) = (new double[size], new double[size], new double[size], new double[size]);
            (Hold, KeepUp) = (new double[size], new double[size]);
            (NearWall, NoBrake, Before, After) = (new bool[size], new bool[size], new int[size], new int[size]);
        }

        /// <summary>
        /// Round <paramref name="round"/>'s storage, with room for <paramref name="n"/> points: the last run's round, with
        /// what it found, when it is <paramref name="reused"/> (this run's spare storage goes to the last run in its place).
        /// </summary>
        public RoundState Take(RunState? last, int round, bool reused, int n)
        {
            while (Rounds.Count <= round)
                Rounds.Add(new RoundState());
            if (reused)
                (Rounds[round], last!.Rounds[round]) = (last.Rounds[round], Rounds[round]);
            Rounds[round].Ensure(n);
            return Rounds[round];
        }

        /// <summary>
        /// The first point whose inputs may differ from <paramref name="last"/>'s run (the points, the pieces and gates they
        /// lie in; a piece counts from its first point); 0 when it can't be reused at all.
        /// </summary>
        public int SamePoints(RunState? last)
        {
            // (the same array: the last run's line was written over, nothing is left to compare with)
            if (last is null || ReferenceEquals(last.Points, Points) || !ReferenceEquals(last.Physics, Physics) || Bits(last.StartKmh) != Bits(StartKmh))
                return 0;
            var same = Math.Min(N, last.N);
            var copied = ReferenceEquals(SameAs.From, last.Points) ? SameAs.Count : 0;
            for (var i = copied; i < same; i++)
                if (!SameBits(Points[i], last.Points[i]))
                {
                    same = i;
                    break;
                }
            same = Math.Min(same, FirstDifference(Pieces, last.Pieces, static (a, b) => a.Same(b), static p => p.First));
            same = Math.Min(same, FirstDifference(Gates, last.Gates, static (a, b) => a == b, static g => g.First));
            same = Math.Min(same, FirstDifference(Rings, last.Rings, static (a, b) => a.Piece == b.Piece && a.First == b.First && a.Last == b.Last
                && Bits(a.Below) == Bits(b.Below) && Bits(a.Above) == Bits(b.Above), static r => r.First));
            return same;
        }

        /// <summary>
        /// Where two lists first differ: the point (<paramref name="first"/>) at which the first entry that isn't <paramref name="equal"/> starts
        /// (the earlier of the two entries, where one list has run out); <see cref="int.MaxValue"/> if they are the same.
        /// </summary>
        private static int FirstDifference<T>(List<T> now, List<T> before, Func<T, T, bool> equal, Func<T, int> first)
        {
            for (var i = 0; i < Math.Max(now.Count, before.Count); i++)
                if (!(i < now.Count && i < before.Count && equal(now[i], before[i])))
                    return Math.Min(i < now.Count ? first(now[i]) : int.MaxValue, i < before.Count ? first(before[i]) : int.MaxValue);
            return int.MaxValue;
        }

        /// <summary>
        /// <paramref name="same"/>, or the first point before it whose limits (or what a wall ride does there) differ from <paramref name="last"/>'s run (the
        /// first <paramref name="kept"/> points' speed limits are the last run's).
        /// </summary>
        public int SameLimits(RunState? last, int same, int kept)
        {
            for (var i = 0; i < same; i++)
                if ((i >= kept && Bits(Limit[i]) != Bits(last!.Limit[i])) || Bits(Stretch[i]) != Bits(last!.Stretch[i]) || Bits(Slower[i]) != Bits(last.Slower[i])
                    || Bits(Hold[i]) != Bits(last.Hold[i]) || Bits(KeepUp[i]) != Bits(last.KeepUp[i]))
                    return i;
            return same;
        }
    }

    /// <summary>One round of a run: its braking points, both passes, and the forward pass's state at every step.</summary>
    private sealed class RoundState
    {
        public int N;
        public List<bool> Barrier = [];
        public bool[] NoBrake = [];
        public double[] CrestMax = [], Back = [], V = [];
        public bool[] BoostOver = [], Airborne = [];
        public int Steps;
        /// <summary>Per step: the point it starts at, the furthest point the steps before it read, and the state it starts with.</summary>
        public int[] Starts = [], ReadBefore = [];
        public ForwardState[] Saved = [];
        public List<Flight> Flights = [];
        /// <summary>Per flight: the point it takes off at, and what it found in the grid.</summary>
        public List<int> FlightFrom = [];
        public List<FlightLookups?> Lookups = [];
        public List<PhysicsProblem> Problems = [];
        public List<int> Grounded = [];
        public List<(int, int, double)> TooFast = [];
        /// <summary>The rule checks per piece: its speeds, the driving time, length and rule breaks up to and with it, and whether a flight hits it.</summary>
        public List<PieceSpeed> PieceSpeeds = [];
        public List<(double Seconds, double Metres, int Problems)> PieceTotals = [];
        public List<PhysicsProblem> PieceProblems = [];
        public bool[] Hit = [];

        /// <summary>Room for <paramref name="n"/> points, keeping what is there.</summary>
        public void Ensure(int n)
        {
            if (Back.Length >= n)
                return;
            var size = Math.Max(n, Back.Length * 2);
            Array.Resize(ref NoBrake, size);
            Array.Resize(ref CrestMax, size);
            Array.Resize(ref Back, size);
            Array.Resize(ref V, size);
            Array.Resize(ref BoostOver, size);
            Array.Resize(ref Airborne, size);
            Array.Resize(ref Starts, size);
            Array.Resize(ref ReadBefore, size);
            Array.Resize(ref Saved, size);
        }

        /// <summary>
        /// The last step of this round a run can resume at when its inputs are the same before point <paramref name="same"/>:
        /// every step before it read only points before that. -1 = none.
        /// </summary>
        public int ResumeAt(int same)
        {
            int lo = 0, hi = Steps - 1, found = -1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                if (ReadBefore[mid] < same)
                    (found, lo) = (mid, mid + 1);
                else
                    hi = mid - 1;
            }
            return found;
        }

        /// <summary>Keeps the first <paramref name="step"/> steps and what they found (-1: nothing), to go on from there.</summary>
        public void Resume(int step)
        {
            var state = step >= 0 ? Saved[step] : default;
            Steps = Math.Max(0, step);
            Flights.RemoveRange(state.Flights, Flights.Count - state.Flights);
            FlightFrom.RemoveRange(state.Flights, FlightFrom.Count - state.Flights);
            Lookups.RemoveRange(state.Flights, Lookups.Count - state.Flights);
            Problems.RemoveRange(state.Problems, Problems.Count - state.Problems);
            Grounded.RemoveRange(state.Grounded, Grounded.Count - state.Grounded);
            TooFast.RemoveRange(state.TooFast, TooFast.Count - state.TooFast);
        }
    }
    /// <summary>Whether two line points are the same down to the bit (a −0 and a 0 can lead elsewhere).</summary>
    private static bool SameBits(in LinePoint a, in LinePoint b) =>
        a.Piece == b.Piece && Bits(a.S) == Bits(b.S) && Bits(a.Height) == Bits(b.Height) && Bits(a.Grade) == Bits(b.Grade)
        && Bits(a.Curvature) == Bits(b.Curvature) && Bits(a.TurnRadius) == Bits(b.TurnRadius) && a.Effect == b.Effect && a.Gap == b.Gap
        && Bits(a.X) == Bits(b.X) && Bits(a.Z) == Bits(b.Z) && a.Wall == b.Wall && a.Ride == b.Ride;

    private static long Bits(double v) => BitConverter.DoubleToInt64Bits(v);
}
