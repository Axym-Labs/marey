# 14. From C#

C# has no units of measure, so it has the unit-optional mode: a chart takes any
`IEnumerable<double>` (an array, a `List<double>`, a LINQ query), and each axis a unit as an
optional named argument. A stated unit gives the axis what a witness gives it in F#, its title,
prefix and the check when two layers meet, at the moment the figure is drawn. The
witnesses and their algebra are under `Units`, the combinators are extension methods on `Figure`,
and the themes, coordinate systems and prefixes are `Themes`, `Coords` and `Prefixes`, all in the
`Marey.CSharp` namespace. The renderers are `SvgRenderer`, `TikzRenderer`, `PngRenderer` and
`PdfRenderer`.

The blocks on this page are not run by the F# session. `tests/Marey.CSharp.Tests/Guide.cs` holds
each of them, runs them, and fails if this page and that file disagree.

§1's dropped ball:

```csharp
using Marey;
using Marey.CSharp;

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
```

§4's Bode plot, with its phase on the right:

```csharp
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
```

§4's dates and scales. `Time.OfDates` turns `DateTime`s into instants, seconds since 1970, and
`WithXTime` reads them on a calendar. The zones are `TimeZones`, since `TimeZone` alone would be
`System.TimeZone` too in a file that uses `System`:

```csharp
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
```

§16's pendulum, with `Marey.Uncertainty`. An input takes its unit last, as a chart's axis does:

```csharp
var length = Uncertainty.Resolution("Length", 0.800, 1e-3, Units.Metre);
var tenSwings = Uncertainty.OfReadings("Ten periods", new[] { 17.951, 17.901, 17.971, 17.921, 17.911 }, Units.Second);
var stopwatch = Uncertainty.Certificate("Stopwatch calibration", 0.0, 0.02, 2.0, Units.Second);

var period = (tenSwings + stopwatch) / 10.0;
var g = 4.0 * Math.PI * Math.PI * length / (period * period);

Console.WriteLine(g.Report());                 // 9.823(18) m·s⁻²
Console.WriteLine(g.Budget().Text());
Console.WriteLine(g.Expanded(0.95).Report());  // (9.823 ± 0.041) m·s⁻² (k = 2.23, 95 %, ν = 10)
```

§3's grouped bars, every group edged and its values written by its bars, the 77 K group hatched:

```csharp
string[] material = { "Si", "Si", "Ge", "Ge", "GaAs", "GaAs" };
string[] temperature = { "300 K", "77 K", "300 K", "77 K", "300 K", "77 K" };
double[] gap = { 1.12, 1.17, 0.66, 0.74, 1.42, 1.51 };

var gaps = Category.BarsBy(material, temperature, gap, yUnit: Units.Electronvolt)
    .OnLayers(g => g.WithEdge(Palette.black, 0.8).AddBarLabels(TickFormat.NewFormatFixed(2)))
    .OnLayer("77 K", g => g.WithHatch(Hatch.Of(HatchPattern.Diagonal)))
    .WithTitle("Band gaps");

gaps.Save(SvgRenderer.Render, "gaps.svg", 720, 400);
```

§17's diagrams: a canvas in metres, a ground, a block, a force pushing it with its label kept
above it, and a brace under the block:

```csharp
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
```

The shapes and marks are `Chart.Circle`, `Chart.Rect`, `Chart.Arrow`, `Chart.Brace`,
`Chart.Dimension` and the rest, each put on with `Add`. `NextTo`, `AlignTo`, `Arrange` and
`WithPlace(Place.NewAt(x, y))` place the last layer, `WithHead(…)` and `WithoutHead()` set its
arrowhead, and `WithMarkSize` a mark's size across. The storyboard is F#'s.

The colour axis takes the x axis's spellings, `WithColorLog()`, `WithColorTicksAt(…)`,
`WithColorCentre(0.0, Units.Kelvin)`, `WithColorbarBelow()`, and `ShareColor()` gives a composed
figure one colour scale.

The arithmetic is `Uncertain`'s own operators, and `Uncertain.Sqrt` and the rest its own static
methods. A sum of metres and seconds throws, where F# would not compile it. `Uncertainty` also
holds the fits, the Monte Carlo check and the charts, and `UncertainConstants` the measured
physical constants, named as in `PhysicalConstants`.

A unit known only as text is `Units.Parse("V/m")`, or `Units.Div(Units.Volt, Units.Metre)`. The
physical constants are `PhysicalConstants`, each a `Quantity` that carries its unit through
arithmetic: `PhysicalConstants.Planck * PhysicalConstants.SpeedOfLight / new Quantity(500e-9,
Units.Metre)` is a photon's energy, with the joule's dimension, and `.Value` is the `double`.
`Category` puts categories on the x axis, and `Category.Events` and `Category.Spans` rows on y;
`Figures.Facet` draws small multiples, and `Grids` samples a field from a delegate for §7's marks,
or reads one from an array, `Grids.OfPixels`. `TriMesh.Delaunay(xs, ys)` joins scattered probes into
triangles for `Field.Tribands` and its siblings, `Chart.Mesh` draws cells between stated edges, and
`Chart.Hist2d(x, y)` counts points into rectangles.
