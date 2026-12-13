/// Nonlinear least squares, checked against NIST's Statistical Reference Datasets for nonlinear
/// regression (StRD, https://www.itl.nist.gov/div898/strd/nls/nls_main.shtml): 21 problems of
/// three levels of difficulty, each with two certified start points and the parameters, their
/// standard deviations and the residual sum of squares certified to 11 digits.
module Marey.Tests.UncertaintyCurveTests

open System
open System.IO
open System.Text.RegularExpressions
open Xunit
open Xunit.Abstractions
open Marey

type private Problem =
    { Name: string
      Starts: float[][]
      Certified: float[]
      Deviations: float[]
      ResidualSumOfSquares: float
      X: float[]
      Y: float[] }

let private read (name: string) : Problem =
    let lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "data", "strd", name + ".dat")) |> Array.map (fun l -> l.TrimEnd())
    let parameter = Regex(@"^\s*b(\d+)\s*=\s*(\S+)\s+(\S+)\s+(\S+)\s+(\S+)\s*$")
    let number (s: string) = Double.Parse(s, Globalization.CultureInfo.InvariantCulture)

    let rows =
        lines
        |> Array.choose (fun l ->
            let m = parameter.Match l
            if m.Success then Some(Array.init 4 (fun k -> number m.Groups.[k + 2].Value)) else None)

    let rss =
        lines |> Array.pick (fun l -> if l.StartsWith "Residual Sum of Squares:" then Some(number (l.Substring(24).Trim())) else None)

    let header = lines |> Array.findIndex (fun l -> Regex.IsMatch(l, @"^Data:\s+y\s+x$"))

    let data =
        lines.[header + 1 ..]
        |> Array.filter (fun l -> l.Trim() <> "")
        |> Array.map (fun l -> l.Split([| ' ' |], StringSplitOptions.RemoveEmptyEntries) |> Array.map number)

    { Name = name
      Starts = [| rows |> Array.map (fun r -> r.[0]); rows |> Array.map (fun r -> r.[1]) |]
      Certified = rows |> Array.map (fun r -> r.[2])
      Deviations = rows |> Array.map (fun r -> r.[3])
      ResidualSumOfSquares = rss
      X = data |> Array.map (fun r -> r.[1])
      Y = data |> Array.map (fun r -> r.[0]) }

/// Each problem's model, as its file states it.
let private model (name: string) : float[] -> float -> float =
    let gauss (b: float[]) x =
        b.[0] * exp (-b.[1] * x) + b.[2] * exp (-((x - b.[3]) ** 2.0) / b.[4] ** 2.0) + b.[5] * exp (-((x - b.[6]) ** 2.0) / b.[7] ** 2.0)

    let cubics (b: float[]) x =
        (b.[0] + b.[1] * x + b.[2] * x * x + b.[3] * x * x * x) / (1.0 + b.[4] * x + b.[5] * x * x + b.[6] * x * x * x)

    match name with
    | "Misra1a"
    | "BoxBOD" -> fun b x -> b.[0] * (1.0 - exp (-b.[1] * x))
    | "Chwirut1"
    | "Chwirut2" -> fun b x -> exp (-b.[0] * x) / (b.[1] + b.[2] * x)
    | "DanWood" -> fun b x -> b.[0] * x ** b.[1]
    | "Eckerle4" -> fun b x -> (b.[0] / b.[1]) * exp (-0.5 * ((x - b.[2]) / b.[1]) ** 2.0)
    | "ENSO" ->
        fun b x ->
            let t = 2.0 * Math.PI * x
            b.[0] + b.[1] * cos (t / 12.0) + b.[2] * sin (t / 12.0) + b.[4] * cos (t / b.[3]) + b.[5] * sin (t / b.[3]) + b.[7] * cos (t / b.[6]) + b.[8] * sin (t / b.[6])
    | "Gauss1"
    | "Gauss2"
    | "Gauss3" -> gauss
    | "Hahn1"
    | "Thurber" -> cubics
    | "Kirby2" -> fun b x -> (b.[0] + b.[1] * x + b.[2] * x * x) / (1.0 + b.[3] * x + b.[4] * x * x)
    | "Lanczos3" -> fun b x -> b.[0] * exp (-b.[1] * x) + b.[2] * exp (-b.[3] * x) + b.[4] * exp (-b.[5] * x)
    | "MGH09" -> fun b x -> b.[0] * (x * x + x * b.[1]) / (x * x + x * b.[2] + b.[3])
    | "MGH10" -> fun b x -> b.[0] * exp (b.[1] / (x + b.[2]))
    | "MGH17" -> fun b x -> b.[0] + b.[1] * exp (-x * b.[3]) + b.[2] * exp (-x * b.[4])
    | "Misra1b" -> fun b x -> b.[0] * (1.0 - (1.0 + b.[1] * x / 2.0) ** -2.0)
    | "Rat42" -> fun b x -> b.[0] / (1.0 + exp (b.[1] - b.[2] * x))
    | "Rat43" -> fun b x -> b.[0] / (1.0 + exp (b.[1] - b.[2] * x)) ** (1.0 / b.[3])
    | "Bennett5" -> fun b x -> b.[0] * (b.[1] + x) ** (-1.0 / b.[2])
    | _ -> failwithf "no model for %s" name

