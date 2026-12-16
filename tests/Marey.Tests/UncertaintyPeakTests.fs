/// Peaks found and fitted on a spectrum (`Fit.peaks`, `peaksAt`, `peaksWith`): from rough
/// positions, by the search, and both, with ranges left out. Seeded synthetic spectra whose truth
/// is known: every peak that is there is found and lands within three of its stated uncertainties
/// of the truth, and every guess where there is none says so.
module Marey.Tests.UncertaintyPeakTests

open System
open Xunit
open Marey

let private within (k: float) (truth: float) (estimate: Uncertain<'u>) =
    let u = float estimate.Uncertainty
    Assert.True(abs (float estimate.Value - truth) <= k * u, sprintf "%.6g ± %.3g is not within %g u of %.6g" (float estimate.Value) u k truth)

let private gauss (random: Random) =
    sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * Math.PI * random.NextDouble())

/// Counts drawn about `expected` with Poisson's spread (normal, rounded, as for counts of tens or
/// more).
let private counted (seed: int) (expected: float[]) =
    let random = Random seed
    expected |> Array.map (fun e -> max 0.0 (Math.Round(e + sqrt e * gauss random)))

let private fwhm = 2.0 * sqrt (2.0 * log 2.0)

/// A Gaussian of height `a`, centre `c` and FWHM `w`.
let private peak (a: float) (c: float) (w: float) (x: float) = a * exp (-0.5 * ((x - c) / (w / fwhm)) ** 2.0)

let private area (a: float) (w: float) = a * w / fwhm * sqrt (2.0 * Math.PI)

let private channels = Array.init 400 float
let private axis (x: float[]) = Uncertain.exactly (U.one.Of x)
let private poisson (n: float[]) = Uncertain.counts "Counts" U.one n

/// Five lines of FWHM 5 on a falling background with a step: a lone strong line at 60, a doublet
/// 7 channels (1.4 FWHM) apart at 150 and 157, a weak line at 240, a strong line at 300 with a
/// shoulder 9 channels above it, and an edge at 345 where the background drops by 80.
let private truth (x: float) =
    200.0 * exp (-x / 250.0)
    + 30.0
    + peak 1500.0 60.0 5.0 x
    + peak 800.0 150.0 5.0 x
    + peak 400.0 157.0 5.0 x
    + peak 60.0 240.0 5.0 x
    + peak 2000.0 300.0 5.0 x
    + peak 300.0 309.0 5.0 x
    + (if x < 345.0 then 80.0 else 0.0)

let private lines = [ 1500.0, 60.0; 800.0, 150.0; 400.0, 157.0; 60.0, 240.0; 2000.0, 300.0; 300.0, 309.0 ]

let private spectrum = counted 7 (Array.map truth channels)

let private ok (r: Result<PeakFit<'ux, 'uy>, PeakFailure>) =
    match r with
    | Ok p -> p
    | Error e -> failwithf "expected a peak, got: %O" e

let private failure (r: Result<PeakFit<'ux, 'uy>, PeakFailure>) =
    match r with
    | Ok p -> failwithf "expected no peak, got one at %g" (float p.Centre.Value)
    | Error e -> e

let private checkLine (a: float, c: float) (p: PeakFit<1, 1>) =
    within 3.0 c p.Centre
    within 3.0 (area a 5.0) p.Area

// ---- Ranges ---------------------------------------------------------------------------------

[<Fact>]
let ``a range holds its ends, and an open one runs to infinity`` () =
    let r = Range.between 14.0 16.5
    Assert.True(r.Contains 14.0 && r.Contains 16.5 && r.Contains 15.0)
    Assert.False(r.Contains 13.999 || r.Contains 16.501)
    Assert.True(Range.below 2.0 |> Range.contains -1e300)
    Assert.False(Range.below 2.0 |> Range.contains 2.001)
    Assert.True(Range.above 30.0 |> Range.contains 1e300)
    Assert.Equal(Double.NegativeInfinity, float (Range.below 2.0).Low)
    Assert.Equal("14 to 16.5", string r)
    Assert.Equal("below 2", string (Range.below 2.0))
    Assert.Equal("above 30", string (Range.above 30.0))

[<Fact>]
let ``a range in a unit of measure`` () =
    let r = Range.between 500.0<s> 520.0<s>
    Assert.True(r.Contains 510.0<s>)
    Assert.Equal(520.0<s>, r.High)

