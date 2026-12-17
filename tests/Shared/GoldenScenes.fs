/// The definitions behind the SVG golden baselines, shared by the .NET suite and the Fable
/// project in `tests/Marey.Fable`, so that "the same compiler under Node" is checked
/// against the same scenes and figures rather than a copy of them.
///
/// Nothing here asserts. `svg` is the table the Node job walks, and `GoldenTests` checks that it
/// names every SVG baseline in `golden/` and renders each one as its own test does.
module Marey.Tests.GoldenScenes

open Marey
open Marey.UnitsOfMeasure

/// The standard surface for golden documents.
///
/// Deliberately **not square and not round**: 320x200 is 8:5, so an anisotropic nd → px map is
/// the normal case rather than the exception. D13's text-rotation finding — that pushing the
/// direction vector through the CTM renders a requested 30° as 23.4° on 800x600 — is invisible
/// on a square surface, and a golden suite that only ever renders squares would never have
/// caught it.
let surface: Extent<px> = { Width = 320.0<px>; Height = 200.0<px> }

// ======================================================================================
// SHARED SCENE VOCABULARY
//
// Small constructors so the golden scenes read as pictures rather than as record literals.
// ======================================================================================

let font size weight italic : FontSpec =
    { Family = "Helvetica"
      Size = size * 1.0<pt>
      Weight = weight
      Italic = italic }

let text (s: string) (x: float) (y: float) (anchor: TextAnchor) (baseline: TextBaseline) (rotation: float) =
    Text
        { Text = s
          Tex = None
          At = { X = x * 1.0<nd>; Y = y * 1.0<nd> }
          Font = font 11.0 400 false
          Paint = Solid(Color.rgb 0.1 0.1 0.12)
          Anchor = anchor
          Baseline = baseline
          Rotation = rotation * 1.0<rad> }

let pt (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }

let stops (cs: (float * Color) list) =
    cs |> List.map (fun (o, c) -> { Offset = o; Color = c }) |> Array.ofList

// ======================================================================================
// THE SHARED FIGURE
//
// Gate 6 in the M1 plan: until now there was **no** golden baseline for a `Figure` in
// either backend. All thirteen scenes are hand-built `Node`s, and `Chart` output was checked only
// by substring assertions — so the one artefact users actually produce, and the only one that
// exercises layout, axes, ticks, legend and theme together, had no reviewable record at all.
//
// One figure, rendered by both backends, so a layout change shows up as a diff in two files that
// can be read against each other.
// ======================================================================================

/// A two-series figure with everything a real one has: a title, a subtitle, a legend, grids on
/// both axes, unit-derived axis titles, a line and a scatter.
///
/// `UnitStyle` is left at the theme default (`Unicode`) deliberately. The siunitx spelling is a
/// TeX-only artefact and would put raw macros into the SVG baseline; it gets its own TikZ-only
/// golden instead, so this pair stays a comparison of *the same picture* through two backends.
let figure: Figure =
    let ts = Array.init 24 (fun i -> float i * 0.4<s>)
    let xs = ts |> Array.map (fun t -> 0.5 * 9.81<m / s^2> * t * t)

    Chart.lineIn U.second U.metre ts xs
    |> Chart.withName "model"
    |> Chart.addScatterIn U.second U.metre ts.[..5] (ts.[..5] |> Array.map (fun t -> 0.5 * 9.6<m / s^2> * t * t))
    |> Chart.withName "measured"
    |> Chart.withTitle "Free fall"
    |> Chart.withSubtitle "displacement against elapsed time"
    |> Chart.withLegend LegendTopLeft
    |> Chart.withGrid true true

/// The categorical figure, and the second thing in this file that a user actually
/// produces.
///
/// Four string levels, one bar each, through `Chart.Category.bar`. What the baseline records
/// that no substring assertion can: that the bands are evenly spaced and centred, that the bars
/// are one band wide, that the level names land under them in order, and that the x axis carries
/// no conventional symbol while the y axis still carries its unit. A shift in any of those is a
/// diff in two files.
let categoryFigure: Figure =
    Chart.Category.barIn
        U.metre
        [| "control"; "treated"; "placebo"; "washout" |]
        [| 12.4<m>; 19.1<m>; 7.8<m>; 15.0<m> |]
    |> Chart.withXLabel "treatment"
    |> Chart.withYLabel "yield"
    |> Chart.withTitle "Yield by treatment"
    |> Chart.withGrid false true

/// A categorical colour channel with shape as its redundant encoding.
///
/// One series, three levels, and the baseline records what the counts cannot: that the legend
/// enumerates the *levels* rather than the series, that each level's marks carry both its colour
/// and its shape, and that a channelled layer is still one batch per level in the emitted
/// document rather than one element per point.
let channelFigure: Figure =
    let keys = Array.init 24 (fun i -> [| "control"; "treated"; "washout" |].[i % 3])
    let ts = Array.init 24 (fun i -> float i * 0.4<s>)
    let xs = ts |> Array.map (fun t -> 0.5 * 9.81<m / s^2> * t * t)

    Chart.scatterIn U.second U.metre ts xs
    |> Chart.colorByKey keys
    |> Chart.shapeByKey keys
    |> Chart.withTitle "Fall by treatment"
    |> Chart.withLegend LegendTopLeft

/// **the colorbar, in both backends, and this is the baseline the decision asked for.**
///
/// The failure it exists to catch is one no assertion can see. A gradient-filled bar is valid in
/// SVG and comes out of the TikZ backend as a single flat `#23908c` block, because
/// `Gradients = false` makes `Degrade.forCaps` collapse the ramp to its Oklab midpoint — valid
/// TeX, clean text diff, and no colorbar. So the bar is strips, and here are the strips, in a
/// file a reviewer can count.
///
/// It also records the placement claim: the bar is one more content column, the plot gives up
/// its width to it, and the x axis keeps its ticks.
let colorbarFigure: Figure =
    let ts = Array.init 24 (fun i -> float i * 0.4<s>)
    let xs = ts |> Array.map (fun t -> 0.5 * 9.81<m / s^2> * t * t)
    let temps = ts |> Array.map (fun t -> (280.0 + 2.5 * float t) * 1.0<K>)

    Chart.scatterIn U.second U.metre ts xs
    |> Chart.colorByIn U.kelvin temps
    |> Chart.withColorLabel "T"
    |> Chart.withTitle "Fall by temperature"

/// M2 phase 6 / D55 — **the box plot, as a picture**, and the first figure in this file whose
/// marks are a *summary* rather than the data.
///
/// What the baseline records that no assertion reaches: that the whiskers stop at an
/// observation rather than at the extreme, that the outlier is drawn outside them and is
/// countable, that the median rule spans the box exactly, and that the three bands are the same
/// width and evenly spaced. Every one of those is a thing that still renders when it is wrong.
///
/// The sample is written out rather than generated, because a golden master over a generated
/// sample is a record of a generator.
let boxplotFigure: Figure =
    let control = [| 12.1; 12.8; 13.4; 13.9; 14.2; 14.6; 15.1; 15.9; 22.5 |]
    let treated = [| 16.4; 17.0; 17.3; 17.9; 18.4; 18.8; 19.2; 19.9; 20.6 |]
    let washout = [| 11.8; 12.4; 13.1; 13.6; 14.0; 14.9; 15.4; 16.2; 16.8 |]

    let keys =
        Array.concat
            [ Array.create control.Length "control"
              Array.create treated.Length "treated"
              Array.create washout.Length "washout" ]

    let values =
        Array.concat [ control; treated; washout ] |> Array.map (fun v -> v * 1.0<m>)

    Chart.Category.boxplotIn U.metre keys values
    |> Chart.withYLabel "yield"
    |> Chart.withTitle "Yield by treatment"
    |> Chart.withGrid false true

/// M2 phase 6 — **the tile, and the colorbar over it.**
///
/// A heatmap is the geom that is worthless without a colour channel, so this is also the second
/// figure in the suite carrying a continuous ramp — and the one where the TikZ half matters for
/// a reason `figure-colorbar` does not cover: the tiles themselves are one `Path` per quantised
/// colour step, so a batching regression shows up here as a file that is many times longer.
let heatmapFigure: Figure =
    let xs = [| 0.0 .. 5.0 |]
    let ys = [| 0.0 .. 3.0 |]

    let grid =
        [| for gy in ys do
               for gx in xs do
                   yield gx, gy |]

    let temps =
        grid |> Array.map (fun (gx, gy) -> (280.0 + 4.0 * gx + 7.0 * gy) * 1.0<K>)

    Chart.heatmapIn U.second U.metre U.kelvin (grid |> Array.map (fst >> (*) 1.0<s>)) (grid |> Array.map (snd >> (*) 1.0<m>)) temps
    |> Chart.withColorLabel "T"
    |> Chart.withTitle "Temperature field"

/// M2.5 phase 1 — **the image, and the sidecar it makes the TikZ backend write**.
///
/// The first figure in the suite that puts a `Raster` into a scene. Nothing above the IR
/// produced one before `Chart.image`, which is why `renderWithAssets` had no customer and
/// `figure-heatmap` — which *looks* like the raster figure — contains no raster at all: a
/// heatmap is tiles.
///
/// **The image is deliberately asymmetric in both axes and in colour**, and that is the whole
/// design of the fixture. Orientation is the one property no coordinate test can reach, because
/// a flip applied wrongly to both backends still satisfies cross-backend agreement — so the top
/// row is bright and the bottom row is dark, and the left column differs from the right. A
/// symmetric test image would hide exactly the bug this figure exists to catch, in both the
/// `data:` URI path and the `\includegraphics` one.
///
/// Six pixels rather than six hundred: the sidecar is a committed baseline, and the encoder's
/// output is what is under review.
let imageFigure: Figure =
    let px r g b = [| byte r; byte g; byte b; 255uy |]

    let rgba =
        Array.concat
            [| px 250 240 60; px 250 140 40; px 230 40 40 // top row, bright, left to right
               px 40 60 150; px 30 40 110; px 15 20 70 |] // bottom row, dark

    Chart.image U.second U.metre { Width = 3; Height = 2; Rgba = rgba } 0.0<s> 0.0<m> 6.0<s> 4.0<m> false
    |> Chart.withTitle "Placed image"

/// A wide log axis: two integrators' energy drift over eleven decades, in joules, written in
/// powers of ten with no prefix (`Ticks.WideLogDecades`). Its TikZ golden is set under
/// `Theme.tikz`, so the ticks reach TeX as `$10^{-8}$` rather than as superscript text.
///
/// The values are products of exact constants, not `exp`: Node and .NET differ in the last bit of
/// `exp`, and this figure is also rendered under Node byte for byte.
let logFigure: Figure =
    let ts = Array.init 11 (fun i -> float i * 1.0<s>)
    let euler = Array.scan (fun e _ -> e * 10.0) 1e-14<J> [| 1..10 |]
    let leapfrog = ts |> Array.mapi (fun i _ -> if i % 2 = 0 then 2e-15<J> else 5e-15<J>)

    Chart.lineIn U.second U.joule ts euler
    |> Chart.withName "Euler"
    |> Chart.addLineIn U.second U.joule ts leapfrog
    |> Chart.withName "leapfrog"
    |> Chart.withYLog
    |> Chart.withYLabel "drift"
    |> Chart.withTitle "Energy drift"
    |> Chart.withLegend LegendTopLeft

/// Rules and spans, out of the domain. A residual panel in millimetres with a rule
/// at zero, a named band, a slope rule and a vertical rule past the data that is counted and
/// not drawn; and beside it a polar panel, where a horizontal rule is a circle and a vertical
/// span a wedge. The residuals are exact decimals rather than `sin`.
let rulesFigure: Figure =
    let ts = Array.init 13 (fun i -> float i * 0.5<s>)

    let residuals =
        [| 0.4; -0.7; 0.9; 0.1; -0.3; -0.8; 0.6; 0.2; -0.5; 0.7; -0.1; -0.9; 0.3 |]
        |> Array.map (fun v -> v * 1e-3<m>)

    let left =
        Chart.scatterIn U.second U.metre ts residuals
        |> Chart.withName "residual"
        |> Chart.addHSpan U.metre -0.5e-3<m> 0.5e-3<m>
        |> Chart.withName "±0.5 mm"
        |> Chart.addHLine U.metre 0.0<m>
        |> Chart.addLineThrough U.second U.metre 0.0<s> -1e-3<m> 0.25e-3<m / s>
        |> Chart.addVLine U.second 9.0<s>
        |> Chart.withLegend LegendTopLeft
        |> Chart.withPanelTitle "rules"

    let right =
        Chart.lineIn U.radian U.metre [| 0.0<rad>; 6.0<rad> |] [| 1.0<m>; 3.0<m> |]
        |> Chart.addHLine U.metre 2.0<m>
        |> Chart.addVSpan U.radian 1.0<rad> 1.5<rad>
        |> Chart.withCoord Coord.polar
        |> Chart.withPanelTitle "polar"

    left |> Chart.beside right |> Chart.withTitle "Rules and spans"