/// The number of digits two values agree to, the log relative error StRD results are read in.
let private digits (certified: float) (estimate: float) =
    if estimate = certified then 15.0
    elif certified = 0.0 then -log10 (abs estimate)
    else min 15.0 (-log10 (abs (estimate - certified) / abs certified))

let private lower = [ "Misra1a"; "Chwirut2"; "Chwirut1"; "Lanczos3"; "Gauss1"; "Gauss2"; "DanWood"; "Misra1b" ]
let private average = [ "Kirby2"; "Hahn1"; "MGH17"; "Gauss3"; "ENSO" ]
let private higher = [ "MGH09"; "Thurber"; "BoxBOD"; "Rat42"; "MGH10"; "Eckerle4"; "Rat43"; "Bennett5" ]

/// The fit of one problem from one start, read as the agreement in digits of its worst parameter,
/// its worst standard deviation and its residual sum of squares, or why it stopped.
let private solve (name: string) (start: int) =
    let p = read name
    let f = model name
    let count = p.Certified.Length
    let w = Array.create p.X.Length 1.0

    match LeastSquares.minimise f None (LeastSquares.search count) p.X p.Y w p.Starts.[start] with
    | Error stop -> Error stop
    | Ok m ->
        // Through the same propagation as every fit: no point has an uncertainty, so each takes
        // the scatter's, and a parameter's is √(s² (JᵀJ)⁻¹ⱼⱼ), NIST's standard deviation.
        let none =
            Array.map (fun v -> ({ Value = v; Standard = 0.0; Inputs = [||]; Parts = [||] }: LeastSquares.Coordinate))
        let fitted = Array.map (f m.Parameters) p.X
        let s = LeastSquares.propagate "the curve" (U.one :> IUnit) (U.one :> IUnit) (none p.X) (none p.Y) m.Parameters m.Jacobian (fun _ -> [||]) (fun _ -> 0.0) m.Inverse w true fitted

        let deviation j =
            let struct (_, parts) = s.Parts.[j]
            sqrt (Array.sumBy (fun q -> q * q) parts)

        let rss = Array.fold2 (fun acc y v -> acc + (y - v) ** 2.0) 0.0 p.Y fitted

        Ok(
            Array.init count (fun j -> digits p.Certified.[j] m.Parameters.[j]) |> Array.min,
            Array.init count (fun j -> digits p.Deviations.[j] (deviation j)) |> Array.min,
            digits p.ResidualSumOfSquares rss,
            m.Iterations
        )

