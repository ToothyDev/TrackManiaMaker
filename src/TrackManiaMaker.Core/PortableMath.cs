namespace TrackManiaMaker.Core;

/// <summary>
/// Sine, cosine, arctangent and logarithm that give the same bits on every system (decision 217). .NET's own come from the
/// operating system's maths library: Windows' and Linux' differ in the last digit now and then, which is enough to send the
/// generator down another way, so a seed gave another track there. These use only + − × ÷ and roundings, which IEEE 754 fixes
/// to the bit. The methods and constants are fdlibm's (Sun Microsystems, freely usable), good to about the last digit.
/// </summary>
public static class PortableMath
{
    /// <summary>The sine of <paramref name="x"/> (radians; meant for up to some thousand turns).</summary>
    public static double Sin(double x)
    {
        var (quarter, r, tail) = Reduce(x);
        return quarter switch { 0 => SinNearZero(r, tail), 1 => CosNearZero(r, tail), 2 => -SinNearZero(r, tail), _ => -CosNearZero(r, tail) };
    }

    /// <summary>The cosine of <paramref name="x"/> (radians; meant for up to some thousand turns).</summary>
    public static double Cos(double x)
    {
        var (quarter, r, tail) = Reduce(x);
        return quarter switch { 0 => CosNearZero(r, tail), 1 => -SinNearZero(r, tail), 2 => -CosNearZero(r, tail), _ => SinNearZero(r, tail) };
    }

    /// <summary>x = quarter × π/2 + r + tail, with |r| ≤ π/4 (quarter modulo 4).</summary>
    private static (int Quarter, double R, double Tail) Reduce(double x)
    {
        // π/2 in three parts, the first two short enough that n times them is exact.
        const double first = 1.57079632673412561417e+00, second = 6.07710050630396597660e-11, rest = 2.02226624879595063154e-21;
        var n = Math.Round(x * (2 / Math.PI));
        if (n == 0)
            return (0, x, 0);
        var t = x - n * first;
        var w = n * second;
        var head = t - w;
        w = n * rest - (t - head - w);
        var r = head - w;
        return ((int)((long)n & 3), r, head - r - w);
    }

    private static double SinNearZero(double x, double tail)
    {
        var z = x * x;
        var v = z * x;
        var r = 8.33333333332248946124e-03 + z * (-1.98412698298579493134e-04 + z * (2.75573137070700676789e-06
            + z * (-2.50507602534068634195e-08 + z * 1.58969099521155010221e-10)));
        return x - (z * (0.5 * tail - v * r) - tail - v * -1.66666666666666324348e-01);
    }

    private static double CosNearZero(double x, double tail)
    {
        var z = x * x;
        var r = z * (4.16666666666666019037e-02 + z * (-1.38888888888741095749e-03 + z * (2.48015872894767294178e-05
            + z * (-2.75573143513906633035e-07 + z * (2.08757232129817482790e-09 + z * -1.13596475577881948265e-11)))));
        var half = 0.5 * z;
        var w = 1 - half;
        return w + (1 - w - half + (z * r - x * tail));
    }

    /// <summary>The angle (radians, −π/2 to π/2) whose tangent is <paramref name="x"/>.</summary>
    public static double Atan(double x)
    {
        if (double.IsNaN(x))
            return x;
        var a = Math.Abs(x);
        double high, low;
        if (a < 0.4375)
            (high, low) = (0, 0);
        else if (a < 0.6875)
            (a, high, low) = ((2 * a - 1) / (2 + a), 4.63647609000806093515e-01, 2.26987774529616870924e-17);
        else if (a < 1.1875)
            (a, high, low) = ((a - 1) / (a + 1), 7.85398163397448278999e-01, 3.06161699786838301793e-17);
        else if (a < 2.4375)
            (a, high, low) = ((a - 1.5) / (1 + 1.5 * a), 9.82793723247329054082e-01, 1.39033110312309984516e-17);
        else
            (a, high, low) = (-1 / a, 1.57079632679489655800e+00, 6.12323399573676603587e-17);
        var z = a * a;
        var w = z * z;
        var odd = z * (3.33333333333329318027e-01 + w * (1.42857142725034663711e-01 + w * (9.09088713343650656196e-02
            + w * (6.66107313738753120669e-02 + w * (4.97687799461593236017e-02 + w * 1.62858201153657823623e-02)))));
        var even = w * (-1.99999999998764832476e-01 + w * (-1.11111104054623557880e-01 + w * (-7.69187620504482999495e-02
            + w * (-5.83357013379057348645e-02 + w * -3.65315727442169155270e-02))));
        return Math.CopySign(high - (a * (odd + even) - low - a), x);
    }

    /// <summary>The angle (radians, −π to π) of the direction (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static double Atan2(double y, double x)
    {
        if (double.IsNaN(x) || double.IsNaN(y))
            return double.NaN;
        double a;
        if (y == 0)
            a = 0;
        else if (x == 0)
            a = Math.PI / 2;
        else
            a = Atan(Math.Abs(y / x));
        // (the second constant is what π's double leaves out)
        return Math.CopySign(double.IsNegative(x) && (x != 0 || y == 0) ? Math.PI - (a - 1.22464679914735317720e-16) : a, y);
    }

    /// <summary>The natural logarithm of <paramref name="x"/>.</summary>
    public static double Log(double x)
    {
        if (double.IsNaN(x) || x < 0)
            return double.NaN;
        if (x == 0)
            return double.NegativeInfinity;
        if (double.IsPositiveInfinity(x))
            return x;
        // x = 2^k × (1 + f), with 1 + f between √½ and √2.
        // (read off the number's bits; the smallest numbers, which have no exponent of their own, scaled up first)
        var k = 0;
        if (x < 2.2250738585072014e-308)
            (x, k) = (x * 18014398509481984.0, -54);
        var bits = BitConverter.DoubleToInt64Bits(x);
        k += (int)(bits >> 52) - 1023;
        var m = BitConverter.Int64BitsToDouble(bits & 0xFFFFFFFFFFFFF | 1023L << 52);
        if (m > 1.4142135623730951)
            (m, k) = (m / 2, k + 1);
        var f = m - 1;
        var s = f / (2 + f);
        var z = s * s;
        var w = z * z;
        var r = w * (3.999999999940941908e-01 + w * (2.222219843214978396e-01 + w * 1.531383769920937332e-01))
            + z * (6.666666666666735130e-01 + w * (2.857142874366239149e-01 + w * (1.818357216161805012e-01 + w * 1.479819860511658591e-01)));
        var half = 0.5 * f * f;
        return k * 6.93147180369123816490e-01 - (half - (s * (half + r) + k * 1.90821492927058770002e-10) - f);
    }
}
