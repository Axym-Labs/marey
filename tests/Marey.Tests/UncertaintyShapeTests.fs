/// The fitted shapes that guess their own start values: Gaussian peaks, alone and on a line, and
/// exponentials, alone and onto a constant, on seeded synthetic spectra and decays whose truth is
/// known. Each must converge from its guess and land within three of its stated uncertainties of
/// the truth.
module Marey.Tests.UncertaintyShapeTests

open System
open Xunit
open Marey

let private within (k: float) (truth: float) (estimate: Uncertain<'u>) =
    let u = float estimate.Uncertainty
    Assert.True(abs (float estimate.Value - truth) <= k * u, sprintf "%.6g ± %.3g is not within %g u of %.6g" (float estimate.Value) u k truth)

/// Counts drawn about `expected` with Poisson's spread (normal, rounded, as for counts of tens or
/// more), each with the uncertainty √max(N, 1) of what was counted.
let private spectrum (seed: int) (expected: float[]) =
    let random = Random seed
    let gauss () = sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * Math.PI * random.NextDouble())

    expected
    |> Array.mapi (fun i e ->
        let n = max 0.0 (Math.Round(e + sqrt e * gauss ()))
        Uncertain.standard (sprintf "channel %d" i) U.one n (sqrt (max n 1.0)))

let private peak (a: float) (c: float) (s: float) (x: float) = a * exp (-0.5 * ((x - c) / s) ** 2.0)

let private channels (lo: int) (hi: int) = Array.init (hi - lo + 1) (fun i -> float (lo + i))
let private axis (x: float[]) = Uncertain.exactly (U.one.Of x)

[<Fact>]
let ``a strong peak on a sloping background`` () =
    let x = channels 480 545
    let y = spectrum 1 (x |> Array.map (fun x -> peak 2000.0 512.4 4.2 x + 150.0 - 0.3 * (x - 512.0)))
    let fit = Fit.gaussianOnLine (axis x) y

    within 3.0 2000.0 fit.Amplitude
    within 3.0 512.4 fit.Centre
    within 3.0 4.2 fit.Sigma
    within 3.0 (2000.0 * 4.2 * sqrt (2.0 * Math.PI)) fit.Area
    within 3.0 (2.0 * sqrt (2.0 * log 2.0) * 4.2) fit.Fwhm
    within 3.0 -0.3 fit.Slope.Value
    Assert.Equal(66 - 5, fit.Curve.Dof)
    Assert.InRange(fit.Curve.ReducedChiSquared, 0.6, 1.5)

[<Fact>]
let ``a weak peak on a flat background`` () =
    let x = channels 100 160
    let y = spectrum 2 (x |> Array.map (fun x -> peak 40.0 131.0 3.0 x + 100.0))
    let fit = Fit.gaussianOnLine (axis x) y

    within 3.0 40.0 fit.Amplitude
    within 3.0 131.0 fit.Centre
    within 3.0 3.0 fit.Sigma
    within 3.0 100.0 fit.Level.Value

[<Fact>]
let ``a dip is a peak of negative amplitude`` () =
    let x = channels 0 80
    let y = spectrum 3 (x |> Array.map (fun x -> 900.0 - peak 300.0 37.5 5.0 x))
    let fit = Fit.gaussianOnLine (axis x) y

    within 3.0 -300.0 fit.Amplitude
    within 3.0 37.5 fit.Centre
    Assert.True(float fit.Sigma.Value > 0.0)

[<Fact>]
let ``two neighbouring peaks, each fitted in its own window`` () =
    let all = channels 170 260
    let expected = all |> Array.map (fun x -> peak 800.0 200.0 4.0 x + peak 500.0 230.0 4.5 x + 60.0)
    let y = spectrum 4 expected
    let window lo hi = Array.init (hi - lo + 1) (fun i -> i + lo - 170)
    let first = window 180 214
    let second = window 216 252
    let a = Fit.gaussianOnLine (axis (first |> Array.map (fun i -> all.[i]))) (first |> Array.map (fun i -> y.[i]))
    let b = Fit.gaussianOnLine (axis (second |> Array.map (fun i -> all.[i]))) (second |> Array.map (fun i -> y.[i]))

    within 3.0 200.0 a.Centre
    within 3.0 230.0 b.Centre
    within 3.0 4.0 a.Sigma
    within 3.0 4.5 b.Sigma