/// The runs that stop short, each with the reason it gives. A fit that fails says so and why;
/// it never returns parameters that are wrong. MGH17 and BoxBOD from their first start wander to
/// where a decay rate is so large that its term vanishes at every x and the parameter moves
/// nothing; MGH10 from its first start crawls along its valley for more than the thousand steps.
let private expectedFailures =
    [ ("MGH17", 1), "Singular"
      ("BoxBOD", 1), "Singular"
      ("MGH10", 1), "NoConvergence" ]
    |> Map.ofList

let private problems =
    [ for name in lower @ average @ higher do
          for start in 1..2 do
              yield [| box name; box start |] ]

let ``StRD problems`` : obj[] seq = problems

/// Every run either agrees with NIST to six digits or more in every parameter, every standard
/// deviation and the residual sum of squares, or is one of the known failures and fails as it
/// should. A known failure that starts to converge fails this too, so the list stays true.
[<Theory; MemberData(nameof ``StRD problems``)>]
let ``an StRD problem agrees to six digits or fails as recorded`` (name: string) (start: int) =
    match solve name (start - 1), Map.tryFind (name, start) expectedFailures with
    | Ok(b, sd, rss, _), None ->
        Assert.True(b >= 6.0, sprintf "%s from start %d: parameters agree to %.1f digits" name start b)
        Assert.True(sd >= 6.0, sprintf "%s from start %d: standard deviations agree to %.1f digits" name start sd)
        Assert.True(rss >= 6.0, sprintf "%s from start %d: residual sum of squares agrees to %.1f digits" name start rss)
    | Error stop, Some reason ->
        let case =
            match stop with
            | FitFailure.NoConvergence _ -> "NoConvergence"
            | FitFailure.Singular _ -> "Singular"
            | FitFailure.AtBound _ -> "AtBound"
            | FitFailure.NotFinite _ -> "NotFinite"

        Assert.Equal(reason, case)
    | Ok _, Some reason -> failwithf "%s from start %d now converges; it was recorded as %s" name start reason
    | Error stop, None -> failwithf "%s from start %d stopped: %A" name start stop

type StrdReport(output: ITestOutputHelper) =

    [<Fact>]
    member _.``every StRD problem from both starts, as a table``() =
        for name in lower @ average @ higher do
            for start in 0..1 do
                match solve name start with
                | Ok(b, sd, rss, steps) -> output.WriteLine(sprintf "%-9s start %d  b %5.1f  sd %5.1f  rss %5.1f  %3d steps" name (start + 1) b sd rss steps)
                | Error stop -> output.WriteLine(sprintf "%-9s start %d  %A" name (start + 1) stop)

// ======================================================================================
// How a search stops
// ======================================================================================

let private misra () =
    let p = read "Misra1a"
    p, model "Misra1a", Array.create p.X.Length 1.0

[<Fact>]
let ``a gradient given finds the minimum differencing finds`` () =
    let p, f, w = misra ()
    let gradient (b: float[]) x = [| 1.0 - exp (-b.[1] * x); b.[0] * x * exp (-b.[1] * x) |]

    match LeastSquares.minimise f None (LeastSquares.search 2) p.X p.Y w p.Starts.[0], LeastSquares.minimise f (Some gradient) (LeastSquares.search 2) p.X p.Y w p.Starts.[0] with
    | Ok differenced, Ok given ->
        for j in 0..1 do
            Assert.True(digits given.Parameters.[j] differenced.Parameters.[j] >= 9.0)
            Assert.True(digits given.Inverse.[j].[j] differenced.Inverse.[j].[j] >= 7.0)
            Assert.True(digits p.Certified.[j] given.Parameters.[j] >= 6.0)
    | a, b -> failwithf "%A / %A" a b

[<Fact>]
let ``bounds the minimum lies inside change nothing`` () =
    let p, f, w = misra ()
    let bounded = { LeastSquares.search 2 with Lower = [| 0.0; 0.0 |]; Upper = [| 1000.0; 1.0 |] }

    match LeastSquares.minimise f None (LeastSquares.search 2) p.X p.Y w p.Starts.[0], LeastSquares.minimise f None bounded p.X p.Y w p.Starts.[0] with
    | Ok free, Ok held -> for j in 0..1 do Assert.True(digits free.Parameters.[j] held.Parameters.[j] >= 9.0)
    | a, b -> failwithf "%A / %A" a b

