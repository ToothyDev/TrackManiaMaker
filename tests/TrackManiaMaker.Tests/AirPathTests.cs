using TrackManiaMaker.Core.Physics;
using static TrackManiaMaker.Tests.PhysicsTestData;

namespace TrackManiaMaker.Tests;

/// <summary>The car's path in the air: gravity and air drag (decision 191).</summary>
public class AirPathTests
{
    [Fact]
    public void StadiumTable_HasMeasuredDragAndGravity()
    {
        Assert.Equal(0.03, Table.AirDrag!.Value);
        Assert.Equal(25, Table.Gravity.Value);
    }

    [Fact]
    public void WithoutDrag_ItIsTheParabola()
    {
        var path = new AirPath(100, 10, 24, 0);

        Assert.Equal(10 * 2 - 24 * 4 / 2.0, path.Height(200), 9);
        Assert.Equal(10 - 24 * 2, path.VerticalSpeed(200), 9);
        Assert.Equal(2 * 100 * 10 / 24.0, path.Down(0), 6);
    }

    [Fact]
    public void Drag_SlowsTheCarInProportionToItsSpeed()
    {
        var path = new AirPath(100, 0, 25, 0.03);

        // After 2 s: horizontal speed 100 e^(−0.06), distance (100 / 0.03)(1 − e^(−0.06)).
        var s = 100 / 0.03 * (1 - Math.Exp(-0.06));
        Assert.Equal(2, path.Time(s), 9);
        Assert.Equal(100 * Math.Exp(-0.06), path.HorizontalSpeed(s), 9);
        // Falling from rest against drag: v = (g / c)(e^(−ct) − 1), z = −(g / c) t + (g / c²)(1 − e^(−ct)).
        Assert.Equal(25 / 0.03 * (Math.Exp(-0.06) - 1), path.VerticalSpeed(s), 9);
        Assert.Equal(-25 / 0.03 * 2 + 25 / 0.03 / 0.03 * (1 - Math.Exp(-0.06)), path.Height(s), 9);
        // It never glides past Vh / drag.
        Assert.Equal(double.NegativeInfinity, path.Height(100 / 0.03 + 1));
    }

    [Fact]
    public void Down_IsWhereThePathComesBackThroughAHeight()
    {
        var path = AirPath.Of(140, 0.226, 25, 0.03);

        var s = path.Down(-10);
        Assert.Equal(-10, path.Height(s), 6);
        Assert.True(path.VerticalSpeed(s) < 0);
        // Never that high: the top.
        var top = path.Down(1000);
        Assert.Equal(0, path.VerticalSpeed(top), 6);
    }

    /// <summary>The user's replay of jump-test (session 32): off the low road ramp at 514 km/h the car flew 276 m.</summary>
    [Fact]
    public void JumpTestReplay_TheLowRampFlight()
    {
        // A landing 10.9 m above the lip makes the old model (gravity 24, no drag) fly the 308 m it did.
        var old = AirPath.Of(514 / 3.6, 0.226, 24, 0);
        Assert.Equal(308, old.Down(10.91), 0);

        Assert.InRange(AirPath.Of(514 / 3.6, 0.226, Table).Down(10.91), 272, 282);
    }

    [Fact]
    public void JumpSpeed_WithDrag_NeedsMore_AndReachesExactly()
    {
        var plain = SpeedSimulation.JumpSpeed(0, 0.1, 150, -5, 25);
        var dragged = SpeedSimulation.JumpSpeed(0, 0.1, 150, -5, 25, 0.03);

        Assert.True(dragged > plain);
        Assert.Equal(-5, AirPath.Of(dragged, 0.1, 25, 0.03).Height(150), 6);
        Assert.Equal(double.PositiveInfinity, SpeedSimulation.JumpSpeed(10, 0, 100, 10, 25, 0.03));
    }

    /// <summary>From where on the car comes down steeper than a landing's slope: the search leaves out landings nearer than the ones it can roll onto (decision 239).</summary>
    [Theory]
    [InlineData(0.03, 0.2)]
    [InlineData(0.03, -0.1)]
    [InlineData(0, 0.2)]
    [InlineData(0, 0)]
    public void Steepens_IsWhereThePathReachesAnAngle(double drag, double angle)
    {
        var path = new AirPath(100, 15, 25, drag);

        var s = path.Steepens(angle);

        double Falls(double at) => Math.Atan2(-path.VerticalSpeed(at), path.HorizontalSpeed(at));
        Assert.True(s > 0);
        Assert.Equal(angle, Falls(s), 6);
        Assert.True(Falls(s - 1) < angle && Falls(s + 1) > angle);
    }

    [Fact]
    public void Steepens_FromTheTakeoffOn_OrNever()
    {
        // Leaves level: steeper than 0.2 up from the start on.
        Assert.True(new AirPath(100, 0, 25, 0.03).Steepens(-0.2) < 0);
        Assert.Equal(double.PositiveInfinity, new AirPath(100, 0, 25, 0.03).Steepens(Math.PI / 2));
    }

    /// <summary>The speeds between which only the path tells whether it passes above a point (decision 239) hold the speed at which it does, closely.</summary>
    [Fact]
    public void ClearSpeed_HoldsTheSpeedThatClearsAPoint()
    {
        foreach (var drag in new[] { 0, 0.03 })
            foreach (var below in new[] { 0.01, 0.5, 5, 60 })
                foreach (var d in new[] { 4.0, 30, 150, 400 })
                {
                    var (falls, flies) = SpeedSimulation.ClearSpeed(below, d, 25, drag);
                    bool Clears(double vh) => new AirPath(vh, 0, 25, drag).Height(d) > -below;

                    Assert.False(Clears(falls));
                    if (double.IsPositiveInfinity(flies))
                        continue;
                    Assert.True(Clears(flies));
                    Assert.True(drag * d / falls > 0.5 || flies < falls * 1.05, $"{falls:0.0} to {flies:0.0} m/s for {below} m below after {d} m");
                }
    }
}