/// Two panels side by side.
let rulesSurface: Extent<px> = { Width = 760.0<px>; Height = 320.0<px> }

/// Annotations and panel letters. Four emission lines marked with straight arrows
/// (one label above the plot area, unclipped), one with an arc to a place in data space, a note
/// in a corner, and the two panels lettered "(a)", "(b)" in reading order. The lines are drawn
/// as triangles over exact values, not Gaussians, so Node compiles the same scene.
let annotateFigure: Figure =
    let nm = 1e-9<m>
    let lines = [| "Hδ", 410.0, 0.2; "Hγ", 434.0, 0.3; "Hβ", 486.0, 0.55; "Hα", 656.0, 1.0 |]

    let lam, intensity =
        [| yield 400.0, 0.03
           for _, c, h in lines do
               yield c - 2.0, 0.03
               yield c, h
               yield c + 2.0, 0.03
           yield 700.0, 0.03 |]
        |> Array.unzip

    let mutable spectrum =
        Chart.lineIn U.metre U.one (lam |> Array.map (fun l -> l * nm)) intensity
        |> Chart.withName "observed"
        |> Chart.withLegend LegendTopLeft

    for name, c, h in lines do
        spectrum <-
            spectrum
            |> Chart.annotate U.metre U.one (c * nm) h name
            |> Chart.withTextOffset 10.0<px> 16.0<px>
            |> Chart.withArrow ArrowStraight

    let spectrum =
        spectrum
        |> Chart.annotate U.metre U.one (486.0 * nm) 0.3 "filter edge"
        |> Chart.withTextAt U.metre U.one (560.0 * nm) 0.6
        |> Chart.withArrow (ArrowArc 0.3)
        |> Chart.addPanelText 0.98 0.5 "T = 10⁴ K"

    let decay =
        Chart.scatterIn U.second U.metre [| 0.0<s>; 1.0<s>; 2.0<s>; 3.0<s> |] [| 4.0<m>; 2.0<m>; 1.0<m>; 0.5<m> |]
        |> Chart.annotate U.second U.metre 2.0<s> 1.0<m> "half-life"
        |> Chart.withTextOffset 12.0<px> 12.0<px>
        |> Chart.withArrow ArrowStraight

    spectrum |> Chart.withPanelLetters LetterParen |> Chart.beside decay

let annotateSurface: Extent<px> = { Width = 760.0<px>; Height = 320.0<px> }

/// Stated ticks. A wavelength axis ticked every 50 nm, stated in metres
/// and labelled in nanometres; a band, as a parabola over exact values, under the named ticks
/// X, Γ, X; a depth profile on a reversed axis; and an axis pinned to plain metres.
let ticksFigure: Figure =
    let nm = 1e-9<m>

    let spectrum =
        Chart.lineIn U.metre U.one [| 400.0 * nm; 550.0 * nm; 700.0 * nm |] [| 0.1; 0.7; 0.4 |]
        |> Chart.withXTicksEvery U.metre (50.0 * nm)
        |> Chart.withXDomain 400e-9 700e-9
        |> Chart.withXLabel "λ"
        |> Chart.withPanelTitle "every 50 nm"

    let edge = 8.0e9</m>
    let k = Array.init 17 (fun i -> -edge + float i * edge / 8.0)
    let energy = k |> Array.map (fun k -> 2.0<eV> * (k / edge) * (k / edge) - 1.0<eV>)

    let band =
        Chart.lineIn (U.recip U.metre) U.electronvolt k energy
        |> Chart.withXTicksNamed (U.recip U.metre) [| -edge, "X"; 0.0</m>, "Γ"; edge, "X" |]
        |> Chart.withXDomain (float -edge) (float edge)
        |> Chart.withXLabel "k"
        |> Chart.withPanelTitle "named"

    let depth =
        Chart.lineIn U.kelvin U.metre [| 290.0<K>; 284.0<K>; 277.0<K>; 276.0<K> |] [| 0.0<m>; 100.0<m>; 400.0<m>; 800.0<m> |]
        |> Chart.withYReversed
        |> Chart.withYLabel "depth"
        |> Chart.withPanelTitle "reversed"

    let pinned =
        Chart.lineIn U.second U.metre [| 0.0<s>; 1.0<s> |] [| 0.0<m>; 0.002<m> |]
        |> Chart.withYPrefix Prefix.none
        |> Chart.withPanelTitle "plain metres"

    (spectrum |> Chart.beside band) |> Chart.above (depth |> Chart.beside pinned)

let ticksSurface: Extent<px> = { Width = 760.0<px>; Height = 520.0<px> }

/// P1 of the M8 port: a fit over measurements with a residual panel below it,
/// under `Theme.publication` — framed, ticks inside on four sides, minor ticks — lettered, with a
/// rule at zero and an axis stated every second. The model is a polynomial over exact values.
/// P1's fit and its residuals, without `exp`.
let private fitAndResiduals =
    let ts = Array.init 13 (fun i -> float i * 0.5<s>)
    let model (t: float<s>) = 1.0e-3<m> * (float t - 3.0) * (float t - 3.0) - 4.0e-3<m>
    let wobble = [| 0.4; -0.7; 0.9; 0.1; -0.3; -0.8; 0.6; 0.2; -0.5; 0.7; -0.1; -0.9; 0.3 |]
    let measured = Array.mapi (fun i t -> model t + wobble.[i] * 0.4e-3<m>) ts
    let sigma = Array.create ts.Length 0.4e-3<m>
    let fine = Array.init 61 (fun i -> float i * 0.1<s>)

    let fit =
        Chart.errorbarIn U.second U.metre ts measured sigma
        |> Chart.withName "measured"
        |> Chart.addLineIn U.second U.metre fine (fine |> Array.map model)
        |> Chart.withName "model"
        |> Chart.withXTicksEvery U.second 1.0<s>
        |> Chart.withLegend LegendBottomRight

    let residual =
        Chart.errorbarIn U.second U.metre ts (Array.map2 (-) measured (ts |> Array.map model)) sigma
        |> Chart.addHLine U.metre 0.0<m>
        |> Chart.withXTicksEvery U.second 1.0<s>
        |> Chart.withYLabel "residual"

    fit, residual

let publicationFigure: Figure =
    let fit, residual = fitAndResiduals

    fit
    |> Chart.above residual
    |> Chart.withPanelLetters LetterParen
    |> Chart.withTheme Theme.publication

let publicationSurface: Extent<px> = { Width = 480.0<px>; Height = 420.0<px> }

/// Legends. Three warming curves (rational, not `exp`, D141) four ways: a legend in its own
/// column, one in its own row in three columns, the emptiest corner, and a corner without a frame.
let private warming (title: string) =
    let ts = Array.init 31 (fun i -> float i * 20.0<s>)
    let curve (offset: float<K>) = ts |> Array.map (fun t -> 300.0<K> - offset + 60.0<K> * (t / (t + 150.0<s>)))

    Chart.lineIn U.second U.kelvin ts (curve 0.0<K>)
    |> Chart.withName "chamber"
    |> Chart.addLineIn U.second U.kelvin ts (curve 4.0<K>)
    |> Chart.withName "probe"
    |> Chart.addLineIn U.second U.kelvin ts (curve 10.0<K>)
    |> Chart.withName "wall"
    |> Chart.withPanelTitle title

let legendsFigure: Figure =
    let right = warming "outside right" |> Chart.withLegend LegendOutsideRight
    let below = warming "below, three columns" |> Chart.withLegend LegendOutsideBottom |> Chart.withLegendColumns 3
    let best = warming "best" |> Chart.withLegend LegendBest
    let bare = warming "no frame" |> Chart.withLegendFrame false
    (right |> Chart.beside below) |> Chart.above (best |> Chart.beside bare) |> Chart.withTheme Theme.publication

let legendsSurface: Extent<px> = { Width = 760.0<px>; Height = 560.0<px> }

/// One legend for three panels, beside them.
let sharedLegendFigure: Figure =
    warming "one" |> Chart.beside (warming "two") |> Chart.beside (warming "three") |> Chart.withFigureLegend FigureLegendRight

let sharedLegendSurface: Extent<px> = { Width = 760.0<px>; Height = 280.0<px> }

/// A mosaic: one panel down the left, two stacked beside it whose y labels differ in
/// width, lettered in reading order. The spanning panel's plot runs from the top of (b)'s to the
/// bottom of (c)'s.
let mosaicFigure: Figure =
    let ts = Array.init 31 (fun i -> float i * 20.0<s>)
    let rise (k: float) = ts |> Array.map (fun t -> k * 1e-3<m> * (t / (t + 150.0<s>)))

    Chart.mosaic
        "AB;AC"
        [ 'A', warming "a panel over two rows"
          'B', Chart.lineIn U.second U.metre ts (rise 1.0)
          'C', Chart.lineIn U.second U.metre ts (rise 100.0) |> Chart.withYLabel "deflection" ]
    |> Chart.withPanelLetters LetterParen
    |> Chart.withTheme Theme.publication

let mosaicSurface: Extent<px> = { Width = 760.0<px>; Height = 420.0<px> }

/// P1 as matplotlib draws it: `subplots(2, 1, sharex=True,
/// height_ratios=[3, 1])`. One x, labelled under the residuals; the plots three to one and lined
/// up; the fit's x ticks kept, inside, without their labels.
let sharedFigure: Figure =
    let fit, residual = fitAndResiduals

    fit
    |> Chart.above residual
    |> Chart.shareX
    |> Chart.withRowHeights [| 3.0; 1.0 |]
    |> Chart.withPanelLetters LetterParen
    |> Chart.withTheme Theme.publication

let sharedSurface: Extent<px> = { Width = 480.0<px>; Height = 420.0<px> }

/// P3: a chamber's temperature on the left and its pressure on the right, against one
/// time. Each axis in its series' colour; one legend. Rational, with a stated wobble.
let twinFigure: Figure =
    let ts = Array.init 41 (fun i -> float i * 15.0<s>)
    let wobble = [| 0.4; -0.7; 0.9; 0.1; -0.3; -0.8; 0.6; 0.2; -0.5; 0.7; -0.1; -0.9; 0.3 |]
    let temperature = ts |> Array.map (fun t -> 300.0<K> + 60.0<K> * (t / (t + 150.0<s>)))
    let pressure = temperature |> Array.mapi (fun i tk -> (101.3 * float tk / 300.0 + 0.4 * wobble.[i % wobble.Length]) * 1e3<Pa>)

    Chart.lineIn U.second U.kelvin ts temperature
    |> Chart.withName "temperature"
    |> Chart.withRightAxis (Chart.lineIn U.second U.pascal ts pressure |> Chart.withName "pressure")
    |> Chart.withLegend LegendBottomRight
    |> Chart.withTheme Theme.publication

let twinSurface: Extent<px> = { Width = 480.0<px>; Height = 300.0<px> }

/// P2's spectrum with photon energy along the top, through E = hc/λ, beside a temperature
/// with °C along the right. Lorentzian lines, rational.
let secondaryFigure: Figure =
    let nm = 1e-9<m>
    let hc = 1.239841984e-6<eV * m>
    let lam = Array.init 301 (fun i -> (400.0 + float i) * nm)
    let line (centre: float) (height: float) (l: float<m>) = height / (1.0 + ((float (l / nm) - centre) / 1.5) ** 2.0)

    let spectrum =
        Chart.lineIn U.metre U.one lam (lam |> Array.map (fun l -> 0.03 + line 486.1 0.55 l + line 656.3 1.0 l))
        |> Chart.withTopAxisMapped U.electronvolt (fun (l: float<m>) -> hc / l) (fun (e: float<eV>) -> hc / e)

    let ts = Array.init 21 (fun i -> float i * 30.0<s>)

    let warming =
        Chart.lineIn U.second U.kelvin ts (ts |> Array.map (fun t -> 280.0<K> + 50.0<K> * (t / (t + 150.0<s>))))
        |> Chart.withRightAxisIn U.degreeCelsius

    spectrum |> Chart.beside warming |> Chart.withTheme Theme.publication

let secondarySurface: Extent<px> = { Width = 760.0<px>; Height = 300.0<px> }

