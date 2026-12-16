# 16. Measurement uncertainty

`Marey.Uncertainty` carries a measured value's standard uncertainty through the arithmetic, as
the GUM (JCGM 100) evaluates it, and keeps where it came from. An `Uncertain<'u>` is an estimate,
the witness of its unit, and the contribution of each input it rests on, so a result knows its
combined standard uncertainty, which input dominates it and its degrees of freedom. A shared input
is one input wherever it is used: `x - x` is exactly zero, and a calibration two readings share
drops out of their difference.

This section follows one lab, g from a pendulum.

## Inputs as a lab names them

A length read off a tape marked in millimetres, five stopwatch timings of ten swings, and the
stopwatch's calibration certificate:

```fsharp
let pendulumLength = Uncertain.resolution "Length" U.metre 0.800<m> 1e-3<m>
let tenSwings = Uncertain.ofReadings "Ten periods" U.second [ 17.951<s>; 17.901<s>; 17.971<s>; 17.921<s>; 17.911<s> ]
let stopwatch = Uncertain.certificate "Stopwatch calibration" U.second 0.0<s> 0.02<s> 2.0

let swingPeriod = (tenSwings + stopwatch) / 10.0
let gPendulum = 4.0 * System.Math.PI ** 2.0 * pendulumLength / (swingPeriod * swingPeriod)

printfn "%s" (Uncertain.report gPendulum)
printfn "%s" (Budget.text (Uncertain.budget gPendulum))
```

`resolution` takes the step an instrument shows, and a reading anywhere within it has the
standard uncertainty step/√12. `ofReadings` is a type A evaluation: the mean, s/√n, and n − 1
degrees of freedom. `certificate` takes the expanded uncertainty a certificate states and its
coverage factor. The session prints:

```text
9.823(18) m·s⁻²
Input                  Value            ν     Type  Contribution  Share
Ten periods            17.931(13) s     4     A     0.014 m·s⁻²   60.6 %
Stopwatch calibration  0.000(10) s      ∞     B     0.011 m·s⁻²   35.7 %
Length                 0.80000(29) m    ∞     B     0.0035 m·s⁻²  3.7 %
Combined               9.823(18) m·s⁻²  10.9        0.018 m·s⁻²
```

The report is the GUM's concise form, the uncertainty to two digits and the estimate rounded to
the same place (7.2.6), and the unit is the one the arithmetic composed. The budget is where an
experiment is improved. The scatter of the timings is three fifths of the variance, so a longer
series pays. The tape barely matters. Timing ten swings has already divided the reaction time and
the calibration by ten.

`Uncertain.standard` takes a standard uncertainty as stated, `rectangular` and `triangular` a
half-width, and `9.81<m/s^2> +- 0.02<m/s^2>` writes an unnamed input where it is used.

## Expanded, compared, written for a paper

An expanded uncertainty reads its coverage factor from Student's t at the effective degrees of
freedom (Welch–Satterthwaite, 10.9 here, taken down to 10 as the GUM does):

```fsharp
let gExpanded = Uncertain.expanded 0.95 gPendulum
printfn "%s" (Uncertain.reportExpanded gExpanded)

let fromStandardGravity = gPendulum - Constants.Quantities.standardGravity
printfn "%s" (Uncertain.reportExpanded (Uncertain.expanded 0.95 fromStandardGravity))

printfn "%s" (Uncertain.reportWith { Uncertain.reportFormat with Style = Siunitx } gPendulum)
```

`(9.823 ± 0.041) m·s⁻² (k = 2.23, 95 %, ν = 10)`. The difference from standard gravity,
`(0.016 ± 0.041) m·s⁻²`, is well inside its interval. `Constants.Quantities.standardGravity` is
exact, and an `Uncertain` takes a `Quantity` or a `float<'u>` in its arithmetic as it takes
another `Uncertain`. A number with a measure of its own multiplies and divides as well, `t / 3.6<s>`
or `k * activity` for a `float<Sv m^2/(h Bq)>`, but it carries no witness, so the result is in SI
and names no unit; a `Quantity` in its place keeps the unit. For a paper, `Siunitx` writes `\qty{9.823(18)}{\metre\per\second\squared}`,
and `Budget.latex` the budget as a `tabular`.

