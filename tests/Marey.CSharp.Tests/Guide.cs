// The C# page of the guide, docs/guide/14-csharp.md, run. Each `csharp` block of the page is a
// method here, line for line, and `ThePageShowsThisCode` fails when the page and this file
// disagree, so the C# a reader copies is the C# that compiles and draws.

using System.Text.RegularExpressions;
using Marey;
using Marey.CSharp;
using Xunit;

namespace Marey.CSharp.Tests;

public class Guide
{
    static readonly object CurrentDirectory = new();

    /// Run a block in a directory of its own, since it writes its files where it stands.
    static void InTemp(Action block)
    {
        lock (CurrentDirectory)
        {
            var before = Directory.GetCurrentDirectory();
            var dir = Directory.CreateTempSubdirectory("marey-guide-cs-");

            try
            {
                Directory.SetCurrentDirectory(dir.FullName);
                block();
            }
            finally
            {
                Directory.SetCurrentDirectory(before);
                dir.Delete(true);
            }
        }
    }

    [Fact]
    public void TheDroppedBall() =>
        InTemp(() =>
        {
            double[] tGate = { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 };
            double[] xGate = { 0.051, 0.193, 0.447, 0.779, 1.232, 1.759 };
            double[] xErr = tGate.Select(_ => 0.02).ToArray();
            double[] tModel = Enumerable.Range(0, 61).Select(i => i * 0.01).ToArray();
            double[] xModel = tModel.Select(t => 0.5 * 9.81 * t * t).ToArray();

            var fall = Chart.Line(tModel, xModel, xUnit: Units.Second, yUnit: Units.Metre)
                .WithName("½ g t²")
                .Add(Chart.Errorbar(tGate, xGate, xErr, xUnit: Units.Second, yUnit: Units.Metre))
                .WithName("light gate")
                .WithTitle("A dropped ball")
                .WithLegend(LegendPlacement.LegendBest);

            fall.Save(SvgRenderer.Render, "fall.svg", 720, 450);
            fall.Save(PdfRenderer.Render, "fall.pdf", 720, 450);

            var svg = File.ReadAllText("fall.svg");
            Assert.Contains("t [ms]", svg);
            Assert.Contains("x [m]", svg);
            Assert.Contains("light gate", svg);
            Assert.True(new FileInfo("fall.pdf").Length > 0);
        });

    [Fact]
    public void TheBodePlot() =>
        InTemp(() =>
        {
            double cutoff = 1000.0, zeta = 0.15;
            double[] f = Enumerable.Range(0, 241).Select(i => 10.0 * Math.Pow(10.0, i / 60.0)).ToArray();
            double[] gain = f.Select(v => 1.0 / Math.Sqrt(Math.Pow(1 - v * v / (cutoff * cutoff), 2) + Math.Pow(2 * zeta * v / cutoff, 2))).ToArray();
            double[] phase = f.Select(v => -Math.Atan2(2 * zeta * v / cutoff, 1 - v * v / (cutoff * cutoff))).ToArray();

            var phaseSide = Chart.Line(f, phase, xUnit: Units.Hertz, yUnit: Units.Radian)
                .WithName("phase")
                .WithXLog()
                .WithYTicksNamed(new[] { 0.0, -Math.PI / 2, -Math.PI }, new[] { "0", "−π/2", "−π" }, Units.Radian);

            var bode = Chart.Line(f, gain, xUnit: Units.Hertz, yUnit: Units.One)
                .WithName("gain")
                .Add(Chart.VLine(cutoff, Units.Hertz))
                .WithXLog()
                .WithYLog()
                .WithRightAxis(phaseSide)
                .WithXLabel("f")
                .WithYLabel("|H|")
                .WithRightYLabel("φ")
                .WithLegend(LegendPlacement.LegendBottomLeft)
                .WithTitle("A second-order low-pass filter, ζ = 0.15");

            bode.Save(SvgRenderer.Render, "bode.svg", 720, 450);

            var svg = File.ReadAllText("bode.svg");
            Assert.Contains("f [Hz]", svg);
            Assert.Contains("−π/2", svg);
            Assert.Contains("10⁴", svg);
        });

    [Fact]
    public void DatesAndScales() =>
        InTemp(() =>
        {
            var stamps = Enumerable.Range(0, 7 * 24).Select(i => new DateTime(2026, 6, 8, 0, 0, 0).AddHours(i)).ToArray();
            double[] roomTemperature = stamps.Select((_, i) => 295.0 + 1.5 * Math.Sin(i * 2.0 * Math.PI / 24.0)).ToArray();

            var week = Chart.Line(Time.OfDates(stamps), roomTemperature, yUnit: Units.Kelvin)
                .WithXTime(TimeZones.Named("Europe/Berlin"))
                .WithTitle("A week of the lab's temperature");

            double[] threshold = Enumerable.Range(0, 81).Select(i => -4.0 + 0.1 * i).ToArray();
            double[] efficiency = threshold.Select(v => 1.0 / (1.0 + Math.Exp(-1.8 * v))).ToArray();
            double[] current = threshold.Select(v => 30.0 * Math.Pow(v, 5)).ToArray();

            var scales = Chart.Line(threshold, efficiency, xUnit: Units.Volt, yUnit: Units.One)
                .WithYLogit()
                .Beside(Chart.Line(threshold, current, xUnit: Units.Volt, yUnit: Units.Ampere).WithYAsinh(1.0));

            week.Save(SvgRenderer.Render, "week.svg", 720, 450);
            scales.Save(SvgRenderer.Render, "scales.svg", 720, 450);

            var svg = File.ReadAllText("week.svg");
            Assert.Contains("Jun 2026 [Europe/Berlin]", svg);
            Assert.Contains(">11<", svg);
            var both = File.ReadAllText("scales.svg");
            Assert.Contains(">0.999<", both);
            Assert.Contains("10⁴", both);
        });

