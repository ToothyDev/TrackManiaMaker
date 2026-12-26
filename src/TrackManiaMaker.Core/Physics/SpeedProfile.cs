using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Speeds (km/h), time (s), length (m) and air time of one piece in a simulated run.</summary>
public sealed record PieceSpeed(
    int PieceIndex,
    double EntryKmh,
    double ExitKmh,
    double MinKmh,
    double MaxKmh,
    double LimitKmh,
    double Seconds,
    double Metres,
    double AirborneMetres);

/// <summary>
/// The car leaves the road at <see cref="TakeoffPiece"/> at <see cref="SpeedKmh"/>, flies
/// <see cref="Metres"/> (horizontally), up to <see cref="Height"/> above the road, and lands in
/// <see cref="LandingPiece"/> (null = not before the finish line) at <see cref="LandingKmh"/>.
/// <see cref="CurveHit"/>: the first curve or diagonal it flies over or lands closer to than the landing
/// clearance, or a stunt (where a ride starts) it lands too close to: the car needs <see cref="CurveRoom"/> metres of road to
/// settle, as it touches down <see cref="Slip"/> degrees turned against its path and <see cref="Impact"/> m/s into the road
/// (decision 183; <see cref="StuntHit"/>: the hit is a stunt's ride, not a curve); with <see cref="CurveGap"/> = metres from the landing to that curve (negative =
/// flown over). <see cref="GateMissed"/>: the first checkpoint or finish it flies over higher
/// than the gate, at <see cref="GateHeight"/> above the road. <see cref="SpeedHit"/>: the piece
/// the car reaches worst too fast (task 8.14) at <see cref="SpeedHitKmh"/>: flown over (it can't
/// steer in the air) or landed on faster than its limit, or too soon after landing to brake
/// down to its limit in time; <see cref="SpeedHitLimitKmh"/> = that limit, or in the last case
/// the fastest the car could have landed at and still braked in time.
/// Jumps over gaps (task 9.5): <see cref="Jump"/> = it takes off at a gap (the piece's exit leads
/// into the air); <see cref="Gap"/> = it crosses a gap (a jump, or a crest flight carried over one).
/// <see cref="ShortPiece"/>: the piece after a gap that the car doesn't reach with margin — at
/// <see cref="JumpSpeed"/> of its takeoff speed it would fall short of that piece's road (or it does
/// even at full speed); <see cref="NeededKmh"/> = the takeoff speed that would do (infinite = none).
/// <see cref="LandingAngle"/>: how steeply (degrees) the car meets the road it lands on (0 = it doesn't land);
/// <see cref="IntoRoad"/>: the part of its speed (m/s) straight into that road, <see cref="Uphill"/> = that road climbs (decision 230).
/// <see cref="Blocked"/>: the first grid cell on the flight the car would fly into that another piece
/// fills, and <see cref="BlockedPiece"/> that piece (−1 = unknown); or
/// a cell an area's border wall can stand in (<see cref="BlockedByWall"/>, <see cref="BlockedPiece"/> = the area).
/// <see cref="RingMissed"/>: the first ring (task 9.17) the car doesn't fly through the opening of, at its
/// speed or at the <c>jumpSpeed</c> share of it; <see cref="RingOffset"/> = how far (m) it passes above
/// the opening's top (positive) or below its bottom (negative), the worse of the two speeds (−∞ = it falls down before the ring).
/// </summary>
public sealed record Flight(
    int TakeoffPiece,
    double SpeedKmh,
    double Metres,
    double Height,
    int? LandingPiece,
    double LandingKmh,
    int? CurveHit = null,
    double CurveGap = 0,
    double CurveRoom = 0,
    double Slip = 0,
    double Impact = 0,
    bool StuntHit = false,
    int? GateMissed = null,
    double GateHeight = 0,
    int? SpeedHit = null,
    double SpeedHitKmh = 0,
    double SpeedHitLimitKmh = 0,
    bool Jump = false,
    bool Gap = false,
    int? ShortPiece = null,
    double NeededKmh = 0,
    double LandingAngle = 0,
    GridCell? Blocked = null,
    int BlockedPiece = -1,
    bool BlockedByWall = false,
    int? RingMissed = null,
    double RingOffset = 0,
    double IntoRoad = 0,
    bool Uphill = false);

/// <summary>
/// A place where the simulated run breaks a physics rule. <see cref="Kind"/>: <c>landing</c>,
/// <c>landing-speed</c>, <c>landing-angle</c>, <c>uphill-landing</c>, <c>gate-overflight</c>, <c>area-takeoff</c>, <c>curve-speed</c>, <c>min-speed</c>, <c>stuck</c>,
/// or for jumps over gaps (task 9.5) <c>jump-short</c>, <c>jump-landing</c>, <c>jump-blocked</c> or
/// (on the ring's piece, task 9.17) <c>jump-ring</c>. <see cref="Boost"/>: how strong the turbos that vary (roulettes) boosted in
/// the run that breaks it (issue #36, decision 220); not typical = the typical run doesn't break it.
/// </summary>
public sealed record PhysicsProblem(string Kind, int PieceIndex, double ActualKmh, double LimitKmh, Flight? Flight = null, BoostCase Boost = BoostCase.Typical);

/// <summary>
/// The simulated run of a track: per piece, flights, rule breaks and the estimated driving time. With turbos that vary
/// (roulettes) it is the typical run; the rule breaks are also those of the weakest and strongest run (decision 220).
/// </summary>
public sealed record SpeedProfile(
    IReadOnlyList<PieceSpeed> Pieces,
    IReadOnlyList<Flight> Flights,
    IReadOnlyList<PhysicsProblem> Problems,
    double Seconds,
    double Metres);