The measured physical constants carry their uncertainties as `Uncertain.Constants`:
`Constants.Quantities.e / Uncertain.Constants.me` is 1.75882000838(54) × 10¹¹ C·kg⁻¹, to compare
an e/m experiment with. They are correlated as CODATA's are, through the fine-structure constant
and the relative atomic masses they rest on, so `Uncertain.Constants.mp / Uncertain.Constants.me`
is known far better than either mass.

## A line through T² against L

One length gives g through one period. Five lengths give it through the slope of T² against L,
4π²/g, and the intercept tells whether the lengths were measured to the right point. The same
stopwatch times every length, so it is one input in all five periods; the reaction time is new at
each timing and sits in each series' own scatter.

```fsharp
let lengthsMeasured = [| 0.400<m>; 0.600<m>; 0.800<m>; 1.000<m>; 1.200<m> |]

let timingsOfTen =
    [| [ 12.692<s>; 12.642<s>; 12.712<s>; 12.662<s>; 12.652<s> ]
       [ 15.576<s>; 15.526<s>; 15.596<s>; 15.546<s>; 15.536<s> ]
       [ 17.951<s>; 17.901<s>; 17.971<s>; 17.921<s>; 17.911<s> ]
       [ 20.099<s>; 20.049<s>; 20.119<s>; 20.069<s>; 20.059<s> ]
       [ 21.978<s>; 21.928<s>; 21.998<s>; 21.948<s>; 21.938<s> ] |]

let lengthsUncertain =
    lengthsMeasured |> Array.mapi (fun i l -> Uncertain.resolution (sprintf "Length %d" (i + 1)) U.metre l 1e-3<m>)

let periodsSquared =
    timingsOfTen
    |> Array.mapi (fun i timings ->
        let t = (Uncertain.ofReadings (sprintf "Ten periods %d" (i + 1)) U.second timings + stopwatch) / 10.0
        t * t)

let pendulumLine = Fit.line lengthsUncertain periodsSquared
let gFromSlope = 4.0 * System.Math.PI ** 2.0 / pendulumLine.Slope |> Uncertain.convert U.metrePerSecondSquared

printfn "slope %s, intercept %s, χ²/ν = %.2f" (Uncertain.report pendulumLine.Slope) (Uncertain.report pendulumLine.Intercept) pendulumLine.ReducedChiSquared
printfn "g = %s" (Uncertain.report gFromSlope)
```

The slope is `4.0251(77) s²·m⁻¹` and the intercept `-0.0012(57) s²`, zero within its uncertainty,
so the lengths ran to the bob's centre. χ²/ν = 1.52 on three degrees of freedom says the points
scatter about the line as their uncertainties say they should. g = `9.808(19) m·s⁻²`.

`Fit.line` weights each point by its uncertainty, and with uncertain lengths too by their effective
variance. Its slope and intercept are `Uncertain` values whose contributions point back to every
input of every point, so g's budget names them. The two end lengths' timings carry most of it, as
the ends of a line hold its slope, and the stopwatch is one row, not five. 4π²/slope composes its
unit as s⁻²·m; `Uncertain.convert` restates it in the witness one would write.

A line with its band, over the residuals with their error bars:

```fsharp output=pendulum-fit size=720x560
let pendulumResiduals =
    Array.map2 (fun (l: Uncertain<m>) (t2: Uncertain<s^2>) -> t2 - (pendulumLine.At l.Value).Value) lengthsUncertain periodsSquared

Chart.uncertain lengthsUncertain periodsSquared
|> Chart.addFitBand pendulumLine
|> Chart.withYLabel "T²"
|> Chart.withLegend LegendTopLeft
|> Chart.above (
    Chart.uncertain lengthsUncertain pendulumResiduals
    |> Chart.addHLine (U.square U.second) 0.0<s^2>
    |> Chart.withXLabel "L"
    |> Chart.withYLabel "residual"
    |> Chart.withLegend LegendNone
)
|> Chart.shareX
|> Chart.withRowHeights [| 3.0; 1.0 |]
```

![T² against L with the fitted line and its band, over the residuals with their error bars](../figures/pendulum-fit.svg)