[<Fact>]
let ``a parameter held at a bound is a failure that names it`` () =
    // Misra1a's b1 is 238.9; held below 200 it ends on the bound.
    let p, f, w = misra ()
    let held = { LeastSquares.search 2 with Upper = [| 200.0; Double.PositiveInfinity |] }

    match LeastSquares.minimise f None held p.X p.Y w [| 150.0; 0.0005 |] with
    | Error(FitFailure.AtBound(0, 200.0)) -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``a start outside the bounds is refused`` () =
    let p, f, w = misra ()
    let held = { LeastSquares.search 2 with Upper = [| 200.0; Double.PositiveInfinity |] }
    let e = Assert.Throws<ArgumentException>(fun () -> LeastSquares.minimise f None held p.X p.Y w p.Starts.[1] |> ignore)
    Assert.Contains("parameter 1 starts at 250", e.Message)

[<Fact>]
let ``a model that is not a number at the start names the point`` () =
    // √(b − x) is a number only for x ≤ b.
    let x = [| 1.0; 2.0; 3.0; 4.0 |]
    let y = [| 1.7; 1.4; 1.0; 0.1 |]

    match LeastSquares.minimise (fun b x -> sqrt (b.[0] - x)) None (LeastSquares.search 1) x y (Array.create 4 1.0) [| 3.5 |] with
    | Error(FitFailure.NotFinite(3, _)) -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``a step into where the model is not a number is refused, not fatal`` () =
    let x = [| 1.0; 2.0; 3.0; 4.0 |]
    let y = x |> Array.map (fun x -> sqrt (4.2 - x))

    match LeastSquares.minimise (fun b x -> sqrt (b.[0] - x)) None (LeastSquares.search 1) x y (Array.create 4 1.0) [| 9.0 |] with
    | Ok m -> Assert.True(digits 4.2 m.Parameters.[0] >= 9.0)
    | other -> failwithf "%A" other

[<Fact>]
let ``parameters the points cannot tell apart are a failure`` () =
    // y = a · b · x: only the product is determined.
    let x = [| 1.0; 2.0; 3.0; 4.0 |]
    let y = [| 2.1; 3.9; 6.2; 7.9 |]

    match LeastSquares.minimise (fun b x -> b.[0] * b.[1] * x) None (LeastSquares.search 2) x y (Array.create 4 1.0) [| 1.0; 1.5 |] with
    | Error(FitFailure.Singular _) -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``a search that needs more steps than allowed says how far it got`` () =
    let p, f, w = misra ()

    match LeastSquares.minimise f None { LeastSquares.search 2 with MaxIterations = 3 } p.X p.Y w p.Starts.[0] with
    | Error(FitFailure.NoConvergence(3, b, chi2)) -> Assert.True(b.Length = 2 && chi2 > p.ResidualSumOfSquares)
    | other -> failwithf "%A" other

[<Fact>]
let ``points that fit exactly converge at once`` () =
    let x = [| 0.0; 1.0; 2.0; 3.0; 4.0 |]
    let y = x |> Array.map (fun x -> 3.0 * exp (-0.5 * x))

    match LeastSquares.minimise (fun b x -> b.[0] * exp (-b.[1] * x)) None (LeastSquares.search 2) x y (Array.create 5 1.0) [| 1.0; 1.0 |] with
    | Ok m ->
        Assert.True(digits 3.0 m.Parameters.[0] >= 9.0)
        Assert.True(digits 0.5 m.Parameters.[1] >= 9.0)
    | other -> failwithf "%A" other

// ======================================================================================
// Fit.curve: the propagation
// ======================================================================================

let private near (tolerance: float) (expected: float) (actual: float) =
    Assert.True(abs (expected - actual) <= tolerance, sprintf "expected %.12g within %g, got %.12g" expected tolerance actual)