[<Fact>]
let ``a range that runs backwards or has no number at an end is refused`` () =
    Assert.Throws<ArgumentException>(fun () -> Range.between 3.0 2.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Range.between nan 2.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Range.below nan |> ignore) |> ignore

// ---- From rough positions -------------------------------------------------------------------

[<Fact>]
let ``guesses a channel or two off are fitted, one result each, in the guesses' order`` () =
    let results = Fit.peaksAt (axis channels) (poisson spectrum) 5.0 [ 309.0; 61.0; 149.0; 158.0; 240.0; 300.0 ]
    Assert.Equal(6, results.Length)
    let fits = results |> List.map ok
    Assert.Equal<float list>([ 309.0; 61.0; 149.0; 158.0; 240.0; 300.0 ], fits |> List.map (fun p -> float p.Guess))
    let byGuess = dict (List.zip [ 309.0; 61.0; 149.0; 158.0; 240.0; 300.0 ] fits)

    for (a, c), g in List.zip lines [ 61.0; 149.0; 158.0; 240.0; 300.0; 309.0 ] do
        checkLine (a, c) byGuess.[g]
        within 3.0 5.0 byGuess.[g].Fwhm
        Assert.Equal(PeakSource.Guessed, byGuess.[g].Source)

[<Fact>]
let ``a doublet is fitted as one group, and its two peaks share the fit`` () =
    let results = Fit.peaksAt (axis channels) (poisson spectrum) 5.0 [ 150.0; 157.0 ] |> List.map ok
    let a, b = results.[0], results.[1]
    Assert.Same(a.Curve, b.Curve)
    Assert.Equal(3 * 2 + 2, a.Curve.Parameters.Length)

    // The ratio of the areas carries the correlation between them, which a ratio of two fits in
    // separate windows would leave out.
    let ratio = a.Area / b.Area
    let independent = Uncertain.standard "a" U.one (float a.Area.Value) (float a.Area.Uncertainty) / Uncertain.standard "b" U.one (float b.Area.Value) (float b.Area.Uncertainty)
    within 3.0 2.0 ratio
    Assert.True(abs (float ratio.Uncertainty - float independent.Uncertainty) > 0.02 * float independent.Uncertainty)

[<Fact>]
let ``a guess where nothing stands says so, by its guess`` () =
    let results = Fit.peaksAt (axis channels) (poisson spectrum) 5.0 [ 61.0; 200.0 ]
    checkLine (1500.0, 60.0) (ok results.[0])

    match failure results.[1] with
    | PeakFailure.NoPeak(g, z) ->
        Assert.Equal(200.0, g)
        Assert.True(z < 3.0)
    | e -> failwithf "expected NoPeak, got %A" e

    Assert.StartsWith("near 200: no peak above the background", (failure results.[1]).Message)

[<Fact>]
let ``a guess beside a stronger neighbour that was not given says so`` () =
    let x = Array.init 200 float
    let n = counted 11 (x |> Array.map (fun x -> peak 3000.0 100.0 5.0 x + peak 400.0 112.0 5.0 x + 50.0))

    let alone = failure (Fit.peaksAt (axis x) (poisson n) 5.0 [ 112.0 ]).[0]

    match alone with
    | PeakFailure.Lost(112.0, z) -> Assert.True(z > 3.0)
    | e -> failwithf "expected Lost, got %A" e

    Assert.EndsWith("is there a stronger neighbour that was not given?", alone.Message)

    // Given both, each is fitted.
    let both = Fit.peaksAt (axis x) (poisson n) 5.0 [ 100.0; 112.0 ] |> List.map ok
    within 3.0 100.0 both.[0].Centre
    within 3.0 112.0 both.[1].Centre
    Assert.Same(both.[0].Curve, both.[1].Curve)

[<Fact>]
let ``a level background has no slope`` () =
    let x = Array.init 120 float
    let n = counted 3 (x |> Array.map (fun x -> peak 500.0 60.0 6.0 x + 40.0))
    let p = (Fit.peaksWith { PeakOptions.Default with Search = false; Guesses = [ 59.0 ]; Background = PeakBackground.Constant } (axis x) (poisson n) 6.0).[0] |> ok
    Assert.True(p.Slope.IsNone)
    Assert.Equal(4, p.Curve.Parameters.Length)
    within 3.0 40.0 p.Level
    within 3.0 60.0 p.Centre