The error bars are too small to see against T² itself, as they are in most labs; the residuals
show them. `Chart.uncertain` draws uncertain values as points with the error bars they carry, on x and on
y, and the legend says what a bar spans. `Chart.uncertainWith (ErrorBars.Coverage 0.95)` draws expanded uncertainties instead,
each with its own factor. The `plot` block takes uncertain values too, with `xUncertain` and
`yUncertain`.

The band is the uncertainty of the fitted curve, from its coefficients, so it stays when the x
values are exact (`Uncertain.exactly`). Its legend entry is renamed by the text it shows,
`Chart.renameLegendEntry "standard uncertainty of the fit" "1σ band"`, or taken out with
`Chart.hideLegendEntry`, which leaves the band drawn. Both work on any entry, error bars' too.
`Chart.withUncertaintyName` words the statement of the series just added, its bars or its band,
and leaves the others': `Chart.uncertain l t |> Chart.withUncertaintyName "Standardunsicherheit"`.
A series given a colour with `Chart.withColor` takes it on its bars or its band as well as on its
points or its curve.

## Peaks on a spectrum, and a calibration through them

A γ spectrometer counts pulses into channels, and a line shows as a Gaussian peak on a continuum.
Its centre is a channel number; an energy calibration through the centres of known lines turns
the centre of an unknown one into an energy. Each step is a fit, and the peak centres are
measurands with uncertainties that the calibration must carry. A simulated spectrum stands in
here for one read off the multichannel analyser.

```fsharp
let keV = U.scaled "keV" 1e3 U.electronvolt

let simulatedSpectrum =
    // Five lines (keV, peak height in counts), a resolution of 7 % FWHM at 662 keV growing as √E,
    // a channel's energy 5 + 1.35 ch + 2·10⁻⁵ ch² keV, and a falling continuum under them.
    let lines = [| 511.0, 900.0; 661.7, 2400.0; 834.8, 700.0; 1173.2, 600.0; 1332.5, 520.0 |]
    let channelOf (e: float) = (-1.35 + sqrt (1.35 ** 2.0 - 8e-5 * (5.0 - e))) / 4e-5
    let random = System.Random 662

    Array.init 1024 (fun ch ->
        let peaks =
            lines
            |> Array.sumBy (fun (e, height) ->
                let sigma = 0.07 / 2.3548 * sqrt (661.7 * e) / 1.35
                height * exp (-0.5 * ((float ch - channelOf e) / sigma) ** 2.0))

        let mean = peaks + 2500.0 * exp (-float ch / 260.0) + 25.0
        let normal = sqrt (-2.0 * log (1.0 - random.NextDouble())) * cos (2.0 * System.Math.PI * random.NextDouble())
        max 0.0 (System.Math.Round(mean + sqrt mean * normal)))

let channels = Uncertain.exactly (U.one.Of(Array.init 1024 float))
let spectrum = Uncertain.counts "Counts" U.one simulatedSpectrum

let peakAround (channel: int) (half: int) =
    Fit.gaussianOnLine channels.[channel - half .. channel + half] spectrum.[channel - half .. channel + half]

let knownLines = [| 511.0<eV>; 661.7<eV>; 1173.2<eV>; 1332.5<eV> |]
let knownPeaks = [| peakAround 372 32; peakAround 482 36; peakAround 855 45; peakAround 970 48 |]

let calibration =
    Fit.linear
        [ (fun _ -> 1.0); (fun c -> float c); (fun c -> float c ** 2.0) ]
        (knownPeaks |> Array.map (fun p -> p.Centre))
        (Uncertain.exactly (keV.Of knownLines))

let energyAt (c: Uncertain<1>) =
    calibration.Coefficients.[0] + calibration.Coefficients.[1] * c + calibration.Coefficients.[2] * c * c

let unknownPeak = peakAround 600 40
let unknownLine = energyAt unknownPeak.Centre

for p in knownPeaks do
    printfn "centre %s, σ %s, area %s, χ²/ν = %.2f" (Uncertain.report p.Centre) (Uncertain.report p.Sigma) (Uncertain.report p.Area) p.Curve.ReducedChiSquared

printfn "unknown line at channel %s: %s" (Uncertain.report unknownPeak.Centre) (Uncertain.report unknownLine)
```