/// Two uncertain values agree within `tolerance` of the larger uncertainty, in value and in the
/// contribution of every input, matched by label (a scatter's inputs are made afresh per fit).
let private agree (tolerance: float) (a: Uncertain<'u>) (b: Uncertain<'v>) =
    let scale = max (float a.Uncertainty) (float b.Uncertainty)
    let ca = Uncertain.contributions a |> Array.map (fun (i, p) -> i.Label, float p)
    let cb = Uncertain.contributions b |> Array.map (fun (i, p) -> i.Label, float p)
    near (tolerance * scale) (float a.Value) (float b.Value)
    Assert.Equal(ca.Length, cb.Length)

    for (la, pa), (lb, pb) in Array.zip ca cb do
        Assert.Equal(la, lb)
        near (tolerance * scale) pa pb

let private parabola = [ (fun _ -> 1.0); (fun (t: float<s>) -> float t); (fun (t: float<s>) -> float t ** 2.0) ]
let private parabolaModel (p: float[]) (t: float<s>) = (p.[0] + p.[1] * float t + p.[2] * float t ** 2.0) * 1.0<m>
let private parabolaGradient = Some(fun (_: float[]) (t: float) -> [| 1.0; t; t * t |])

/// Points on both axes, on one axis, and on neither, each fitted as a parabola.
let private cases () =
    let zero = Uncertain.standard "zero" U.metre 0.0<m> 0.03<m>
    let t = [| 0.0; 0.5; 1.0; 1.5; 2.0; 2.5; 3.0; 3.5 |]
    let h = [| 1.18; 2.95; 3.52; 3.21; 2.02; 0.11; -2.49; -6.01 |]
    let tExact = Uncertain.exactly (U.second.Of(t |> Array.map (fun v -> v * 1.0<s>)))
    let tUncertain = Array.init t.Length (fun i -> Uncertain.standard (sprintf "t%d" i) U.second (t.[i] * 1.0<s>) ((0.01 + 0.005 * float i) * 1.0<s>))
    let hUncertain = Array.init t.Length (fun i -> Uncertain.standard (sprintf "h%d" i) U.metre (h.[i] * 1.0<m>) ((0.05 + 0.01 * float i) * 1.0<m>) + zero)
    let hExact = Uncertain.exactly (U.metre.Of(h |> Array.map (fun v -> v * 1.0<m>)))

    [ "uncertain y", tExact, hUncertain
      "uncertain x and y", tUncertain, hUncertain
      "from the scatter", tExact, hExact ]

[<Fact>]
let ``a model linear in its parameters is the linear fit, input by input`` () =
    for name, t, h in cases () do
        let linear = Fit.linear parabola t h

        let curve =
            match Fit.curveWith { CurveOptions.Default with Gradient = parabolaGradient } parabolaModel [| 1.0; 1.0; 1.0 |] t h with
            | Ok fit -> fit
            | Error e -> failwithf "%s: %A" name e

        Assert.Equal(linear.Dof, curve.Dof)
        Assert.Equal(linear.FromScatter, curve.FromScatter)

        for j in 0..2 do
            agree 1e-12 linear.Coefficients.[j] curve.Parameters.[j]

        agree 1e-12 (linear.At 1.7<s>) (curve.At 1.7<s>)

        if not linear.FromScatter then
            near (1e-12 * linear.ChiSquared) linear.ChiSquared curve.ChiSquared

[<Fact>]
let ``differenced, the gradient gives the same fit to differencing's precision`` () =
    for _, t, h in cases () do
        let linear = Fit.linear parabola t h
        let curve = Fit.curve parabolaModel [| 1.0; 1.0; 1.0 |] t h

        for j in 0..2 do
            agree 1e-6 linear.Coefficients.[j] curve.Parameters.[j]

