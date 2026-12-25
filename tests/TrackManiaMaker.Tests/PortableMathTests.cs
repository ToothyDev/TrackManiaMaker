using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TrackManiaMaker.Core;

namespace TrackManiaMaker.Tests;

/// <summary>Decision 217: the same bits on every system, so a seed gives the same track everywhere.</summary>
public partial class PortableMathTests
{
    /// <summary>As exact as the system's own functions, to about the last digit.</summary>
    [Fact]
    public void Functions_MatchTheSystems()
    {
        for (var i = -20_000; i <= 20_000; i++)
        {
            var x = i * 0.00123;
            Close(Math.Sin(x), PortableMath.Sin(x), 2.3e-16);
            Close(Math.Cos(x), PortableMath.Cos(x), 2.3e-16);
            Close(Math.Atan(x), PortableMath.Atan(x), 4.5e-16);
            Close(Math.Atan2(x, 3 - x), PortableMath.Atan2(x, 3 - x), 9e-16);
            if (i > 0)
                Close(Math.Log(x), PortableMath.Log(x), 9e-16);
        }
        foreach (var (y, x) in new[] { (0.0, 1.0), (0.0, -1.0), (1.0, 0.0), (-1.0, 0.0), (-0.0, -1.0), (0.0, 0.0), (1e-300, -1e300) })
            Assert.Equal(Math.Atan2(y, x), PortableMath.Atan2(y, x));
        Assert.Equal(0, PortableMath.Log(1));
        Assert.Equal(double.NegativeInfinity, PortableMath.Log(0));
        for (var q = -8; q <= 8; q++)
        {
            Close(Math.Sin(q * Math.PI / 2), PortableMath.Sin(q * Math.PI / 2), 1e-30);
            Close(Math.Cos(q * Math.PI / 2), PortableMath.Cos(q * Math.PI / 2), 1e-30);
        }

        static void Close(double expected, double actual, double most) =>
            Assert.True(Math.Abs(expected - actual) <= most, $"{actual:R} instead of {expected:R}");
    }

    /// <summary>These exact bits, on every system the tests run on.</summary>
    [Fact]
    public void Functions_GiveTheSameBitsEverywhere()
    {
        var hash = 17L;
        for (var i = 1; i <= 20_000; i++)
        {
            var x = i * 0.00123;
            foreach (var v in new[] { PortableMath.Sin(x), PortableMath.Cos(x), PortableMath.Atan(x), PortableMath.Atan2(x, 3 - x), PortableMath.Log(x) })
                hash = unchecked(hash * 31 + BitConverter.DoubleToInt64Bits(v));
        }
        Assert.Equal(-6522241560340531381L, hash);
    }

    /// <summary>The core must not go back to the system's functions.</summary>
    [Fact]
    public void Core_UsesNoSystemMathsFunctions()
    {
        var core = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src", "TrackManiaMaker.Core");
        var found = Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(core, f).StartsWith("obj", StringComparison.Ordinal))
            .Where(f => SystemMaths().IsMatch(File.ReadAllText(f))).Select(Path.GetFileName);
        Assert.Empty(found);
    }

    private static string Here([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"\bMath\.(Sin|Cos|SinCos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Exp|Log|Log2|Log10|Pow|Cbrt)\(")]
    private static partial Regex SystemMaths();
}