`Uncertain.counts` makes each channel an input with Poisson's uncertainty √N (1 for an empty
channel), labelled by its number. `Fit.gaussianOnLine` fits a peak on a straight background in a
window about it, from start values it reads off the points: the background from the window's ends,
the peak from what stands above it. The four centres come out as `372.71(20)`, `482.998(96)`,
`854.63(25)` and `969.60(26)`, each within about one uncertainty of the channel the simulation put
its line at, with χ²/ν between 0.76 and 1.01. A window has to hold one peak and some background on
either side: one placed between the two ⁶⁰Co peaks fits the dip between them, with an area that is
nonsense, and nothing in the fit can know that.

The calibration is `Fit.linear` with a quadratic basis, its x values the uncertain centres. It
gives `5.3(2.0) keV`, `1.3492(64) keV` per channel and `2.02(47) × 10⁻⁵ keV` per channel squared,
the 5, 1.35 and 2·10⁻⁵ the simulation used. The unknown line is at `834.01(46) keV`, within two
standard uncertainties of ⁵⁴Mn's 834.8 keV. `energyAt` takes the centre as an uncertain value, so
the result carries both the unknown peak's channels and every calibration channel, with the
calibration coefficients' correlations; its budget has 407 rows, one per channel fitted, and the
unknown peak's own channels hold 72 % of the variance. `calibration.At` would read the curve at the
centre's value alone, leave the centre's own uncertainty out, and claim `0.24 keV`.

A model the shapes do not cover goes to `Fit.curve`, or to `Fit.curveWith` for bounds, names and a
result in place of an exception. Both ⁶⁰Co peaks in one window, on one background:

```fsharp
let twoPeaks (p: float[]) (c: float) =
    p.[0] * exp (-0.5 * ((c - p.[1]) / p.[2]) ** 2.0)
    + p.[3] * exp (-0.5 * ((c - p.[4]) / p.[5]) ** 2.0)
    + p.[6] + p.[7] * (c - 915.0)

let cobaltOptions =
    { CurveOptions.Default with
        Names = [| "A₁"; "c₁"; "σ₁"; "A₂"; "c₂"; "σ₂"; "level"; "slope" |]
        Lower = [| 0.0; -infinity; 0.0; 0.0; -infinity; 0.0; -infinity; -infinity |] }

let cobaltPair =
    match Fit.curveWith cobaltOptions twoPeaks [| 600.0; 855.0; 19.0; 500.0; 970.0; 21.0; 60.0; 0.0 |] channels.[800..1023] spectrum.[800..1023] with
    | Ok fit -> fit
    | Error failure -> failwithf "the ⁶⁰Co pair: %A" failure

printfn "c₁ = %s, c₂ = %s, r = %.2f" (Uncertain.report cobaltPair.Parameters.[1]) (Uncertain.report cobaltPair.Parameters.[4]) (Uncertain.correlation cobaltPair.Parameters.[1] cobaltPair.Parameters.[4])
```

The parameters are `Uncertain<1>`, numbers in whatever unit the model reads them in;
`cobaltPair.Parameter(1, U.one)` states one. The centres come out as `854.63(17)` and `969.50(19)`,
tighter than the separate fits gave, because one background over the wider window is better
determined than two, and correlated at 0.19 through it. A fit that does not converge, ends with a
parameter on a bound, or cannot tell two parameters apart is an `Error` naming which. The minimum is
found by Levenberg–Marquardt, and the uncertainties are the curve's linearisation there, as NIST
certifies its reference fits. Weighting by √N, as `Uncertain.counts` does, pulls a weak peak's area
low; for a few counts a channel, wider channels are the remedy.

```fsharp output=gamma-cobalt size=720x420
Chart.uncertain channels.[800..1023] spectrum.[800..1023]
|> Chart.addFitBand cobaltPair
|> Chart.withXLabel "channel"
|> Chart.withYLabel "counts"
|> Chart.withLegend LegendTopRight
```

![The ⁶⁰Co pair of peaks, counts with their error bars and the two-peak fit with its band](../figures/gamma-cobalt.svg)