    [Fact]
    public void ThePendulum()
    {
        var length = Uncertainty.Resolution("Length", 0.800, 1e-3, Units.Metre);
        var tenSwings = Uncertainty.OfReadings("Ten periods", new[] { 17.951, 17.901, 17.971, 17.921, 17.911 }, Units.Second);
        var stopwatch = Uncertainty.Certificate("Stopwatch calibration", 0.0, 0.02, 2.0, Units.Second);

        var period = (tenSwings + stopwatch) / 10.0;
        var g = 4.0 * Math.PI * Math.PI * length / (period * period);

        Console.WriteLine(g.Report());                 // 9.823(18) m·s⁻²
        Console.WriteLine(g.Budget().Text());
        Console.WriteLine(g.Expanded(0.95).Report());  // (9.823 ± 0.041) m·s⁻² (k = 2.23, 95 %, ν = 10)

        Assert.Equal("9.823(18) m·s⁻²", g.Report());
        Assert.Equal("(9.823 ± 0.041) m·s⁻² (k = 2.23, 95 %, ν = 10)", g.Expanded(0.95).Report());
        Assert.StartsWith("Input", g.Budget().Text());
    }

    [Fact]
    public void TheBandGaps() =>
        InTemp(() =>
        {
            string[] material = { "Si", "Si", "Ge", "Ge", "GaAs", "GaAs" };
            string[] temperature = { "300 K", "77 K", "300 K", "77 K", "300 K", "77 K" };
            double[] gap = { 1.12, 1.17, 0.66, 0.74, 1.42, 1.51 };

            var gaps = Category.BarsBy(material, temperature, gap, yUnit: Units.Electronvolt)
                .OnLayers(g => g.WithEdge(Palette.black, 0.8).AddBarLabels(TickFormat.NewFormatFixed(2)))
                .OnLayer("77 K", g => g.WithHatch(Hatch.Of(HatchPattern.Diagonal)))
                .WithTitle("Band gaps");

            gaps.Save(SvgRenderer.Render, "gaps.svg", 720, 400);

            var svg = File.ReadAllText("gaps.svg");
            Assert.Contains("E [eV]", svg);
            Assert.Contains(">1.12<", svg);
            Assert.Contains(">1.51<", svg);
            Assert.Contains("clip-path", svg);
        });

    [Fact]
    public void TheSketch() =>
        InTemp(() =>
        {
            var m = Units.Metre;
            var sketch = Chart.Canvas(-2.0, 2.0, -1.125, 1.125, xUnit: m, yUnit: m)
                .Add(Chart.Ground(-1.8, -0.6, 1.8, -0.6, xUnit: m, yUnit: m))
                .Add(Chart.Rect(-0.4, -0.6, 0.4, 0.2, xUnit: m, yUnit: m))
                .WithName("block")
                .Add(Chart.Vector(0.4, -0.2, 0.9, 0.0, xUnit: m, yUnit: m))
                .WithName("push")
                .Add(Chart.Text(new[] { 0.0 }, new[] { 0.0 }, new[] { "F" }, xUnit: m, yUnit: m))
                .NextTo("push", Side.Above, 4.0)
                .AddBraceUnder("block", "0.8 m");

            sketch.Save(SvgRenderer.Render, "sketch.svg", 640, 360);

            var svg = File.ReadAllText("sketch.svg");
            Assert.Contains(">F<", svg);
            Assert.Contains(">0.8 m<", svg);
            Assert.Contains("clip-path", svg);
        });

    /// Every line of every `csharp` block on the page, other than its `using`s, is a line of this
    /// file, in order.
    [Fact]
    public void ThePageShowsThisCode()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Marey.slnx")))
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("no Marey.slnx above the test binary");

        var page = File.ReadAllText(Path.Combine(root, "docs", "guide", "14-csharp.md")).Replace("\r\n", "\n");
        var here = File.ReadAllLines(Path.Combine(root, "tests", "Marey.CSharp.Tests", "Guide.cs")).Select(l => l.Trim()).ToArray();
        var blocks = Regex.Matches(page, @"^```csharp\n(.*?)^```$", RegexOptions.Multiline | RegexOptions.Singleline);

        Assert.Equal(6, blocks.Count);

        var at = 0;

        foreach (var line in blocks.SelectMany(b => b.Groups[1].Value.Split('\n')).Select(l => l.Trim()))
        {
            if (line == "" || line.StartsWith("using ")) continue;

            var found = Array.IndexOf(here, line, at);
            Assert.True(found >= 0, $"the guide's C# has a line this file does not run, or not in this order:\n  {line}");
            at = found + 1;
        }
    }
}