[<Fact>]
let ``a peak near the window's edge`` () =
    let x = channels 200 260
    let y = spectrum 5 (x |> Array.map (fun x -> peak 600.0 211.0 3.5 x + 80.0))
    let fit = Fit.gaussianOnLine (axis x) y

    within 3.0 211.0 fit.Centre
    within 3.0 600.0 fit.Amplitude

[<Fact>]
let ``a window with no peak finds no more than its largest fluctuation`` () =
    // Pure background. The fit settles on the window's largest fluctuation, which over sixty
    // channels is often past 3 σ (the look-elsewhere effect), or fails saying why. It never makes
    // a peak that stands out beyond what noise can do.
    for seed in 6..15 do
        let x = channels 0 60
        let y = spectrum seed (Array.create x.Length 200.0)

        try
            let fit = Fit.gaussianOnLine (axis x) y
            within 5.0 0.0 fit.Amplitude
        with :? FitFailedException -> ()

[<Fact>]
let ``a peak in a physical unit, with its area in the product of the units`` () =
    // A voltage pulse against time, the points' uncertainty from their scatter.
    let t = Array.init 41 (fun i -> 0.05 * float i)
    let noise = Array.init 41 (fun i -> 0.004 * sin (13.0 * float i))
    let v = Array.init 41 (fun i -> peak 2.5 1.02 0.18 t.[i] + noise.[i])
    let fit = Fit.gaussian (Uncertain.exactly (U.second.Of(t |> Array.map (fun t -> t * 1.0<s>)))) (Uncertain.exactly (U.volt.Of(v |> Array.map (fun v -> v * 1.0<V>))))
    let centre: Uncertain<s> = fit.Centre
    let area: Uncertain<V * s> = fit.Area

    Assert.True(fit.Curve.FromScatter)
    Assert.True(abs (float centre.Value - 1.02) < 0.002)
    Assert.True(abs (float area.Value - 2.5 * 0.18 * sqrt (2.0 * Math.PI)) < 0.01)
    Assert.Equal(None, fit.Level |> Option.map (fun l -> float l.Value))
    // V·s is a weber.
    Assert.EndsWith("Wb", Uncertain.report area)

[<Fact>]
let ``the area carries the correlation of amplitude and width`` () =
    let x = channels 480 545
    let y = spectrum 1 (x |> Array.map (fun x -> peak 2000.0 512.4 4.2 x + 150.0))
    let fit = Fit.gaussianOnLine (axis x) y
    let a, s = float fit.Amplitude.Value, float fit.Sigma.Value
    let k = sqrt (2.0 * Math.PI)
    let ua, us = float fit.Amplitude.Uncertainty, float fit.Sigma.Uncertainty
    let r = Uncertain.correlation fit.Amplitude fit.Sigma
    let byMatrix = k * sqrt ((s * ua) ** 2.0 + (a * us) ** 2.0 + 2.0 * a * s * r * ua * us)

    Assert.True(r < -0.3, sprintf "amplitude and width should anticorrelate, r = %g" r)
    Assert.True(abs (byMatrix - float fit.Area.Uncertainty) <= 1e-9 * byMatrix)

[<Fact>]
let ``a decay, its time constant and half-life`` () =
    let t = Array.init 31 (fun i -> 0.5 * float i)
    let y = spectrum 16 (t |> Array.map (fun t -> 1000.0 * exp (-t / 2.5)))
    let fit = Fit.exponential (Uncertain.exactly (U.second.Of(t |> Array.map (fun t -> t * 1.0<s>)))) y
    let tau: Uncertain<s> = fit.Tau

    within 3.0 2.5 tau
    within 3.0 1000.0 fit.Amplitude
    within 3.0 (2.5 * log 2.0) fit.HalfLife
    Assert.Equal(0.0<s>, fit.Reference)