[<Fact>]
let ``the curve at x has the uncertainty of the parameters' covariance`` () =
    // A decay onto a level, both axes uncertain.
    let times = Array.init 10 (fun i -> 0.4 * float i)
    let wiggle = [| 0.02; -0.03; 0.01; 0.04; -0.02; 0.0; -0.01; 0.03; -0.02; 0.01 |]
    let t = Array.init 10 (fun i -> Uncertain.standard (sprintf "t%d" i) U.second (times.[i] * 1.0<s>) 0.02<s>)
    let h = Array.init 10 (fun i -> Uncertain.standard (sprintf "h%d" i) U.metre ((4.0 * exp (-0.8 * times.[i]) + 1.0 + wiggle.[i]) * 1.0<m>) 0.03<m>)
    let fit = Fit.curve (fun p (t: float<s>) -> p.[0] * exp (-p.[1] * float t) * 1.0<m> + p.[2] * 1.0<m>) [| 3.0; 0.5; 0.5 |] t h
    Assert.Equal(20, (Uncertain.contributions fit.Parameters.[1]).Length)

    for x in [ 0.0<s>; 1.3<s>; 4.0<s> ] do
        let g = fit.Gradient (fit.Parameters |> Array.map (fun p -> float p.Value)) x

        let variance =
            [ for j in 0..2 do
                  for k in 0..2 do
                      yield g.[j] * g.[k] * float (Uncertain.covariance fit.Parameters.[j] fit.Parameters.[k]) ]
            |> List.sum

        near (1e-12 * variance) variance (float (fit.At x).Uncertainty ** 2.0)

[<Fact>]
let ``a parameter takes the unit it is stated in`` () =
    let _, t, h = cases () |> List.item 0
    let fit = Fit.curve (fun p (t: float<s>) -> p.[0] * exp (-float t / p.[1]) * 1.0<m>) [| 3.0; 2.0 |] t h
    let tau: Uncertain<s> = fit.Parameter(1, U.second)
    Assert.Equal(float fit.Parameters.[1].Value, float tau.Value)
    Assert.Equal(float fit.Parameters.[1].Uncertainty, float tau.Uncertainty)
    Assert.Equal("s", Uncertain.report tau |> fun r -> r.Substring(r.LastIndexOf ' ' + 1))
    Chart.fitBand fit |> ignore

[<Fact>]
let ``a Gaussian peak's uncertainties and correlations are those of the spectra it could have been`` () =
    // A peak on a sloping background, sixty channels of counts with u = √N of the true counts.
    // Two thousand spectra drawn about it and each fitted: the parameters' spread and their
    // correlations are what one fit states, within what two thousand draws can tell.
    let truth = [| 400.0; 30.3; 3.1; 20.0; 0.4 |]
    let peak (p: float[]) (x: float) = p.[0] * exp (-0.5 * ((x - p.[1]) / p.[2]) ** 2.0) + p.[3] + p.[4] * (x - 30.0)
    let channels = Array.init 60 float
    let expected = channels |> Array.map (peak truth)
    let random = Random 20261203
    let gauss () = sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * Math.PI * random.NextDouble())
    let x = Uncertain.exactly (U.one.Of channels)

    let draw () =
        Array.init 60 (fun i -> Uncertain.standard "" U.one (expected.[i] + sqrt expected.[i] * gauss ()) (sqrt expected.[i]))

    let fit () = Fit.curve (fun p x -> peak p (float x)) [| 350.0; 29.0; 4.0; 15.0; 0.0 |] x (draw ())
    let stated = fit ()
    let fits = Array.init 2000 (fun _ -> fit ())
    let column j = fits |> Array.map (fun f -> float f.Parameters.[j].Value)
    let mean (v: float[]) = Array.average v
    let sd (v: float[]) = let m = mean v in sqrt (Array.sumBy (fun x -> (x - m) ** 2.0) v / float (v.Length - 1))

    let r (a: float[]) (b: float[]) =
        let ma, mb = mean a, mean b
        Array.fold2 (fun acc x y -> acc + (x - ma) * (y - mb)) 0.0 a b / (float (a.Length - 1) * sd a * sd b)

    // The standard deviation of 2000 draws is known to 1.6 %, a correlation to about 0.02.
    for j in 0..4 do
        let u = float stated.Parameters.[j].Uncertainty
        near (0.06 * u) u (sd (column j))
        near (0.15 * u) truth.[j] (mean (column j))

    for j, k in [ 0, 2; 1, 4; 0, 3; 2, 3 ] do
        near 0.06 (Uncertain.correlation stated.Parameters.[j] stated.Parameters.[k]) (r (column j) (column k))

    near 0.1 1.0 (fits |> Array.averageBy (fun f -> f.ReducedChiSquared))