/// A circle of 2 mm round an ellipse, drawn round because one millimetre is as long on y
/// as on x, beside a panel that keeps its rectangle. The rational parametrisation of the circle
///.
let aspectFigure: Figure =
    let ts = Array.init 41 (fun i -> -1.0 + 2.0 * float i / 40.0)

    // t from −1 to 1 is the right half, from the bottom round to the top; mirrored, the left half
    // comes back down to where it started.
    let circle (rx: float<m>) (ry: float<m>) =
        let right = ts |> Array.map (fun t -> rx * (1.0 - t * t) / (1.0 + t * t), ry * 2.0 * t / (1.0 + t * t))
        Array.append right (right |> Array.rev |> Array.map (fun (x, y) -> -x, y))

    let c = circle 2e-3<m> 2e-3<m>
    let e = circle 1.5e-3<m> 0.6e-3<m>

    let orbit =
        Chart.lineIn U.metre U.metre (Array.map fst c) (Array.map snd c)
        |> Chart.withName "circle"
        |> Chart.addLineIn U.metre U.metre (Array.map fst e) (Array.map snd e)
        |> Chart.withName "ellipse"
        |> Chart.withLegend LegendOutsideRight
        |> Chart.withEqualAspect

    let ts2 = Array.init 21 (fun i -> float i * 30.0<s>)
    let warming = Chart.lineIn U.second U.kelvin ts2 (ts2 |> Array.map (fun t -> 280.0<K> + 50.0<K> * (t / (t + 150.0<s>))))
    orbit |> Chart.beside warming |> Chart.withTheme Theme.publication

let aspectSurface: Extent<px> = { Width = 760.0<px>; Height = 300.0<px> }

/// A resonance with its peak drawn again in an inset, the zoom marked on the host. A
/// Lorentzian, rational.
let insetFigure: Figure =
    let hz = U.hertz
    let fs = Array.init 401 (fun i -> float i * 0.05<s^-1>)
    // A product rather than `** 2.0`: `Math.Pow` is not correctly rounded on every platform, and
    // under Node two of the inset's points came out a bit apart from .NET's.
    let resonance (f: float<s^-1>) =
        let d = (f - 10.0<s^-1>) / 0.3<s^-1>
        1e-3<m> / (1.0 + d * d)

    let peak = fs |> Array.filter (fun f -> f >= 9.0<s^-1> && f <= 11.0<s^-1>)

    Chart.lineIn hz U.metre fs (fs |> Array.map resonance)
    |> Chart.withYLabel "amplitude"
    // The inset's axes are the host's quantities, so its titles would only repeat them.
    |> Chart.withInset
        (0.58, 0.45, 0.96, 0.95)
        (Chart.lineIn hz U.metre peak (peak |> Array.map resonance)
         |> Chart.withAxesLook AxisUntitled)
    |> Chart.withInsetZoom
    |> Chart.withTheme Theme.publication

let insetSurface: Extent<px> = { Width = 560.0<px>; Height = 360.0<px> }

/// The figure surface. Larger than `surface` because a figure has margins, ticks and a legend to
/// fit, and a cramped one tests the collision ladder rather than the layout.
let figureSurface: Extent<px> = { Width = 480.0<px>; Height = 300.0<px> }

// ======================================================================================
// SCENES
//
// Defined as values rather than inline so the determinism suite can iterate over all of them
// without restating any of it.
// ======================================================================================

