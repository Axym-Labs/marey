(*  A γ spectrum's peaks, an energy calibration through them, and an unknown line's energy, with
    its uncertainty carried from every channel counted.

    Run it:  dotnet fsi examples/gamma-calibration.fsx
    Writes:  gamma-calibration.svg in the current directory.

    A CsI(Tl) scintillator's spectrum, 1024 channels of counts, simulated here from five lines on
    a falling continuum (a real one comes off the multichannel analyser as a column of numbers).
    Every channel is an input with Poisson's uncertainty √N. Each full-energy peak is fitted as a
    Gaussian on a straight background; the centres of four known lines (²²Na's annihilation line,
    ¹³⁷Cs, and ⁶⁰Co's pair) carry their uncertainties into a quadratic energy calibration, and the
    calibration turns the fifth peak's centre into an energy, whose budget names the channels it
    rests on. Then the ⁶⁰Co pair again, as one model of two peaks on one background, through
    `Fit.curveWith`. *)

#r "nuget: Marey.Uncertainty"
#r "nuget: Marey.Backend.Svg"

open System
open Marey
open Marey.UnitsOfMeasure

let keV = U.scaled "keV" 1e3 U.electronvolt

// ---- The spectrum -----------------------------------------------------------------------

/// The line each channel would have shown without noise: five lines (keV, peak height in counts)
/// with a resolution of 7 % FWHM at 662 keV growing as √E, a channel's energy
/// 5 + 1.35 ch + 2·10⁻⁵ ch² keV, and a falling continuum.
let lines = [| 511.0, 900.0; 661.7, 2400.0; 834.8, 700.0; 1173.2, 600.0; 1332.5, 520.0 |]
let channelOf (e: float) = (-1.35 + sqrt (1.35 ** 2.0 - 8e-5 * (5.0 - e))) / 4e-5

let expected (ch: float) =
    let peaks =
        lines
        |> Array.sumBy (fun (e, height) ->
            let sigma = 0.07 / 2.3548 * sqrt (661.7 * e) / 1.35
            height * exp (-0.5 * ((ch - channelOf e) / sigma) ** 2.0))

    peaks + 2500.0 * exp (-ch / 260.0) + 25.0

let random = Random 662
let normal () = sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * Math.PI * random.NextDouble())
let counted = Array.init 1024 (fun ch -> max 0.0 (Math.Round(expected (float ch) + sqrt (expected (float ch)) * normal ())))

let channels = Uncertain.exactly (U.one.Of(Array.init 1024 float))
let spectrum = Uncertain.counts "Counts" U.one counted

// ---- The peaks, and the calibration through them ----------------------------------------

/// A peak on a straight background in a window of ± `half` channels about `channel`, read off
/// the spectrum by eye. The window should hold one peak and some background either side.
let peakAround (channel: int) (half: int) =
    Fit.gaussianOnLine channels.[channel - half .. channel + half] spectrum.[channel - half .. channel + half]

let known = [| "²²Na", 511.0<eV>, peakAround 372 32; "¹³⁷Cs", 661.7<eV>, peakAround 482 36; "⁶⁰Co", 1173.2<eV>, peakAround 855 45; "⁶⁰Co", 1332.5<eV>, peakAround 970 48 |]

for name, e, p in known do
    printfn "%-6s %6.1f keV  channel %-12s σ %-10s area %-12s χ²/ν = %.2f" name (float e) (Uncertain.report p.Centre) (Uncertain.report p.Sigma) (Uncertain.report p.Area) p.Curve.ReducedChiSquared

let calibration =
    Fit.linear
        [ (fun _ -> 1.0); (fun c -> float c); (fun c -> float c ** 2.0) ]
        (known |> Array.map (fun (_, _, p) -> p.Centre))
        (Uncertain.exactly (keV.Of(known |> Array.map (fun (_, e, _) -> e))))

printfn "\nE(ch) = a₀ + a₁ ch + a₂ ch²: %s"
    (calibration.Coefficients |> Array.map Uncertain.report |> String.concat ", ")

/// The calibration at an uncertain channel: the centre's uncertainty and the coefficients',
/// with their correlations, both carried.
let energyAt (c: Uncertain<1>) =
    calibration.Coefficients.[0] + calibration.Coefficients.[1] * c + calibration.Coefficients.[2] * c * c