// ======================================================================================
// Fit.curve: failures
// ======================================================================================

let private decay () =
    let t = Array.init 8 (fun i -> float i * 0.5)
    let v = t |> Array.map (fun t -> 5.0 * exp (-t / 1.5) + 0.01 * sin (7.0 * t))
    Uncertain.exactly (U.second.Of(t |> Array.map (fun t -> t * 1.0<s>))), Uncertain.exactly (U.metre.Of(v |> Array.map (fun v -> v * 1.0<m>)))

let private decayModel (p: float[]) (t: float<s>) = p.[0] * exp (-float t / p.[1]) * 1.0<m>

[<Fact>]
let ``a curve that fails throws, naming why and which parameter`` () =
    let t, v = decay ()
    let e = Assert.Throws<FitFailedException>(fun () -> Fit.curve (fun p t -> sqrt (p.[0] - float t) * 1.0<m>) [| 2.0 |] t v |> ignore)

    match e.Failure with
    | FitFailure.NotFinite(5, _) -> Assert.Contains("point 6", e.Message)
    | other -> failwithf "%A" other

[<Fact>]
let ``curveWith returns each failure`` () =
    let t, v = decay ()
    let run options model start = Fit.curveWith options model start t v

    match run { CurveOptions.Default with Upper = [| 4.0; 10.0 |] } decayModel [| 3.0; 1.0 |] with
    | Error(FitFailure.AtBound(0, 4.0)) -> ()
    | other -> failwithf "%A" other

    match run { CurveOptions.Default with MaxIterations = 1 } decayModel [| 1.0; 0.2 |] with
    | Error(FitFailure.NoConvergence(1, _, _)) -> ()
    | other -> failwithf "%A" other

    match run CurveOptions.Default (fun p t -> p.[0] * p.[1] * exp (-float t / 1.5) * 1.0<m>) [| 1.0; 2.0 |] with
    | Error(FitFailure.Singular _) -> ()
    | other -> failwithf "%A" other

    match run CurveOptions.Default decayModel [| 3.0; 1.0 |] with
    | Ok fit ->
        near 0.01 5.0 (float fit.Parameters.[0].Value)
        near 0.01 1.5 (float fit.Parameters.[1].Value)
    | other -> failwithf "%A" other

[<Fact>]
let ``bad input throws, as for a line`` () =
    let t, v = decay ()
    let mixed = Array.append [| Uncertain.standard "v0" U.metre 5.0<m> 0.1<m> |] (Array.tail v)
    Assert.Throws<ArgumentException>(fun () -> Fit.curve decayModel [| 3.0; 1.0 |] t mixed |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> Fit.curve decayModel [||] t v |> ignore) |> ignore

    let e = Assert.Throws<ArgumentException>(fun () -> Fit.curveWith { CurveOptions.Default with Lower = [| 0.0 |] } decayModel [| 3.0; 1.0 |] t v |> ignore)
    Assert.Contains("CurveOptions.Lower has 1 values for a curve of 2 parameters", e.Message)

    let e = Assert.Throws<ArgumentException>(fun () -> Fit.curveWith { CurveOptions.Default with Lower = [| 0.0; 2.0 |] } decayModel [| 3.0; 1.0 |] t v |> ignore)
    Assert.Contains("parameter 2 starts at 1, outside its bounds", e.Message)