[<Fact>]
let ``counts with no uncertainty take it from the scatter`` () =
    let results = Fit.peaksAt (axis channels) (Uncertain.exactly (U.one.Of spectrum)) 5.0 [ 60.0; 240.0 ] |> List.map ok
    Assert.True(results.[0].Curve.FromScatter)
    checkLine (1500.0, 60.0) results.[0]
    checkLine (60.0, 240.0) results.[1]

[<Fact>]
let ``net counts with negative bins and a stated uncertainty`` () =
    let x = Array.init 100 float
    let random = Random 5
    let net = x |> Array.map (fun x -> peak 80.0 50.0 6.0 x + 10.0 * gauss random)
    let y = net |> Array.mapi (fun i v -> Uncertain.standard (sprintf "bin %d" i) U.one v 10.0)
    Assert.True(Array.exists (fun v -> v < 0.0) net)
    let p = (Fit.peaksAt (axis x) y 6.0 [ 51.0 ]).[0] |> ok
    within 3.0 50.0 p.Centre
    within 3.0 (area 80.0 6.0) p.Area

// ---- The search -----------------------------------------------------------------------------

[<Fact>]
let ``the search finds every line: a doublet, a weak line, a shoulder`` () =
    let found =
        Fit.peaksWith { PeakOptions.Default with Exclude = [ Range.between 335.0 355.0 ] } (axis channels) (poisson spectrum) 5.0
        |> List.map ok

    Assert.Equal(lines.Length, found.Length)
    let centres = found |> List.map (fun p -> float p.Centre.Value)
    Assert.Equal<float list>(List.sort centres, centres)

    for line, p in List.zip lines found do
        checkLine line p
        Assert.Equal(PeakSource.Found, p.Source)

    // The shoulder is fitted with its strong neighbour.
    Assert.Same(found.[4].Curve, found.[5].Curve)

[<Fact>]
let ``without the exclusion the edge is taken for a line`` () =
    let found = Fit.peaks (axis channels) (poisson spectrum) 5.0 |> List.map ok
    Assert.Equal(lines.Length + 1, found.Length)
    Assert.InRange(float found.[found.Length - 1].Centre.Value, 335.0, 350.0)

[<Fact>]
let ``the search finds no line in pure background`` () =
    for seed in 1..10 do
        let n = counted (100 + seed) (Array.init 400 (fun i -> 150.0 - 0.2 * float i))
        let found = Fit.peaks (axis channels) (poisson n) 5.0
        Assert.True(List.isEmpty found, sprintf "seed %d: %A" seed (found |> List.map (Result.map (fun p -> p.Centre.Value))))

[<Fact>]
let ``a guess beside a found line takes its place, and a guess with no line is still reported`` () =
    let results = Fit.peaksWith { PeakOptions.Default with Guesses = [ 61.5; 200.0 ] } (axis channels) (poisson spectrum) 5.0
    let atSixty = results |> List.choose (function Ok p when abs (float p.Centre.Value - 60.0) < 3.0 -> Some p | _ -> None)
    Assert.Equal(1, atSixty.Length)
    Assert.Equal(PeakSource.Guessed, atSixty.[0].Source)
    Assert.Equal(61.5, float atSixty.[0].Guess)
    let failures = results |> List.choose (function Error e -> Some e | _ -> None)
    Assert.Equal<float list>([ 200.0 ], failures |> List.map (fun e -> e.Guess))

// ---- Exclusions -----------------------------------------------------------------------------