module Scenes =

    let private ink = Color.rgb 0.11 0.12 0.15
    let private accent = Color.rgb 0.16 0.38 0.86
    let private warm = Color.rgb 0.90 0.36 0.18

    let private rampStops =
        stops
            [ 0.0, Color.rgba 0.99 0.85 0.20 1.0
              0.5, Color.rgb 0.90 0.36 0.18
              1.0, Color.rgba 0.30 0.05 0.35 0.85 ]

    /// All four `PathSeg` cases, both `FillRule`s, and a stroked path with no fill — which is
    /// the case that goes wrong if `fill="none"` is ever omitted, because SVG's initial fill is
    /// black and every unfilled outline becomes a blob.
    let paths =
        Group
            [| Path(
                   [| MoveTo(pt 0.08 0.15)
                      LineTo(pt 0.28 0.15)
                      CubicTo(pt 0.36 0.15, pt 0.36 0.55, pt 0.28 0.55)
                      LineTo(pt 0.08 0.55)
                      ClosePath |],
                   Some(Stroke.solid ink 1.5<px>),
                   Some(Solid(Color.rgba 0.16 0.38 0.86 0.4)),
                   NonZero
               )
               // A five-pointed star: the shape whose interior differs between the two fill
               // rules, so the rule is actually visible in the rendered document.
               Path(
                   [| let cx, cy, r = 0.62, 0.36, 0.2

                      for i in 0..4 do
                          let a = -System.Math.PI / 2.0 + float i * 4.0 * System.Math.PI / 5.0
                          let p = pt (cx + r * cos a) (cy + r * sin a * 1.6)
                          yield (if i = 0 then MoveTo p else LineTo p)

                      yield ClosePath |],
                   Some(Stroke.solid warm 2.0<px>),
                   Some(Solid(Color.rgba 0.90 0.36 0.18 0.55)),
                   EvenOdd
               )
               // Stroked, unfilled.
               Path(
                   [| MoveTo(pt 0.05 0.85); CubicTo(pt 0.35 0.98, pt 0.65 0.72, pt 0.95 0.85) |],
                   Some
                       { Paint = Solid accent
                         Width = 3.0<px>
                         Dash = [||]
                         DashOffset = 0.0<px>
                         Cap = Round
                         Join = RoundJoin
                         MiterLimit = 4.0 },
                   None,
                   NonZero
               ) |]

    /// Anchors, baselines, weights, italics, XML escaping, and the leading/trailing whitespace
    /// that forces `xml:space="preserve"` — "tick labels padded with a space are a real thing".
    let textRuns =
        Group
            [| text "start" 0.05 0.9 AnchorStart BaselineAlphabetic 0.0
               text "middle" 0.5 0.9 AnchorMiddle BaselineAlphabetic 0.0
               text "end" 0.95 0.9 AnchorEnd BaselineAlphabetic 0.0
               text "hanging" 0.05 0.72 AnchorStart BaselineHanging 0.0
               text "central" 0.05 0.58 AnchorStart BaselineMiddle 0.0
               Text
                   { Text = "bold 700"
                     Tex = None
                     At = pt 0.05 0.44
                     Font = font 13.0 700 false
                     Paint = Solid ink
                     Anchor = AnchorStart
                     Baseline = BaselineAlphabetic
                     Rotation = 0.0<rad> }
               Text
                   { Text = "italic"
                     Tex = None
                     At = pt 0.5 0.44
                     Font = font 13.0 400 true
                     Paint = Solid warm
                     Anchor = AnchorStart
                     Baseline = BaselineAlphabetic
                     Rotation = 0.0<rad> }
               // Escaping: ampersand, angle brackets, quotes, and an astral-plane character.
               text "a & b < c > \"d\" 'e'" 0.05 0.28 AnchorStart BaselineAlphabetic 0.0
               text "kg·m·s⁻² · µm · Ω · Å" 0.05 0.16 AnchorStart BaselineAlphabetic 0.0
               text "  padded  " 0.05 0.05 AnchorStart BaselineAlphabetic 0.0 |]

    /// All seven `MarkerShape` cases, one batch each, so the shape table in `markerGeometry`
    /// is covered case by case. D5: shape is "the only redundant encoding channel for colour",
    /// so §9's colour-blind-safe scatter depends on every one of these being right.
    let markerShapes =
        let shapes =
            [ MarkCircle; MarkSquare; MarkDiamond; MarkTriangleUp; MarkTriangleDown; MarkCross; MarkPlus ]

        Group
            [| for i, shape in List.indexed shapes do
                   let x = 0.09 + float i * 0.135

                   yield
                       Markers
                           { Points = [| pt x 0.68 |]
                             Shape = shape
                             Size = 18.0<px>
                             Fill = Some(Solid(Color.rgba 0.16 0.38 0.86 0.75))
                             Stroke = Some(Stroke.solid ink 1.0<px>) }

                   // The same shape filled only, to prove Fill and Stroke are independent
                   // options and that a fill-only batch still draws (the twelve-vertex plus/cross
                   // outline exists for exactly this).
                   yield
                       Markers
                           { Points = [| pt x 0.32 |]
                             Shape = shape
                             Size = 14.0<px>
                             Fill = Some(Solid warm)
                             Stroke = None } |]

    /// A batch of many points: one shape definition, one group, one `<use>` per point. §5.1's
    /// "single biggest performance decision in the IR", made visible.
    let markerBatch =
        Markers
            { Points = Array.init 24 (fun i -> pt (0.05 + float i * 0.039) (0.5 + 0.35 * sin (float i * 0.5)))
              Shape = MarkCircle
              Size = 6.0<px>
              Fill = Some(Solid accent)
              Stroke = None }

    /// Both gradient kinds, plus a deliberate duplicate: the second linear gradient is
    /// identical to the first and must collapse to one `<defs>` entry, because `SvgDocument.Def`
    /// deduplicates on the rendered definition.
    let gradients =
        let linear =
            LinearGradient(pt 0.0 0.0, pt 1.0 1.0, rampStops)

        Group
            [| Scene.rect None (Some linear) { X0 = 0.04<nd>; Y0 = 0.55<nd>; X1 = 0.47<nd>; Y1 = 0.95<nd> }
               Scene.rect
                   (Some(Stroke.solid ink 1.0<px>))
                   (Some(RadialGradient(pt 0.75 0.75, 0.22<nd>, rampStops)))
                   { X0 = 0.53<nd>
                     Y0 = 0.55<nd>
                     X1 = 0.96<nd>
                     Y1 = 0.95<nd> }
               // Identical to the first: must reuse the same gradient id.
               Scene.rect None (Some linear) { X0 = 0.04<nd>; Y0 = 0.05<nd>; X1 = 0.47<nd>; Y1 = 0.45<nd> }
               // Gradient-painted text: an acknowledged corner in the backend.
               Text
                   { Text = "gradient text"
                     Tex = None
                     At = pt 0.75 0.25
                     Font = font 14.0 700 false
                     Paint = linear
                     Anchor = AnchorMiddle
                     Baseline = BaselineMiddle
                     Rotation = 0.0<rad> } |]

    /// Dash patterns, offsets, both non-default caps and both non-default joins, and a
    /// non-default miter limit — every branch of `writeStroke` that is not the SVG default.
    let dashes =
        let zig y =
            [| MoveTo(pt 0.05 y)
               LineTo(pt 0.3 (y + 0.08))
               LineTo(pt 0.55 (y - 0.08))
               LineTo(pt 0.95 y) |]

        Group
            [| Path(
                   zig 0.82,
                   Some
                       { Paint = Solid ink
                         Width = 2.0<px>
                         Dash = [| 6.0<px>; 3.0<px> |]
                         DashOffset = 0.0<px>
                         Cap = Butt
                         Join = Miter
                         MiterLimit = 4.0 },
                   None,
                   NonZero
               )
               Path(
                   zig 0.58,
                   Some
                       { Paint = Solid accent
                         Width = 3.0<px>
                         Dash = [| 1.0<px>; 4.0<px> |]
                         DashOffset = 2.5<px>
                         Cap = Round
                         Join = RoundJoin
                         MiterLimit = 4.0 },
                   None,
                   NonZero
               )
               Path(
                   zig 0.34,
                   Some
                       { Paint = Solid warm
                         Width = 4.0<px>
                         Dash = [| 10.0<px>; 2.0<px>; 2.0<px>; 2.0<px> |]
                         DashOffset = 1.0<px>
                         Cap = Square
                         Join = Bevel
                         MiterLimit = 4.0 },
                   None,
                   NonZero
               )
               // Miter limit only shows up when the join is a miter and the limit is not 4.
               Path(
                   zig 0.1,
                   Some
                       { Paint = Solid ink
                         Width = 5.0<px>
                         Dash = [||]
                         DashOffset = 0.0<px>
                         Cap = Butt
                         Join = Miter
                         MiterLimit = 1.5 },
                   None,
                   NonZero
               ) |]

    /// Clipping, including the empty clip path — which clips everything away, and which the
    /// backend emits faithfully rather than quietly reinterpreting.
    let clipping =
        let disc cx cy r =
            [| yield MoveTo(pt (cx + r) cy)
               for i in 1..48 do
                   let a = float i / 48.0 * 2.0 * System.Math.PI
                   yield LineTo(pt (cx + r * cos a) (cy + r * sin a))
               yield ClosePath |]

        Group
            [| Clip(
                   disc 0.3 0.5 0.22,
                   Group
                       [| Scene.rect None (Some(Solid accent)) { X0 = 0.1<nd>; Y0 = 0.3<nd>; X1 = 0.5<nd>; Y1 = 0.7<nd> }
                          Scene.polyline
                              (Stroke.solid Color.white 2.0<px>)
                              [| pt 0.1 0.35; pt 0.5 0.65 |] |]
               )
               // The same clip path again: deduplicated in <defs>.
               Clip(disc 0.3 0.5 0.22, Scene.rect None (Some(Solid(Color.rgba 1.0 1.0 1.0 0.25))) Rect.unit)
               Clip(
                   [||],
                   Scene.rect None (Some(Solid warm)) { X0 = 0.6<nd>; Y0 = 0.3<nd>; X1 = 0.9<nd>; Y1 = 0.7<nd> }
               ) |]

    /// `Keyed` and `Annotated`: every `SemanticRole`, an `aria-label`, `data-*` metadata, a
    /// duplicate data key (suffixed rather than dropped, because a repeated attribute is
    /// malformed XML), and two identical keys (resolved by appending `-2`).
    let keyedAndAnnotated =
        let mark y role label =
            Annotated(
                { Role = role
                  Label = label
                  Data = [| "value", "42"; "value", "43"; "series/id", "a&b" |] },
                Scene.polyline (Stroke.solid ink 1.0<px>) [| pt 0.06 y; pt 0.94 y |]
            )

        Group
            [| Keyed(Key "panel", mark 0.92 RoleSeries "measured series")
               Keyed(Key "panel", mark 0.80 RoleDatum "a single datum")
               Keyed(Key "9 starts with a digit", mark 0.68 RoleAxis "x axis")
               Keyed(Key "", mark 0.56 RoleLegend "legend")
               mark 0.44 RoleAnnotation "an annotation"
               // Decoration is aria-hidden, and a label on a hidden element is contradictory,
               // so the backend drops the label and keeps the data.
               mark 0.32 RoleDecoration "should not be emitted as a label"
               mark 0.20 (RoleOther "custom role") "custom" |]

    /// A 2x2 RGBA image with a transparent pixel, drawn without smoothing. Rows run top-first
    /// while `nd` is y-up, so the backend flips inside the destination box; a symmetric test
    /// image would hide that, so this one is deliberately asymmetric.
    let raster =
        Group
            [| Raster
                   { Image =
                       { Width = 2
                         Height = 2
                         Rgba =
                           [| 255uy; 0uy; 0uy; 255uy // top-left  red
                              0uy; 255uy; 0uy; 255uy // top-right green
                              0uy; 0uy; 255uy; 255uy // bottom-left  blue
                              255uy; 255uy; 0uy; 0uy |] } // bottom-right transparent
                     Bounds = { X0 = 0.1<nd>; Y0 = 0.15<nd>; X1 = 0.55<nd>; Y1 = 0.85<nd> }
                     Smooth = false }
               Raster
                   { Image =
                       { Width = 3
                         Height = 1
                         Rgba = [| 20uy; 20uy; 30uy; 255uy; 120uy; 40uy; 20uy; 200uy; 250uy; 220uy; 40uy; 255uy |] }
                     Bounds = { X0 = 0.62<nd>; Y0 = 0.35<nd>; X1 = 0.92<nd>; Y1 = 0.65<nd> }
                     Smooth = true } |]

    /// Nested `Transform`s composing into the root map, with `Group` carrying no element of its
    /// own. D15: no `transform` attribute is emitted for geometry, so what a reviewer reads in
    /// the diff is the already-composed device coordinates.
    let groupsAndTransforms =
        let unitSquare =
            Scene.rect (Some(Stroke.solid ink 1.0<px>)) (Some(Solid(Color.rgba 0.16 0.38 0.86 0.3))) { X0 = -0.1<nd>; Y0 = -0.1<nd>; X1 = 0.1<nd>; Y1 = 0.1<nd> }

        Group
            [| for i in 0..4 do
                   let a = float i * 0.3

                   yield
                       Transform(
                           Affine.compose (Affine.rotate<nd> (a * 1.0<rad>)) (Affine.translate (pt (0.2 + float i * 0.15) 0.5)),
                           Group [| unitSquare; Scene.polyline (Stroke.solid warm 1.0<px>) [| pt 0.0 0.0; pt 0.1 0.0 |] |]
                       ) |]

    /// Text rotation is a device-space typographic property.
    ///
    /// "Pushing the direction vector `(cos θ, sin θ)` through the CTM is geometrically faithful,
    /// but the nd→px map is anisotropic on any non-square surface: a requested 30° renders as
    /// 23.4° on 800×600, and as 16.1° on 400×200." The golden document records the emitted
    /// `rotate(...)` angles, so a regression to the direction-vector implementation shows up as
    /// a changed number rather than as a subtly wrong picture.
    let rotatedText =
        Group
            [| for i in 0..5 do
                   let deg = float i * 30.0
                   let rad = deg * System.Math.PI / 180.0

                   yield
                       Text
                           { Text = sprintf "%g deg" deg
                             Tex = None
                             At = pt (0.1 + float i * 0.16) 0.5
                             Font = font 11.0 400 false
                             Paint = Solid ink
                             Anchor = AnchorStart
                             Baseline = BaselineAlphabetic
                             Rotation = rad * 1.0<rad> }

               // The frame's own rotation contributes on top of the run's, taken from the CTM.
               yield
                   Transform(
                       Affine.rotateAbout (0.25<rad>) (pt 0.5 0.15),
                       text "rotated frame, upright run" 0.5 0.15 AnchorMiddle BaselineAlphabetic 0.0
                   ) |]

    /// A realistic axis composition: a real `Scale`, real ticks from `Ticks.linear`, real labels
    /// from `Axis.auto` including prefix selection, gridlines, a frame, a data series as one
    /// batched `Markers` node, and semantics on each part.
    ///
    /// This is the document a reviewer would actually look at in a pull request, and it is an
    /// integration test of Core, Units and the backend at once: if prefix selection, tick
    /// formatting, or the nd → px map changes, this file changes.
    let axisComposition =
        let xs = Scale.linear U.second (0.0<s>, 2.5<s>)
        let ys = Scale.linear U.metre (0.0<m>, 4.0e-9<m>)

        let xAxis = Axis.auto Unicode "t" xs
        let yAxis = Axis.auto Unicode "y" ys

        let panel: Rect<nd> =
            { X0 = 0.16<nd>
              Y0 = 0.16<nd>
              X1 = 0.97<nd>
              Y1 = 0.94<nd> }

        let toPanel (u: float<nd>) (v: float<nd>) =
            pt
                (float panel.X0 + float u * (float panel.X1 - float panel.X0))
                (float panel.Y0 + float v * (float panel.Y1 - float panel.Y0))

        let gridPaint = Stroke.solid (Color.rgba 0.0 0.0 0.0 0.12) 1.0<px>
        let axisPaint = Stroke.solid ink 1.0<px>

        let gridlines =
            Annotated(
                { Role = RoleDecoration
                  Label = ""
                  Data = [||] },
                Group
                    [| for t in xAxis.Ticks do
                           yield Scene.polyline gridPaint [| toPanel t.Position 0.0<nd>; toPanel t.Position 1.0<nd> |]
                       for t in yAxis.Ticks do
                           yield Scene.polyline gridPaint [| toPanel 0.0<nd> t.Position; toPanel 1.0<nd> t.Position |] |]
            )

        let ticksAndLabels =
            Annotated(
                { Role = RoleAxis
                  Label = xAxis.Title
                  Data = [| "unit", xAxis.UnitText |] },
                Group
                    [| for t in xAxis.Ticks do
                           let p = toPanel t.Position 0.0<nd>

                           yield
                               Scene.polyline
                                   axisPaint
                                   [| p; { X = p.X; Y = p.Y - 0.025<nd> } |]

                           yield text t.Label (float p.X) (float p.Y - 0.055) AnchorMiddle BaselineHanging 0.0
                       yield text xAxis.Title 0.565 0.03 AnchorMiddle BaselineHanging 0.0 |]
            )

        let yTicksAndLabels =
            Annotated(
                { Role = RoleAxis
                  Label = yAxis.Title
                  Data = [| "unit", yAxis.UnitText |] },
                Group
                    [| for t in yAxis.Ticks do
                           let p = toPanel 0.0<nd> t.Position

                           yield
                               Scene.polyline
                                   axisPaint
                                   [| p; { X = p.X - 0.02<nd>; Y = p.Y } |]

                           yield text t.Label (float p.X - 0.03) (float p.Y) AnchorEnd BaselineMiddle 0.0
                       yield
                           Transform(
                               Affine.identity<nd>,
                               text yAxis.Title 0.04 0.55 AnchorMiddle BaselineAlphabetic (System.Math.PI / 2.0)
                           ) |]
            )

        // A damped oscillation, projected through the real scales.
        let data =
            Array.init 40 (fun i ->
                let t = float i / 39.0 * 2.5<s>
                let y = 4.0e-9<m> * (0.5 + 0.45 * exp (-float t * 0.8) * sin (float t * 6.0))
                toPanel (xs.Forward t) (ys.Forward y))

        Keyed(
            Key "figure",
            Group
                [| Scene.rect (Some axisPaint) (Some(Solid(Color.rgb 0.99 0.99 1.0))) panel
                   gridlines
                   Clip(
                       [| MoveTo { X = panel.X0; Y = panel.Y0 }
                          LineTo { X = panel.X1; Y = panel.Y0 }
                          LineTo { X = panel.X1; Y = panel.Y1 }
                          LineTo { X = panel.X0; Y = panel.Y1 }
                          ClosePath |],
                       Annotated(
                           { Role = RoleSeries
                             Label = "displacement"
                             Data = [| "n", "40" |] },
                           Group
                               [| Scene.polyline (Stroke.solid accent 1.75<px>) data
                                  Markers
                                      { Points = data
                                        Shape = MarkDiamond
                                        Size = 5.0<px>
                                        Fill = Some(Solid warm)
                                        Stroke = None } |]
                       )
                   )
                   ticksAndLabels
                   yTicksAndLabels |]
        )

    /// Every one of the ten `Node` cases in a single document, asserted rather than asserted-by-
    /// eye. §5: "this type is small, closed, total" — ten cases, and the reference backend has
    /// to handle all ten.
    let allTenCases =
        Group
            [| Keyed(
                   Key "all-ten",
                   Annotated(
                       { Role = RoleSeries
                         Label = "everything"
                         Data = [| "cases", "10" |] },
                       Group
                           [| Transform(
                                  Affine.translate (pt 0.0 0.05),
                                  Clip(
                                      [| MoveTo(pt 0.02 0.02)
                                         LineTo(pt 0.98 0.02)
                                         LineTo(pt 0.98 0.9)
                                         LineTo(pt 0.02 0.9)
                                         ClosePath |],
                                      Group
                                          [| Path(
                                                 [| MoveTo(pt 0.05 0.2); CubicTo(pt 0.3 0.8, pt 0.6 0.05, pt 0.9 0.6) |],
                                                 Some(Stroke.solid accent 2.0<px>),
                                                 None,
                                                 NonZero
                                             )
                                             Markers
                                                 { Points = [| pt 0.2 0.4; pt 0.5 0.5; pt 0.8 0.6 |]
                                                   Shape = MarkSquare
                                                   Size = 8.0<px>
                                                   Fill = Some(Solid warm)
                                                   Stroke = Some(Stroke.solid ink 0.75<px>) }
                                             Raster
                                                 { Image =
                                                     { Width = 2
                                                       Height = 2
                                                       Rgba =
                                                         [| 200uy; 30uy; 30uy; 255uy; 30uy; 200uy; 30uy; 255uy
                                                            30uy; 30uy; 200uy; 255uy; 200uy; 200uy; 30uy; 128uy |] }
                                                   Bounds = { X0 = 0.6<nd>; Y0 = 0.68<nd>; X1 = 0.9<nd>; Y1 = 0.86<nd> }
                                                   Smooth = false }
                                             // D67, and the reason group opacity is a node
                                             // rather than an alpha on each fill: these two
                                             // rectangles *overlap*. `Opacity` composites the
                                             // pair and fades the result, so the overlap reads
                                             // like the rest of the group; folding 0.5 into
                                             // each fill instead paints the overlap twice and
                                             // it comes out darker.
                                             //
                                             // The three baselines are where that is legible.
                                             // SVG and Skia composite, TikZ advertises
                                             // `GroupOpacity = false` and gets the fold, so
                                             // `all-ten-nodes.tex` and `all-ten-nodes.svg`
                                             // disagree about exactly one rectangle-sized
                                             // region — which is what the capability costs,
                                             // stated in a file a reviewer can open.
                                             Scene.opacity
                                                 0.5
                                                 (Group
                                                     [| Scene.rect
                                                            None
                                                            (Some(Solid accent))
                                                            { X0 = 0.10<nd>
                                                              Y0 = 0.10<nd>
                                                              X1 = 0.30<nd>
                                                              Y1 = 0.26<nd> }
                                                        Scene.rect
                                                            None
                                                            (Some(Solid warm))
                                                            { X0 = 0.22<nd>
                                                              Y0 = 0.17<nd>
                                                              X1 = 0.42<nd>
                                                              Y1 = 0.33<nd> } |])
                                             text "all ten" 0.06 0.08 AnchorStart BaselineAlphabetic 0.0 |]
                                  )
                              ) |]
                   )
               ) |]

    /// A deliberately anisotropic 2:1 surface — where D13's rejected rotation implementation
    /// would have differed.
    let anisotropic: Extent<px> = { Width = 400.0<px>; Height = 200.0<px> }

    /// Room for a realistic axis composition to be legible.
    let wide: Extent<px> = { Width = 480.0<px>; Height = 320.0<px> }

    // ======================================================================================
    // M2 PHASE 6 — the rest of §9's geom list
    //
    // Two scenes rather than one, because the two halves are read for different things: the
    // band geoms are read for where their *edges* are, and the distribution geoms for whether a
    // summary is drawn correctly. Both go through `Geom.compile` rather than being hand-built,
    // so what a reviewer diffs is the geom compiler's output and not a restatement of it.
    // ======================================================================================

    /// A nine-point series on the unit square, so every coordinate in the baseline is the data
    /// value scaled by the surface and a wrong number can be read rather than reverse-engineered.
    let private wave: Series<1, 1> =
        let n = 9
        let x = Array.init n (fun i -> float i / float (n - 1))

        { Name = "wave"
          X = x
          Y = x |> Array.map (fun v -> 0.45 + 0.22 * sin (v * System.Math.PI * 1.5))
          XScale = Scale.linear U.one (0.0, 1.0)
          YScale = Scale.linear U.one (0.0, 1.0) }

    let private wavePts =
        Array.init wave.X.Length (fun i -> pt wave.X.[i] wave.Y.[i])

    let private geomStyle i =
        Geom.styleFor Theme.initial i |> Geom.withMarkerSize 5.0<px>

    let private drawn i (g: GeomOf<nd>) (pts: Vec2<nd>[]) =
        Geom.compile Coord.cartesian surface (geomStyle i) g pts

    /// `ribbon`, `step`, `segment`, `tile` and `text` in one picture.
    ///
    /// The band is drawn first and the staircase over it, which is the composition
    /// `Chart.line |> Chart.addRibbon` produces and the order a reviewer has to be able to see:
    /// a ribbon painted last hides the line it was drawn for.
    let phase6Bands =
        let low = wave.Y |> Array.map (fun v -> v - 0.12)
        let high = wave.Y |> Array.map (fun v -> v + 0.12)

        let labels =
            wave.Y |> Array.mapi (fun i v -> if i % 4 = 0 then sprintf "%.2f" v else "")

        Group
            [| drawn 2 (Geom.ribbon wave low high |> Geom.onSeries wave) wavePts
               drawn 0 (GeomStep StepAfter) wavePts
               // A tile grid along the bottom, at a size that tessellates exactly: nine tiles of
               // 1/9 filling the unit interval, so there is neither a seam nor an overlap and
               // nothing hangs off the surface — a scene has no panel to clip it.
               //
               // The corners come from the *series*, not from the points `compile` is handed —
               // `Geom.tile` spends the measures at construction — so the shifted centres go in
               // the series and the two must agree. That asymmetry is the one thing about this
               // geom that is easy to get wrong twice.
               (let centres = wave.X |> Array.map (fun x -> 1.0 / 18.0 + x * 8.0 / 9.0)

                let strip =
                    { wave with
                        X = centres
                        Y = Array.create centres.Length 0.08 }

                drawn 1 (Geom.tile (1.0 / 9.0) 0.09 strip |> Geom.onSeries strip) (centres |> Array.map (fun x -> pt x 0.08)))
               // Each point joined to the one below it on the axis — the geom read for its
               // direction, so both ends have to be right and not only the start.
               drawn 3 (Geom.segment wave wave.X (Array.create wave.X.Length 0.2) |> Geom.onSeries wave) wavePts
               drawn 0 (Geom.text labels) wavePts |]

    /// `boxplot` and `violin`, side by side over four evenly spaced bands.
    ///
    /// Both are compiled from real `Stat` output rather than from hand-written spans, so the
    /// baseline also pins the quartile definition and the KDE grid: a change to either shows up
    /// here as a diff before it shows up as a wrong figure.
    let phase6Distributions =
        let bands: Series<1, 1> =
            { Name = "bands"
              X = [| 0.0; 1.0; 2.0; 3.0 |]
              Y = Array.create 4 0.5
              XScale = Scale.linear U.one (-0.5, 3.5)
              // Wide enough for the KDE grid, which runs three bandwidths past the sample: the
              // outlier at 22.5 plus 3 x 1.2 is 26.1, and a scene has no panel to clip it.
              YScale = Scale.linear U.one (4.0, 28.0) }

        let bandPts =
            bands.X |> Array.map (fun x -> pt (float (bands.XScale.Forward x)) 0.5)

        let control = [| 12.1; 12.8; 13.4; 13.9; 14.2; 14.6; 15.1; 15.9; 22.5 |]
        let treated = [| 16.4; 17.0; 17.3; 17.9; 18.4; 18.8; 19.2; 19.9; 20.6 |]

        let summaries =
            [| Stat.summary U.one control
               Stat.summary U.one treated
               Stat.summary U.one control
               Stat.summary U.one treated |]

        // One stated bandwidth for every violin, which is what makes the four comparable — and
        // a stated one rather than Silverman's, because a golden master must not move when a
        // bandwidth rule is tuned.
        let densities =
            [| control; treated; control; treated |]
            |> Array.map (Stat.densityWith U.one 1.2 32)

        Group
            [| drawn 0 (Geom.boxplot 0.6 bands summaries |> Geom.onSeries bands) bandPts.[..1]
               drawn 1 (Geom.violin 0.8 bands densities |> Geom.onSeries bands) bandPts.[2..] |]

    /// Base name, scene, and the surface it is rendered at.
    ///
    /// The surface belongs in this table rather than in each test because there are now **two**
    /// backends rendering these scenes, and a golden pair is only worth having if both halves
    /// describe the same picture. Naming the extents once is what makes `paths.svg` and
    /// `paths.tex` comparable line by line.
    ///
    /// The name carries no extension, for the same reason.
    let all: (string * Node * Extent<px>) list =
        [ "paths", paths, surface
          "text", textRuns, surface
          "markers-shapes", markerShapes, surface
          "markers-batch", markerBatch, surface
          "gradients", gradients, surface
          "dashes", dashes, surface
          "clipping", clipping, surface
          "keyed-annotated", keyedAndAnnotated, surface
          "raster", raster, surface
          "groups-transforms", groupsAndTransforms, surface
          "rotated-text", rotatedText, anisotropic
          "axis-composition", axisComposition, wide
          "all-ten-nodes", allTenCases, surface
          "geoms-bands", phase6Bands, surface
          "geoms-distributions", phase6Distributions, surface ]