[<Fact>]
let ``a growth is a negative time constant`` () =
    let t = Array.init 21 (fun i -> 10.0 + 0.2 * float i)
    let y = spectrum 17 (t |> Array.map (fun t -> 50.0 * exp ((t - 10.0) / 1.5)))
    let fit = Fit.exponential (axis t) y

    within 3.0 -1.5 fit.Tau
    within 3.0 50.0 fit.Amplitude
    Assert.Equal(10.0, float fit.Reference)

[<Fact>]
let ``a decay onto a constant background`` () =
    let t = Array.init 60 (fun i -> 0.2 * float i)
    let y = spectrum 18 (t |> Array.map (fun t -> 800.0 * exp (-t / 1.2) + 50.0))
    let fit = Fit.exponentialOnConstant (axis t) y

    within 3.0 1.2 fit.Tau
    within 3.0 800.0 fit.Amplitude
    within 3.0 50.0 fit.Constant.Value
    Assert.InRange(fit.Curve.ReducedChiSquared, 0.5, 1.6)

[<Fact>]
let ``a shape's failure names its parameters`` () =
    // Three points cannot hold five parameters.
    let e = Assert.Throws<ArgumentException>(fun () -> Fit.gaussianOnLine (axis [| 1.0; 2.0; 3.0 |]) (spectrum 1 [| 5.0; 9.0; 5.0 |]) |> ignore)
    Assert.Contains("a Gaussian on a line has 5 parameters", e.Message)

    // A line with nothing on it: a peak of no height has no centre and no width.
    let x = channels 0 30
    let flat = x |> Array.map (fun x -> Uncertain.standard "" U.one (100.0 + 0.5 * x) 1.0)
    let e = Assert.Throws<FitFailedException>(fun () -> Fit.gaussianOnLine (axis x) flat |> ignore)

    match e.Failure with
    | FitFailure.Singular _ -> Assert.Contains("cannot be told apart", e.Message)
    | other -> failwithf "%A" other

// ======================================================================================
// Uncertain.counts
// ======================================================================================

[<Fact>]
let ``counts carry Poisson's uncertainty, one for an empty bin`` () =
    let n = Uncertain.counts "Counts" U.one [ 0.0; 1.0; 4.0; 100.0; 2500.0 ]
    Assert.Equal<float[]>([| 1.0; 1.0; 2.0; 10.0; 50.0 |], n |> Array.map (fun c -> float c.Uncertainty))
    Assert.Equal<string[]>([| "Counts, bin 1"; "Counts, bin 2"; "Counts, bin 3"; "Counts, bin 4"; "Counts, bin 5" |], n |> Array.map (fun c -> (fst (Uncertain.contributions c).[0]).Label))

    let input = fst (Uncertain.contributions n.[3]).[0]
    Assert.Equal(InputKind.TypeA, input.Kind)
    Assert.Equal(Double.PositiveInfinity, input.Dof)

    let e = Assert.Throws<ArgumentException>(fun () -> Uncertain.counts "Counts" U.one [ 3.0; -1.0 ] |> ignore)
    Assert.Contains("\"Counts\", bin 2, is -1", e.Message)
    Assert.Throws<ArgumentException>(fun () -> Uncertain.counts "Counts" U.one [ nan ] |> ignore) |> ignore

[<Fact>]
let ``a counted peak's budget shows the bins it rests on`` () =
    let x = channels 480 545
    let random = Random 19
    let gauss () = sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * Math.PI * random.NextDouble())

    let counted =
        x |> Array.map (fun x -> max 0.0 (Math.Round(peak 2000.0 512.4 4.2 x + 150.0 + sqrt (peak 2000.0 512.4 4.2 x + 150.0) * gauss ())))

    let fit = Fit.gaussianOnLine (axis x) (Uncertain.counts "Counts" U.one counted)
    let budget = Uncertain.budget fit.Area
    let labels = budget.Rows |> Array.map (fun row -> row.Input.Label)

    Assert.Equal(66, labels.Length)
    Assert.All(labels, fun l -> Assert.StartsWith("Counts, bin ", l))
    // The bins at the peak weigh most in its area.
    let top = budget.Rows |> Array.maxBy (fun row -> row.Share)
    Assert.InRange(int (top.Input.Label.Substring 12), 28, 40)
    within 3.0 (2000.0 * 4.2 * sqrt (2.0 * Math.PI)) fit.Area
