namespace Marey.UnitsOfMeasure

open System
open Marey

/// **The unit-required mode**: `open Marey.UnitsOfMeasure`, and every chart takes a witness
/// per axis, checked at compile time.
///
/// ```fsharp
/// open Marey
/// open Marey.UnitsOfMeasure
///
/// let t = U.second.Of ts                 // a Q<s>: the values and their witness
/// let x = 0.5 * g * t * t                 // g a Quantity<m/s^2>; x is a Q<m>
///
/// Chart.line t x                          // the witnesses come with the values
/// |> Chart.addScatterIn U.second U.metre tGate xGate   // the form for values without one
/// |> Chart.withTitle "Free fall"
/// ```
///
/// On the pattern of Flips' `Flips.UnitsOfMeasure`: a module named as the core's, so that F#,
/// which resolves `Chart.x` across every `Chart` in scope with the latest open first, finds the
/// data entry here and everything else — the combinators, the arrangement, the output — in the
/// core. Nothing is duplicated but the door. Each function here is the core's measure-generic
/// implementation, reached directly.
///
/// ### The shadows
///
/// `float` is `float<1>`, so plain arrays type-check against either mode, and a unit-optional
/// call written here would compile and draw an axis with no unit — the one failure this mode
/// exists to make impossible. So each unit-optional constructor is shadowed below by a value of
/// the same name marked obsolete-as-error: under this `open`, `Chart.Line(xs, ys)` does not
/// compile, and says which spelling to use instead. A shadowing *type* would not do it, because
/// F# merges the members of two types of one name. `Marey.Chart.Line(…)`, written out, still
/// reaches the core, for the file that means it.
///
/// `SurfaceTests`' coverage gate holds the two lists together: every unit-optional member has a
/// curried counterpart here and a shadow.
[<RequireQualifiedAccess>]
module Chart =

    /// A typed series over linear scales with 5% breathing room. The last point at which the
    /// measures are alive on this path.
    let seriesIn (name: string) (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Series<'ux, 'uy> =
        Marey.Chart.series name ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `seriesIn` with the witnesses the series carry.
    let series (name: string) (x: Q<'ux>) (y: Q<'uy>) : Series<'ux, 'uy> =
        seriesIn name x.Unit y.Unit x y


    let lineIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.line ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `lineIn` with the witnesses the series carry.
    let line (x: Q<'ux>) (y: Q<'uy>) : Figure =
        lineIn x.Unit y.Unit x y


    /// Scatter. **One `Markers` node for the whole series**, however many points — batching,
    /// the single biggest performance decision in the IR. Verifiable with `Scene.count`.
    let scatterIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.scatter ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `scatterIn` with the witnesses the series carry.
    let scatter (x: Q<'ux>) (y: Q<'uy>) : Figure =
        scatterIn x.Unit y.Unit x y


    let areaIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.area ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `areaIn` with the witnesses the series carry.
    let area (x: Q<'ux>) (y: Q<'uy>) : Figure =
        areaIn x.Unit y.Unit x y

    /// **Stacked areas** (matplotlib's `stackplot`): each named series filled on the ones before
    /// it, one layer and one legend entry each, the legend top-down.
    let stackAreaIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (series: seq<string * seq<float<'uy>>>) : Figure =
        Marey.Chart.stackArea ux uy (Array.ofSeq x) (series |> Seq.map (fun (n, ys) -> n, Array.ofSeq ys) |> Array.ofSeq)

    /// `stackAreaIn` with the witnesses the series carry.
    let stackArea (x: Q<'ux>) (series: seq<string * Q<'uy>>) : Figure =
        let series = Array.ofSeq series

        if series.Length = 0 then
            invalidArg "series" "Marey: a stacked area needs at least one series."

        stackAreaIn x.Unit (snd series.[0]).Unit x (series |> Array.map (fun (n, q) -> n, q :> seq<float<'uy>>))


    /// Bars from zero — see `withZero`. The y domain is the data's, widened to reach the
    /// baseline the marks are measured from.
    let barIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.bar ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `barIn` with the witnesses the series carry.
    let bar (x: Q<'ux>) (y: Q<'uy>) : Figure =
        barIn x.Unit y.Unit x y

    /// Stems from zero to each point, a marker at each tip (matplotlib's `stem`): one layer, one
    /// legend entry. `withStemBaseline` moves where they start.
    let stemIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.stem ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `stemIn` with the witnesses the series carry.
    let stem (x: Q<'ux>) (y: Q<'uy>) : Figure =
        stemIn x.Unit y.Unit x y


    /// Error bars with symmetric uncertainties.
    ///
    /// `err` is `float('uy)[]` — the same measure as `y`. An uncertainty in the wrong unit does
    /// not compile, which is the whole thesis applied to the one place experimental data most
    /// often gets it wrong. The y domain is taken over `y ± err`, so the caps are inside the
    /// panel rather than clipped by it.
    let errorbarIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (err: seq<float<'uy>>) : Figure =
        Marey.Chart.errorbar ux uy (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq err)

    /// `errorbarIn` with the witnesses the series carry.
    let errorbar (x: Q<'ux>) (y: Q<'uy>) (err: Q<'uy>) : Figure =
        errorbarIn x.Unit y.Unit x y (Q.convert y.Unit err)


    /// A staircase: the same points as `line`, with the claim that nothing happened between
    /// them.
    ///
    /// The default is `StepAfter` — the value holds from each sample until the next — which is
    /// what a sampled-and-held signal, a counter and a piecewise-constant control input all do.
    /// `stepWith` states the other two.
    let stepIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.step ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `stepIn` with the witnesses the series carry.
    let step (x: Q<'ux>) (y: Q<'uy>) : Figure =
        stepIn x.Unit y.Unit x y


    let stepWithIn (align: StepAlign) (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.stepWith align ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `stepWithIn` with the witnesses the series carry.
    let stepWith (align: StepAlign) (x: Q<'ux>) (y: Q<'uy>) : Figure =
        stepWithIn align x.Unit y.Unit x y


    /// A filled band between two y series — a confidence interval, an envelope, a min/max
    /// spread.
    ///
    /// The band and nothing else. `Chart.line … |> Chart.addRibbon …` is the fit-with-interval
    /// figure, and the order matters: the band is added second and drawn over the line, so it
    /// wants the theme's fill opacity, which it has.
    let ribbonIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (low: seq<float<'uy>>) (high: seq<float<'uy>>) : Figure =
        Marey.Chart.ribbon ux uy (Array.ofSeq x) (Array.ofSeq low) (Array.ofSeq high)

    /// `ribbonIn` with the witnesses the series carry.
    let ribbon (x: Q<'ux>) (low: Q<'uy>) (high: Q<'uy>) : Figure =
        ribbonIn x.Unit low.Unit x low (Q.convert low.Unit high)


    /// Tiles of a stated size, centred on the given points — the heatmap geom.
    ///
    /// Both sizes are in the data's own units, so a cell 0.5 s wide and 2 K tall is written as
    /// `0.5&lt;s&gt;` and `2.0&lt;K&gt;` and cannot be transposed: the compiler will not accept
    /// a width in kelvin. What makes the tiles *mean* anything is a colour channel —
    /// `Chart.tile … |> Chart.colorBy U.kelvin temps`, which is what `Chart.heatmap` is.
    let tileIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (w: float<'ux>)
        (h: float<'uy>)
        (x: seq<float<'ux>>)
        (y: seq<float<'uy>>)
        : Figure =
        Marey.Chart.tile ux uy w h (Array.ofSeq x) (Array.ofSeq y)

    /// `tileIn` with the witnesses the series carry.
    let tile (w: float<'ux>) (h: float<'uy>) (x: Q<'ux>) (y: Q<'uy>) : Figure =
        tileIn x.Unit y.Unit w h x y


    /// An RGBA image placed in data space — a micrograph under its scale bar, a map under a
    /// track, a reference plate beside a measurement.
    ///
    /// The box is given in the axes' own units, so the image lands where the data says it does
    /// and the axes label themselves from the witnesses as they do for anything else. `smooth`
    /// is bilinear interpolation: `false` is right for anything whose pixels are measurements,
    /// where smoothing invents values that were never recorded.
    ///
    /// **This is the only thing in Marey that produces a `Raster`**, and until it existed
    /// `renderWithAssets` had no customer — a facility nobody reads, which is why the two
    /// ship together. `Chart.heatmap` is *tiles*, not a raster, and always was.
    ///
    /// Both backends draw it: SVG inlines a `data:` URI, and TikZ writes a sidecar `.png`
    /// through `TikzBackend.renderToFileWithAssets`. `TikzBackend.render` returns a bare string
    /// and so cannot carry the sidecar; it degrades the image away rather than emitting an
    /// `\\includegraphics` of a file nobody wrote.
    ///
    /// The domain is the box, unpadded, on the same rule as a tessellation's: an image
    /// partitions the region it covers, and a margin past its edge draws part of that region as
    /// if the image did not cover it.
    let image
        (ux: U<'ux>)
        (uy: U<'uy>)
        (img: Image)
        (x0: float<'ux>)
        (y0: float<'uy>)
        (x1: float<'ux>)
        (y1: float<'uy>)
        (smooth: bool)
        : Figure =
        Marey.Chart.image ux uy img x0 y0 x1 y1 smooth

    /// A line from each `(x0, y0)` to the matching `(x1, y1)` — a displacement, an edge of a
    /// graph, a before-and-after pair.
    ///
    /// Both ends are inside the domain, which is the one thing a caller cannot fix afterwards:
    /// a segment whose far end is off the panel is clipped to a line pointing at nothing.
    let segmentIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: seq<float<'ux>>)
        (y0: seq<float<'uy>>)
        (x1: seq<float<'ux>>)
        (y1: seq<float<'uy>>)
        : Figure =
        Marey.Chart.segment ux uy (Array.ofSeq x0) (Array.ofSeq y0) (Array.ofSeq x1) (Array.ofSeq y1)

    /// `segmentIn` with the witnesses the series carry.
    let segment (x0: Q<'ux>) (y0: Q<'uy>) (x1: Q<'ux>) (y1: Q<'uy>) : Figure =
        segmentIn x0.Unit y0.Unit x0 y0 (Q.convert x0.Unit x1) (Q.convert y0.Unit y1)


    /// Labels at stated positions — an annotated point, a named landmark, a value printed on
    /// its own mark.
    ///
    /// `Chart.addLabels` is the form that labels a series already on the figure, and is what
    /// most callers want; this one is for text that is the whole layer.
    let textIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (labels: seq<string>) : Figure =
        Marey.Chart.text ux uy (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq labels)

    /// `textIn` with the witnesses the series carry.
    let text (x: Q<'ux>) (y: Q<'uy>) (labels: seq<string>) : Figure =
        textIn x.Unit y.Unit x y labels

    /// `textIn` added to the last panel as a layer of its own, as a diagram's labels are: one
    /// label at a point, then `Chart.nextTo` to keep it beside a part (M12b).
    let addTextIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (labels: seq<string>) (fig: Figure) : Figure =
        Marey.Chart.add (textIn ux uy x y labels) fig

    /// `addTextIn` with the witnesses the series carry.
    let addText (x: Q<'ux>) (y: Q<'uy>) (labels: seq<string>) (fig: Figure) : Figure =
        addTextIn x.Unit y.Unit x y labels fig

    /// **Formulas** at stated positions, from TeX sources, each centred on its point:
    /// `Chart.formulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$e^{i\\pi} + 1 = 0$" ]`.
    ///
    /// Compiled with a measurer that typesets (`ITypesetter`, `TexTypesetter` in
    /// `Marey.Tools.Tex`), a formula is drawn as its outline and laid out by its true box, so a
    /// label `nextTo` it sits beside its ink, and each `\mpart{name}{…}` in it is a part a
    /// storyboard can name (`h.Part "name"`). With any other measurer it is drawn as its plain
    /// text and carries its source, for the TikZ backend or `Typeset.scene` to set.
    let formulaIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (sources: seq<string>) : Figure =
        Marey.Chart.formula ux uy (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq sources)

    /// `formulaIn` with the witnesses the series carry.
    let formula (x: Q<'ux>) (y: Q<'uy>) (sources: seq<string>) : Figure =
        formulaIn x.Unit y.Unit x y sources

    /// `formulaIn` added to the last panel as a layer of its own.
    let addFormulaIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (sources: seq<string>) (fig: Figure) : Figure =
        Marey.Chart.add (formulaIn ux uy x y sources) fig

    /// `addFormulaIn` with the witnesses the series carry.
    let addFormula (x: Q<'ux>) (y: Q<'uy>) (sources: seq<string>) (fig: Figure) : Figure =
        addFormulaIn x.Unit y.Unit x y sources fig


    /// Add a second (third, …) series to the last panel.
    ///
    /// The panel's axes are then shared: `Figure.unify` unions the domains at compile time and
    /// rebuilds every layer's scale over the union. It also checks that the added series has the
    /// *same physical dimension* as the existing ones and raises if not — the one runtime
    /// dimensional check in the library, and it is runtime only because the two series have
    /// already crossed the rank-2 existential and F# can no longer compare their measures.
    let addLineIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addLine ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addLineIn` with the witnesses the series carry.
    let addLine (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addLineIn x.Unit y.Unit x y fig


    let addScatterIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addScatter ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addScatterIn` with the witnesses the series carry.
    let addScatter (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addScatterIn x.Unit y.Unit x y fig

    let addStemIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addStem ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addStemIn` with the witnesses the series carry.
    let addStem (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addStemIn x.Unit y.Unit x y fig


    let addAreaIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addArea ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addAreaIn` with the witnesses the series carry.
    let addArea (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addAreaIn x.Unit y.Unit x y fig


    let addErrorbarIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (err: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addErrorbar ux uy (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq err) fig

    /// `addErrorbarIn` with the witnesses the series carry.
    let addErrorbar (x: Q<'ux>) (y: Q<'uy>) (err: Q<'uy>) (fig: Figure) : Figure =
        addErrorbarIn x.Unit y.Unit x y (Q.convert y.Unit err) fig


    let addStepIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addStep ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addStepIn` with the witnesses the series carry.
    let addStep (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addStepIn x.Unit y.Unit x y fig


    /// Add a band between two y series to the last panel — the interval around a fit that was
    /// already drawn.
    ///
    /// It goes in the palette like any other added series, so a band added to a line comes out
    /// in the *next* colour rather than the line's. That is deliberate and matches
    /// `addErrorbar`: the two arrays are a second thing that was measured, and a caller who
    /// means it as a shading of the first says so with `Chart.withStyle`.
    let addRibbonIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x: seq<float<'ux>>)
        (low: seq<float<'uy>>)
        (high: seq<float<'uy>>)
        (fig: Figure)
        : Figure =
        Marey.Chart.addRibbon ux uy (Array.ofSeq x) (Array.ofSeq low) (Array.ofSeq high) fig

    /// `addRibbonIn` with the witnesses the series carry.
    let addRibbon (x: Q<'ux>) (low: Q<'uy>) (high: Q<'uy>) (fig: Figure) : Figure =
        addRibbonIn x.Unit low.Unit x low (Q.convert low.Unit high) fig


    let addSegmentIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: seq<float<'ux>>)
        (y0: seq<float<'uy>>)
        (x1: seq<float<'ux>>)
        (y1: seq<float<'uy>>)
        (fig: Figure)
        : Figure =
        Marey.Chart.addSegment ux uy (Array.ofSeq x0) (Array.ofSeq y0) (Array.ofSeq x1) (Array.ofSeq y1) fig

    /// `addSegmentIn` with the witnesses the series carry.
    let addSegment (x0: Q<'ux>) (y0: Q<'uy>) (x1: Q<'ux>) (y1: Q<'uy>) (fig: Figure) : Figure =
        addSegmentIn x0.Unit y0.Unit x0 y0 (Q.convert x0.Unit x1) (Q.convert y0.Unit y1) fig

    // ---- Canvases and shapes (M12b) -------------------------------------------------------

    /// **A canvas**: a panel of free objects in data coordinates in a unit, drawn edge to edge.
    /// Hidden axes, one unit as long on y as on x, and the stated domain the least it shows
    /// (it widens about its centre to fill an extent of another shape). A manim frame is
    /// `Chart.canvas U.one U.one (-7.1, 7.1) (-4.0, 4.0)`. What is added to it does not widen it.
    let canvas (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux> * float<'ux>) (y: float<'uy> * float<'uy>) : Figure =
        Marey.Chart.canvas ux uy x y

    /// **A plane**: a canvas with a grid line at every multiple of `dx` across and of `dy` up,
    /// and the axes drawn through the origin (manim's `NumberPlane`). The grid is a layer named
    /// "grid" and the axes one named "axes", so `withColor` after it recolours the axes and a
    /// storyboard can `reveal "axes"`. `Chart.plane U.metre U.metre (-3.0<m>, 3.0<m>)
    /// (-2.0<m>, 2.0<m>) 1.0<m> 1.0<m>` is a plane of one metre squares.
    let plane (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux> * float<'ux>) (y: float<'uy> * float<'uy>) (dx: float<'ux>) (dy: float<'uy>) : Figure =
        Marey.Chart.plane ux uy x y dx dy

    /// A circle of radius `r`, in x's unit, about a point: round on a canvas or any equal-aspect
    /// panel. Outlined; `Chart.withStyle (Geom.withFillOpacity 0.3)` fills it.
    let circle (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) : Figure =
        Marey.Chart.circle ux uy centre r

    /// `circle`, drawn on the last panel of `fig`.
    let addCircle (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (fig: Figure) : Figure =
        Marey.Chart.addCircle ux uy centre r fig

    /// An ellipse about a point, its radii along the axes, each in its axis's unit.
    let ellipse (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (rx: float<'ux>) (ry: float<'uy>) : Figure =
        Marey.Chart.ellipse ux uy centre rx ry

    let addEllipse (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (rx: float<'ux>) (ry: float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addEllipse ux uy centre rx ry fig

    /// Part of a circle of radius `r` about a point, from the angle `start` by `sweep`, which
    /// turns from x towards y when positive. Open: stroked, never filled.
    let arc (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (start: float<rad>) (sweep: float<rad>) : Figure =
        Marey.Chart.arc ux uy centre r start sweep

    let addArc (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (start: float<rad>) (sweep: float<rad>) (fig: Figure) : Figure =
        Marey.Chart.addArc ux uy centre r start sweep fig

    /// A closed polygon through its vertices.
    let polygon (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.polygon ux uy (Array.ofSeq x) (Array.ofSeq y)

    let addPolygon (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addPolygon ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// A rectangle between two opposite corners.
    let rect (ux: U<'ux>) (uy: U<'uy>) (corner: float<'ux> * float<'uy>) (opposite: float<'ux> * float<'uy>) : Figure =
        Marey.Chart.rect ux uy corner opposite

    let addRect (ux: U<'ux>) (uy: U<'uy>) (corner: float<'ux> * float<'uy>) (opposite: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addRect ux uy corner opposite fig

    /// **Any outline**: `PathSeg`s whose points are read in the axes' own numbers (x in `ux`,
    /// y in `uy`), not the surface's. Filled when it is closed and a fill opacity is set.
    let path (ux: U<'ux>) (uy: U<'uy>) (segments: seq<PathSeg>) : Figure =
        Marey.Chart.path ux uy (Array.ofSeq segments)

    let addPath (ux: U<'ux>) (uy: U<'uy>) (segments: seq<PathSeg>) (fig: Figure) : Figure =
        Marey.Chart.addPath ux uy (Array.ofSeq segments) fig

    /// A dot at a point, its radius on the page: the same size at any domain, as a marker.
    let dot (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (radius: float<px>) : Figure =
        Marey.Chart.dot ux uy at radius

    let addDot (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (radius: float<px>) (fig: Figure) : Figure =
        Marey.Chart.addDot ux uy at radius fig

    /// An arrow from one point to another, its head at the second, sized on the page
    /// (`Geom.headFor`; `Chart.withHead` changes it).
    let arrow (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        Marey.Chart.arrow ux uy from ``to``

    let addArrow (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addArrow ux uy from ``to`` fig

    /// **A vector**: an arrow from a point by a displacement in the axes' units, as a force or a
    /// velocity is drawn where it acts.
    let vector (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (by: float<'ux> * float<'uy>) : Figure =
        Marey.Chart.vector ux uy at by

    let addVector (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (by: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addVector ux uy at by fig

    // ---- Marks (M12b) ---------------------------------------------------------------------

    /// **A brace** from one point to another, its tip 8 px to the right of that direction on
    /// the page (below a brace drawn left to right), its label beyond the tip.
    /// `Chart.withMarkSize` sets the depth.
    let brace (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (label: string) : Figure =
        Marey.Chart.brace ux uy from ``to`` label

    let addBrace (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (label: string) (fig: Figure) : Figure =
        Marey.Chart.addBrace ux uy from ``to`` label fig

    /// **A brace under a layer**: across the last panel's layer named `key` (`Chart.withName`),
    /// along its lowest point, its label below. The layer's extent is its data, known when the
    /// brace is added: its points, a segment's ends, a shape's outline.
    let addBraceUnder (key: string) (label: string) (fig: Figure) : Figure = Marey.Chart.addBraceUnder key label fig

    /// **An angle** at a vertex, from the ray through `a` to the ray through `b` the shorter
    /// way round: an arc 18 px out, or a square corner when it is right on the page, and its
    /// label beyond the arc's middle ("" for none).
    let angle (ux: U<'ux>) (uy: U<'uy>) (vertex: float<'ux> * float<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) (label: string) : Figure =
        Marey.Chart.angle ux uy vertex a b label

    let addAngle (ux: U<'ux>) (uy: U<'uy>) (vertex: float<'ux> * float<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) (label: string) (fig: Figure) : Figure =
        Marey.Chart.addAngle ux uy vertex a b label fig

    /// **A dimension line** between two points, heads at both ends and its length beside its
    /// middle, written in its unit with the prefix an axis would choose: `4.2 mm` from 0 to
    /// 0.0042 m. Along a slant both axes need one dimension. `Chart.withMarkSize` offsets it.
    let dimension (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        Marey.Chart.dimension ux uy from ``to``

    let addDimension (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addDimension ux uy from ``to`` fig

    /// **A number line**: an axis drawn as an object from one point to another, over `range`
    /// in a unit of its own, ticked, labelled and titled by the axis compiler.
    let numberLine
        (ux: U<'ux>)
        (uy: U<'uy>)
        (from: float<'ux> * float<'uy>)
        (``to``: float<'ux> * float<'uy>)
        (v: U<'v>)
        (range: float<'v> * float<'v>)
        (label: string)
        : Figure =
        Marey.Chart.numberLine ux uy from ``to`` v range label

    let addNumberLine
        (ux: U<'ux>)
        (uy: U<'uy>)
        (from: float<'ux> * float<'uy>)
        (``to``: float<'ux> * float<'uy>)
        (v: U<'v>)
        (range: float<'v> * float<'v>)
        (label: string)
        (fig: Figure)
        : Figure =
        Marey.Chart.addNumberLine ux uy from ``to`` v range label fig

    /// **A spring** of `coils` coils between two points, 10 px across.
    let spring (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (coils: int) : Figure =
        Marey.Chart.spring ux uy from ``to`` coils

    let addSpring (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (coils: int) (fig: Figure) : Figure =
        Marey.Chart.addSpring ux uy from ``to`` coils fig

    /// **A ground**: a line between two points, hatched 8 px deep on its side (below a ground
    /// drawn left to right).
    let ground (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        Marey.Chart.ground ux uy from ``to``

    let addGround (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.addGround ux uy from ``to`` fig


    /// A histogram of a sample, binned by Freedman–Diaconis.
    let histogramIn (u: U<'u>) (xs: seq<float<'u>>) : Figure = Marey.Chart.histogram u (Array.ofSeq xs)

    /// `histogramIn` with the witnesses the series carry.
    let histogram (xs: Q<'u>) : Figure =
        histogramIn xs.Unit xs


    /// A histogram of a sample with a stated bin count.
    let histogramWithIn (u: U<'u>) (bins: int) (xs: seq<float<'u>>) : Figure = Marey.Chart.histogramWith u bins (Array.ofSeq xs)

    /// `histogramWithIn` with the witnesses the series carry.
    let histogramWith (bins: int) (xs: Q<'u>) : Figure =
        histogramWithIn xs.Unit bins xs


    /// A Gaussian kernel density estimate of a sample, at Silverman's bandwidth.
    let densityIn (u: U<'u>) (xs: seq<float<'u>>) : Figure = Marey.Chart.density u (Array.ofSeq xs)

    /// `densityIn` with the witnesses the series carry.
    let density (xs: Q<'u>) : Figure =
        densityIn xs.Unit xs


    /// The empirical CDF of a sample, drawn as the step function it is.
    let ecdfIn (u: U<'u>) (xs: seq<float<'u>>) : Figure = Marey.Chart.ecdf u (Array.ofSeq xs)

    /// `ecdfIn` with the witnesses the series carry.
    let ecdf (xs: Q<'u>) : Figure =
        ecdfIn xs.Unit xs


    /// Add a least-squares fit of y against x to the last panel, as a two-point line over the
    /// range of the data.
    ///
    /// **The slope is not returned, and that is the stats' split rather than an omission.** The fit
    /// is a number — `float<'uy/'ux>`, and for a displacement against a time that is a velocity
    /// the caller can bind, print, and do arithmetic with. Handing it back through a `Figure`
    /// would mean packing it into an existential to get it out of this function, so a caller
    /// who wants the number calls `Stat.regression` and keeps it typed; this draws it.
    ///
    /// ```fsharp
    /// let fit = Stat.regression U.second U.metre ts xs
    /// let v: float<m/s> = fit.Slope
    /// Chart.scatter U.second U.metre ts xs |> Chart.addFit U.second U.metre ts xs
    /// ```
    let addFitIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addFit ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addFitIn` with the witnesses the series carry.
    let addFit (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addFitIn x.Unit y.Unit x y fig


    /// Add a loess smooth of y against x to the last panel: R's defaults, span 0.75 and a local
    /// quadratic, at 80 points over the data's range. `Stat.loess` returns the curve itself.
    let addLoessIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addLoess ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addLoessIn` with the witnesses the series carry.
    let addLoess (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addLoessIn x.Unit y.Unit x y fig


    /// `addLoess` with a stated span: the fraction of the points each local fit uses.
    let addLoessWithIn (span: float) (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) (fig: Figure) : Figure =
        Marey.Chart.addLoessWith span ux uy (Array.ofSeq x) (Array.ofSeq y) fig

    /// `addLoessWithIn` with the witnesses the series carry.
    let addLoessWith (span: float) (x: Q<'ux>) (y: Q<'uy>) (fig: Figure) : Figure =
        addLoessWithIn span x.Unit y.Unit x y fig


    /// The least-squares line through `(x, y)`, on its own: what `addFit` draws, as a figure that
    /// `add` can put over the data.
    let fitIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.fit ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `fitIn` with the witnesses the series carry.
    let fit (x: Q<'ux>) (y: Q<'uy>) : Figure =
        fitIn x.Unit y.Unit x y


    /// The loess smooth of `(x, y)`, on its own — see `fit`.
    let loessIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.loess ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `loessIn` with the witnesses the series carry.
    let loess (x: Q<'ux>) (y: Q<'uy>) : Figure =
        loessIn x.Unit y.Unit x y


    let loessWithIn (span: float) (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.loessWith span ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `loessWithIn` with the witnesses the series carry.
    let loessWith (span: float) (x: Q<'ux>) (y: Q<'uy>) : Figure =
        loessWithIn span x.Unit y.Unit x y


    /// **Colour by a quantity**, over a named ramp.
    ///
    /// The witness is an argument for the same reason it is one on `Chart.line`: `float<K>` is
    /// `float` at runtime, and something has to hand the library the evidence exactly once.
    /// What it buys is the same thing it buys on an axis — the colorbar labels itself `T [K]`,
    /// picks its own prefix, and its ticks are the axis compiler's.
    ///
    /// The domain is the data's own range, **unpadded**: an axis pads so that the extreme
    /// points are not on the frame, and a colour ramp has no frame to sit on — padding it would
    /// simply throw away both ends of the ramp.
    let colorByWithIn (ramp: Ramp) (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.colorByWith ramp u (Array.ofSeq values) fig

    /// `colorByWithIn` with the witnesses the series carry.
    let colorByWith (ramp: Ramp) (values: Q<'u>) (fig: Figure) : Figure =
        colorByWithIn ramp values.Unit values fig


    /// `colorByWith` over the theme's sequential ramp — viridis-family, perceptually ordered
    /// and lightness-monotone, so it survives greyscale printing.
    let colorByIn (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.colorBy u (Array.ofSeq values) fig

    /// `colorByIn` with the witnesses the series carry.
    let colorBy (values: Q<'u>) (fig: Figure) : Figure =
        colorByIn values.Unit values fig


    /// **State a continuous colour channel's domain** rather than taking its values' range: the
    /// most recent layer's colour scale runs from `lo` to `hi`, in `u`, and a value beyond either
    /// end takes the ramp's end colour.
    ///
    /// For two figures that must share a colour scale, and for a film whose colours should mean
    /// a stated range rather than the union of its sampled frames. `u` need not be the
    /// channel's own unit, only of its dimension: the ends are converted. A different dimension,
    /// or an angle against no angle, raises, as `Figure.unify` does for an axis. When
    /// either is `U.unspecified` there is nothing to check or convert, and the ends are used as
    /// given.
    let withColorDomain (u: U<'u>) (lo: float<'u>) (hi: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withColorDomain u lo hi fig

    /// **Size by a quantity**, between two device diameters.
    ///
    /// Interpolated in area rather than in diameter, because area is what the eye reads off a
    /// disc. Size is the weakest of the channels for accurate reading, so it is the one to
    /// reach for last: the key it produces is three marks in the legend, not a bar.
    /// **A heatmap**: one tile per row, sized to the grid's own pitch, coloured by a third
    /// quantity.
    ///
    /// Three witnesses and three measures, and the middle one is what a heatmap usually gets
    /// wrong: `z` has its own unit, so the colorbar labels itself `T [K]` off the same witness
    /// the values were declared with, and a `z` handed the x array does not compile.
    ///
    /// The cell size is derived rather than asked for, because it is a property of the grid and
    /// not a choice: the smallest positive gap between two x values is the column pitch, and a
    /// tile that size tessellates. `Chart.tile` takes the size for the case where the grid is
    /// irregular and the caller knows what the cells are.
    let heatmapIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (uz: U<'uz>)
        (x: seq<float<'ux>>)
        (y: seq<float<'uy>>)
        (z: seq<float<'uz>>)
        : Figure =
        Marey.Chart.heatmap ux uy uz (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq z)

    /// `heatmapIn` with the witnesses the series carry.
    let heatmap (x: Q<'ux>) (y: Q<'uy>) (z: Q<'uz>) : Figure =
        heatmapIn x.Unit y.Unit z.Unit x y z


    /// `ofHexbin` over `Stat.hexbinWith across`.
    let hexbinWithIn (ux: U<'ux>) (uy: U<'uy>) (across: int) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.hexbinWith ux uy across (Array.ofSeq x) (Array.ofSeq y)

    /// `hexbinWithIn` with the witnesses the series carry.
    let hexbinWith (across: int) (x: Q<'ux>) (y: Q<'uy>) : Figure =
        hexbinWithIn x.Unit y.Unit across x y


    /// `ofHexbin` over `Stat.hexbin`: 24 hexagons across.
    let hexbinIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.hexbin ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `hexbinIn` with the witnesses the series carry.
    let hexbin (x: Q<'ux>) (y: Q<'uy>) : Figure =
        hexbinIn x.Unit y.Unit x y

    /// **A mesh** (matplotlib's `pcolormesh`): a rectangle per cell between stated edges, `nx +
    /// 1` along x and `ny + 1` along y, coloured by `values.[j * nx + i]`; the counts are checked.
    /// A NaN cell is not drawn. Vector; `withRasterized` makes a large one an image.
    let meshIn
        (ux: U<'ux>)
        (uy: U<'uy>)
        (uv: U<'uv>)
        (xEdges: seq<float<'ux>>)
        (yEdges: seq<float<'uy>>)
        (values: seq<float<'uv>>)
        : Figure =
        Marey.Chart.mesh ux uy uv (Array.ofSeq xEdges) (Array.ofSeq yEdges) (Array.ofSeq values)

    /// `meshIn` with the witnesses the edges and values carry.
    let mesh (xEdges: Q<'ux>) (yEdges: Q<'uy>) (values: Q<'uv>) : Figure =
        meshIn xEdges.Unit yEdges.Unit values.Unit xEdges yEdges values

    /// **A 2-D histogram** (matplotlib's `hist2d`): `ofBin2d` over `Stat.bin2d`, as many bins
    /// each way as a 1-D histogram of that axis takes. Empty bins are not drawn;
    /// `withDensity` reads the colours as a density.
    let hist2dIn (ux: U<'ux>) (uy: U<'uy>) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.hist2d ux uy (Array.ofSeq x) (Array.ofSeq y)

    /// `hist2dIn` with the witnesses the series carry.
    let hist2d (x: Q<'ux>) (y: Q<'uy>) : Figure =
        hist2dIn x.Unit y.Unit x y

    /// `hist2dIn` with `nx` by `ny` bins over the data's range.
    let hist2dWithIn (ux: U<'ux>) (uy: U<'uy>) (bins: int * int) (x: seq<float<'ux>>) (y: seq<float<'uy>>) : Figure =
        Marey.Chart.hist2dWith ux uy bins (Array.ofSeq x) (Array.ofSeq y)

    /// `hist2dWithIn` with the witnesses the series carry.
    let hist2dWith (bins: int * int) (x: Q<'ux>) (y: Q<'uy>) : Figure =
        hist2dWithIn x.Unit y.Unit bins x y


    let sizeByWithIn (smallest: float<px>) (largest: float<px>) (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.sizeByWith smallest largest u (Array.ofSeq values) fig

    /// `sizeByWithIn` with the witnesses the series carry.
    let sizeByWith (smallest: float<px>) (largest: float<px>) (values: Q<'u>) (fig: Figure) : Figure =
        sizeByWithIn smallest largest values.Unit values fig


    /// `sizeByWith` over a range centred on the theme's marker size: half of it to three times
    /// it, which is a visible span without producing marks that swallow their neighbours.
    let sizeByIn (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.sizeBy u (Array.ofSeq values) fig

    /// `sizeByIn` with the witnesses the series carry.
    let sizeBy (values: Q<'u>) (fig: Figure) : Figure =
        sizeByIn values.Unit values fig


    // ---- Secondary axes ----------------------------------------------------------------

    /// The x axis read along the top through a map, typed: `forward` takes the x axis's
    /// unit to `u`, and the compiler checks both directions. See `Marey.Chart.withTopAxisMapped`.
    let withTopAxisMapped (u: U<'v>) (forward: float<'ux> -> float<'v>) (inverse: float<'v> -> float<'ux>) (fig: Figure) : Figure =
        Marey.Chart.withTopAxisMapped
            u
            (fun x -> float (forward (LanguagePrimitives.FloatWithMeasure<'ux> x)))
            (fun w -> float (inverse (LanguagePrimitives.FloatWithMeasure<'v> w)))
            fig

    /// The y axis read along the right through a map, typed. See `withTopAxisMapped`.
    let withRightAxisMapped (u: U<'v>) (forward: float<'uy> -> float<'v>) (inverse: float<'v> -> float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.withRightAxisMapped
            u
            (fun y -> float (forward (LanguagePrimitives.FloatWithMeasure<'uy> y)))
            (fun w -> float (inverse (LanguagePrimitives.FloatWithMeasure<'v> w)))
            fig

    // ---- Rules and spans ----------------------------------------------------------------

    /// A horizontal rule at `y`, across the last panel wherever its domain ends up, and without
    /// moving that domain (`withDomainIncluded` lets it). The witness is the y axis's, so a
    /// rule at `9.81<m/s^2>` on a metre axis does not compile. Unnamed it is furniture and stays
    /// out of the legend; `withName` puts it in.
    let addHLine (uy: U<'uy>) (y: float<'uy>) (fig: Figure) : Figure = Marey.Chart.addHLine uy y fig

    /// A vertical rule at `x`. See `addHLine`.
    let addVLine (ux: U<'ux>) (x: float<'ux>) (fig: Figure) : Figure = Marey.Chart.addVLine ux x fig

    /// A horizontal band between `lo` and `hi`, across the panel. See `addHLine`.
    let addHSpan (uy: U<'uy>) (lo: float<'uy>) (hi: float<'uy>) (fig: Figure) : Figure = Marey.Chart.addHSpan uy lo hi fig

    /// A vertical band between `lo` and `hi`, up the panel. See `addHLine`.
    let addVSpan (ux: U<'ux>) (lo: float<'ux>) (hi: float<'ux>) (fig: Figure) : Figure = Marey.Chart.addVSpan ux lo hi fig

    /// The line through (`x`, `y`) with `slope`, to both edges of the panel. The slope is in the
    /// y unit per x unit, so a speed is the slope of a line of metres against seconds and a
    /// slope in the wrong units does not compile. On a log axis it is straight on the page.
    let addLineThrough (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (slope: float<'uy / 'ux>) (fig: Figure) : Figure =
        Marey.Chart.addLineThrough ux uy x y slope fig

    /// A figure that is only a horizontal rule, for `Chart.add` or `Chart.overlay`.
    let hLine (uy: U<'uy>) (y: float<'uy>) : Figure = Marey.Chart.hLine uy y

    let vLine (ux: U<'ux>) (x: float<'ux>) : Figure = Marey.Chart.vLine ux x

    let hSpan (uy: U<'uy>) (lo: float<'uy>) (hi: float<'uy>) : Figure = Marey.Chart.hSpan uy lo hi

    let vSpan (ux: U<'ux>) (lo: float<'ux>) (hi: float<'ux>) : Figure = Marey.Chart.vSpan ux lo hi

    let lineThrough (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (slope: float<'uy / 'ux>) : Figure =
        Marey.Chart.lineThrough ux uy x y slope

    // ---- Annotations -------------------------------------------------------------------

    /// Text marking the point (`x`, `y`) on the last panel, 6 px up and to the right of it,
    /// without moving the domain. `withTextOffset`, `withTextAt` and `withArrow` place it and
    /// point at the point; `withColor` and `withStyle` restyle it.
    let annotate (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (text: string) (fig: Figure) : Figure =
        Marey.Chart.annotate ux uy x y text fig

    /// A figure that is only an annotation, for `Chart.add`.
    let annotation (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (text: string) : Figure =
        Marey.Chart.annotation ux uy x y text

    /// Put the most recent annotation's text at a place in data space, checked against the axes'
    /// witnesses.
    let withTextAt (_ux: U<'ux>) (_uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (fig: Figure) : Figure =
        Marey.Chart.withTextAt (float x) (float y) fig

    // ---- Stated ticks -------------------------------------------------------------------

    let private erased (u: U<'u>) : U<1> = U.erase (u :> IUnit)

    /// A tick at every multiple of `step` on the x axis. The step is checked against the axis's
    /// unit when the figure is compiled, and converted when it is another unit of the same
    /// dimension: `withXTicksEvery U.kilometre 0.5<km>` on a metre axis ticks every 500 m.
    let withXTicksEvery (u: U<'u>) (step: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withXTickSpec (TicksEvery(float step)) (erased u) fig

    let withYTicksEvery (u: U<'u>) (step: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withYTickSpec (TicksEvery(float step)) (erased u) fig

    /// Ticks at these values on the x axis, labelled as chosen ticks would be.
    let withXTicksAt (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.withXTickSpec (TicksAt(Array.ofSeq values |> Array.map float)) (erased u) fig

    let withYTicksAt (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.withYTickSpec (TicksAt(Array.ofSeq values |> Array.map float)) (erased u) fig

    /// Ticks at these values on the x axis, each with its own label — `X`, `Γ`, `X`.
    let withXTicksNamed (u: U<'u>) (ticks: seq<float<'u> * string>) (fig: Figure) : Figure =
        Marey.Chart.withXTickSpec (TicksNamed(Array.ofSeq ticks |> Array.map (fun (v, n) -> float v, n))) (erased u) fig

    let withYTicksNamed (u: U<'u>) (ticks: seq<float<'u> * string>) (fig: Figure) : Figure =
        Marey.Chart.withYTickSpec (TicksNamed(Array.ofSeq ticks |> Array.map (fun (v, n) -> float v, n))) (erased u) fig

    /// A tick at every multiple of `step` on the last panel's colorbar, checked against the
    /// colour channel's unit at the call and converted when it is another unit of its dimension:
    /// `withColorTicksEvery U.degreeCelsius 5.0<degC>` on a kelvin channel.
    let withColorTicksEvery (u: U<'u>) (step: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withColorTickSpec (TicksEvery(float step)) (erased u) fig

    /// Ticks at these values on the colorbar, checked against the channel's unit.
    let withColorTicksAt (u: U<'u>) (values: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.withColorTickSpec (TicksAt(Array.ofSeq values |> Array.map float)) (erased u) fig

    /// Ticks at these values on the colorbar, each with its own label: `-π`, `0`, `π`.
    let withColorTicksNamed (u: U<'u>) (ticks: seq<float<'u> * string>) (fig: Figure) : Figure =
        Marey.Chart.withColorTickSpec (TicksNamed(Array.ofSeq ticks |> Array.map (fun (v, n) -> float v, n))) (erased u) fig

    /// The value the last layer's colour ramp puts its middle at, checked against the channel's
    /// unit and converted into it: `withColorCentre U.degreeCelsius 0.0<degC>` on a kelvin channel.
    let withColorCentre (u: U<'u>) (at: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withColorCentreIn (u :> IUnit) (float at) fig

    /// Bins at stated edges on the last layer's colour channel, checked against its unit and
    /// converted into it. See `Marey.Chart.withColorBins`.
    let withColorBins (u: U<'u>) (edges: seq<float<'u>>) (fig: Figure) : Figure =
        Marey.Chart.withColorBinsIn (u :> IUnit) (edges |> Seq.map float |> Array.ofSeq) None fig

    /// Bins at stated edges, each in a colour given: one fewer colour than edges.
    let withColorBinsColored (u: U<'u>) (edges: seq<float<'u>>) (colors: seq<Color>) (fig: Figure) : Figure =
        Marey.Chart.withColorBinsIn (u :> IUnit) (edges |> Seq.map float |> Array.ofSeq) (Some(Array.ofSeq colors)) fig

    /// The linear width of an asinh axis, stated in `u` and read in the numbers of the axis
    /// `pick` names on the last panel: checked against its dimension, converted when it is
    /// another unit of it.
    let private widthOn (axis: string) (pick: IScaleErased * IScaleErased -> IScaleErased) (u: U<'u>) (w: float<'u>) (fig: Figure) =
        let unit = erased u

        let layer =
            fig.Panels
            |> Array.tryLast
            |> Option.bind (fun p -> p.Layers |> Array.tryHead)

        match layer with
        | Some l ->
            let scale = pick (Erase.seriesScales l.Data)

            if unit.Stated && scale.Stated && scale.Dim <> unit.Dim then
                failwithf
                    "Marey: the asinh %s axis's linear width is stated in %s but the axis is in %s. Two physical dimensions cannot share an axis."
                    axis
                    unit.Symbol
                    scale.Symbol

            float w * unit.ToSI / scale.ToSI
        | None -> float w

    /// The x axis as an asinh axis, its linear width stated in a unit and checked against the
    /// axis's: `withXAsinh U.ampere 1.0<A>`.
    let withXAsinh (u: U<'u>) (linearWidth: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withXAsinh (widthOn "x" fst u linearWidth fig) fig

    /// The left y axis as an asinh axis: `withYAsinh U.ampere 1.0<A>`.
    let withYAsinh (u: U<'u>) (linearWidth: float<'u>) (fig: Figure) : Figure =
        Marey.Chart.withYAsinh (widthOn "y" snd u linearWidth fig) fig

    // ---- The shadows -------------------------------------------------------------------------

    [<Obsolete("Marey.UnitsOfMeasure is open, so an annotation takes a witness per axis: Chart.annotate or Chart.annotation. Chart.Annotation(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Annotation (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a rule takes a witness: Chart.addHLine or Chart.hLine. Chart.HLine(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let HLine (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a rule takes a witness: Chart.addVLine or Chart.vLine. Chart.VLine(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let VLine (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a span takes a witness: Chart.addHSpan or Chart.hSpan. Chart.HSpan(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let HSpan (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a span takes a witness: Chart.addVSpan or Chart.vSpan. Chart.VSpan(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let VSpan (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a rule takes a witness per axis: Chart.addLineThrough or Chart.lineThrough. Chart.LineThrough(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let LineThrough (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.line. Chart.Line(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Line (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.scatter. Chart.Scatter(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Scatter (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.area. Chart.Area(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Area (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stackArea. Chart.StackArea(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let StackArea (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.bar. Chart.Bar(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Bar (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.errorbar. Chart.Errorbar(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Errorbar (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.step. Chart.Step(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Step (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stepWith. Chart.StepWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let StepWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ribbon. Chart.Ribbon(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Ribbon (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.tile. Chart.Tile(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Tile (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.image. Chart.Image(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Image (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.segment. Chart.Segment(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Segment (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.canvas. Chart.Canvas(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Canvas (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.plane. Chart.Plane(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Plane (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.circle. Chart.Circle(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Circle (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ellipse. Chart.Ellipse(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Ellipse (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.arc. Chart.Arc(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Arc (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.polygon. Chart.Polygon(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Polygon (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.rect. Chart.Rect(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Rect (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.path. Chart.Path(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Path (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.dot. Chart.Dot(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Dot (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.arrow. Chart.Arrow(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Arrow (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.vector. Chart.Vector(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Vector (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.brace. Chart.Brace(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Brace (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.angle. Chart.Angle(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Angle (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.dimension. Chart.Dimension(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Dimension (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.numberLine. Chart.NumberLine(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let NumberLine (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.spring. Chart.Spring(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Spring (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ground. Chart.Ground(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Ground (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.text. Chart.Text(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Text (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.formulaIn. Chart.Formula(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Formula (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.fit. Chart.Fit(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Fit (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.loess. Chart.Loess(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Loess (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.loessWith. Chart.LoessWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let LoessWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.histogram. Chart.Histogram(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Histogram (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.histogramWith. Chart.HistogramWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let HistogramWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.density. Chart.Density(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Density (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ecdf. Chart.Ecdf(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Ecdf (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.heatmap. Chart.Heatmap(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Heatmap (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hexbin. Chart.Hexbin(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Hexbin (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hexbinWith. Chart.HexbinWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let HexbinWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stem. Chart.Stem(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Stem (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.mesh. Chart.Mesh(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Mesh (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hist2d. Chart.Hist2d(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Hist2d (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hist2dWith. Chart.Hist2dWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Hist2dWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.series. Chart.Series(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let Series (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.colorBy. Chart.ColorBy(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let ColorBy (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.colorByWith. Chart.ColorByWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let ColorByWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.withColorDomain. Chart.WithColorDomain(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorDomain (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so colour bins take a witness: Chart.withColorBins. Chart.WithColorBins(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorBins (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a colour centre takes a witness: Chart.withColorCentre. Chart.WithColorCentre(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorCentre (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksEvery. Chart.WithColorTicksEvery(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorTicksEvery (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksAt. Chart.WithColorTicksAt(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorTicksAt (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksNamed. Chart.WithColorTicksNamed(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let WithColorTicksNamed (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.sizeBy. Chart.SizeBy(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let SizeBy (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    [<Obsolete("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.sizeByWith. Chart.SizeByWith(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
    let SizeByWith (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

    /// The categorical door in the unit-required mode: the values take a witness, the keys are
    /// data. `Chart.Category.count`, which takes no witness, is the core's and resolves there.
    [<RequireQualifiedAccess>]
    module Category =

        /// The typed categorical series, over the levels the keys themselves define.
        let seriesIn (name: string) (uy: U<'uy>) (keys: seq<'k>) (values: seq<float<'uy>>) : Levels<'k> * Series<1, 'uy> =
            Marey.Chart.Category.series name uy (Array.ofSeq keys) (Array.ofSeq values)

        /// `seriesIn` with the witnesses the series carry.
        let series (name: string) (keys: seq<'k>) (values: Q<'uy>) : Levels<'k> * Series<1, 'uy> =
            seriesIn name values.Unit keys values


        /// A bar per row, in the band its key names, measured from zero.
        let barIn (uy: U<'uy>) (keys: seq<'k>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.bar uy (Array.ofSeq keys) (Array.ofSeq values)

        /// `barIn` with the witnesses the series carry.
        let bar (keys: seq<'k>) (values: Q<'uy>) : Figure =
            barIn values.Unit keys values

        /// **Events in rows** (matplotlib's `eventplot`): a tick at each instant, in the band of
        /// its row's key, the rows named by their keys from the bottom. Over a time axis
        /// (`withXTime`), the instants are drawn where they fall.
        let eventsIn (ux: U<'ux>) (rows: seq<'k * seq<float<'ux>>>) : Figure =
            Marey.Chart.Category.events ux (rows |> Seq.map (fun (k, ts) -> k, Array.ofSeq ts) |> Array.ofSeq)

        /// `eventsIn` with the witness the instants carry.
        let events (rows: seq<'k * Q<'ux>>) : Figure =
            let rows = Array.ofSeq rows

            if rows.Length = 0 then
                invalidArg "rows" "Marey: events need at least one row."

            eventsIn (snd rows.[0]).Unit (rows |> Array.map (fun (k, q) -> k, q :> seq<float<'ux>>))

        /// **Spans in rows** (matplotlib's `broken_barh`): a bar from each interval's start to its
        /// end, in the band of its row's key. Over a time axis, a schedule.
        let spansIn (ux: U<'ux>) (rows: seq<'k * seq<float<'ux> * float<'ux>>>) : Figure =
            Marey.Chart.Category.spans ux (rows |> Seq.map (fun (k, iv) -> k, Array.ofSeq iv) |> Array.ofSeq)

        /// `spansIn` with the witness the starts and ends carry: each row a key, its starts and
        /// its ends.
        let spans (rows: seq<'k * Q<'ux> * Q<'ux>>) : Figure =
            let rows = Array.ofSeq rows

            if rows.Length = 0 then
                invalidArg "rows" "Marey: spans need at least one row."

            let _, first, _ = rows.[0]

            spansIn
                first.Unit
                (rows
                 |> Array.map (fun (k, starts, ends) ->
                     let starts = Array.ofSeq starts
                     let ends = Array.ofSeq ends

                     if starts.Length <> ends.Length then
                         invalidArg "rows" (sprintf "Marey: the row %A has %d starts and %d ends." k starts.Length ends.Length)

                     k, Array.zip starts ends))

        /// **Grouped bars**: a bar per (key, group), the groups side by side in the key's band,
        /// one layer and one legend entry per group. A (key, group) with no row leaves its slot empty.
        let barsByIn (uy: U<'uy>) (keys: seq<'k>) (groups: seq<'g>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.barsBy uy (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values)

        /// `barsByIn` with the witness the values carry.
        let barsBy (keys: seq<'k>) (groups: seq<'g>) (values: Q<'uy>) : Figure =
            barsByIn values.Unit keys groups values

        /// **Stacked bars**: a bar per key, its groups' parts on top of each other in group
        /// order, negative parts down from zero. The legend lists the groups top-down.
        let stackedByIn (uy: U<'uy>) (keys: seq<'k>) (groups: seq<'g>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.stackedBy uy (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values)

        /// `stackedByIn` with the witness the values carry.
        let stackedBy (keys: seq<'k>) (groups: seq<'g>) (values: Q<'uy>) : Figure =
            stackedByIn values.Unit keys groups values

        /// Error bars on grouped bars, `values ± errors` at the bars' slots.
        let addErrorbarsByIn (uy: U<'uy>) (keys: seq<'k>) (groups: seq<'g>) (values: seq<float<'uy>>) (errors: seq<float<'uy>>) (fig: Figure) : Figure =
            Marey.Chart.Category.addErrorbarsBy uy (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values) (Array.ofSeq errors) fig


        /// The same axis with points instead of bars — a dot plot, and the shape a categorical
        /// colour channel hangs off.
        let scatterIn (uy: U<'uy>) (keys: seq<'k>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.scatter uy (Array.ofSeq keys) (Array.ofSeq values)

        /// `scatterIn` with the witnesses the series carry.
        let scatter (keys: seq<'k>) (values: Q<'uy>) : Figure =
            scatterIn values.Unit keys values


        /// **A box plot per level**, from the rows that carry it.
        ///
        /// The measures again do the work nobody had to ask for: `Stat.summary` of a
        /// `float&lt;'uy&gt;[]` is entirely in `float&lt;'uy&gt;`, so the box, the whiskers and
        /// the outliers all project through the same y scale and the axis labels itself off the
        /// same witness the values were declared with.
        ///
        /// The y domain covers the whiskers **and the outliers**, padded. A domain taken from
        /// the boxes alone is the tidier picture and it is a lie by omission: the points that
        /// fall outside it are exactly the ones a box plot is read to find, and clipping them
        /// hides them behind the panel edge rather than dropping them somewhere visible.
        let boxplotIn (uy: U<'uy>) (keys: seq<'k>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.boxplot uy (Array.ofSeq keys) (Array.ofSeq values)

        /// `boxplotIn` with the witnesses the series carry.
        let boxplot (keys: seq<'k>) (values: Q<'uy>) : Figure =
            boxplotIn values.Unit keys values


        /// **A violin per level**: the same split, drawn as a density instead of a
        /// summary.
        ///
        /// **The bandwidth comes from the undivided sample** (`Stat.frameOf`), not from each group,
        /// and that is the facets' shared-scale argument arriving in a second place. A bandwidth
        /// chosen per group smooths the sparse ones harder and invents a difference in *shape* that
        /// is not in the data — the quiet kind of wrong, because the figure looks fine. It also
        /// removes a failure: a group of one value has no bandwidth of its own and a density over
        /// it raises, where under a shared one it draws the whole sample's kernel over its single
        /// point, which is what it is.
        ///
        /// A sample with no spread at all still has no density to estimate, and says so.
        let violinIn (uy: U<'uy>) (keys: seq<'k>) (values: seq<float<'uy>>) : Figure =
            Marey.Chart.Category.violin uy (Array.ofSeq keys) (Array.ofSeq values)

        /// `violinIn` with the witnesses the series carry.
        let violin (keys: seq<'k>) (values: Q<'uy>) : Figure =
            violinIn values.Unit keys values


        [<Obsolete("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.series. Chart.Category.Series(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Series (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.bar. Chart.Category.Bar(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Bar (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so the instants take a witness: Chart.Category.events. Chart.Category.Events(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Events (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so the intervals take a witness: Chart.Category.spans. Chart.Category.Spans(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Spans (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.barsBy. Chart.Category.BarsBy(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let BarsBy (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.stackedBy. Chart.Category.StackedBy(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let StackedBy (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.addErrorbarsByIn. Chart.Category.AddErrorbarsBy(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let AddErrorbarsBy (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.scatter. Chart.Category.Scatter(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Scatter (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.boxplot. Chart.Category.Boxplot(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Boxplot (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

        [<Obsolete("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.violin. Chart.Category.Violin(…) is the unit-optional spelling, for code that does not open this namespace.", true)>]
        let Violin (_: obj) : Figure = invalidOp "Marey: unreachable — an error-obsolete shadow."

/// **The encoding block in the unit-required mode**: every channel that takes a witness
/// takes one, and an accessor without a measure stated for it is FS3099 rather than an unspecified
/// axis. The block's other operations are inherited from the core's; only the witness-free forms
/// `Marey.PlotBuilder` adds are missing, which is the whole difference.
type PlotBuilder<'r>(rows: 'r[]) =
    inherit PlotBuilderBase<'r>(rows)

/// The encoding block's entry point in the unit-required mode. It shadows the core's `plot`,
/// which is how the block, a class whose members cannot be shadowed one by one, changes mode with
/// the `open`.
[<AutoOpen>]
module Grammar =

    /// Open an encoding block over a dataset, every channel with its witness.
    let plot (data: 'r seq) : PlotBuilder<'r> = PlotBuilder<'r>(Seq.toArray data)