`Fit.peaksAt` does the windows itself: from rough positions it fits each peak with its neighbours,
one model a group, and returns a `Result` a peak: the fit, or why a guess did not hold.
`Fit.heldPeaks` keeps the fits. `Chart.addPeakFits` draws the fits it found as
one series, each group's curve and band in one colour under one legend entry; a fold of
`Chart.addFitBand` would give every peak a colour and an entry of its own.
`Chart.addPeakFitsWith None` draws the curves alone.

```fsharp output=gamma-peaks size=720x420
let fitted = Fit.peaksAt channels.[300..1023] spectrum.[300..1023] 30.0 [ 372.0; 482.0; 600.0; 855.0; 970.0 ]

Chart.uncertain channels.[300..1023] spectrum.[300..1023]
|> Chart.addPeakFits (Fit.heldPeaks fitted)
|> Chart.withXLabel "channel"
|> Chart.withYLabel "counts"
|> Chart.withLegend LegendTopRight
```

![Five peaks of the spectrum, counts with their error bars and every peak's fit in one colour](../figures/gamma-peaks.svg)

The fits are generic in the units of x and y. Here both are plain numbers, channels and counts, so
a peak is a `PeakFit<1, 1>` and its group's fit a `CurveFit<1, 1>`; with x in `keV` it would be a
`PeakFit<keV, 1>`. Naming the types where a fit is kept saves meeting them first in a compiler
error:

```fsharp
let held: PeakFit<1, 1> list = Fit.heldPeaks fitted

for peak in held do
    let group: CurveFit<1, 1> = peak.Curve
    printfn "%s: area %s, %d parameters in its group" (Uncertain.report peak.Centre) (Uncertain.report peak.Area) group.Parameters.Length
```

## When first order is not enough

The law of propagation is first order: it treats the model as straight over each input's
uncertainty. A model curved on that scale breaks it. Before the timings, the bob is let go from
an angle read off a protractor as somewhere between 0 and 0.1 rad, so it starts h = L(1 − cos θ)
above its lowest point:

```fsharp
let millimetre = U.scaled "mm" 1e-3 U.metre
let releaseAngle = Uncertain.rectangular "Release angle" U.radian 0.05<rad> 0.05<rad>
let releaseHeight (l: Uncertain<m>) (angle: Uncertain<rad>) = l * (1.0 - Uncertain.cos angle) |> Uncertain.convert millimetre

let releaseCheck = MonteCarlo.model2 releaseHeight pendulumLength releaseAngle |> MonteCarlo.check
printfn "%s" (MonteCarlo.report releaseCheck)
```

The law of propagation gives h = 1.0(1.2) mm, and a 95 % interval from −1.26 to 3.26 mm, below
the bob's lowest point. `MonteCarlo.check` draws every input from its distribution, evaluates the
model for each draw and compares the two intervals as JCGM 101 does. Here they differ by 1.26 mm
against a tolerance of 0.05, and the check says to report the Monte Carlo interval, 0 to 3.79 mm.
It runs in batches until the comparison is settled, 2 × 10⁴ trials here.

```fsharp output=pendulum-release
Chart.monteCarlo releaseCheck |> Chart.withXLabel "h"
```

![The release height's Monte Carlo histogram, piled up at zero, against the normal curve of the law of propagation, whose interval reaches below zero](../figures/pendulum-release.svg)

g fails the same check, and not for curvature:

```fsharp
let gModel (l: Uncertain<m>) (tens: Uncertain<s>) (calibration: Uncertain<s>) =
    let t = (tens + calibration) / 10.0
    4.0 * System.Math.PI ** 2.0 * l / (t * t)

let gCheck = MonteCarlo.model3 gModel pendulumLength tenSwings stopwatch |> MonteCarlo.check
printfn "%s" (MonteCarlo.report gCheck)
```

The Monte Carlo interval is 9.7762 to 9.8680 m·s⁻², wider than the law of propagation's 9.7820 to
9.8638. JCGM 101 draws the mean of five readings from Student's t with four degrees of freedom,
whose standard deviation is √2 times the mean's standard uncertainty, where the law of
propagation spends the few readings only on k. Five timings claim less than the first-order
interval says.

From C#, the same lab is in §14.