// ======================================================================================
// THE STATISTICS AND FIELD FIGURES
// ======================================================================================

module Hexbin =

    /// A seeded two-dimensional normal sample, by Box–Muller over `Rng`: x in metres with a
    /// spread of 2 m, y in seconds with a spread of 0.5 s.
    let sample (n: int) =
        let us, _ = Rng.units (2 * n) (Rng.seeded 7UL)

        Array.init n (fun i ->
            let a, b = us.[2 * i], us.[2 * i + 1]
            let r = sqrt (-2.0 * log (1.0 - a))
            r * cos (2.0 * System.Math.PI * b) * 2.0<m>, r * sin (2.0 * System.Math.PI * b) * 0.5<s>)
        |> Array.unzip

    let xs, ys = sample 2000
    let h = Stat.hexbin U.metre U.second xs ys

    let figure = Chart.ofHexbin h |> Chart.withTitle "A two-dimensional normal sample"

module Fields =

    let potential =
        let xs = Grid.linear -2.0<m> 2.0<m> 13
        let ys = Grid.linear -1.5<m> 1.5<m> 9

        Field.sampleScalar xs ys (fun p ->
            let d1 = Vec2.norm { X = p.X - 0.6<m>; Y = p.Y + 0.1<m> }
            let d2 = Vec2.norm { X = p.X + 0.6<m>; Y = p.Y - 0.1<m> }
            (log (float d2) - log (float d1)) * 1.0<V>)

    let fieldUnit = U.div U.volt U.metre

    let chargePair =
        let xs = Grid.linear -1.8<m> 1.8<m> 10
        let ys = Grid.linear -1.2<m> 1.2<m> 7

        Field.sampleScalar xs ys (fun p ->
            let d1 = Vec2.norm { X = p.X - 0.6<m>; Y = p.Y + 0.1<m> }
            let d2 = Vec2.norm { X = p.X + 0.6<m>; Y = p.Y - 0.1<m> }
            (log (float d2) - log (float d1)) * 1.0<V>)

    let eField =
        let g = Field.grad chargePair
        { g with U = Array.map (~-) g.U; W = Array.map (~-) g.W }

    let quiverFigure =
        Field.quiverBy U.metre U.metre fieldUnit eField
        |> Chart.withYLabel "y"
        |> Chart.withTitle "The field of two line charges"

    let streamlinePendulum =
        let flow: Flow<rad, rad / s, s> = fun th om -> struct (om, -9.81<1 / s ^ 2> * sin (float th) * 1.0<rad>)
        Field.sampleFlow (Grid.linear -6.5<rad> 6.5<rad> 53) (Grid.linear -9.0<rad / s> 9.0<rad / s> 37) flow

    let streamlinePortrait =
        Field.streamlinesWith 18.0<px> U.radian (U.div U.radian U.second) streamlinePendulum
        |> Chart.withTitle "A pendulum's phase portrait"

    let portraitPendulum (n: int) =
        let flow: Flow<rad, rad / s, s> = fun th om -> struct (om, -9.81<1 / s ^ 2> * sin (float th) * 1.0<rad>)
        Field.sampleFlow (Grid.linear -6.5<rad> 6.5<rad> n) (Grid.linear -9.0<rad / s> 9.0<rad / s> (n * 37 / 53)) flow

    let phasePortrait =
        Phase.portraitWith 18.0<px> U.radian (U.div U.radian U.second) (portraitPendulum 53)
        |> Chart.withTitle "A pendulum's phase portrait"

    let heatmapFigure =
        Field.heatmap U.metre U.metre U.volt potential
        |> Chart.overlay (Field.contours U.metre U.metre potential)
        |> Chart.withYLabel "y"
        |> Chart.withTitle "Two line charges"