[<Fact>]
let ``an excluded range is as if its points were not there`` () =
    let out = Range.between 160.0 170.0
    let keep = channels |> Array.map (fun x -> not (out.Contains x))
    let pick (a: 'a[]) = Array.zip a keep |> Array.filter snd |> Array.map fst
    let options = { PeakOptions.Default with Search = false; Guesses = [ 150.0; 157.0 ] }
    let excluded = Fit.peaksWith { options with Exclude = [ out ] } (axis channels) (poisson spectrum) 5.0 |> List.map ok
    let removed = Fit.peaksWith options (axis (pick channels)) (pick (poisson spectrum)) 5.0 |> List.map ok

    for a, b in List.zip excluded removed do
        Assert.Equal(float b.Centre.Value, float a.Centre.Value)
        Assert.Equal(float b.Area.Uncertainty, float a.Area.Uncertainty)
        Assert.Equal(b.Curve.Points, a.Curve.Points)

[<Fact>]
let ``the search finds nothing inside an excluded range`` () =
    let found =
        Fit.peaksWith { PeakOptions.Default with Exclude = [ Range.between 140.0 165.0 ] } (axis channels) (poisson spectrum) 5.0
        |> List.map ok

    Assert.DoesNotContain(found, fun p -> float p.Centre.Value >= 140.0 && float p.Centre.Value <= 165.0)
    Assert.Contains(found, fun p -> abs (float p.Centre.Value - 60.0) < 1.0)
    Assert.Contains(found, fun p -> abs (float p.Centre.Value - 240.0) < 2.0)

[<Fact>]
let ``a guess inside an excluded range is refused, naming the range`` () =
    let results = Fit.peaksWith { PeakOptions.Default with Search = false; Guesses = [ 60.0; 350.0 ]; Exclude = [ Range.above 335.0 ] } (axis channels) (poisson spectrum) 5.0
    checkLine (1500.0, 60.0) (ok results.[0])

    match failure results.[1] with
    | PeakFailure.Excluded(g, lo, hi) ->
        Assert.Equal(350.0, g)
        Assert.Equal(335.0, lo)
        Assert.True(Double.IsPositiveInfinity hi)
    | e -> failwithf "expected Excluded, got %A" e

    Assert.Equal("near 350: inside the excluded range above 335", (failure results.[1]).Message)

[<Fact>]
let ``a window with too few points left says so`` () =
    let results = Fit.peaksWith { PeakOptions.Default with Search = false; Guesses = [ 60.0 ]; Exclude = [ Range.below 57.0; Range.above 63.0 ] } (axis channels) (poisson spectrum) 5.0

    match failure results.[0] with
    | PeakFailure.TooFewPoints(60.0, 5, 5) -> ()
    | e -> failwithf "expected TooFewPoints, got %A" e

// ---- Units and bad input --------------------------------------------------------------------

[<Fact>]
let ``peaks in physical units`` () =
    let t = channels |> Array.map (fun c -> c * 1.0<s>)
    let v = spectrum |> Array.map (fun n -> n * 1.0<V>)
    let y = v |> Array.mapi (fun i v -> Uncertain.standard (sprintf "bin %d" i) U.volt v (sqrt (max (float v) 1.0) * 1.0<V>))
    let p = (Fit.peaksWith { PeakOptions.Default with Search = false; Guesses = [ 61.0<s> ]; Exclude = [ Range.above 335.0<s> ] } (Uncertain.exactly (U.second.Of t)) y 5.0<s>).[0] |> ok
    within 3.0 60.0 p.Centre
    let a: Uncertain<V * s> = p.Area
    within 3.0 (area 1500.0 5.0) a

[<Fact>]
let ``bad input is refused`` () =
    let x, y = axis channels, poisson spectrum
    Assert.Throws<ArgumentException>(fun () -> Fit.peaksWith { PeakOptions.Default with Search = false } x y 5.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.peaks x y 0.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.peaks x y -1.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.peaksAt x y 5.0 [ nan ] |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.peaksWith { PeakOptions.Default with Window = 0.0 } x y 5.0 |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.peaks x (Array.truncate 10 y) 5.0 |> ignore) |> ignore

[<Fact>]
let ``a fitted peak is drawn as its group's curve`` () =
    let p = (Fit.peaksAt (axis channels) (poisson spectrum) 5.0 [ 150.0 ]).[0] |> ok
    let figure = Chart.fitBand p
    Assert.NotEmpty(figure.Panels.[0].Layers)

[<Fact>]
let ``heldPeaks keeps the fits and drops the guesses that failed`` () =
    let c = Array.init 100 float
    let n = c |> Array.map (fun c -> System.Math.Round(400.0 * exp (-0.5 * ((c - 50.0) / 2.0) ** 2.0) + 20.0))
    let x = Uncertain.exactly (U.one.Of c)
    let y = Uncertain.counts "Counts" U.one n
    let results = Fit.peaksAt x y 5.0 [ 50.0; 90.0 ]
    Assert.Equal(2, results.Length)
    Assert.True(Result.isError results.[1])
    let held: PeakFit<1, 1> list = Fit.heldPeaks results
    Assert.Equal(1, held.Length)
    Assert.InRange(float held.Head.Centre.Value, 49.8, 50.2)
