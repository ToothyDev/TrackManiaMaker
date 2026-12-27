namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// The car's path in the air (decision 191): gravity pulls it down and air drag slows it against
/// its velocity, in proportion to its speed (dv/dt = −g·ẑ − drag·v). Everything is measured along
/// the path's horizontal distance <c>s</c> from the takeoff (m); heights are relative to it. With
/// <see cref="Drag"/> 0 it is the plain parabola.
/// </summary>
/// <param name="Vh">Horizontal speed at takeoff, m/s (positive).</param>
/// <param name="Vz">Vertical speed at takeoff, m/s (up = positive).</param>
/// <param name="Gravity">m/s².</param>
/// <param name="Drag">1/s: deceleration per m/s of speed.</param>
public readonly record struct AirPath(double Vh, double Vz, double Gravity, double Drag)
{
    /// <summary>Takeoff at <paramref name="speed"/> (m/s) along <paramref name="grade"/> (rise per metre).</summary>
    public static AirPath Of(double speed, double grade, PhysicsTable physics) =>
        Of(speed, grade, physics.Gravity, physics.AirDrag?.Value ?? 0);

    /// <summary>Takeoff at <paramref name="speed"/> (m/s) along <paramref name="grade"/> (rise per metre).</summary>
    public static AirPath Of(double speed, double grade, double gravity, double drag)
    {
        var vh = speed / Math.Sqrt(1 + grade * grade);
        return new AirPath(vh, vh * grade, gravity, drag);
    }

    /// <summary>Seconds to fly <paramref name="s"/> metres on; infinite at or past the farthest the car glides (<see cref="Vh"/> / <see cref="Drag"/>).</summary>
    public double Time(double s)
    {
        if (Drag <= 0)
            return s / Vh;
        var left = 1 - Drag * s / Vh;
        return left <= 0 ? double.PositiveInfinity : -PortableMath.Log(left) / Drag;
    }

    /// <summary>Height above the takeoff <paramref name="s"/> metres on (−∞ where it never gets).</summary>
    public double Height(double s)
    {
        var t = Time(s);
        if (double.IsPositiveInfinity(t))
            return double.NegativeInfinity;
        // (1 − e^(−drag·t)) / drag = s / Vh
        return Drag <= 0 ? Vz * t - Gravity * t * t / 2 : (Vz + Gravity / Drag) * s / Vh - Gravity / Drag * t;
    }

    /// <summary>Horizontal speed <paramref name="s"/> metres on.</summary>
    public double HorizontalSpeed(double s) => Math.Max(0, Vh - Drag * s);

    /// <summary>Vertical speed <paramref name="s"/> metres on (up = positive).</summary>
    public double VerticalSpeed(double s)
    {
        if (Drag <= 0)
            return Vz - Gravity * Time(s);
        // (past the farthest it glides it only falls, at the speed the drag holds it at)
        var vt = Gravity / Drag;
        var left = 1 - Drag * s / Vh;
        return left <= 0 ? -vt : (Vz + vt) * left - vt;
    }

    /// <summary>Speed <paramref name="s"/> metres on.</summary>
    public double Speed(double s)
    {
        var (vh, vz) = (HorizontalSpeed(s), VerticalSpeed(s));
        return Math.Sqrt(vh * vh + vz * vz);
    }

    /// <summary>
    /// How far on the path falls at <paramref name="angle"/> (radians below level): it only gets steeper with the distance. Negative: it falls steeper from the
    /// takeoff on; infinite: it never does (only straight down is steeper).
    /// </summary>
    public double Steepens(double angle)
    {
        if (angle >= Math.PI / 2)
            return double.PositiveInfinity;
        var fall = PortableMath.Sin(angle) / PortableMath.Cos(angle);
        // vertical speed = −fall · horizontal speed, both as they are s metres on
        if (Drag <= 0)
            return (Vz + fall * Vh) / Gravity * Vh;
        var vt = Gravity / Drag;
        var beyond = Vz + vt + fall * Vh;
        return beyond <= 0 ? double.NegativeInfinity : (1 - vt / beyond) * Vh / Drag;
    }

    /// <summary>The same takeoff at <paramref name="share"/> of the speed.</summary>
    public AirPath Scaled(double share) => this with { Vh = Vh * share, Vz = Vz * share };

    /// <summary>
    /// How far on the path comes down through <paramref name="rise"/> (m above the takeoff) after its
    /// top: the top itself when it never gets that high, infinite when it never gets that low.
    /// </summary>
    public double Down(double rise)
    {
        // The top: where the vertical speed is 0 (none when it takes off downwards).
        double top = 0;
        if (Vz > 0)
            top = Drag <= 0 ? Vh * Vz / Gravity : Vh / Drag * (1 - Gravity / Drag / (Vz + Gravity / Drag));
        if (Height(top) < rise)
            return top;
        // Past the top the path only falls: bisect between the top and a point below the rise.
        var far = Math.Max(top, 1);
        while (Height(far) >= rise)
        {
            if (far > 1e7)
                return double.PositiveInfinity;
            far *= 2;
        }
        var near = top;
        for (var k = 0; k < 60 && far - near > 1e-9 * far; k++)
        {
            var mid = (near + far) / 2;
            if (Height(mid) >= rise)
                near = mid;
            else
                far = mid;
        }
        return (near + far) / 2;
    }
}