/// Colour and categories: the colour axis, its norms and its bar, bins, the marker shapes, edges
/// and hatching, grouped and stacked bars, and contour labels.
module ColourAndCategories =

    let surface: Extent<px> = { Width = 560.0<px>; Height = 340.0<px> }

    let private grid (f: float -> float -> float) =
        let xs = Grid.linear -1.0<m> 1.0<m> 41
        ScalarGrid.sample xs xs (fun x y -> f (float x) (float y) * 1.0<K>)

    /// Two charge densities over decades of both signs: a symlog norm, one bar for both panels.
    let norms =
        let blob (s: float) (x: float) (y: float) =
            1000.0 * exp (-((x + 0.35) ** 2.0 + y * y) / (0.02 * s)) - 1000.0 * exp (-((x - 0.35) ** 2.0 + y * y) / 0.02)

        let panel (title: string) (s: float) =
            Field.heatmapWith Palette.redBlue false U.metre U.metre U.kelvin (grid (blob s))
            |> Chart.withColorSymlog 10.0 1.0
            |> Chart.withEqualAspect
            |> Chart.withPanelTitle title

        panel "even" 1.0 |> Chart.beside (panel "wide" 3.0) |> Chart.shareAxes |> Chart.shareColor

    /// A diverging ramp centred on zero over an uneven domain, its bar below, clipped at the top.
    let centre =
        Field.heatmapWith Palette.coolWarm false U.metre U.metre U.kelvin (grid (fun x y -> 3.0 * x + y - 0.5))
        |> Chart.withColorDomain U.kelvin -1.5<K> 2.5<K>
        |> Chart.withColorCentre U.kelvin 0.0<K>
        |> Chart.withColorbarBelow
        |> Chart.withColorbarLength 0.8

    /// Bands and binned station markers on one panel: one bar of six equal bins.
    let bins =
        // Arithmetic only, no `exp`: .NET and JavaScript round transcendental functions in their
        // own ways, and a band's edge would move by a last bit between them.
        let g = grid (fun x y -> 25.0 / (1.0 + 1.5 * (x * x + y * y)) * (1.0 + 0.6 * x))
        let edges = [| 0.0<K>; 1.0<K>; 2.0<K>; 5.0<K>; 10.0<K>; 20.0<K>; 50.0<K> |]
        let sx = [| -0.8<m>; -0.3<m>; 0.1<m>; 0.5<m>; 0.8<m> |]
        let sy = [| 0.6<m>; -0.5<m>; 0.2<m>; -0.7<m>; 0.4<m> |]
        let rain = [| 3.0<K>; 12.0<K>; 31.0<K>; 6.0<K>; 15.0<K> |]

        Field.bandsWith Theme.initial.Sequential edges U.metre U.metre U.kelvin g
        |> Chart.addScatterIn U.metre U.metre sx sy
        |> Chart.colorByIn U.kelvin rain
        |> Chart.withColorBins U.kelvin edges
        |> Chart.withEdge (Color.rgb 0.0 0.0 0.0) 0.8<px>

    /// All fourteen marker shapes: filled, hollow and edged.
    let markers =
        let shapes =
            [| MarkCircle; MarkSquare; MarkDiamond; MarkTriangleUp; MarkTriangleDown; MarkCross; MarkPlus
               MarkStar; MarkPentagon; MarkHexagon; MarkTriangleLeft; MarkTriangleRight; MarkVLine; MarkHLine |]

        let row (y: float) (style: Figure -> Figure) (shape: int) (fig: Figure) =
            fig
            |> Chart.addScatterIn U.second U.metre [| float shape * 1.0<s> |] [| y * 1.0<m> |]
            |> Chart.withMarker shapes.[shape]
            |> Chart.withStyle (Geom.withMarkerSize 12.0<px>)
            |> style

        let first = Chart.scatterIn U.second U.metre [| 0.0<s> |] [| 2.0<m> |] |> Chart.withMarker MarkCircle |> Chart.withStyle (Geom.withMarkerSize 12.0<px>)

        [ 1 .. shapes.Length - 1 ]
        |> List.fold (fun f i -> row 2.0 id i f) first
        |> fun f -> [ 0 .. shapes.Length - 1 ] |> List.fold (fun f i -> row 1.0 Chart.withHollow i f) f
        |> fun f -> [ 0 .. shapes.Length - 1 ] |> List.fold (fun f i -> row 0.0 (Chart.withEdge (Color.rgb 0.0 0.0 0.0) 1.0<px>) i f) f
        |> Chart.withYDomain -0.6 2.6

    /// Grouped bars with error bars and hatching, beside stacked horizontal bars with labels.
    let bars =
        let keys = [| "Si"; "Si"; "Ge"; "Ge"; "GaAs"; "GaAs" |]
        let groups = [| "300 K"; "77 K"; "300 K"; "77 K"; "300 K"; "77 K" |]
        let gaps = [| 1.12<J>; 1.17<J>; 0.66<J>; 0.74<J>; 1.42<J>; 1.51<J> |]

        let grouped =
            Chart.Category.barsByIn U.joule keys groups gaps
            |> Chart.withHatch (Hatch.ofPattern HatchPattern.Diagonal)
            |> Chart.Category.addErrorbarsByIn U.joule keys groups gaps (gaps |> Array.map (fun g -> g * 0.04))
            |> Chart.withLegend LegendTopLeft

        let stacked =
            Chart.Category.stackedByIn U.joule [| "a"; "a"; "b"; "b" |] [| "kinetic"; "potential"; "kinetic"; "potential" |] [| 2.0<J>; 1.0<J>; 1.5<J>; 2.5<J> |]
            |> Chart.horizontal

        grouped |> Chart.beside stacked

    /// Contour lines labelled in millimetres over a heatmap.
    let contourLabels =
        let xs = Grid.linear -1.0<m> 1.0<m> 41
        // Arithmetic only, for the reason `bins` gives.
        let g = ScalarGrid.sample xs xs (fun x y -> 0.03 / (1.0 + (float x * float x + float y * float y) / 0.3) * (1.0 + 0.3 * float x) * 1.0<m>)

        Field.heatmap U.metre U.metre U.metre g
        |> Chart.overlay (Field.contoursAt [ 0.005<m>; 0.01<m>; 0.02<m> ] U.metre U.metre g |> Field.withContourLabels U.metre)

/// Time axes, and the logit and asinh scales. No figure here uses a named zone or the machine's
/// own: their offsets come from the machine's tz data, and these are compared byte for byte under
/// Node, where the process's zone is set to differ from every one of them.
module Time =

    open System

    let surface: Extent<px> = { Width = 640.0<px>; Height = 360.0<px> }

    /// Seconds since 1970 of a UTC wall clock.
    let at (y: int) (mo: int) (d: int) (h: int) (mi: int) (s: int) =
        Time.ofDate (DateTime(y, mo, d, h, mi, s, DateTimeKind.Utc))

    /// A triangle wave between -1 and 1 with the given period in samples: exact decimals, no `sin`.
    let private wave (period: int) (i: int) =
        let k = ((i % period) + period) % period
        let half = float period / 2.0
        if float k < half then -1.0 + 2.0 * float k / half else 3.0 - 2.0 * float k / half

    /// Four days of a lab's temperature, hourly, in UTC.
    let daysFigure: Figure =
        let t0 = at 2026 3 27 0 0 0
        let ts = Array.init 97 (fun i -> t0 + float i * 3600.0<s>)
        let temp = Array.init 97 (fun i -> (293.0 + 1.5 * wave 24 (i + 6) + 0.0125 * float i) * 1.0<K>)

        Chart.lineIn U.second U.kelvin ts temp
        |> Chart.withXTime TimeZone.utc
        |> Chart.withYLabel "T"
        |> Chart.withTitle "Four days, in UTC"

    /// One afternoon at a fixed offset, with minor ticks every quarter of an hour.
    let offsetFigure: Figure =
        let zone = TimeZone.offset (1, 0)
        // 12:00 to 18:00 at UTC+01:00 is 11:00 to 17:00 UTC.
        let t0 = at 2026 6 12 11 0 0
        let ts = Array.init 73 (fun i -> t0 + float i * 300.0<s>)
        let power = Array.init 73 (fun i -> (40.0 + 12.0 * wave 36 i) * 1.0<W>)

        Chart.lineIn U.second U.watt ts power
        |> Chart.withXTime zone
        |> Chart.withXMinorTicks (MinorCalendar(15, CalendarUnit.Minute))
        |> Chart.withYLabel "P"
        |> Chart.withTitle "An afternoon at UTC+01:00"

    /// Decades, years and months: three spans of one record, each ticked at its own level.
    let yearsFigure: Figure =
        let yearly = Array.init 66 (fun i -> at (1960 + i) 7 1 0 0 0)
        let level = Array.init 66 (fun i -> (317.0 + 1.6 * float i + 0.01 * float (i * i)) * 1.0<1>)

        let monthly = Array.init 84 (fun i -> at (2019 + i / 12) (i % 12 + 1) 15 0 0 0)
        let monthlyLevel = Array.init 84 (fun i -> (410.0 + 0.2 * float i + 3.0 * wave 12 (i + 2)) * 1.0<1>)

        let daily = Array.init 270 (fun i -> at 2026 1 1 12 0 0 + float i * 86400.0<s>)
        let dailyLevel = Array.init 270 (fun i -> (424.0 + 0.008 * float i + 3.0 * wave 365 (i + 120)) * 1.0<1>)

        let panel (ts: float<s>[]) (vs: float<1>[]) (title: string) =
            Chart.lineIn U.second U.one ts vs
            |> Chart.withXTime TimeZone.utc
            |> Chart.withYLabel "CO₂ (ppm)"
            |> Chart.withPanelTitle title

        panel yearly level "decades"
        |> Chart.above (panel monthly monthlyLevel "years")
        |> Chart.above (panel daily dailyLevel "months")

    let yearsSurface: Extent<px> = { Width = 640.0<px>; Height = 720.0<px> }

    /// Tall enough that zero and ±1 A, nine-tenths of a unit apart in asinh against two and a
    /// third for each decade beyond, are all labelled.
    let asinhSurface: Extent<px> = { Width = 640.0<px>; Height = 520.0<px> }

    /// Forty milliseconds of a hundred-hertz triangle sampled at ten kilohertz.
    let subSecondFigure: Figure =
        let t0 = at 2026 3 27 13 0 0 + 0.12<s>
        let ts = Array.init 401 (fun i -> t0 + float i * 1e-4<s>)
        let v = Array.init 401 (fun i -> wave 100 i * 1.0<V>)

        Chart.lineIn U.second U.volt ts v
        |> Chart.withXTime TimeZone.utc
        |> Chart.withYLabel "U"
        |> Chart.withTitle "Forty milliseconds"

    /// A detection efficiency against threshold, on a logit axis from a thousandth to 0.999.
    let logitFigure: Figure =
        let thr = Array.init 81 (fun i -> (-4.0 + 0.1 * float i) * 1.0<V>)
        // A rational sigmoid, `0.5 + x / (2 (1 + |x|))` of `x = 8 v³`: from about a thousandth to
        // 0.999 over ±4 V, in arithmetic both runtimes round alike.
        let eff =
            thr
            |> Array.map (fun v ->
                let x = 8.0 * float v * float v * float v
                (0.5 + x / (2.0 * (1.0 + abs x))) * 1.0<1>)

        Chart.lineIn U.volt U.one thr eff
        |> Chart.withYLogit
        |> Chart.withYDomain 0.001 0.999
        |> Chart.withYLabel "efficiency"
        |> Chart.withTitle "Detection efficiency"

    /// A signed current over five decades, on an asinh axis one ampere wide.
    let asinhFigure: Figure =
        let thr = Array.init 81 (fun i -> (-4.0 + 0.1 * float i) * 1.0<V>)
        let current = thr |> Array.map (fun v -> (let x = float v in x * x * x * x * x * 30.0) * 1.0<A>)

        Chart.lineIn U.volt U.ampere thr current
        |> Chart.withYAsinh U.ampere 1.0<A>
        |> Chart.withYLabel "I"
        |> Chart.withTitle "Signed current"

/// A dense layer drawn as one image inside a vector figure: through the Skia pass in .NET, and
/// as vectors under Fable, which has no rasteriser; the canvas log and the wire hold the latter.
module Rasterized =

    let surface: Extent<px> = { Width = 320.0<px>; Height = 200.0<px> }

    /// A triangle wave between -1 and 1 of the given period: exact decimals, no `sin`.
    let private wave (period: int) (i: int) =
        let k = i % period
        let half = float period / 2.0
        if float k < half then -1.0 + 2.0 * float k / half else 3.0 - 2.0 * float k / half

    let figure: Figure =
        let xs = Array.init 400 (fun i -> wave 97 i * 1.0<m>)
        let ys = Array.init 400 (fun i -> (0.5 * wave 97 i + 0.6 * wave 31 (7 * i)) * 1.0<m>)

        Chart.scatterIn U.metre U.metre xs ys
        |> Chart.withOpacity 0.4
        |> Chart.withRasterized 48.0
        |> Chart.withName "dense"
        |> Chart.addLineIn U.metre U.metre [| -1.0<m>; 1.0<m> |] [| -0.5<m>; 0.5<m> |]
        |> Chart.withName "trend"
        |> Chart.withTitle "One layer as an image"

#if !FABLE_COMPILER
    /// The SVG through the pass, unantialiased so the pixels are Skia's rasteriser's coverage rule
    /// and nothing finer.
    let svg () =
        let options = { SkiaOptions.Default with Antialias = false }
        Chart.render (fun e n -> SvgBackend.render e (SkiaBackend.rasterizeMarkedWith options e n)) surface figure
#endif

