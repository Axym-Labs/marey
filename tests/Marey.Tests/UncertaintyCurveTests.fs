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
        let s = LeastSquares.propagate "the curve" (U.one :> IUnit) (none p.X) (none p.Y) m.Parameters m.Jacobian (fun _ -> [||]) (fun _ -> 0.0) m.Inverse w true fitted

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
            | LeastSquares.Stop.NoConvergence _ -> "NoConvergence"
            | LeastSquares.Stop.Singular _ -> "Singular"
            | LeastSquares.Stop.AtBound _ -> "AtBound"
            | LeastSquares.Stop.NotFinite _ -> "NotFinite"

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
    | Error(LeastSquares.Stop.AtBound(0, 200.0)) -> ()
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
    | Error(LeastSquares.Stop.NotFinite(3, _)) -> ()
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
    | Error(LeastSquares.Stop.Singular _) -> ()
    | other -> failwithf "%A" other

[<Fact>]
let ``a search that needs more steps than allowed says how far it got`` () =
    let p, f, w = misra ()

    match LeastSquares.minimise f None { LeastSquares.search 2 with MaxIterations = 3 } p.X p.Y w p.Starts.[0] with
    | Error(LeastSquares.Stop.NoConvergence(3, b, chi2)) -> Assert.True(b.Length = 2 && chi2 > p.ResidualSumOfSquares)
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