let unknown = peakAround 600 40
let unknownLine = energyAt unknown.Centre
printfn "the unknown line: channel %s, %s (⁵⁴Mn: 834.8 keV)\n" (Uncertain.report unknown.Centre) (Uncertain.report unknownLine)

// Which channels the energy rests on: the unknown peak's own window, and the four calibration
// windows.
let budget = Uncertain.budget unknownLine
let channelOfRow (row: BudgetRow<eV>) = int (row.Input.Label.Substring "Counts, bin ".Length) - 1
let ownShare = budget.Rows |> Array.filter (fun r -> abs (channelOfRow r - 600) <= 40) |> Array.sumBy (fun r -> r.Share)
printfn "%d channels in the budget; the unknown peak's own hold %.0f %% of the variance" budget.Rows.Length (100.0 * ownShare)

// ---- Two peaks in one model ------------------------------------------------------------

let twoPeaks (p: float[]) (c: float) =
    p.[0] * exp (-0.5 * ((c - p.[1]) / p.[2]) ** 2.0)
    + p.[3] * exp (-0.5 * ((c - p.[4]) / p.[5]) ** 2.0)
    + p.[6] + p.[7] * (c - 915.0)

let options =
    { CurveOptions.Default with
        Names = [| "A₁"; "c₁"; "σ₁"; "A₂"; "c₂"; "σ₂"; "level"; "slope" |]
        Lower = [| 0.0; -infinity; 0.0; 0.0; -infinity; 0.0; -infinity; -infinity |] }

let pair =
    match Fit.curveWith options twoPeaks [| 600.0; 855.0; 19.0; 500.0; 970.0; 21.0; 60.0; 0.0 |] channels.[800..1023] spectrum.[800..1023] with
    | Ok fit -> fit
    | Error failure -> failwithf "the ⁶⁰Co pair: %A" failure

printfn "\nthe ⁶⁰Co pair in one model: c₁ = %s, c₂ = %s, r(c₁, c₂) = %.2f, χ²/ν = %.2f\n"
    (Uncertain.report pair.Parameters.[1]) (Uncertain.report pair.Parameters.[4]) (Uncertain.correlation pair.Parameters.[1] pair.Parameters.[4]) pair.ReducedChiSquared

// ---- The figure -------------------------------------------------------------------------

// The spectrum, over the ⁶⁰Co pair with the two-peak fit and its band.
let figure =
    Chart.uncertain channels spectrum
    |> Chart.withXLabel "channel"
    |> Chart.withYLabel "counts"
    |> Chart.withLegend LegendNone
    |> Chart.above (
        Chart.uncertain channels.[800..1023] spectrum.[800..1023]
        |> Chart.addFitBand pair
        |> Chart.withXLabel "channel"
        |> Chart.withYLabel "counts"
        |> Chart.withLegend LegendTopRight
    )
    |> Chart.withRowHeights [| 1.0; 1.0 |]

let out = IO.Path.Combine(IO.Directory.GetCurrentDirectory(), "gamma-calibration.svg")
figure |> Chart.toSvg SvgBackend.render out (Chart.size 900.0 640.0)
printfn "wrote %s\n" out

// What the analysis claims, as checks.
let within (k: float) (truth: float) (x: Uncertain<'u>) = abs (float x.Value - truth) <= k * float x.Uncertainty
printfn "every known peak is where its line is:         %b" (known |> Array.forall (fun (_, e, p) -> within 3.0 (channelOf (float e)) p.Centre))
printfn "the calibration finds the one simulated:       %b" (within 3.0 5.0 calibration.Coefficients.[0] && within 3.0 1.35 calibration.Coefficients.[1] && within 3.0 2e-5 calibration.Coefficients.[2])
printfn "the unknown line is ⁵⁴Mn's, within 3 u:        %b" (within 3.0 834.8 unknownLine)
printfn "its budget names every channel fitted:         %b" (budget.Rows.Length = ([ 32; 36; 45; 48; 40 ] |> List.sumBy (fun half -> 2 * half + 1)))
printfn "one background pins the pair's centres closer: %b" (pair.Parameters.[1].Uncertainty < (let _, _, p = known.[2] in p.Centre.Uncertainty))