/// M11b's marks: a mesh over uneven depths, a 2-D histogram, a triangulation's bands and edges,
/// stems, events, a schedule over a time axis and an image from an array. Every value is
/// arithmetic (no `exp`, `sin` or `pow`), so .NET and Node compute the same bits.
module GridsAndMarks =

    open System

    let surface: Extent<px> = { Width = 560.0<px>; Height = 340.0<px> }

    /// The fractional part of `i · a`: a low-discrepancy sequence in [0, 1) from arithmetic.
    let private frac (a: float) (i: int) =
        let v = float i * a
        v - floor v

    let private golden = 0.6180339887498949
    let private plastic = 0.7548776662466927

    /// P2's CTD: uneven depths, thirty days, a thermocline that moves; cells between stated edges.
    let mesh: Figure =
        let days = Array.init 31 (fun i -> float i * 1.0<d>)
        let depths = [| 0.0; 1.0; 2.0; 5.0; 10.0; 20.0; 50.0; 100.0; 200.0; 500.0 |] |> Array.map (fun z -> z * 1.0<m>)

        let values =
            [| for j in 0 .. depths.Length - 2 do
                   for i in 0 .. days.Length - 2 do
                       let z = (float depths.[j] + float depths.[j + 1]) / 2.0
                       let shift = 40.0 + 10.0 * (float (i % 10) / 5.0 - 1.0)
                       let u = (z - shift) / 12.0
                       yield (277.0 + 14.0 / (1.0 + u * u)) * 1.0<K> |]

        Chart.meshIn U.day U.metre U.kelvin days depths values
        |> Chart.withYReversed
        |> Chart.withXLabel "t"
        |> Chart.withYLabel "z"
        |> Chart.withColorLabel "T"
        |> Chart.withTitle "A mesh over uneven depths"

    /// 2 000 correlated points binned 24 × 24; the empty bins are not drawn.
    let hist2d: Figure =
        let x = Array.init 2000 (fun i -> (frac golden i + frac plastic (3 * i) - 1.0) * 1.0<V>)
        let y = Array.init 2000 (fun i -> (0.6 * float x.[i] + 0.5 * (frac plastic i - 0.5)) * 1.0<A>)

        Chart.hist2dWithIn U.volt U.ampere (24, 24) x y
        |> Chart.withTitle "A 2-D histogram"

    /// Forty probes on a plate, their Delaunay triangulation, bands of a peaked field, the edges
    /// over them.
    let tri: Figure =
        let px = Array.init 40 (fun i -> frac golden (i + 1) * 0.2<m>)
        let py = Array.init 40 (fun i -> frac plastic (i + 1) * 0.1<m>)

        let t =
            Array.map2
                (fun (x: float<m>) (y: float<m>) ->
                    let dx, dy = (float x - 0.07) / 0.04, (float y - 0.05) / 0.03
                    (300.0 + 40.0 / (1.0 + dx * dx + dy * dy)) * 1.0<K>)
                px
                py

        let mesh = TriMesh.delaunay px py

        Field.tribandsWith Palette.viridis [ 300.0<K>; 305.0<K>; 310.0<K>; 315.0<K>; 320.0<K>; 330.0<K>; 340.0<K> ] U.metre U.metre U.kelvin mesh t
        |> Chart.withColorLabel "T"
        |> Chart.overlay (Field.triplot U.metre U.metre mesh)
        |> Chart.withEqualAspect
        |> Chart.withTitle "Bands on a triangulation"

    /// An impulse response: stems from zero, one legend entry.
    let stem: Figure =
        let k = Array.init 25 (fun i -> float i * 1.0<s>)
        let signs = [| 1.0; 0.6; -0.2; -0.7; -0.5; 0.1; 0.5; 0.4 |]
        let mutable decay = 1.0

        let h =
            Array.init 25 (fun i ->
                let v = decay * signs.[i % signs.Length]
                decay <- decay * 0.85
                v * 1.0<V>)

        Chart.stemIn U.second U.volt k h
        |> Chart.withName "h"
        |> Chart.withTitle "Stems"

    /// Six spike trains in their rows.
    let events: Figure =
        let rows =
            [ for r in 1..6 ->
                  sprintf "unit %d" r, Seq.init (10 + 3 * r) (fun i -> frac golden (37 * r + i) * 2.0<s>) ]

        Chart.Category.eventsIn U.second rows |> Chart.withTitle "Events in rows"

    /// An instrument schedule over a UTC morning.
    let spans: Figure =
        let at (h: float) = Time.ofDate (DateTime(2026, 3, 29, 8, 0, 0, DateTimeKind.Utc)) + h * 3600.0<s>

        Chart.Category.spansIn
            U.second
            [ "laser", [ at 0.0, at 2.0; at 3.0, at 4.5 ]
              "camera", [ at 1.0, at 5.0; at 6.0, at 7.0 ]
              "shutter", [ at 0.5, at 1.0; at 2.0, at 7.0 ] ]
        |> Chart.withXTime TimeZone.utc
        |> Chart.withTitle "A schedule"

    /// An 8 × 6 array, row 0 at the top, as an image over 0–4 by 0–3 m.
    let imageArray: Figure =
        let rows = [ for r in 0..5 -> [ for c in 0..7 -> float (r * 8 + c) * 1.0<K> ] |> Seq.ofList ]
        let g = ScalarGrid.ofPixelRows PixelOrigin.Upper (0.0<m>, 4.0<m>) (0.0<m>, 3.0<m>) rows

        Field.heatmapWith Palette.viridis false U.metre U.metre U.kelvin g
        |> Chart.withColorLabel "T"
        |> Chart.withTitle "An image from an array"

/// **Films drawn on, as contact sheets**: a storyboard filmed in a 320 x 200 cell and five of its
/// frames, at fixed fractions, side by side. Every value is arithmetic, so Node draws .NET's bits.
module Films =

    open Marey.Storyboard

    let cell: Extent<px> = { Width = 320.0<px>; Height = 200.0<px> }
    let fractions = [| 0.15; 0.4; 0.65; 0.9; 1.0 |]
    let surface: Extent<px> = { Width = cell.Width * float fractions.Length; Height = cell.Height }

    let sheet (m: ITextMeasurer) (story: Story<unit>) : Node =
        let film = Film.ofStoryWith 16 m cell story
        let w = 1.0 / float fractions.Length

        fractions
        |> Array.mapi (fun i u ->
            let r: Rect<nd> = { X0 = float i * w * 1.0<nd>; Y0 = 0.0<nd>; X1 = float (i + 1) * w * 1.0<nd>; Y1 = 1.0<nd> }
            Transform(Affine.fromRects Rect.unit r, film.Frames.AtFraction u))
        |> Group

    let private drawnOn (step: Handle -> Step<unit>) (fig: Figure) =
        scene {
            let! f = draw fig
            do! step f |> over 2.0<s>
        }

    /// A step response with an overshoot, rational so that both runtimes agree.
    let private response (t: float) = 1.0 - (1.0 - 1.5 * t) / (1.0 + 2.0 * t * t * t)

    /// A model drawn on in data order under a band swept the same way, the measurements appearing
    /// one by one over them.
    let line: Story<unit> =
        let ts = Array.init 41 (fun i -> float i * 0.05)
        let measured = Array.init 11 (fun i -> float i * 0.2)

        Chart.areaIn U.second U.metre (ts |> Array.map (fun t -> t * 1.0<s>)) (ts |> Array.map (fun t -> response t * 1.0<m>))
        |> Chart.withOpacity 0.25
        |> Chart.addLineIn U.second U.metre (ts |> Array.map (fun t -> t * 1.0<s>)) (ts |> Array.map (fun t -> response t * 1.0<m>))
        |> Chart.addScatterIn
            U.second
            U.metre
            (measured |> Array.map (fun t -> t * 1.0<s>))
            (measured |> Array.mapi (fun i t -> (response t + 0.03 * float ((i * 7) % 5 - 2)) * 1.0<m>))
        |> drawnOn drawOn

    /// Bars grown from the baseline in turn, and a rule drawn along its length.
    let bars: Story<unit> =
        let xs = Array.init 8 (fun i -> float i * 1.0<s>)

        Chart.barIn U.second U.metre xs (xs |> Array.map (fun x -> (1.0 + float x * (8.0 - float x) * 0.25) * 1.0<m>))
        |> Chart.addHLine U.metre 3.0<m>
        |> drawnOn (drawOnWith 0.5)

    /// Closed shapes drawn by their borders, then filled; segments by arc length.
    let shapes: Story<unit> =
        let at (xs: float[]) (ys: float[]) = Array.map (fun x -> x * 1.0<m>) xs, Array.map (fun y -> y * 1.0<m>) ys
        let tx, ty = at [| 0.5; 2.5; 1.5 |] [| 0.5; 0.5; 2.2 |]
        let sx, sy = at [| 3.0; 4.6; 4.6; 3.0 |] [| 0.5; 0.5; 2.1; 2.1 |]
        let hx, hy = at [| 5.6; 6.4; 6.8; 6.4; 5.6; 5.2 |] [| 0.6; 0.6; 1.3; 2.0; 2.0; 1.3 |]
        let shapes = Chart.seriesIn "" U.metre U.metre [| 1.5<m>; 3.8<m>; 6.0<m> |] [| 1.2<m>; 1.3<m>; 1.3<m> |]

        Chart.ofSeries (GeomPolygon([| tx; sx; hx |] |> Array.map (Array.map float), [| ty; sy; hy |] |> Array.map (Array.map float))) shapes
        |> Chart.withEdge (Color.rgb 0.1 0.1 0.12) 1.5<px>
        |> Chart.addSegmentIn U.metre U.metre [| 0.5<m>; 3.0<m>; 5.2<m> |] [| 2.6<m>; 2.6<m>; 2.6<m> |] [| 2.5<m>; 4.6<m>; 6.8<m> |] [| 2.9<m>; 2.9<m>; 2.9<m> |]
        |> Chart.withXDomain 0.0 7.2
        |> Chart.withYDomain 0.0 3.2
        |> drawnOn (drawOnWith 0.3)

/// M12b's diagrams: a canvas of shapes, arrowheads, the physics marks, placement, and a cast
/// revealed part by part.
module Diagrams =

    open Marey.Storyboard

    let surface: Extent<px> = { Width = 640.0<px>; Height = 360.0<px> }
    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

    /// Every shape kind on a canvas edge to edge: a circle, an ellipse, an arc, a filled polygon,
    /// a rectangle, a path of a cubic, and a dot.
    let shapes: Figure =
        canvas
        |> Chart.addCircle U.metre U.metre (-1.4<m>, 0.5<m>) 0.4<m>
        |> Chart.addEllipse U.metre U.metre (-0.4<m>, 0.5<m>) 0.5<m> 0.3<m>
        |> Chart.addArc U.metre U.metre (0.7<m>, 0.4<m>) 0.4<m> 0.0<rad> 2.0<rad>
        |> Chart.addPolygon U.metre U.metre [ 1.2<m>; 1.8<m>; 1.5<m> ] [ 0.2<m>; 0.2<m>; 0.9<m> ]
        |> Chart.withStyle (Geom.withFillOpacity 0.4)
        |> Chart.addRect U.metre U.metre (-1.8<m>, -0.9<m>) (-1.0<m>, -0.3<m>)
        |> Chart.addPath
            U.metre
            U.metre
            [ MoveTo { X = -0.6<nd>; Y = -0.8<nd> }
              CubicTo({ X = -0.2<nd>; Y = 0.0<nd> }, { X = 0.4<nd>; Y = -1.0<nd> }, { X = 0.8<nd>; Y = -0.3<nd> }) ]
        |> Chart.addDot U.metre U.metre (1.4<m>, -0.6<m>) 6.0<px>

    /// Heads on a segment (both ends), on a line's last point, on an arrow and a vector, and on an
    /// annotation's arrow, in a plot with axes.
    let arrows: Figure =
        Chart.lineIn U.second U.metre [ 0.0<s>; 1.0<s>; 2.0<s>; 3.0<s> ] [ 0.2<m>; 0.9<m>; 1.1<m>; 1.6<m> ]
        |> Chart.withHead (Some(Geom.headFor 1.5<px>))
        |> Chart.addSegmentIn U.second U.metre [| 0.5<s> |] [| 1.8<m> |] [| 2.5<s> |] [| 1.8<m> |]
        |> Chart.withHead (Some { Geom.headFor 1.5<px> with At = HeadAtBoth })
        |> Chart.addArrow U.second U.metre (0.5<s>, 0.0<m>) (1.5<s>, 0.5<m>)
        |> Chart.addVector U.second U.metre (2.0<s>, 0.2<m>) (0.6<s>, 0.0<m>)
        |> Chart.annotate U.second U.metre 2.0<s> 1.1<m> "peak"
        |> Chart.withTextOffset 30.0<px> -30.0<px>
        |> Chart.withArrow ArrowStraight

    /// The six marks: a brace with its label, an angle and a right angle, a dimension with its
    /// prefixed length, a number line, a spring and a ground.
    let marks: Figure =
        canvas
        |> Chart.addBrace U.metre U.metre (-1.8<m>, 0.6<m>) (-0.6<m>, 0.6<m>) "L"
        |> Chart.addSegmentIn U.metre U.metre [| 0.0<m>; 0.0<m> |] [| 0.2<m>; 0.2<m> |] [| 0.8<m>; 0.6<m> |] [| 0.2<m>; 0.75<m> |]
        |> Chart.addAngle U.metre U.metre (0.0<m>, 0.2<m>) (0.8<m>, 0.2<m>) (0.6<m>, 0.75<m>) "α"
        |> Chart.addSegmentIn U.metre U.metre [| 1.2<m>; 1.2<m> |] [| 0.2<m>; 0.2<m> |] [| 1.8<m>; 1.2<m> |] [| 0.2<m>; 0.8<m> |]
        |> Chart.addAngle U.metre U.metre (1.2<m>, 0.2<m>) (1.8<m>, 0.2<m>) (1.2<m>, 0.8<m>) ""
        |> Chart.addDimension U.metre U.metre (-1.8<m>, -0.1<m>) (-1.8<m> + 0.0042<m>, -0.1<m>)
        |> Chart.addDimension U.metre U.metre (-1.2<m>, -0.1<m>) (-0.2<m>, -0.1<m>)
        |> Chart.addNumberLine U.metre U.metre (0.2<m>, -0.2<m>) (1.5<m>, -0.2<m>) U.second (0.0<s>, 0.004<s>) "t"
        |> Chart.addSpring U.metre U.metre (-1.8<m>, -0.7<m>) (-0.4<m>, -0.7<m>) 6
        |> Chart.addGround U.metre U.metre (0.0<m>, -0.9<m>) (1.8<m>, -0.9<m>)

    /// Labels placed against an arrow on its four sides, one aligned to its top edge, and three
    /// arranged in a row.
    let placement: Figure =
        let label (text: string) (fig: Figure) = fig |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ text ]

        canvas
        |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.3<m>) (0.4<m>, 0.4<m>)
        |> Chart.withName "F"
        |> label "right" |> Chart.nextTo "F" Side.Right 8.0<px>
        |> label "left" |> Chart.nextTo "F" Side.Left 8.0<px>
        |> label "above" |> Chart.nextTo "F" Side.Above 4.0<px>
        |> label "below" |> Chart.nextTo "F" Side.Below 4.0<px>
        // Aligned only across: its x is its own data's, its top on the arrow's top.
        |> Chart.addTextIn U.metre U.metre [ 1.3<m> ] [ 0.0<m> ] [ "top edge" ]
        |> Chart.alignTo "F" Edge.Top
        |> Chart.addTextIn U.metre U.metre [ 0.9<m> ] [ -0.8<m> ] [ "one" ]
        |> Chart.withName "a"
        |> label "two" |> Chart.withName "b"
        |> label "three" |> Chart.withName "c"
        |> Chart.arrange [ "a"; "b"; "c" ] Side.Right 6.0<px>

    /// A plane of (−4, 4) × (−2.25, 2.25) by 1 m, a vector from the origin to (2, 1) labelled
    /// beside it, and a dot.
    let plane: Figure =
        Chart.plane U.metre U.metre (-4.0<m>, 4.0<m>) (-2.25<m>, 2.25<m>) 1.0<m> 1.0<m>
        |> Chart.addVector U.metre U.metre (0.0<m>, 0.0<m>) (2.0<m>, 1.0<m>)
        |> Chart.withName "v"
        |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "v = (2, 1)" ]
        |> Chart.nextTo "v" Side.Right 6.0<px>
        |> Chart.withColor Color.black
        |> Chart.addDot U.metre U.metre (-2.0<m>, -1.0<m>) 5.0<px>

    /// A cast staged hidden and revealed in turn: ground, a block, a force grown from its tail and
    /// its label, then indicated.
    let castReveal: Story<unit> =
        let fig =
            Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-0.625<m>, 0.625<m>)
            |> Chart.addGround U.metre U.metre (-0.9<m>, -0.3<m>) (0.9<m>, -0.3<m>)
            |> Chart.withName "ground"
            |> Chart.addRect U.metre U.metre (-0.25<m>, -0.3<m>) (0.25<m>, 0.1<m>)
            |> Chart.withName "block"
            |> Chart.addVector U.metre U.metre (0.25<m>, -0.1<m>) (0.4<m>, 0.0<m>)
            |> Chart.withName "push"
            |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "F" ]
            |> Chart.nextTo "push" Side.Above 4.0<px>
            |> Chart.withName "label"

        scene {
            let! h = stage fig
            do! reveal (h.Layer "ground") |> over 0.4<s>
            do! reveal (h.Layer "block") |> over 0.4<s>
            do! growFrom (h.Layer "push") |> over 0.6<s>
            do! reveal (h.Layer "label") |> over 0.2<s>
            do! indicate (h.Layer "push") |> over 0.4<s>
        }

/// Every SVG baseline, by file name without the extension, and how to render it.
/// Every golden's scene, the figures compiled against a measurer: what a backend other than SVG
/// draws (the GPU's gate 6, the canvas's gate 13).
let scenesWith (m: ITextMeasurer) : (string * Extent<px> * Node) list =
    let wide = Chart.size 480.0 300.0
    let fig name extent f = name, extent, Chart.toSceneWith m extent f

    [ for name, node, extent in Scenes.all -> name, extent, node ]
    @ [ fig "figure" figureSurface figure
        fig "figure-category" figureSurface categoryFigure
        fig "figure-channels" figureSurface channelFigure
        fig "figure-colorbar" figureSurface colorbarFigure
        fig "figure-boxplot" figureSurface boxplotFigure
        fig "figure-heatmap" figureSurface heatmapFigure
        fig "figure-image" figureSurface imageFigure
        fig "figure-log" figureSurface logFigure
        fig "figure-hexbin" wide Hexbin.figure
        fig "figure-field-heatmap" wide Fields.heatmapFigure
        fig "figure-field-quiver" wide Fields.quiverFigure
        fig "figure-field-streamlines" wide Fields.streamlinePortrait
        fig "figure-field-portrait" wide Fields.phasePortrait
        fig "figure-rules" rulesSurface rulesFigure
        fig "figure-annotate" annotateSurface annotateFigure
        fig "figure-ticks" ticksSurface ticksFigure
        fig "figure-publication" publicationSurface publicationFigure
        fig "figure-legends" legendsSurface legendsFigure
        fig "figure-legend-shared" sharedLegendSurface sharedLegendFigure
        fig "figure-mosaic" mosaicSurface mosaicFigure
        fig "figure-shared" sharedSurface sharedFigure
        fig "figure-twin" twinSurface twinFigure
        fig "figure-secondary" secondarySurface secondaryFigure
        fig "figure-aspect" aspectSurface aspectFigure
        fig "figure-inset" insetSurface insetFigure
        fig "figure-color-norms" ColourAndCategories.surface ColourAndCategories.norms
        fig "figure-color-centre" ColourAndCategories.surface ColourAndCategories.centre
        fig "figure-color-bins" ColourAndCategories.surface ColourAndCategories.bins
        fig "figure-markers" ColourAndCategories.surface ColourAndCategories.markers
        fig "figure-bars" ColourAndCategories.surface ColourAndCategories.bars
        fig "figure-contour-labels" ColourAndCategories.surface ColourAndCategories.contourLabels
        fig "figure-time-days" Time.surface Time.daysFigure
        fig "figure-time-offset" Time.surface Time.offsetFigure
        fig "figure-time-years" Time.yearsSurface Time.yearsFigure
        fig "figure-time-sub-second" Time.surface Time.subSecondFigure
        fig "figure-logit" Time.surface Time.logitFigure
        fig "figure-asinh" Time.asinhSurface Time.asinhFigure
        fig "figure-rasterized" Rasterized.surface Rasterized.figure
        fig "figure-mesh" GridsAndMarks.surface GridsAndMarks.mesh
        fig "figure-hist2d" GridsAndMarks.surface GridsAndMarks.hist2d
        fig "figure-tri" GridsAndMarks.surface GridsAndMarks.tri
        fig "figure-stem" GridsAndMarks.surface GridsAndMarks.stem
        fig "figure-events" GridsAndMarks.surface GridsAndMarks.events
        fig "figure-spans" GridsAndMarks.surface GridsAndMarks.spans
        fig "figure-image-array" GridsAndMarks.surface GridsAndMarks.imageArray
        "film-draw-on-line", Films.surface, Films.sheet m Films.line
        "film-draw-on-bars", Films.surface, Films.sheet m Films.bars
        "film-create-shape", Films.surface, Films.sheet m Films.shapes
        fig "figure-canvas-shapes" Diagrams.surface Diagrams.shapes
        fig "figure-arrows" Diagrams.surface Diagrams.arrows
        fig "figure-marks" Diagrams.surface Diagrams.marks
        fig "figure-placement" Diagrams.surface Diagrams.placement
        fig "figure-plane" Diagrams.surface Diagrams.plane
        "film-cast-reveal", Films.surface, Films.sheet m Diagrams.castReveal ]

let svg: (string * (unit -> string)) list =
    let wide = Chart.size 480.0 300.0
    let figureAt extent fig = fun () -> Chart.render SvgBackend.render extent fig

    [ for name, node, extent in Scenes.all -> name, (fun () -> SvgBackend.render extent node) ]
    @ [ "figure", figureAt figureSurface figure
        "figure-category", figureAt figureSurface categoryFigure
        "figure-channels", figureAt figureSurface channelFigure
        "figure-colorbar", figureAt figureSurface colorbarFigure
        "figure-boxplot", figureAt figureSurface boxplotFigure
        "figure-heatmap", figureAt figureSurface heatmapFigure
        "figure-image", figureAt figureSurface imageFigure
        "figure-log", figureAt figureSurface logFigure
        "figure-hexbin", figureAt wide Hexbin.figure
        "figure-field-heatmap", figureAt wide Fields.heatmapFigure
        "figure-field-quiver", figureAt wide Fields.quiverFigure
        "figure-field-streamlines", figureAt wide Fields.streamlinePortrait
        "figure-field-portrait", figureAt wide Fields.phasePortrait
        "figure-rules", figureAt rulesSurface rulesFigure
        "figure-annotate", figureAt annotateSurface annotateFigure
        "figure-ticks", figureAt ticksSurface ticksFigure
        "figure-publication", figureAt publicationSurface publicationFigure
        "figure-legends", figureAt legendsSurface legendsFigure
        "figure-legend-shared", figureAt sharedLegendSurface sharedLegendFigure
        "figure-mosaic", figureAt mosaicSurface mosaicFigure
        "figure-shared", figureAt sharedSurface sharedFigure
        "figure-twin", figureAt twinSurface twinFigure
        "figure-secondary", figureAt secondarySurface secondaryFigure
        "figure-aspect", figureAt aspectSurface aspectFigure
        "figure-inset", figureAt insetSurface insetFigure
        "figure-color-norms", figureAt ColourAndCategories.surface ColourAndCategories.norms
        "figure-color-centre", figureAt ColourAndCategories.surface ColourAndCategories.centre
        "figure-color-bins", figureAt ColourAndCategories.surface ColourAndCategories.bins
        "figure-markers", figureAt ColourAndCategories.surface ColourAndCategories.markers
        "figure-bars", figureAt ColourAndCategories.surface ColourAndCategories.bars
        "figure-contour-labels", figureAt ColourAndCategories.surface ColourAndCategories.contourLabels
        "figure-time-days", figureAt Time.surface Time.daysFigure
        "figure-time-offset", figureAt Time.surface Time.offsetFigure
        "figure-time-years", figureAt Time.yearsSurface Time.yearsFigure
        "figure-time-sub-second", figureAt Time.surface Time.subSecondFigure
        "figure-logit", figureAt Time.surface Time.logitFigure
        "figure-asinh", figureAt Time.asinhSurface Time.asinhFigure
        "figure-mesh", figureAt GridsAndMarks.surface GridsAndMarks.mesh
        "figure-hist2d", figureAt GridsAndMarks.surface GridsAndMarks.hist2d
        "figure-tri", figureAt GridsAndMarks.surface GridsAndMarks.tri
        "figure-stem", figureAt GridsAndMarks.surface GridsAndMarks.stem
        "figure-events", figureAt GridsAndMarks.surface GridsAndMarks.events
        "figure-spans", figureAt GridsAndMarks.surface GridsAndMarks.spans
        "figure-image-array", figureAt GridsAndMarks.surface GridsAndMarks.imageArray
        "film-draw-on-line", (fun () -> SvgBackend.render Films.surface (Films.sheet TextMeasure.approx Films.line))
        "film-draw-on-bars", (fun () -> SvgBackend.render Films.surface (Films.sheet TextMeasure.approx Films.bars))
        "film-create-shape", (fun () -> SvgBackend.render Films.surface (Films.sheet TextMeasure.approx Films.shapes))
        "figure-canvas-shapes", figureAt Diagrams.surface Diagrams.shapes
        "figure-arrows", figureAt Diagrams.surface Diagrams.arrows
        "figure-marks", figureAt Diagrams.surface Diagrams.marks
        "figure-placement", figureAt Diagrams.surface Diagrams.placement
        "figure-plane", figureAt Diagrams.surface Diagrams.plane
        "film-cast-reveal", (fun () -> SvgBackend.render Films.surface (Films.sheet TextMeasure.approx Diagrams.castReveal)) ]
#if !FABLE_COMPILER
    @ [ "figure-rasterized", Rasterized.svg ]
#endif
