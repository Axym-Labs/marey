namespace Marey

open System
open System.Runtime.InteropServices

/// **The quick, matplotlib-shaped front door.**
///
/// ```fsharp
/// Chart.lineIn U.second U.metre ts positions
/// |> Chart.withTitle "Free fall"
/// |> Chart.toSvg SvgBackend.render "fall.svg" (Chart.size 800.0 500.0)
/// ```
///
/// ### Why the witnesses are arguments and cannot be anything else
///
/// There is no alternative to passing them. `float(s)` **is** `float` at runtime; a `float(s)[]`
/// carries no evidence that it is seconds. Something has to hand the library the runtime
/// witness, exactly once, and `U.second` is that something.
///
/// What is *not* configured is everything downstream of it: the scale, the domain, the prefix,
/// the tick values, the tick labels and both axis titles. `Chart.lineIn U.second U.metre ts xs`
/// prints `t [s]` and `x [m]`, and the same call on data spanning 1e-9…5e-9 m prints `x [nm]`
/// with ticks reading 1, 2, 3, 4, 5. That is the payoff, and it survives being handed the
/// witness because the witness is the *only* thing supplied.
///
/// ### Nothing here mutates
///
/// Plotly.NET's documented caveat is exactly the one thing this module could get wrong: its
/// styling functions *mutate* the chart. Every `with*` and `add*` below returns a new
/// `Figure`; there is no `mutable` in this file and no member on any type in this package that
/// changes one. `Chart.withTitle` on a figure you have already rendered gives you a second
/// figure and leaves the first alone.
[<RequireQualifiedAccess>]
module Chart =

    let private tag<[<Measure>] 'u> (x: float) : float<'u> =
        LanguagePrimitives.FloatWithMeasure<'u> x

    /// A surface size in device pixels.
    let size (w: float) (h: float) : Extent<px> =
        { Width = w * 1.0<px>
          Height = h * 1.0<px> }

    /// A default figure size that is a sensible aspect ratio for one panel.
    let defaultSize = size 800.0 500.0

    // ---- Building series -------------------------------------------------------------------

    let private paddedOr (fraction: float) (xs: float<'u>[]) : float<'u> * float<'u> =
        match Scale.paddedDomain fraction xs with
        | Some d -> d
        | None -> tag<'u> 0.0, tag<'u> 1.0

    /// **A bar is read as a length from zero, so zero is in the domain.**
    ///
    /// A bar chart over 7.8 … 19.1 on a 7.2 … 19.7 axis draws the smallest value as a sliver
    /// and the largest as a full-height bar — a ratio of about 50:1 for data whose real ratio
    /// is 2.4:1. That is not a styling preference, it is the mark type's encoding: length
    /// *means* magnitude, and a baseline that is not zero misstates every comparison the chart
    /// exists to support. `Geom.baselineOf` already says as much for areas, and its clamp is
    /// the fallback for a domain that could not be widened, not a licence to leave one narrow.
    ///
    /// Zero enters **unpadded**, and only on the side it is missing from: all-positive data
    /// gets `0 … hi+pad`, all-negative gets `lo-pad … 0`, and data straddling zero is
    /// unaffected because zero is already inside. Padding below zero would lift the baseline
    /// off the axis, which is the thing being fixed.
    let private withZero (lo: float<'u>, hi: float<'u>) : float<'u> * float<'u> =
        min lo (tag<'u> 0.0), max hi (tag<'u> 0.0)

    /// **A bar reaches past its centre**, by half its width, so its x domain is padded around the
    /// bars and not only their centres: padded from the centres alone, the outer half of the first
    /// and last bar fell outside the panel. `reach` is that half width as a fraction of the median
    /// spacing of consecutive centres, which is how `Geom.bar` sizes a bar. With no spacing to
    /// measure, a lone bar, the centres' padding stands.
    let internal reachingDomain (reach: float) (x: float<'u>[]) : float<'u> * float<'u> =
        let gaps =
            x
            |> Array.pairwise
            |> Array.map (fun (a, b) -> abs (float b - float a))
            |> Array.filter (fun g -> g > 0.0)
            |> Array.sort

        if reach <= 0.0 || gaps.Length = 0 then
            paddedOr 0.05 x
        else
            let half = gaps.[gaps.Length / 2] * reach
            let shifted (by: float) = x |> Array.map (fun v -> tag<'u> (float v + by))
            paddedOr 0.05 (Array.append (shifted -half) (shifted half))

    let internal series (name: string) (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Series<'ux, 'uy> =
        if x.Length <> y.Length then
            invalidArg "y" (sprintf "Marey: series '%s' has %d x values and %d y values." name x.Length y.Length)

        { Name = name
          X = x
          Y = y
          XScale = Scale.linear ux (paddedOr 0.05 x)
          YScale = Scale.linear uy (paddedOr 0.05 y) }

    let private figureOf (layers: Layer[]) =
        Figure.create [| Figure.panelOf layers |]

    let private layerOf (name: string) (theme: Theme) (index: int) (g: Geom) (data: PackedSeries) : Layer =
        { Name = name
          Data = data
          Geom = g
          Style = Geom.styleOf theme index g
          Channels = [||]
          ShowInLegend = not (System.String.IsNullOrEmpty name)
          Addressed = [||]
          RowKeys = [||]
          InDomain = (true, true)
          SecondaryY = false
          Rasterize = None
          JoinsNext = false
          Place = None }

    // ---- Constructors ------------------------------------------------------------------------

    /// A figure built from an already-scaled typed series. The full-control door: pick the
    /// scales yourself and everything downstream still works.
    let ofSeries (g: Geom) (s: Series<'ux, 'uy>) : Figure =
        figureOf [| layerOf s.Name Theme.initial 0 g (Erase.packSeries s) |]

    /// A figure from an already-reunified `PackedSeries` — the door the encoding CE comes
    /// through. The reunifier lives in `Marey.Core` and terminates there; this
    /// is what lets it, so nothing in `Marey.Plot` has to write a rank-2 consumer of its own.
    let ofPacked (g: Geom) (p: PackedSeries) : Figure =
        figureOf [| layerOf (Erase.seriesName p) Theme.initial 0 g p |]

    let internal line (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofSeries GeomLine (series "" ux uy x y)

    let internal scatter (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofSeries GeomPoint (series "" ux uy x y)

    let internal area (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let s = series "" ux uy x y
        ofSeries (Geom.area s) s

    let internal bar (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let s = series "" ux uy x y
        let width = 0.7

        let s =
            { s with
                XScale = Scale.withDomain (reachingDomain (width / 2.0) x) s.XScale
                YScale = Scale.withDomain (withZero (paddedOr 0.05 y)) s.YScale }

        ofSeries (Geom.bar width s) s

    let internal errorbar (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (err: float<'uy>[]) : Figure =
        if err.Length <> y.Length then
            invalidArg "err" (sprintf "Marey: %d y values but %d error values." y.Length err.Length)

        let span =
            Array.append (Array.init y.Length (fun i -> y.[i] - err.[i])) (Array.init y.Length (fun i -> y.[i] + err.[i]))

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = x
              Y = y
              XScale = Scale.linear ux (paddedOr 0.05 x)
              YScale = Scale.linear uy (paddedOr 0.05 span) }

        let bars = Geom.errorY s err
        let packed = Erase.packSeries s

        figureOf
            [| layerOf "" Theme.initial 0 bars packed
               { layerOf "" Theme.initial 0 GeomPoint packed with
                   ShowInLegend = false
                   Addressed = [||]
                   RowKeys = [||] } |]

    // ---- Phase 6's constructors ---------------------------------------------------------------

    let internal step (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofSeries (GeomStep StepAfter) (series "" ux uy x y)

    let internal stepWith (align: StepAlign) (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofSeries (GeomStep align) (series "" ux uy x y)

    /// The series a band is drawn against: x, the midline, and a y domain over **both** bounds.
    ///
    /// The midline is the series' y because a `PackedSeries` has to have one and the geom reads
    /// only x from it — but it is the honest choice rather than a placeholder: it is what the
    /// axis-sharing union in `Figure.unify` will compare against, and a band whose domain was
    /// taken from one bound would clip the other.
    let private ribbonSeries
        (name: string)
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x: float<'ux>[])
        (low: float<'uy>[])
        (high: float<'uy>[])
        : Series<'ux, 'uy> * Geom =
        if low.Length <> x.Length || high.Length <> x.Length then
            invalidArg
                "low"
                (sprintf "Marey: %d x values but %d low and %d high values." x.Length low.Length high.Length)

        let s: Series<'ux, 'uy> =
            { Name = name
              X = x
              Y = Array.init x.Length (fun i -> (low.[i] + high.[i]) * 0.5)
              XScale = Scale.linear ux (paddedOr 0.05 x)
              YScale = Scale.linear uy (paddedOr 0.05 (Array.append low high)) }

        s, Geom.ribbon s low high

    let internal ribbon (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (low: float<'uy>[]) (high: float<'uy>[]) : Figure =
        let s, g = ribbonSeries "" ux uy x low high
        ofSeries g s

    /// The exact extent a tessellation occupies: the data's range, out to the outer edge of the
    /// outermost tile, and **unpadded**.
    ///
    /// Same rule as a histogram's x domain, for the same reason. A grid of tiles partitions a
    /// region; a margin past the last tile draws a piece of that region as if no cell covered
    /// it, and a reader takes the gap for missing data.
    let private tileDomain (v: float<'u>[]) (half: float<'u>) : float<'u> * float<'u> =
        match Scale.domainOf v with
        | Some(lo, hi) -> lo - half, hi + half
        | None -> tag<'u> 0.0, tag<'u> 1.0

    /// **The grid pitch of a coordinate array**: the smallest positive gap between two of its
    /// values.
    ///
    /// On a regular grid — which is what a tiled figure is — that gap *is* the cell size, and
    /// taking the smallest rather than the mean is what keeps a grid with a missing row from
    /// widening every tile to cover the hole.
    let private pitch (v: float<'u>[]) : float<'u> =
        let gaps =
            v
            |> Array.filter (fun x -> not (System.Double.IsNaN(float x)) && not (System.Double.IsInfinity(float x)))
            |> Array.sort
            |> Array.pairwise
            |> Array.map (fun (a, b) -> b - a)
            |> Array.filter (fun g -> float g > 0.0)

        if gaps.Length = 0 then tag<'u> 1.0 else Array.min gaps

    let internal tile
        (ux: U<'ux>)
        (uy: U<'uy>)
        (w: float<'ux>)
        (h: float<'uy>)
        (x: float<'ux>[])
        (y: float<'uy>[])
        : Figure =
        if x.Length <> y.Length then
            invalidArg "y" (sprintf "Marey: %d x values and %d y values." x.Length y.Length)

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = x
              Y = y
              XScale = Scale.linear ux (tileDomain x (w * 0.5))
              YScale = Scale.linear uy (tileDomain y (h * 0.5)) }

        ofSeries (Geom.tile w h s) s

    let internal image
        (ux: U<'ux>)
        (uy: U<'uy>)
        (img: Image)
        (x0: float<'ux>)
        (y0: float<'uy>)
        (x1: float<'ux>)
        (y1: float<'uy>)
        (smooth: bool)
        : Figure =
        if img.Width <= 0 || img.Height <= 0 then
            invalidArg "img" (sprintf "Marey: an image of %dx%d has no pixels to draw." img.Width img.Height)

        let expected = int64 img.Width * int64 img.Height * 4L
        let actual = if isNull img.Rgba then 0L else int64 img.Rgba.Length

        // Checked here rather than left to the backends, which pad the missing rows with
        // transparent black and say so in a comment. That is the right behaviour for a scene
        // built by hand and the wrong one for a constructor: at this level the caller has the
        // array in their hand and a wrong stride is a bug in the line above, not a figure to
        // draw approximately.
        if actual <> expected then
            invalidArg "img" (sprintf "Marey: a %dx%d RGBA image needs %d bytes; got %d." img.Width img.Height expected actual)

        // Two points, the box's opposite corners, so the axes fit the image exactly. They are
        // also what any later layer's domain is unified against, which is what makes
        // `Chart.image … |> Chart.addScatter …` land the points on the picture.
        let s: Series<'ux, 'uy> =
            { Name = ""
              X = [| x0; x1 |]
              Y = [| y0; y1 |]
              XScale = Scale.linear ux (min x0 x1, max x0 x1)
              YScale = Scale.linear uy (min y0 y1, max y0 y1) }

        ofSeries (Geom.image s img x0 y0 x1 y1 smooth) s

    let internal segment
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: float<'ux>[])
        (y0: float<'uy>[])
        (x1: float<'ux>[])
        (y1: float<'uy>[])
        : Figure =
        if x0.Length <> y0.Length || x1.Length <> x0.Length || y1.Length <> x0.Length then
            invalidArg "x1" (sprintf "Marey: a segment needs four arrays of one length; got %d, %d, %d, %d." x0.Length y0.Length x1.Length y1.Length)

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = x0
              Y = y0
              XScale = Scale.linear ux (paddedOr 0.05 (Array.append x0 x1))
              YScale = Scale.linear uy (paddedOr 0.05 (Array.append y0 y1)) }

        ofSeries (Geom.segment s x1 y1) s

    let internal text (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (labels: string[]) : Figure =
        if labels.Length <> x.Length then
            invalidArg "labels" (sprintf "Marey: %d positions and %d labels." x.Length labels.Length)

        ofSeries (Geom.text labels) (series "" ux uy x y)

    let internal formula (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (sources: string[]) : Figure =
        if sources.Length <> x.Length then
            invalidArg "sources" (sprintf "Marey: %d positions and %d formulas." x.Length sources.Length)

        ofSeries (Geom.formulaAt AnchorMiddle BaselineMiddle { X = 0.0<px>; Y = 0.0<px> } sources) (series "" ux uy x y)

    // ---- Adding layers -----------------------------------------------------------------------

    let private lastPanel (fig: Figure) =
        if fig.Panels.Length = 0 then 0 else fig.Panels.Length - 1

    let private mapPanel (i: int) (f: Panel -> Panel) (fig: Figure) =
        { fig with
            Panels = fig.Panels |> Array.mapi (fun j p -> if j = i then f p else p) }

    let private addLayers (mk: int -> Layer[]) (fig: Figure) : Figure =
        let i = lastPanel fig

        if fig.Panels.Length = 0 then
            fig
        else
            mapPanel
                i
                (fun p ->
                    // A canvas's domain is the one it was given: what is drawn on it does not
                    // widen it, though its units are still checked against the canvas's.
                    let added = mk p.Layers.Length
                    let added = if p.Canvas then added |> Array.map (fun l -> { l with InDomain = (false, false) }) else added

                    { p with
                        Layers = Array.append p.Layers added })
                fig

    /// Draw `top`'s layers over the last panel of `fig`, styles and channels as they were built.
    ///
    /// The general form of `addLine` and its siblings, for layers that were built by something
    /// other than this module — a field's heatmap and its contours (`Marey.Fields`), or any two
    /// figures over the same quantities. The panels' axes are unified at compile time and must
    /// agree in dimension, exactly as for `addLine`.
    let overlay (top: Figure) (fig: Figure) : Figure =
        match Array.tryLast top.Panels with
        | None -> fig
        | Some p -> fig |> addLayers (fun _ -> p.Layers)

    /// **Add a figure's layers as the next series**: `Chart.add (Chart.Line(xs, ys)) fig`.
    ///
    /// The unit-optional mode's one spelling for what `addLine` and its nine siblings do. Unlike
    /// `overlay`, which keeps the top figure's styles because the field marks are built to be
    /// drawn as they came, this gives every layer of `top` the *next* palette slot of `fig`'s
    /// theme, as `addLine` does — one slot for all of them, so the bars and the points of an
    /// error-bar figure stay one colour. A style set on `top` before adding is replaced; style
    /// the added layer afterwards, as after `addLine`. Names, channels and keys are kept.
    let add (top: Figure) (fig: Figure) : Figure =
        match Array.tryLast top.Panels with
        | None -> fig
        | Some p ->
            // The head stays: it is part of what an arrow is, not of its colour.
            fig
            |> addLayers (fun i -> p.Layers |> Array.map (fun l -> { l with Style = { Geom.styleOf fig.Theme i l.Geom with Head = l.Style.Head } }))

    let internal addLine (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i GeomLine (Erase.packSeries (series "" ux uy x y)) |])

    /// Stems from zero to each point, a marker at each tip: matplotlib's `stem`. The y domain
    /// reaches the baseline, as a bar's does.
    let internal stem (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let s = series "" ux uy x y
        ofSeries (GeomStem 0.0) { s with YScale = Scale.withDomain (withZero (paddedOr 0.05 y)) s.YScale }

    let internal addStem (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let s = series "" ux uy x y
        let s = { s with YScale = Scale.withDomain (withZero (paddedOr 0.05 y)) s.YScale }
        fig |> addLayers (fun i -> [| layerOf "" fig.Theme i (GeomStem 0.0) (Erase.packSeries s) |])

    let internal addScatter (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i GeomPoint (Erase.packSeries (series "" ux uy x y)) |])

    let internal addArea (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let s = series "" ux uy x y
        fig |> addLayers (fun i -> [| layerOf "" fig.Theme i (Geom.area s) (Erase.packSeries s) |])

    let internal addErrorbar (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (err: float<'uy>[]) (fig: Figure) : Figure =
        let span =
            Array.append (Array.init y.Length (fun i -> y.[i] - err.[i])) (Array.init y.Length (fun i -> y.[i] + err.[i]))

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = x
              Y = y
              XScale = Scale.linear ux (paddedOr 0.05 x)
              YScale = Scale.linear uy (paddedOr 0.05 span) }

        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i (Geom.errorY s err) (Erase.packSeries s) |])

    let internal addStep (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i (GeomStep StepAfter) (Erase.packSeries (series "" ux uy x y)) |])

    let internal addRibbon
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x: float<'ux>[])
        (low: float<'uy>[])
        (high: float<'uy>[])
        (fig: Figure)
        : Figure =
        let s, g = ribbonSeries "" ux uy x low high
        fig |> addLayers (fun i -> [| layerOf "" fig.Theme i g (Erase.packSeries s) |])

    let internal addSegment
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: float<'ux>[])
        (y0: float<'uy>[])
        (x1: float<'ux>[])
        (y1: float<'uy>[])
        (fig: Figure)
        : Figure =
        let s: Series<'ux, 'uy> =
            { Name = ""
              X = x0
              Y = y0
              XScale = Scale.linear ux (paddedOr 0.05 (Array.append x0 x1))
              YScale = Scale.linear uy (paddedOr 0.05 (Array.append y0 y1)) }

        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i (Geom.segment s x1 y1) (Erase.packSeries s) |])

    // ---- Rules and spans ----------------------------------------------------------------

    /// A rule's layer. Its data is one point, or two for a span, on the axis it marks and NaN
    /// on the other: enough for `unify` to check its unit against the axis and for
    /// `withDomainIncluded` to have a value to put in, and nothing for an axis it does not
    /// constrain. Out of the domain on both axes, in the rule's own style, and in the
    /// legend only once it is named.
    let private ruleLayer (theme: Theme) (i: int) (rule: RuleSpec<1>) (data: PackedSeries) : Layer =
        { layerOf "" theme i (GeomRule rule) data with
            Style = Geom.ruleStyle theme rule
            InDomain = (false, false)
            SecondaryY = false
            Rasterize = None }

    let private ruleFigure (rule: RuleSpec<1>) (s: Series<'ux, 'uy>) : Figure =
        figureOf [| ruleLayer Theme.initial 0 rule (Erase.packSeries s) |]

    let private addRule (rule: RuleSpec<1>) (s: Series<'ux, 'uy>) (fig: Figure) : Figure =
        fig |> addLayers (fun i -> [| ruleLayer fig.Theme i rule (Erase.packSeries s) |])

    let private hRule (uy: U<'uy>) (y: float<'uy>) =
        RuleH(float y), series "" U.unspecified uy [| nan |] [| y |]

    let private vRule (ux: U<'ux>) (x: float<'ux>) =
        RuleV(float x), series "" ux U.unspecified [| x |] [| nan |]

    let private spanH (uy: U<'uy>) (lo: float<'uy>) (hi: float<'uy>) =
        SpanH(float lo, float hi), series "" U.unspecified uy [| nan; nan |] [| lo; hi |]

    let private spanV (ux: U<'ux>) (lo: float<'ux>) (hi: float<'ux>) =
        SpanV(float lo, float hi), series "" ux U.unspecified [| lo; hi |] [| nan; nan |]

    /// The second point is a run of `|x|` away (1 at zero), which on linear axes gives the slope
    /// exactly, whatever the run, and on a log axis a line that is straight on the page.
    let private throughRule (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (slope: float<'uy / 'ux>) =
        let run = if float x = 0.0 then tag<'ux> 1.0 else abs x
        RuleThrough(float x, float y, float (x + run), float (y + slope * run)), series "" ux uy [| x |] [| y |]

    let internal hLine (uy: U<'uy>) (y: float<'uy>) : Figure = hRule uy y ||> ruleFigure
    let internal vLine (ux: U<'ux>) (x: float<'ux>) : Figure = vRule ux x ||> ruleFigure
    let internal hSpan (uy: U<'uy>) (lo: float<'uy>) (hi: float<'uy>) : Figure = spanH uy lo hi ||> ruleFigure
    let internal vSpan (ux: U<'ux>) (lo: float<'ux>) (hi: float<'ux>) : Figure = spanV ux lo hi ||> ruleFigure

    let internal lineThrough (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (slope: float<'uy / 'ux>) : Figure =
        throughRule ux uy x y slope ||> ruleFigure

    let internal addHLine (uy: U<'uy>) (y: float<'uy>) (fig: Figure) : Figure =
        let rule, s = hRule uy y
        addRule rule s fig

    let internal addVLine (ux: U<'ux>) (x: float<'ux>) (fig: Figure) : Figure =
        let rule, s = vRule ux x
        addRule rule s fig

    let internal addHSpan (uy: U<'uy>) (lo: float<'uy>) (hi: float<'uy>) (fig: Figure) : Figure =
        let rule, s = spanH uy lo hi
        addRule rule s fig

    let internal addVSpan (ux: U<'ux>) (lo: float<'ux>) (hi: float<'ux>) (fig: Figure) : Figure =
        let rule, s = spanV ux lo hi
        addRule rule s fig

    let internal addLineThrough
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x: float<'ux>)
        (y: float<'uy>)
        (slope: float<'uy / 'ux>)
        (fig: Figure)
        : Figure =
        let rule, s = throughRule ux uy x y slope
        addRule rule s fig

    // ---- Stats ----------------------------------------------------------------------

    /// The y domain of a quantity that cannot be negative and is read from zero: zero exactly,
    /// to the maximum plus breathing room *above only*.
    ///
    /// A bar's domain is widened to reach zero; this is the same rule for a quantity that never
    /// leaves the positive half-line, and it differs from `withZero (paddedOr …)` in the case
    /// that matters here. An empty histogram bin, or a density that reaches the axis, has the
    /// value zero — and padding below it draws a strip of negative count under the baseline,
    /// which is a region the quantity cannot occupy.
    let private fromZero (ys: float<'u>[]) : float<'u> * float<'u> =
        let hi =
            if Array.isEmpty ys then
                0.0
            else
                ys |> Array.fold (fun acc v -> if System.Double.IsNaN(float v) then acc else max acc (float v)) 0.0

        tag<'u> 0.0, tag<'u> (if hi <= 0.0 then 1.0 else hi * 1.05)

    /// **The bar series a histogram is drawn as**: bin centres against counts, bars
    /// touching, y from zero.
    ///
    /// **The x measure is the sample's and the y measure is `float<1>`**, and nothing had to be
    /// told so — which is the first place a stat pays out on the grammar's promise. A histogram
    /// of metres is a dimensionless count against a metre axis, and the count cannot end up on
    /// the metre axis by a transposition, because the two do not have the same type.
    ///
    /// The x domain is the outer bin edges *exactly*, unpadded, and the bars are full width.
    /// A histogram partitions an interval; a gap between the bars, or a margin past the last
    /// edge, both draw a piece of that interval as if no bin covered it.
    let histogramSeries (name: string) (h: Stat.Histogram<'u>) : Series<'u, 1> * Geom =
        let counts = h.Frequencies

        let s: Series<'u, 1> =
            { Name = name
              X = h.Centers
              Y = counts
              XScale = Scale.linear h.Unit (h.Edges.[0], h.Edges.[h.Edges.Length - 1])
              YScale = Scale.linear U.one (fromZero counts) }

        s, Geom.bar 1.0 s

    /// The line series a kernel density estimate is drawn as.
    ///
    /// **`Series<'u, 1/'u>`.** The y axis of a density over metres is in reciprocal metres, and
    /// this is where the library says it out loud: the axis labels itself `m⁻¹` off the witness
    /// `Stat.density` built, and `Figure.unify` refuses to put this layer on the same panel as
    /// the sample it summarises — which is correct, and is a mistake most plotting libraries
    /// will draw for you.
    let densitySeries (name: string) (d: Stat.Density<'u>) : Series<'u, 1 / 'u> * Geom =
        let s: Series<'u, 1 / 'u> =
            { Name = name
              X = d.X
              Y = d.Y
              XScale = Scale.linear d.Unit (d.X.[0], d.X.[d.X.Length - 1])
              YScale = Scale.linear d.DensityUnit (fromZero d.Y) }

        s, GeomLine

    /// The staircase an empirical CDF is drawn as, and the y domain it is known to occupy.
    ///
    /// Two points per distinct value — the foot and the head of its riser — because `GeomLine`
    /// through one point per value draws a diagonal where the function has a jump, and an ECDF
    /// interpolated between observations asserts data between them that was not observed.
    ///
    /// **`GeomStep` exists now and this still does not use it**, which is worth stating because
    /// the obvious reading is that it should. `GeomStep StepAfter` draws the riser
    /// *between* two points, so it has no riser to draw at the first observation — and the jump
    /// from zero to `1/n` at the smallest datum is the one an ECDF is read for. The doubled
    /// array draws it. `Chart.step` is the geom's own front door for the data that has no such
    /// edge.
    ///
    /// The y domain is `0 … 1` stated rather than measured: an ECDF's range is known before the
    /// data is, and taking it from the sample instead would start the axis at `1/n`.
    let ecdfSeries (name: string) (e: Stat.Ecdf<'u>) : Series<'u, 1> * Geom =
        let n = e.X.Length
        let xs = Array.zeroCreate<float<'u>> (2 * n)
        let ys = Array.zeroCreate<float> (2 * n)

        for i in 0 .. n - 1 do
            let below = if i = 0 then 0.0 else e.F.[i - 1]
            xs.[2 * i] <- e.X.[i]
            ys.[2 * i] <- below
            xs.[2 * i + 1] <- e.X.[i]
            ys.[2 * i + 1] <- e.F.[i]

        let s: Series<'u, 1> =
            { Name = name
              X = xs
              Y = ys
              XScale = Scale.linear e.Unit (paddedOr 0.05 e.X)
              YScale = Scale.linear U.one (0.0, 1.0) }

        s, GeomLine

    /// A figure from an already-computed histogram — the door for a caller who chose the bins.
    let ofHistogram (h: Stat.Histogram<'u>) : Figure =
        let s, g = histogramSeries "" h
        ofSeries g s

    let internal histogram (u: U<'u>) (xs: float<'u>[]) : Figure = ofHistogram (Stat.bin u xs)

    let internal histogramWith (u: U<'u>) (bins: int) (xs: float<'u>[]) : Figure = ofHistogram (Stat.binWith u bins xs)

    /// A figure from an already-computed density — the door for a caller who chose the bandwidth.
    let ofDensity (d: Stat.Density<'u>) : Figure =
        let s, g = densitySeries "" d
        ofSeries g s

    let internal density (u: U<'u>) (xs: float<'u>[]) : Figure = ofDensity (Stat.density u xs)

    /// A figure from an already-computed ECDF.
    let ofEcdf (e: Stat.Ecdf<'u>) : Figure =
        let s, g = ecdfSeries "" e
        ofSeries g s

    let internal ecdf (u: U<'u>) (xs: float<'u>[]) : Figure = ofEcdf (Stat.ecdf u xs)

    let internal addFit (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let f = Stat.regression ux uy x y
        let fx, fy = Stat.fitLine f x

        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i GeomLine (Erase.packSeries (series "" ux uy fx fy)) |])

    let internal addLoess (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let l = Stat.loess ux uy x y

        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i GeomLine (Erase.packSeries (series "" ux uy l.X l.Y)) |])

    let internal addLoessWith (span: float) (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let l = Stat.loessWith ux uy span Stat.DefaultLoessPoints x y

        fig
        |> addLayers (fun i -> [| layerOf "" fig.Theme i GeomLine (Erase.packSeries (series "" ux uy l.X l.Y)) |])

    let internal fit (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let fx, fy = Stat.fitLine (Stat.regression ux uy x y) x
        ofSeries GeomLine (series "" ux uy fx fy)

    let internal loess (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let l = Stat.loess ux uy x y
        ofSeries GeomLine (series "" ux uy l.X l.Y)

    let internal loessWith (span: float) (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let l = Stat.loessWith ux uy span Stat.DefaultLoessPoints x y
        ofSeries GeomLine (series "" ux uy l.X l.Y)

    /// **The categorical front door**: a chart whose x is a category rather than a
    /// quantity.
    ///
    /// A sibling module rather than a `Chart.bars` beside `Chart.bar`, for two reasons. The
    /// names would differ by one letter while taking entirely different arguments, which is how
    /// a caller gets an error message about the wrong thing; and this module grows — a
    /// categorical scatter and a boxplot are the same axis with a different geom.
    ///
    /// The category is *stated as data*, exactly as a unit witness is: `keys` is one value per
    /// row, and the level set is derived from it in first-appearance order (`Levels.ofSeq`). The
    /// y axis is dimensioned as everywhere else, so `Chart.Category.barIn U.metre keys yields`
    /// prints named bands under `x [m]` with nothing configured.
    ///
    /// Repeated keys are **not** aggregated: two rows with the same key are two bars in one
    /// band, which is honest about the data. Counting them is a stat's job, and `Category.count`
    /// is that stat with its chart — an explicit call, because doing it silently here would be
    /// the library deciding what the data means.
    [<RequireQualifiedAccess>]
    module Category =

        let internal series (name: string) (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) : Levels<'k> * Series<1, 'uy> =
            if keys.Length <> values.Length then
                invalidArg
                    "values"
                    (sprintf "Marey: series '%s' has %d keys and %d values." name keys.Length values.Length)

            let levels = Levels.ofSeq keys

            let s: Series<1, 'uy> =
                { Name = name
                  X = Levels.positions levels keys
                  Y = values
                  XScale = Levels.scale levels
                  YScale = Scale.linear uy (paddedOr 0.05 values) }

            levels, s

        /// The same series with the bar rule on y: zero is in the domain, because a bar is a
        /// length from it.
        let private barSeries (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) =
            let levels, s = series "" uy keys values

            levels,
            { s with
                YScale = Scale.withDomain (withZero (paddedOr 0.05 values)) s.YScale }

        /// A categorical axis is titled by its bands, so the conventional symbol is suppressed.
        ///
        /// `Axes.defaultLabel` reads the quantity name out of the dimension — `t` for a time
        /// axis, `x` for a length one — and a category's dimension is `1`, so it falls back to
        /// the axis's own name and prints a bare `x` underneath bands already labelled
        /// `control`, `treated`. Two different meanings of `x` in one figure, one of which is
        /// noise. An explicit empty label wins over the fallback, and `Chart.withXLabel` still
        /// puts a real name back.
        let private unlabelledX (fig: Figure) =
            { fig with
                Panels =
                    fig.Panels
                    |> Array.map (fun p ->
                        { p with
                            XAxis = { p.XAxis with Label = Some "" } }) }

        let internal bar (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) : Figure =
            let _, s = barSeries uy keys values
            ofSeries (Geom.bar 0.7 s) s |> unlabelledX

        /// How much of its row's band an event's tick or a span's bar takes.
        [<Literal>]
        let RowHeight = 0.8

        /// A categorical y is titled by its rows, as a categorical x is by its bands.
        let private unlabelledY (fig: Figure) =
            { fig with
                Panels =
                    fig.Panels
                    |> Array.map (fun p ->
                        { p with
                            YAxis = { p.YAxis with Label = Some "" } }) }

        /// **Events in rows** (matplotlib's `eventplot`): a short upright tick at each instant,
        /// in the band of its row's key, the rows named by their keys in first-appearance order
        /// from the bottom. A row with no events keeps its band.
        let internal events (ux: U<'ux>) (rows: ('k * float<'ux>[])[]) : Figure =
            let keys = rows |> Array.map fst
            let levels = Levels.ofSeq keys
            let at = Levels.positions levels keys
            let xs = rows |> Array.collect snd
            let mids = rows |> Array.mapi (fun i (_, ts) -> Array.create ts.Length at.[i]) |> Array.collect id

            let s: Series<'ux, 1> =
                { Name = ""
                  X = xs
                  Y = mids |> Array.map (fun y -> (y - RowHeight / 2.0) * 1.0<1>)
                  XScale = Scale.linear ux (paddedOr 0.05 xs)
                  YScale = Levels.scale levels }

            ofSeries (Geom.segment s xs (mids |> Array.map (fun y -> (y + RowHeight / 2.0) * 1.0<1>))) s |> unlabelledY

        /// **Spans in rows** (matplotlib's `broken_barh`): a bar from each interval's start to its
        /// end, in the band of its row's key. Over a time axis, a schedule.
        let internal spans (ux: U<'ux>) (rows: ('k * (float<'ux> * float<'ux>)[])[]) : Figure =
            let keys = rows |> Array.map fst
            let levels = Levels.ofSeq keys
            let at = Levels.positions levels keys
            let starts = rows |> Array.collect (snd >> Array.map fst)
            let ends = rows |> Array.collect (snd >> Array.map snd)
            let mids = rows |> Array.mapi (fun i (_, iv) -> Array.create iv.Length at.[i]) |> Array.collect id
            let bottom = mids |> Array.map (fun y -> (y - RowHeight / 2.0) * 1.0<1>)
            let top = mids |> Array.map (fun y -> (y + RowHeight / 2.0) * 1.0<1>)

            let s: Series<'ux, 1> =
                { Name = ""
                  X = starts
                  Y = mids |> Array.map (fun y -> y * 1.0<1>)
                  XScale = Scale.linear ux (paddedOr 0.05 (Array.append starts ends))
                  YScale = Levels.scale levels }

            ofSeries (Geom.rect s starts bottom ends top) s |> unlabelledY

        let internal scatter (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) : Figure =
            let _, s = series "" uy keys values
            ofSeries GeomPoint s |> unlabelledX

        /// How much of a key's band a grouped or stacked bar takes, all its groups together.
        [<Literal>]
        let GroupWidth = 0.8

        let private checkGroups (keys: 'k[]) (groups: 'g[]) (values: float<'uy>[]) =
            if keys.Length <> values.Length || groups.Length <> values.Length then
                invalidArg
                    "values"
                    (sprintf "Marey: %d keys, %d groups and %d values; each row needs one of each." keys.Length groups.Length values.Length)

        let private rowsOf (groups: 'g[]) (g: 'g) =
            [| for i in 0 .. groups.Length - 1 do
                   if HashIdentity.Structural.Equals(groups.[i], g) then
                       yield i |]

        /// One layer per group, named by it and in the next palette slot, from each group's points
        /// and bars; the first group's layer starts the figure.
        let private layered (parts: (Series<1, 'uy> * Geom)[]) : Figure =
            let first, rest = parts.[0], parts.[1..]

            rest
            |> Array.fold (fun fig (s, g) -> fig |> add (ofSeries g s)) (ofSeries (snd first) (fst first))

        /// The x position of a group's bars: the key's band centre, moved to the group's slot.
        let private slot (groupCount: int) (gi: int) =
            let w = GroupWidth / float groupCount
            -GroupWidth / 2.0 + (float gi + 0.5) * w

        /// **Grouped bars** (matplotlib's bars with offsets, ggplot's `position_dodge`): a bar per
        /// (key, group), the groups side by side inside the key's band, each group one layer with
        /// one legend entry and the next colour. A (key, group) with no row leaves its slot empty,
        /// so a group's bars stand in the same place under every key.
        let internal barsBy (uy: U<'uy>) (keys: 'k[]) (groups: 'g[]) (values: float<'uy>[]) : Figure =
            checkGroups keys groups values
            let levels = Levels.ofSeq keys
            let groupLevels = Levels.ofSeq groups
            let n = groupLevels.Values.Length

            if n = 0 then
                invalidArg "values" "Marey: grouped bars need at least one row."

            let at = Levels.positions levels keys
            let domain = withZero (paddedOr 0.05 values)

            [| for gi in 0 .. n - 1 do
                   let rows = rowsOf groups groupLevels.Values.[gi]
                   let offset = slot n gi

                   let s: Series<1, 'uy> =
                       { Name = groupLevels.Labels.[gi]
                         X = rows |> Array.map (fun i -> (at.[i] + offset) * 1.0<1>)
                         Y = rows |> Array.map (fun i -> values.[i])
                         XScale = Levels.scale levels
                         YScale = Scale.linear uy domain }

                   yield s, GeomBarOn(Array.zeroCreate rows.Length, GroupWidth / float n) |]
            |> layered
            |> unlabelledX

        /// Running sums of each group's parts, by key: positive parts from zero up and negative
        /// ones from zero down, in group order. Returns each row's bottom and top.
        let private stacks (keys: 'k[]) (groups: 'g[]) (groupOrder: 'g[]) (values: float[]) =
            let up = System.Collections.Generic.Dictionary<'k, float>(HashIdentity.Structural)
            let down = System.Collections.Generic.Dictionary<'k, float>(HashIdentity.Structural)
            let bottom = Array.zeroCreate values.Length
            let top = Array.zeroCreate values.Length

            for g in groupOrder do
                for i in rowsOf groups g do
                    let v = values.[i]
                    let sums = if v >= 0.0 then up else down
                    let b = match sums.TryGetValue keys.[i] with | true, x -> x | _ -> 0.0
                    bottom.[i] <- b
                    top.[i] <- b + v
                    sums.[keys.[i]] <- b + v

            bottom, top

        /// Layers listed top-down in the legend, as the stack is read, drawn in the same order.
        let private topDown (fig: Figure) =
            { fig with Panels = fig.Panels |> Array.map (fun p -> { p with Layers = Array.rev p.Layers }) }

        /// **Stacked bars** (matplotlib's `bottom=`, ggplot's `position_stack`): a bar per key, its
        /// groups' parts on top of each other in group order, each group one layer and one legend
        /// entry. Negative parts stack down from zero, apart from the positive ones. The y axis
        /// reaches the tallest stack.
        let internal stackedBy (uy: U<'uy>) (keys: 'k[]) (groups: 'g[]) (values: float<'uy>[]) : Figure =
            checkGroups keys groups values
            let levels = Levels.ofSeq keys
            let groupLevels = Levels.ofSeq groups
            let n = groupLevels.Values.Length

            if n = 0 then
                invalidArg "values" "Marey: stacked bars need at least one row."

            let at = Levels.positions levels keys
            let bottom, top = stacks keys groups groupLevels.Values (values |> Array.map float)
            let domain = withZero (paddedOr 0.05 (Array.append bottom top |> Array.map tag<'uy>))

            [| for gi in 0 .. n - 1 do
                   let rows = rowsOf groups groupLevels.Values.[gi]

                   let s: Series<1, 'uy> =
                       { Name = groupLevels.Labels.[gi]
                         X = rows |> Array.map (fun i -> at.[i] * 1.0<1>)
                         Y = rows |> Array.map (fun i -> tag<'uy> top.[i])
                         XScale = Levels.scale levels
                         YScale = Scale.linear uy domain }

                   yield s, GeomBarOn(rows |> Array.map (fun i -> bottom.[i]), GroupWidth) |]
            |> layered
            |> topDown
            |> unlabelledX

        /// Error bars on grouped bars, at the same slots: `values ± errors`, one layer per group in
        /// the theme's foreground, out of the legend.
        let internal addErrorbarsBy (uy: U<'uy>) (keys: 'k[]) (groups: 'g[]) (values: float<'uy>[]) (errors: float<'uy>[]) (fig: Figure) : Figure =
            checkGroups keys groups values

            if errors.Length <> values.Length then
                invalidArg "errors" (sprintf "Marey: %d values but %d errors." values.Length errors.Length)

            let levels = Levels.ofSeq keys
            let groupLevels = Levels.ofSeq groups
            let n = groupLevels.Values.Length
            let at = Levels.positions levels keys

            fig
            |> addLayers (fun _ ->
                [| for gi in 0 .. n - 1 do
                       let rows = rowsOf groups groupLevels.Values.[gi]
                       let offset = slot n gi
                       let y = rows |> Array.map (fun i -> values.[i])

                       let reach = rows |> Array.collect (fun i -> [| values.[i] - errors.[i]; values.[i] + errors.[i] |])

                       let s: Series<1, 'uy> =
                           { Name = ""
                             X = rows |> Array.map (fun i -> (at.[i] + offset) * 1.0<1>)
                             Y = y
                             XScale = Levels.scale levels
                             YScale = Scale.linear uy (paddedOr 0.05 reach) }

                       let low = rows |> Array.map (fun i -> float (values.[i] - errors.[i]))
                       let high = rows |> Array.map (fun i -> float (values.[i] + errors.[i]))
                       let l = layerOf "" fig.Theme 0 (GeomErrorY(low, high)) (Erase.packSeries s)

                       yield
                           { l with
                               ShowInLegend = false
                               Style = { l.Style with Color = fig.Theme.Foreground } } |])

        /// **`count`**: one bar per level, as tall as the number of rows that carry
        /// it.
        ///
        /// The categorical counterpart of `Chart.histogram`, and it has the same two measures:
        /// no x measure at all, because a category has none, and `float<1>` on y, because
        /// a count is a number of rows.
        ///
        /// The level order is `Stat.count`'s, which is `Levels.ofSeq`'s, which is
        /// first-appearance — so a counted axis and a plotted one put the same category in the
        /// same band.
        let count (keys: seq<'k>) : Figure =
            let pairs = Stat.count (Array.ofSeq keys)
            bar U.one (pairs |> Array.map fst) (pairs |> Array.map (snd >> float))

        /// One point per **level** rather than per row, which is what a summarising geom needs:
        /// a box plot has one box per band however many rows went into it.
        ///
        /// The x array is the level numbers `0 … n-1` in level order, so `medianSpacing` reads
        /// a pitch of exactly one band and a width fraction means what it says.
        let private bandSeries
            (uy: U<'uy>)
            (levels: Levels<'k>)
            (domain: float<'uy> * float<'uy>)
            (mid: float<'uy>[])
            : Series<1, 'uy> =
            { Name = ""
              X = Array.init levels.Values.Length float
              Y = mid
              XScale = Levels.scale levels
              YScale = Scale.linear uy domain }

        let internal boxplot (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) : Figure =
            let groups = Stat.groupBy keys values
            let levels = Levels.ofSeq (groups |> Array.map fst)
            let summaries = groups |> Array.map (fun (_, vs) -> Stat.summary uy vs)

            let reach =
                summaries
                |> Array.collect (fun q ->
                    let lo, hi = q.Extent
                    [| lo; hi |])

            let s =
                bandSeries uy levels (paddedOr 0.05 reach) (summaries |> Array.map (fun q -> q.Median))

            ofSeries (Geom.boxplot 0.6 s summaries) s |> unlabelledX

        let internal violin (uy: U<'uy>) (keys: 'k[]) (values: float<'uy>[]) : Figure =
            let groups = Stat.groupBy keys values
            let levels = Levels.ofSeq (groups |> Array.map fst)
            let h = tag<'uy> (Stat.frameOf values).Bandwidth

            if float h <= 0.0 then
                invalidArg
                    "values"
                    "Marey: a violin needs a sample with spread. Every value here is the same, so there is no density to estimate."

            let densities =
                groups
                |> Array.map (fun (_, vs) -> Stat.densityWith uy h Stat.DefaultDensityPoints vs)

            let reach =
                densities |> Array.collect (fun d -> [| d.X.[0]; d.X.[d.X.Length - 1] |])

            let s =
                bandSeries uy levels (paddedOr 0.05 reach) (groups |> Array.map (fun (_, vs) -> Stat.quantile 0.5 vs))

            ofSeries (Geom.violin 0.8 s densities) s |> unlabelledX

    /// **Stacked areas** (matplotlib's `stackplot`): each series filled between the sum of those
    /// before it and the sum including it, one layer and one legend entry each, the legend top-down
    /// as the stack is read. Negative values stack down from zero, apart from positive ones.
    let internal stackArea (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (parts: (string * float<'uy>[])[]) : Figure =
        if parts.Length = 0 then
            invalidArg "parts" "Marey: a stacked area needs at least one series."

        for name, ys in parts do
            if ys.Length <> x.Length then
                invalidArg "parts" (sprintf "Marey: series '%s' has %d values for %d x values." name ys.Length x.Length)

        let up = Array.zeroCreate x.Length
        let down = Array.zeroCreate x.Length

        let bands =
            parts
            |> Array.map (fun (name, ys) ->
                let low = Array.zeroCreate x.Length
                let high = Array.zeroCreate x.Length

                for i in 0 .. x.Length - 1 do
                    let v = float ys.[i]
                    let sums = if v >= 0.0 then up else down
                    low.[i] <- sums.[i]
                    high.[i] <- sums.[i] + v
                    sums.[i] <- sums.[i] + v

                name, low, high)

        let reach = bands |> Array.collect (fun (_, low, high) -> Array.append low high) |> Array.map tag<'uy>
        let domain = withZero (paddedOr 0.05 reach)

        let fig =
            bands
            |> Array.map (fun (name, low, high) ->
                let s: Series<'ux, 'uy> =
                    { Name = name
                      X = x
                      Y = high |> Array.map tag<'uy>
                      XScale = Scale.linear ux (paddedOr 0.0 x)
                      YScale = Scale.linear uy domain }

                s, GeomRibbon(low, high))
            |> fun ps ->
                ps.[1..]
                |> Array.fold (fun fig (s, g) -> fig |> add (ofSeries g s)) (ofSeries (snd ps.[0]) (fst ps.[0]))

        { fig with Panels = fig.Panels |> Array.map (fun p -> { p with Layers = Array.rev p.Layers }) }

    /// The categorical front door in the unit-optional mode: `Chart.Category.Bar(keys,
    /// values, yUnit = U.metre)`. A type beside `module Category`, as `type Chart` stands beside
    /// `module Chart`, so `Chart.Category.count` still resolves to the module. The keys are data
    /// and have no unit; the values have the one stated, or none.
    [<AbstractClass; Sealed>]
    type Category =

        static member Series(name: string, keys: seq<'k>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Levels<'k> * Series<1, 1> =
            Category.series name (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq values)

        static member Bar(keys: seq<'k>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
            Category.bar (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq values)

        static member Scatter(keys: seq<'k>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
            Category.scatter (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq values)

        /// Events in rows: a tick at each instant, in its row's band.
        static member Events(rows: seq<'k * seq<float>>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit) : Figure =
            Category.events (U.erase xUnit) (rows |> Seq.map (fun (k, ts) -> k, Array.ofSeq ts) |> Array.ofSeq)

        /// Spans in rows: a bar from each interval's start to its end, in its row's band.
        static member Spans(rows: seq<'k * seq<float * float>>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit) : Figure =
            Category.spans (U.erase xUnit) (rows |> Seq.map (fun (k, iv) -> k, Array.ofSeq iv) |> Array.ofSeq)

        /// Grouped bars: a bar per (key, group), the groups side by side in the key's band.
        static member BarsBy
            (keys: seq<'k>, groups: seq<'g>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
            : Figure =
            Category.barsBy (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values)

        /// Stacked bars: a bar per key, its groups' parts on top of each other.
        static member StackedBy
            (keys: seq<'k>, groups: seq<'g>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
            : Figure =
            Category.stackedBy (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values)

        /// Error bars on grouped bars, at the same slots.
        static member AddErrorbarsBy
            (
                keys: seq<'k>,
                groups: seq<'g>,
                values: seq<float>,
                errors: seq<float>,
                [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
            ) : Figure -> Figure =
            Category.addErrorbarsBy (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq groups) (Array.ofSeq values) (Array.ofSeq errors)

        static member Boxplot(keys: seq<'k>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
            Category.boxplot (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq values)

        static member Violin(keys: seq<'k>, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
            Category.violin (U.erase yUnit) (Array.ofSeq keys) (Array.ofSeq values)

    // ---- Combinators. All pure; every one returns a new figure. -------------------------------

    let withTitle (t: string) (fig: Figure) = { fig with Title = t }
    let withSubtitle (t: string) (fig: Figure) = { fig with Subtitle = t }

    /// Re-theme, recolouring only the layers that were never coloured by hand.
    ///
    /// A layer's style is resolved values (same rule as `Theme`), so a layer coloured under the
    /// publication palette keeps that colour when the theme changes — unless it still has
    /// exactly the colour the old theme would have given it, which is the machine-checkable
    /// definition of "the user did not choose this". Explicit choices survive; defaults follow
    /// the theme.
    let withTheme (t: Theme) (fig: Figure) =
        let old = fig.Theme

        // A categorical channel's colours came off the outgoing theme's palette, so they follow
        // a retheme on exactly the rule a layer's style does: replaced when they are still what
        // the old theme would have chosen, kept when they are not. Without this, a rethemed
        // figure would draw its levels in the old palette while its unchannelled layers moved —
        // the worst of both, and silent.
        let retheme (c: Channel) =
            match c.Map with
            | ColorByLevel(levels, colors) when colors = Channel.levelColors old levels.Length ->
                { c with
                    Map = ColorByLevel(levels, Channel.levelColors t levels.Length) }
            | ShapeByLevel(levels, shapes) when shapes = Channel.levelShapes old levels.Length ->
                { c with
                    Map = ShapeByLevel(levels, Channel.levelShapes t levels.Length) }
            | _ -> c

        { fig with
            Theme = t
            Panels =
                fig.Panels
                |> Array.map (fun p ->
                    { p with
                        Layers =
                            p.Layers
                            |> Array.mapi (fun i l ->
                                let l =
                                    { l with
                                        Channels = l.Channels |> Array.map retheme }

                                if l.Style = Geom.styleOf old i l.Geom then
                                    { l with Style = Geom.styleOf t i l.Geom }
                                else
                                    l) }) }

    let private mapLast (f: Panel -> Panel) (fig: Figure) = mapPanel (lastPanel fig) f fig

    /// `f` on the last panel, or on every panel of its colour share group when it has one: the
    /// group draws one bar, so its colour axis and its bar's settings are the group's.
    let private mapColourGroup (f: Panel -> Panel) (fig: Figure) =
        let group = if fig.Panels.Length = 0 then 0 else abs fig.Panels.[lastPanel fig].ColorShare

        if group = 0 then
            mapLast f fig
        else
            { fig with Panels = fig.Panels |> Array.map (fun p -> if abs p.ColorShare = group then f p else p) }

    let private mapLastLayer (f: Layer -> Layer) (fig: Figure) =
        mapLast
            (fun p ->
                if p.Layers.Length = 0 then
                    p
                else
                    { p with
                        Layers = p.Layers |> Array.mapi (fun i l -> if i = p.Layers.Length - 1 then f l else l) })
            fig

    /// Name the most recently added series. The name is what the legend shows and what the
    /// `Annotated` node carries for hit-testing.
    let withName (n: string) (fig: Figure) =
        mapLastLayer (fun l -> { l with Name = n; ShowInLegend = true }) fig

    /// `f` on the most recently added series: its last layer, and the layers before it that
    /// join it (`Layer.JoinsNext`), such as the error bars under an uncertain series' points.
    let private mapLastSeries (f: Layer -> Layer) (fig: Figure) =
        mapLast
            (fun p ->
                let n = p.Layers.Length
                // The series starts at the first of the run of joining layers before the last.
                let mutable first = n - 1

                while first > 0 && p.Layers.[first - 1].JoinsNext do
                    first <- first - 1

                { p with Layers = p.Layers |> Array.mapi (fun i l -> if i >= first then f l else l) })
            fig

    /// Colour the most recently added series, every layer of it: an uncertain series' error bars
    /// with its points, a fit's band with its curve.
    let withColor (c: Color) (fig: Figure) =
        mapLastSeries (fun l -> { l with Style = Geom.withColor c l.Style }) fig

    let withStyle (f: GeomStyle -> GeomStyle) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = f l.Style }) fig

    /// Dash the most recently added series: alternating lengths drawn and left out, in pixels,
    /// `Chart.withDash [ 5.0<px>; 3.0<px> ]`. Empty draws it solid.
    let withDash (d: seq<float<px>>) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = Geom.withDash (Array.ofSeq d) l.Style }) fig

    let withMarker (s: MarkerShape) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = Geom.withShape s l.Style }) fig

    /// **Give these rows nodes of their own**, by original row index.
    ///
    /// The IR batches a scatter's marks into one `Markers` node, so mark 42 has nothing a
    /// rewrite can address. Naming it here splits that batch three ways — before it, itself
    /// under `Keys.mark`, after it — and `Scene.mapKey (Keys.mark layer 42)` then reaches
    /// exactly one mark. Two extra nodes, not N.
    ///
    /// The storyboard's `highlight` calls this for you; it is public because addressing a mark
    /// is not an animation idea. Circling the outlier in a still figure wants the same node.
    ///
    /// Only a scatter (`GeomPoint`) can honour it — that is the geom whose marks are a batch.
    /// Rows named on a layer that draws a `Path` are carried and never asked for.
    let addressMarks (rows: seq<int>) (fig: Figure) : Figure =
        mapLastLayer (fun l -> { l with Addressed = Array.distinct (Array.append l.Addressed (Array.ofSeq rows)) }) fig

    /// **Name the rows of the most recently added series**, one key per row. Its marks
    /// are then keyed by these rather than by row: drop row 3 and every later mark keeps its
    /// name, and a storyboard's `morphTo` pairs each datum with the one of the same name. Keys
    /// must be unique; a duplicate is refused here, with the duplicated keys and their rows.
    ///
    /// `plot { key (fun r -> r.Station) }` is the same thing in the encoding block.
    let withKeys (keys: seq<string>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        mapLastLayer
            (fun l ->
                Keys.validate (Erase.seriesLength l.Data) keys
                { l with RowKeys = Array.copy keys })
            fig

    let withOpacity (o: float) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = Geom.withOpacity o l.Style }) fig

    /// **Outline the last layer's filled marks** (markers, bars, areas, rectangles, polygons,
    /// boxes, violins) in `color`, `width` wide, with its colour as their fill (matplotlib's
    /// `edgecolor`): white bars with a black edge, markers with a dark rim. The legend's swatch is
    /// outlined too.
    let withEdge (color: Color) (width: float<px>) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = { l.Style with Edge = Some color; EdgeWidth = Some width } }) fig

    /// **Hatch the last layer's filled marks** (matplotlib's `hatch=`): `withHatch (Hatch.ofPattern
    /// HatchPattern.Diagonal)`, lines 6 px apart, clipped to each mark, anchored to the plot so
    /// a stack's parts' lines meet across their seams. The legend's swatch is hatched too.
    let withHatch (hatch: Hatch) (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = { l.Style with Hatch = Some hatch } }) fig

    /// **Draw the last layer's filled marks without a fill**: the outline alone, in the edge's
    /// colour when `withEdge` gave one and in the layer's otherwise (matplotlib's
    /// `facecolors='none'`). A hollow series beside a filled one is the pair a greyscale page
    /// can still tell apart.
    let withHollow (fig: Figure) =
        mapLastLayer (fun l -> { l with Style = { l.Style with Hollow = true } }) fig

    /// **Draw the last layer as one image** at `dpi` dots per inch inside a vector figure: a
    /// scatter of 10⁵ points is then one picture in a PDF rather than 10⁵ paths, and the axes,
    /// the text and every other layer stay vector (matplotlib's `rasterized=True`). The Skia
    /// backend's PDF does it; an SVG or TikZ figure goes through `SkiaBackend.rasterizeMarked`
    /// first, in .NET. Under Fable, and through any other path, the layer is drawn as vectors.
    let withRasterized (dpi: float) (fig: Figure) =
        if not (dpi > 0.0) || Double.IsInfinity dpi then
            invalidArg "dpi" (sprintf "Marey: a layer is rasterised at a positive resolution in dots per inch, and %g is not one." dpi)

        mapLastLayer (fun l -> { l with Rasterize = Some dpi }) fig

    /// `f` on the last panel as it would be if `layers.[i]` were its last layer: the layers after
    /// it are set aside, `f` runs, and they are put back after whatever `f` left, so a layer `f`
    /// adds (bar labels, say) stands just after the one it belongs to.
    let private onLayerAt (verb: string) (i: int) (f: Figure -> Figure) (fig: Figure) : Figure =
        let pi = lastPanel fig
        let layers = fig.Panels.[pi].Layers
        let after = layers.[i + 1 ..]

        let scoped = mapPanel pi (fun p -> { p with Layers = layers.[.. i] }) fig
        let result = f scoped

        if result.Panels.Length <> fig.Panels.Length then
            invalidArg
                "f"
                (sprintf
                    "Marey: %s runs a verb on one layer of the last panel, and this one turned %d panels into %d."
                    verb
                    fig.Panels.Length
                    result.Panels.Length)

        if result.Panels.[pi].Layers.Length <= i then
            invalidArg "f" (sprintf "Marey: %s runs a verb on one layer of the last panel, and this one removed it." verb)

        mapPanel pi (fun p -> { p with Layers = Array.append p.Layers after }) result

    /// **Run a last-layer verb on the layer named `name`** in the last panel: `withEdge`,
    /// `withHatch`, `addBarLabels` or any other verb that acts on the last layer then acts on that
    /// one. Grouped and stacked bars make a layer per group, named by the group:
    ///
    /// ```fsharp
    /// Chart.Category.barsByIn U.electronvolt samples source gap
    /// |> Chart.onLayer "measured" (Chart.addBarLabels FormatAuto)
    /// |> Chart.onLayer "DFT" (Chart.withHatch (Hatch.ofPattern HatchPattern.Diagonal))
    /// ```
    ///
    /// A layer `f` adds stands just after the named one. The name must be one layer's, and the
    /// refusal lists the names there are.
    let onLayer (name: string) (f: Figure -> Figure) (fig: Figure) : Figure =
        let layers = if fig.Panels.Length = 0 then [||] else fig.Panels.[lastPanel fig].Layers

        let names () =
            layers
            |> Array.map (fun l -> l.Name)
            |> Array.filter (fun n -> n <> "")
            |> Array.distinct
            |> Array.map (sprintf "'%s'")
            |> String.concat ", "

        match layers |> Array.indexed |> Array.filter (fun (_, l) -> l.Name = name) with
        | [| i, _ |] -> onLayerAt "onLayer" i f fig
        | [||] when names () = "" ->
            invalidArg "name" (sprintf "Marey: onLayer found no layer named '%s'; the last panel has no named layers." name)
        | [||] ->
            invalidArg "name" (sprintf "Marey: onLayer found no layer named '%s'; the last panel's layers are %s." name (names ()))
        | many ->
            invalidArg
                "name"
                (sprintf "Marey: %d layers of the last panel are named '%s', so onLayer cannot tell which one is meant." many.Length name)

    /// **Run a last-layer verb on every layer** of the last panel, one layer at a time, in order:
    /// an edge on every group of grouped bars, labels on every part of a stack.
    ///
    /// ```fsharp
    /// Chart.Category.barsByIn U.electronvolt samples source gap
    /// |> Chart.onLayers (Chart.withEdge Palette.black 0.8<px>)
    /// ```
    ///
    /// The layers are the ones there before; a layer `f` adds is not visited, and stands just
    /// after the one it belongs to. Apply it before `addErrorbarsBy` when the error bars should
    /// not take the verb.
    let onLayers (f: Figure -> Figure) (fig: Figure) : Figure =
        if fig.Panels.Length = 0 then
            fig
        else
            let n = fig.Panels.[lastPanel fig].Layers.Length

            // From the last layer back, so a layer `f` adds never shifts the ones still to visit.
            (fig, [ n - 1 .. -1 .. 0 ]) ||> List.fold (fun acc i -> onLayerAt "onLayers" i f acc)

    /// **Where the last layer's stems start**, in its y numbers: 0 unless stated. The y domain
    /// widens to reach it.
    let withStemBaseline (baseline: float) (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                match l.Geom with
                | GeomStem _ ->
                    let data =
                        l.Data.Accept
                            { new ISeriesConsumer<PackedSeries> with
                                member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) =
                                    let lo, hi = s.YScale.Domain
                                    let b = tag<'uy> baseline
                                    Erase.packSeries { s with YScale = Scale.withDomain (min lo b, max hi b) s.YScale } }

                    { l with Geom = GeomStem baseline; Data = data }
                | _ -> invalidArg "fig" "Marey: withStemBaseline needs a stem layer last (Chart.stem or addStem).")
            fig

    /// **Let the most recently added layer move the axes.** A rule, a span or an
    /// annotation marks a place on the domain the data chose and stays out of it; this puts it
    /// back in, for the figure that must show the rule ("the panel must reach y = 0"). A data
    /// layer is in already, so on one this changes nothing.
    ///
    /// A rule joins on the axis it marks and only that one: a horizontal rule says nothing about
    /// x.
    let withDomainIncluded (fig: Figure) =
        mapLastLayer
            (fun l ->
                let inDomain =
                    match l.Geom with
                    | GeomRule(RuleH _)
                    | GeomRule(SpanH _) -> false, true
                    | GeomRule(RuleV _)
                    | GeomRule(SpanV _) -> true, false
                    | _ -> true, true

                { l with InDomain = inDomain })
            fig

    // ---- Annotations ------------------------------------------------------------

    /// An annotation's layer: one point, the place it marks, out of the domain on both axes
    ///, so labelling a point never moves the axes. The theme's foreground, not a palette
    /// colour. Text starts 6 px up and to the right of the point, so it does not cover the mark.
    let private annotationLayer (theme: Theme) (i: int) (text: string) (placement: TextPlacement<1>) (data: PackedSeries) : Layer =
        { layerOf "" theme i (GeomAnnotation(text, placement, ArrowNone)) data with
            Style = Geom.annotationStyle theme
            InDomain = (false, false)
            SecondaryY = false
            Rasterize = None }

    let private besidePoint: TextPlacement<1> = TextOffset { X = 6.0<px>; Y = 6.0<px> }

    let internal annotation (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (text: string) : Figure =
        figureOf [| annotationLayer Theme.initial 0 text besidePoint (Erase.packSeries (series "" ux uy [| x |] [| y |])) |]

    let internal annotate (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>) (y: float<'uy>) (text: string) (fig: Figure) : Figure =
        fig
        |> addLayers (fun i -> [| annotationLayer fig.Theme i text besidePoint (Erase.packSeries (series "" ux uy [| x |] [| y |])) |])

    let private mapAnnotation (f: string * TextPlacement<1> * ArrowStyle -> string * TextPlacement<1> * ArrowStyle) (fig: Figure) =
        mapLastLayer
            (fun l ->
                match l.Geom with
                | GeomAnnotation(text, placement, arrow) -> { l with Geom = GeomAnnotation(f (text, placement, arrow)) }
                | _ -> l)
            fig

    /// Put the most recent annotation's text `dx`, `dy` px from its point, y up. A device
    /// offset is the default kind, because it stays put under a zoom and a change of figure size.
    let withTextOffset (dx: float<px>) (dy: float<px>) (fig: Figure) : Figure =
        mapAnnotation (fun (text, _, arrow) -> text, TextOffset { X = dx; Y = dy }, arrow) fig

    /// Put the most recent annotation's text at a place in data space, in the axes' units.
    /// `Marey.UnitsOfMeasure` has the spelling that takes a witness per axis.
    let withTextAt (x: float) (y: float) (fig: Figure) : Figure =
        mapAnnotation (fun (text, _, arrow) -> text, TextAt(x, y), arrow) fig

    /// An arrow from the most recent annotation's text to its point: `ArrowStraight`, or
    /// `ArrowArc bend` for a curve bent `bend` times its length to the left.
    let withArrow (arrow: ArrowStyle) (fig: Figure) : Figure =
        mapAnnotation (fun (text, placement, _) -> text, placement, arrow) fig

    /// Text in the last panel's plot area at (`x`, `y`), as fractions of its width and
    /// height from the bottom left: a note in a corner. It is anchored on the side it is near, so
    /// `(0.98, 0.98)` hangs from the top right corner. For panel letters, `withPanelLetters`.
    let addPanelText (x: float) (y: float) (text: string) (fig: Figure) : Figure =
        let data = Erase.packSeries (series "" U.unspecified U.unspecified [| nan |] [| nan |])
        fig |> addLayers (fun i -> [| annotationLayer fig.Theme i text (TextInPanel(x, y)) data |])

    /// **Letter the panels**, "(a)", "(b)", … in reading order (row, then column), at the
    /// top left of each plot area in the panel-title face, bold. Assigned when the figure is
    /// drawn, so a panel added afterwards by `beside` or `above` is lettered too.
    let withPanelLetters (letter: LetterStyle) (fig: Figure) : Figure =
        { fig with Letters = Some { Letter = letter; Bold = true } }

    /// `withPanelLetters`, saying whether the letters are bold.
    let withPanelLettersWith (letter: LetterStyle) (bold: bool) (fig: Figure) : Figure =
        { fig with Letters = Some { Letter = letter; Bold = bold } }

    /// Label the points of the most recently added series, one string per point.
    ///
    /// **It reuses that layer's own data and style**, which is the whole reason it is a
    /// combinator and not a constructor: the labels then sit on the marks they name, in the
    /// colour of the series they belong to, and there is no second copy of the positions to
    /// fall out of step with the first. It is not in the legend — the labels *are* the reading,
    /// so a swatch saying so adds nothing.
    ///
    /// `Chart.withStyle` on the result moves the labels, because the offset and the face live in
    /// the geom and the style: `Chart.addLabels names |> Chart.withStyle (Geom.withFont small)`.
    let addLabels (labels: seq<string>) (fig: Figure) : Figure =
        let labels = Array.ofSeq labels
        mapLast
            (fun p ->
                if p.Layers.Length = 0 then
                    p
                else
                    let last = p.Layers.[p.Layers.Length - 1]
                    let n = Erase.seriesLength last.Data

                    if labels.Length <> n then
                        invalidArg "labels" (sprintf "Marey: the series has %d points and %d labels." n labels.Length)

                    { p with
                        Layers =
                            Array.append
                                p.Layers
                                [| { last with
                                       Geom = Geom.text labels
                                       Channels = [||]
                                       ShowInLegend = false
                                       Addressed = [||] } |] })
            fig

    // ---- Non-positional channels -----------------------------------------------

    /// Attach a channel to the most recently added layer.
    ///
    /// The length check is here rather than inside `Channel` because here is where the caller's
    /// array is: a channel with the wrong number of values would otherwise silently leave the
    /// tail of a series unmapped, and unmapped points are not drawn.
    ///
    /// Attaching a channel also puts the layer **in** the legend, which is what `ShowInLegend`
    /// now means: a categorical channel gives an unnamed layer something to enumerate, and
    /// `Figure.layerEntries` reads the flag before it enumerates anything. Without this line the
    /// primary case — `Chart.scatter |> Chart.colorByKey`, where the layer's name is empty and
    /// the flag is therefore `false` — would lose its legend.
    let private withChannel (what: string) (values: int) (ch: Channel) (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                let n = Erase.seriesLength l.Data

                if values <> n then
                    invalidArg
                        "values"
                        (sprintf "Marey: the %s channel has %d values but the series has %d points." what values n)

                { l with
                    Channels = Array.append l.Channels [| ch |]
                    ShowInLegend = true })
            fig

    /// **Colour by a category.** One colour per level, one batch per level, one legend entry
    /// per level — and the levels come from the keys themselves, in first-appearance order,
    /// exactly as `Chart.Category` derives them.
    ///
    /// ```fsharp
    /// Chart.scatterIn U.second U.metre ts xs
    /// |> Chart.colorByKey species
    /// |> Chart.shapeByKey species
    /// ```
    ///
    /// Applying both to the same keys is the colour-blind-safe scatter, and it is still *one
    /// batch per level*: the two channels read the same level number, so the grouping does not
    /// take their product.
    let colorByKey (keys: seq<'k>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        let levels = Levels.ofSeq keys

        withChannel "colour" keys.Length (Channel.colorByLevel fig.Theme levels.Labels (Levels.positions levels keys)) fig

    /// **Shape by a category** — the redundant encoding that keeps a scatter readable in
    /// greyscale and under colour-vision deficiency, which is why `MarkerShape` is on the
    /// batched node at all.
    let shapeByKey (keys: seq<'k>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        let levels = Levels.ofSeq keys

        withChannel "shape" keys.Length (Channel.shapeByLevel fig.Theme levels.Labels (Levels.positions levels keys)) fig

    /// **Hatch by a category**: a hatch per level from the theme's cycle (`Hatch.cycle` when it
    /// names none), on the last layer's filled marks, one legend entry per level with its hatch.
    /// With `colorByKey` on the same keys, one entry per level carries both.
    let hatchByKey (keys: seq<'k>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        let levels = Levels.ofSeq keys

        withChannel "hatch" keys.Length (Channel.hatchByLevel fig.Theme levels.Labels (Levels.positions levels keys)) fig

    /// **Filled or open by a category**: the first level filled, the second open, the third
    /// filled, in the keys' first-appearance order, on the last layer's filled marks. With
    /// `colorByKey` or `shapeByKey` on the same keys, one legend entry per level carries both.
    /// A layer whose levels want another pattern states it: `Channel.Map = HollowByLevel(levels,
    /// hollow)`.
    ///
    /// ```fsharp
    /// Chart.scatterIn U.pascal U.kelvin p t
    /// |> Chart.colorByKey source
    /// |> Chart.hollowByKey source
    /// ```
    let hollowByKey (keys: seq<'k>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        let levels = Levels.ofSeq keys

        withChannel "hollow" keys.Length (Channel.hollowByLevel levels.Labels (Levels.positions levels keys)) fig

    let internal colorByWith (ramp: Ramp) (u: U<'u>) (values: float<'u>[]) (fig: Figure) : Figure =
        let domain =
            match Scale.domainOf values with
            | Some d -> d
            | None -> tag<'u> 0.0, tag<'u> 1.0

        withChannel "colour" values.Length (Channel.colorByValue "" ramp (Scale.linear u domain) values) fig

    let internal colorBy (u: U<'u>) (values: float<'u>[]) (fig: Figure) : Figure =
        colorByWith fig.Theme.Sequential u values fig

    /// Name the quantity a colour channel encodes: `T` in `T [K]`. The unit half is never
    /// configured, exactly as on an axis.
    ///
    /// Without it the name is read from the channel's *dimension* — a kelvin channel is `T`, a
    /// time channel is `t` — and a dimension with no conventional symbol leaves the bar
    /// labelled with its unit alone rather than borrowing an axis's `y`.
    ///
    /// The name is the colour axis's (`Panel.ColorAxis.Label`), and the last layer's colour
    /// channel keeps it too, for a figure built before the panel had one.
    let withColorLabel (label: string) (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                { l with
                    Channels =
                        l.Channels
                        |> Array.map (fun c ->
                            match c.Map with
                            | ColorByValue _
                            | ColorByBins _ -> { c with Label = label }
                            | _ -> c) })
            fig
        |> mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Label = Some label } })

    let internal withColorDomain (u: U<'u>) (lo: float<'u>) (hi: float<'u>) (fig: Figure) : Figure =
        let angle = U.angleExponentOf u.Symbol u.Factors

        let rescale (scale: PackedScale) =
            scale.Accept
                { new IScaleConsumer<PackedScale> with
                    member _.Apply<[<Measure>] 'c>(s: Scale<'c>) =
                        // Either side unstated: no claim to check and no conversion to
                        // make, so the ends are taken as the numbers they are.
                        let both = s.Unit.Stated && u.Stated

                        if both && (s.Unit.Dim <> u.Dim || U.angleExponentOf s.Unit.Symbol s.Unit.Factors <> angle) then
                            invalidArg
                                "u"
                                (sprintf
                                    "Marey: a colour domain in %s cannot apply to a colour channel in %s."
                                    (UnitDisplay.renderExpanded Unicode u.Dim)
                                    (UnitDisplay.renderExpanded Unicode s.Unit.Dim))

                        let into (v: float<'u>) =
                            if both then U.ofSI s.Unit (U.toSI u v) else LanguagePrimitives.FloatWithMeasure<'c>(float v)

                        // An end the norm cannot place would give every mark no colour.
                        let mappable = Figure.mappableBy s.Kind

                        if not (mappable (float (into lo)) && mappable (float (into hi))) then
                            invalidArg
                                "lo"
                                (sprintf
                                    "Marey: a colour domain of %s … %s has an end a %s colour scale cannot place. A log scale needs both ends positive."
                                    (Num.shortest (float lo))
                                    (Num.shortest (float hi))
                                    (match s.Kind with
                                     | ScaleKind.Log _ -> "log"
                                     | ScaleKind.Symlog _ -> "symlog"
                                     | ScaleKind.Power _ -> "power"
                                     | ScaleKind.Reciprocal -> "reciprocal"
                                     | _ -> "linear"))

                        Erase.packScale (Scale.ofKind s.Kind s.Unit (into lo, into hi)) }

        let restate (l: Layer) =
            { l with
                Channels =
                    l.Channels
                    |> Array.map (fun c ->
                        match c.Map with
                        | ColorByValue(scale, ramp) -> { c with Map = ColorByValue(rescale scale, ramp) }
                        | _ -> c) }

        // A domain stated on a panel whose colour scale is shared is stated on its whole group,
        // as a shared axis's is.
        let group = if fig.Panels.Length = 0 then 0 else abs fig.Panels.[lastPanel fig].ColorShare

        if group = 0 then
            mapLastLayer restate fig
        else
            { fig with
                Panels =
                    fig.Panels
                    |> Array.map (fun p -> if abs p.ColorShare = group then { p with Layers = p.Layers |> Array.map restate } else p) }

    // ---- The colour axis --------------------------------------------------------------
    //
    // A continuous colour channel is a third axis of its panel, drawn as the colorbar. These are
    // the x axis's verbs on it: its kind is the norm the channel maps through, and its ticks,
    // format, prefix and look are the bar's.

    /// The last panel's colour axis, replaced. `Chart.axis "T"` names it.
    let withColorAxis (cfg: AxisConfig) (fig: Figure) = mapColourGroup (fun p -> { p with ColorAxis = cfg }) fig

    /// **The norm**: the scale every continuous colour channel on the last panel maps through,
    /// a channel added later included. `ScaleKind.Log 10.0` is a log norm, `ScaleKind.Symlog`
    /// a symmetric-log one, `ScaleKind.Power` a power one. The bar is ticked as an axis of that
    /// kind would be. A categorical kind is refused: a channel of levels has a legend, not a norm.
    let withColorScaleKind (k: ScaleKind) (fig: Figure) =
        match k with
        | ScaleKind.Ordinal _ ->
            invalidArg
                "k"
                "Marey: a colour scale cannot be categorical. A colour channel over levels is drawn with Chart.colorByKey and keyed by a legend."
        | _ -> mapColourGroup (fun p -> Figure.adoptColorKind { p with ColorAxis = { p.ColorAxis with Kind = Some k } }) fig

    /// A log norm on the last panel's colour channels (matplotlib's `LogNorm`). The domain is
    /// taken over the positive values when the one it had holds zero or a negative end.
    let withColorLog (fig: Figure) = withColorScaleKind (ScaleKind.Log 10.0) fig

    /// A symmetric-log norm (matplotlib's `SymLogNorm`): linear within `±linthresh`, in the
    /// channel's own numbers, logarithmic in `logBase` beyond. The bar is ticked at 0 and the
    /// decades past the threshold on both sides.
    let withColorSymlog (logBase: float) (linthresh: float) (fig: Figure) =
        withColorScaleKind (ScaleKind.Symlog(logBase, linthresh)) fig

    /// A power norm (matplotlib's `PowerNorm`): the value to the power `p` along the ramp.
    /// `0.5` spreads the low end, `2.0` the high end.
    let withColorPower (p: float) (fig: Figure) = withColorScaleKind (ScaleKind.Power p) fig

    /// The unit of the last panel's first continuous colour channel, when it states one.
    let private colourUnitOf (fig: Figure) : IScaleErased option =
        if fig.Panels.Length = 0 then
            None
        else
            fig.Panels.[lastPanel fig].Layers
            |> Array.tryPick (fun l ->
                l.Channels
                |> Array.tryPick (fun c ->
                    match c.Map with
                    | ColorByValue(scale, _)
                    | ColorByBins(scale, _, _) -> Some(Channel.erasedScale scale)
                    | _ -> None))

    /// Refuse a unit in another dimension than the colour channel's, both named.
    let private checkColourUnit (what: string) (u: IUnit) (fig: Figure) =
        match colourUnitOf fig with
        | Some scale when u.Stated && scale.Stated && (u.Dim <> scale.Dim || U.angleExponentOf u.Symbol u.Factors <> U.angleExponentOf scale.Symbol scale.Factors) ->
            let name (sym, factors, dim, toSI, offset) =
                UnitDisplay.unitTextErasedWith Unicode UnitRegistry.si Prefix.none sym factors dim toSI offset

            invalidArg
                "unit"
                (sprintf
                    "Marey: %s in %s cannot apply to a colour channel in %s. Two physical dimensions cannot share an axis."
                    what
                    (name (u.Symbol, u.Factors, u.Dim, u.ToSI, u.OffsetSI))
                    (name (scale.Symbol, scale.Factors, scale.Dim, scale.ToSI, scale.OffsetSI)))
        | _ -> ()

    let internal withColorTickSpec (ticks: TickSpec) (unit: U<1>) (fig: Figure) =
        checkColourUnit "colour ticks" (unit :> IUnit) fig
        mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Ticks = ticks; TickUnit = unit } }) fig

    /// A tick at every multiple of `step` on the last panel's colorbar, in the channel's own
    /// numbers. `Marey.UnitsOfMeasure` has the spelling that takes a witness and checks it.
    let withColorTicksEvery (step: float) (fig: Figure) = withColorTickSpec (TicksEvery step) U.unspecified fig

    /// Ticks at these values on the colorbar, labelled as chosen ticks would be.
    let withColorTicksAt (values: seq<float>) (fig: Figure) = withColorTickSpec (TicksAt(Array.ofSeq values)) U.unspecified fig

    /// Ticks at these values on the colorbar, each with its own label: `-π`, `0`, `π` on a
    /// phase. The title keeps its unit.
    let withColorTicksNamed (ticks: seq<float * string>) (fig: Figure) =
        withColorTickSpec (TicksNamed(Array.ofSeq ticks)) U.unspecified fig

    /// How the colorbar's tick numbers are written. See `withXTickFormat`.
    let withColorTickFormat (format: TickFormat) (fig: Figure) =
        mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Format = format } }) fig

    /// Write the colorbar in `prefix` rather than the one its domain selects.
    let withColorPrefix (prefix: Prefix) (fig: Figure) =
        mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Prefix = Some prefix } }) fig

    /// The colorbar's minor ticks: `MinorEvery step` in the channel's numbers or `MinorCount n`
    /// draws them; `MinorAuto` and `MinorOff` draw none on a bar.
    let withColorMinorTicks (minor: MinorSpec) (fig: Figure) =
        mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Minor = minor } }) fig

    /// How much of the colorbar's axis is drawn. `AxisHidden` draws no bar at all, and the
    /// panel takes no column for one; the marks keep their colours.
    let withColorLook (look: AxisLook) (fig: Figure) =
        mapColourGroup (fun p -> { p with ColorAxis = Figure.withLook look p.ColorAxis }) fig

    /// What the last layer's continuous colour channel does with a finite value beyond its
    /// domain: `Clamp` draws it in the end colour (the default, and the bar then has a triangle
    /// at that end), `Drop` leaves it out and counts it, as a NaN is.
    let withColorOutside (outside: Outside) (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                { l with
                    Channels =
                        l.Channels
                        |> Array.map (fun c ->
                            match c.Map with
                            | ColorByValue _
                            | ColorByBins _ -> { c with Outside = outside }
                            | _ -> c) })
            fig

    /// The last layer's colour centre, in raw numbers of the channel's own unit, or converted
    /// from `u` when both state one.
    let internal withColorCentreIn (u: IUnit) (at: float) (fig: Figure) : Figure =
        checkColourUnit "a colour centre" u fig

        let centre (l: Layer) =
            { l with
                Channels =
                    l.Channels
                    |> Array.map (fun c ->
                        match c.Map with
                        | ColorByValue(scale, _) ->
                            let s = Channel.erasedScale scale

                            let value =
                                if u.Stated && s.Stated then (at * u.ToSI + u.OffsetSI - s.OffsetSI) / s.ToSI else at

                            { c with Centre = Some value }
                        | _ -> c) }

        // A centre stated on a panel whose colour scale is shared is stated on its whole group,
        // as a domain is.
        let group = if fig.Panels.Length = 0 then 0 else abs fig.Panels.[lastPanel fig].ColorShare

        if group = 0 then
            mapLastLayer centre fig
        else
            { fig with
                Panels =
                    fig.Panels
                    |> Array.map (fun p -> if abs p.ColorShare = group then { p with Layers = p.Layers |> Array.map centre } else p) }

    /// **A colour scale symmetric about its centre** (matplotlib's `CenteredNorm`): the last
    /// layer's colour domain widened to the same distance on both sides of the centre (`0` unless
    /// `withColorCentre` stated another), so a diverging ramp's neutral is at the centre without
    /// moving. The domain is the one the channel has at the call; state a domain first to start
    /// from it.
    let withColorSymmetric (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                { l with
                    Channels =
                        l.Channels
                        |> Array.map (fun c ->
                            match c.Map with
                            | ColorByValue(scale, ramp) ->
                                let centre = defaultArg c.Centre 0.0
                                let lo, hi = Axis.domainOfPacked scale
                                let half = max (abs (lo - centre)) (abs (hi - centre))
                                let a, b = centre - half, centre + half
                                let domain = if lo <= hi then a, b else b, a

                                let widened =
                                    scale.Accept
                                        { new IScaleConsumer<PackedScale> with
                                            member _.Apply<[<Measure>] 'c>(s: Scale<'c>) =
                                                Erase.packScale (
                                                    Scale.ofKind s.Kind s.Unit (tag<'c> (fst domain), tag<'c> (snd domain))
                                                ) }

                                { c with Map = ColorByValue(widened, ramp) }
                            | _ -> c) })
            fig

    /// The last layer's continuous colour channel binned at `edges`, converted from `u` into the
    /// channel's unit when both state one, coloured by `colors` or by its ramp.
    let internal withColorBinsIn (u: IUnit) (edges: float[]) (colors: Color[] option) (fig: Figure) : Figure =
        checkColourUnit "colour bin edges" u fig
        Channel.checkEdges edges

        match colors with
        | Some cs when cs.Length <> edges.Length - 1 ->
            invalidArg
                "colors"
                (sprintf "Marey: %d colour bin edges make %d bins, and %d colours were given." edges.Length (edges.Length - 1) cs.Length)
        | _ -> ()

        mapLastLayer
            (fun l ->
                { l with
                    Channels =
                        l.Channels
                        |> Array.map (fun c ->
                            // A channel binned before is binned again from the theme's ramp: its
                            // own ramp went when it was first binned.
                            let continuous =
                                match c.Map with
                                | ColorByValue(scale, ramp) -> Some(scale, ramp)
                                | ColorByBins(scale, _, _) -> Some(scale, fig.Theme.Sequential)
                                | _ -> None

                            match continuous with
                            | Some(scale, ramp) ->
                                let s = Channel.erasedScale scale

                                let into (v: float) =
                                    if u.Stated && s.Stated then (v * u.ToSI + u.OffsetSI - s.OffsetSI) / s.ToSI else v

                                let edges = edges |> Array.map into

                                let rescaled =
                                    scale.Accept
                                        { new IScaleConsumer<PackedScale> with
                                            member _.Apply<[<Measure>] 'c>(sc: Scale<'c>) =
                                                Erase.packScale (
                                                    Scale.ofKind sc.Kind sc.Unit (tag<'c> edges.[0], tag<'c> edges.[edges.Length - 1])
                                                ) }

                                let colours = defaultArg colors (Channel.binColors ramp (edges.Length - 1))
                                { c with Map = ColorByBins(rescaled, edges, colours) }
                            | _ -> c) })
            fig

    /// **Bins at stated edges** (matplotlib's `BoundaryNorm`): the last layer's colour channel
    /// takes one colour per bin, sampled from its ramp at each bin's middle along the bar, and a
    /// value takes its bin's exactly. `withColorBins [ 0.0; 1.0; 2.0; 5.0; 10.0; 20.0; 50.0 ]`
    /// is six bins, the bar six equal bands ticked at the edges. A value on an edge is in the bin
    /// above it; one beyond the edges is drawn in the end bin's colour and the bar gets a
    /// triangle there, unless `withColorOutside Drop`. Raw, in the channel's own numbers.
    let withColorBins (edges: seq<float>) (fig: Figure) : Figure =
        withColorBinsIn (U.unspecified :> IUnit) (Array.ofSeq edges) None fig

    /// Bins at stated edges, each in a colour given: one fewer colour than edges.
    let withColorBinsColored (edges: seq<float>) (colors: seq<Color>) (fig: Figure) : Figure =
        withColorBinsIn (U.unspecified :> IUnit) (Array.ofSeq edges) (Some(Array.ofSeq colors)) fig

    /// Lay the last panel's colorbar under its x axis's title, as wide as the plot and ticked
    /// below, rather than upright on its right.
    let withColorbarBelow (fig: Figure) : Figure =
        mapColourGroup (fun p -> { p with Colorbar = { p.Colorbar with Placement = ColorbarBelow } }) fig

    /// The last panel's colorbar as a fraction of the plot side it runs along, centred
    /// (matplotlib's `shrink`): `withColorbarLength 0.8`.
    let withColorbarLength (fraction: float) (fig: Figure) : Figure =
        if not (fraction > 0.0 && fraction <= 1.0) then
            invalidArg "fraction" (sprintf "Marey: a colorbar's length is a fraction of the plot's side, above 0 and at most 1, and %g is not." fraction)

        mapColourGroup (fun p -> { p with Colorbar = { p.Colorbar with Length = fraction } }) fig

    /// **One colour scale for every panel the figure has now** (matplotlib's
    /// `fig.colorbar(im, ax=[a, b])`): their continuous colour channels take the first one's
    /// mapping over the union of their domains, and the figure draws one bar for them, beside
    /// (or, under `withColorbarBelow`, below) the panels, along their plots. Two dimensions among
    /// them are refused here, naming both. A domain stated later on one of them is stated on all.
    let shareColor (fig: Figure) : Figure = Figure.shareColorRecorded fig

    /// Space a binned colorbar's bins in proportion to the scale rather than equally.
    let withColorbarProportional (fig: Figure) : Figure =
        mapColourGroup (fun p -> { p with Colorbar = { p.Colorbar with Spacing = ColorbarSpacing.Proportional } }) fig

    /// The texts contour levels are labelled with: each level as an axis over the levels would
    /// write it, in the prefix that axis would choose, and its unit after it (`5 mm`, `20 mm`).
    let private contourTexts (u: U<1>) (format: TickFormat) (levels: float[]) : string[] =
        let finite = levels |> Array.filter (fun v -> not (System.Double.IsNaN v || System.Double.IsInfinity v))

        if finite.Length = 0 then
            Array.create levels.Length ""
        else
            let lo, hi = Array.min finite, Array.max finite
            let scale = Erase.packScale (Scale.linear u (lo * 1.0<1>, (if hi > lo then hi else lo + 1.0) * 1.0<1>))
            let spec = Axes.specTicked (TicksAt finite) MinorOff format None Unicode 5 (Some "") AxisRight scale

            levels
            |> Array.map (fun v ->
                match spec.Ticks |> Array.tryFind (fun t -> abs (t.Value - v / Prefix.factor spec.Prefix) <= 1e-9 * max 1.0 (abs t.Value)) with
                | None -> ""
                | Some t ->
                    if System.String.IsNullOrEmpty spec.UnitText then t.Label else t.Label + " " + spec.UnitText)

    let private relabel (u: U<1>) (format: TickFormat) (fig: Figure) =
        mapLastLayer
            (fun l ->
                match l.Geom with
                | GeomField(f, FieldContours levels)
                | GeomField(f, FieldContoursLabelled(levels, _)) ->
                    { l with Geom = GeomField(f, FieldContoursLabelled(levels, { Texts = contourTexts u format levels; Unit = u; Format = format })) }
                | _ -> invalidArg "fig" "Marey: contour labels go on contour lines, and the last layer is not contours.")
            fig

    /// **Label the last layer's contour lines** (matplotlib's `clabel(inline=True)`): each line long
    /// enough to carry one gets its level on its straightest stretch, kept upright and clear of
    /// the plot's edge and of the other labels, and the lines are cut under every label. The
    /// level is written in `u`, with the prefix an axis over the levels would take: `5 mm`.
    let internal withContourLabelsIn (u: IUnit) (fig: Figure) : Figure = relabel (U.erase u) FormatAuto fig

    /// How the last layer's contour labels write their numbers (`FormatFixed 1`), in the unit
    /// they were labelled in.
    let withContourLabelFormat (format: TickFormat) (fig: Figure) : Figure =
        let unit =
            if fig.Panels.Length = 0 then
                U.unspecified
            else
                fig.Panels.[lastPanel fig].Layers
                |> Array.tryLast
                |> Option.bind (fun l ->
                    match l.Geom with
                    | GeomField(_, FieldContoursLabelled(_, labels)) -> Some labels.Unit
                    | _ -> None)
                |> Option.defaultValue U.unspecified

        relabel unit format fig

    /// Whether the last panel's colorbar draws a triangle at an end: `ColorExtend.Auto` (where
    /// the data is clipped, the default), `Neither`, `Min`, `Max` or `Both`.
    let withColorExtend (extend: ColorExtend) (fig: Figure) : Figure =
        mapColourGroup (fun p -> { p with Colorbar = { p.Colorbar with Extend = extend } }) fig

    /// The last panel's colorbar settings, changed by `f`.
    let withColorbar (f: ColorbarConfig -> ColorbarConfig) (fig: Figure) : Figure =
        mapColourGroup (fun p -> { p with Colorbar = f p.Colorbar }) fig

    /// The nodes of a full lattice, if the points are one: each pairing of a distinct x with a
    /// distinct y exactly once. The sorted xs and ys, and for each node (x fastest) its row.
    let private latticeOf (x: float[]) (y: float[]) : (float[] * float[] * int[]) option =
        let finite (v: float) = not (System.Double.IsNaN v || System.Double.IsInfinity v)

        if x.Length <> y.Length || not (Array.forall finite x && Array.forall finite y) then
            None
        else
            let xs = x |> Array.distinct |> Array.sort
            let ys = y |> Array.distinct |> Array.sort

            if xs.Length < 2 || ys.Length < 2 || xs.Length * ys.Length <> x.Length then
                None
            else
                let rows = Array.create x.Length -1
                let mutable ok = true

                for k in 0 .. x.Length - 1 do
                    let node = System.Array.BinarySearch(ys, y.[k]) * xs.Length + System.Array.BinarySearch(xs, x.[k])

                    if rows.[node] >= 0 then ok <- false else rows.[node] <- k

                if ok then Some(xs, ys, rows) else None

    /// **A heatmap over positions.** Over a full lattice it is a field heatmap: one raster where
    /// the lattice is even in panel space, a cell per node with edges midway between neighbours
    /// where it is not (stated depths). Positions that are not a lattice are tiles at their
    /// median pitch.
    let internal heatmap
        (ux: U<'ux>)
        (uy: U<'uy>)
        (uz: U<'uz>)
        (x: float<'ux>[])
        (y: float<'uy>[])
        (z: float<'uz>[])
        : Figure =
        match latticeOf (Array.map float x) (Array.map float y) with
        | Some(xs, ys, rows) when z.Length = x.Length ->
            let domain (cs: float[]) =
                if FieldMarks.evenlySpaced cs then
                    let half = (cs.[1] - cs.[0]) / 2.0
                    cs.[0] - half, cs.[cs.Length - 1] + half
                else
                    cs.[0], cs.[cs.Length - 1]

            let x0, x1 = domain xs
            let y0, y1 = domain ys
            let nx = xs.Length

            let s: Series<'ux, 'uy> =
                { Name = ""
                  X = rows |> Array.mapi (fun k _ -> tag<'ux> xs.[k % nx])
                  Y = rows |> Array.mapi (fun k _ -> tag<'uy> ys.[k / nx])
                  XScale = Scale.linear ux (tag<'ux> x0, tag<'ux> x1)
                  YScale = Scale.linear uy (tag<'uy> y0, tag<'uy> y1) }

            let values = rows |> Array.map (fun r -> z.[r])

            ofSeries
                (GeomField(
                    { Xs = xs
                      Ys = ys
                      Values = values |> Array.map float
                      U = [||]
                      W = [||] },
                    FieldHeatmap false
                ))
                s
            |> colorBy uz values
        | _ -> tile ux uy (pitch x) (pitch y) x y |> colorBy uz z

    /// **A mesh** (matplotlib's `pcolormesh`): a rectangle per cell between stated edges, `nx + 1`
    /// along x and `ny + 1` along y, coloured by its value; `values.[j * nx + i]` is the cell
    /// right of `xEdges.[i]` and above `yEdges.[j]`. A cell whose value is NaN is not drawn.
    /// Each rectangle is projected corner by corner, so a log or a time axis takes it.
    let internal mesh
        (ux: U<'ux>)
        (uy: U<'uy>)
        (uv: U<'uv>)
        (xEdges: float<'ux>[])
        (yEdges: float<'uy>[])
        (values: float<'uv>[])
        : Figure =
        let nx, ny = xEdges.Length - 1, yEdges.Length - 1

        if nx < 1 || ny < 1 || values.Length <> nx * ny then
            invalidArg
                "values"
                (sprintf
                    "Marey: %d x edges and %d y edges make %d × %d cells, but %d values were given."
                    xEdges.Length
                    yEdges.Length
                    (max 0 nx)
                    (max 0 ny)
                    values.Length)

        let ascending (e: float[]) = e |> Array.pairwise |> Array.forall (fun (a, b) -> b > a)

        if not (ascending (Array.map float xEdges) && ascending (Array.map float yEdges)) then
            invalidArg "xEdges" "Marey: a mesh's edges ascend strictly along each axis."

        let n = nx * ny
        let i k = k % nx
        let j k = k / nx

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = Array.init n (fun k -> (xEdges.[i k] + xEdges.[i k + 1]) / 2.0)
              Y = Array.init n (fun k -> (yEdges.[j k] + yEdges.[j k + 1]) / 2.0)
              XScale = Scale.linear ux (xEdges.[0], xEdges.[nx])
              YScale = Scale.linear uy (yEdges.[0], yEdges.[ny]) }

        ofSeries
            (Geom.rect
                s
                (Array.init n (fun k -> xEdges.[i k]))
                (Array.init n (fun k -> yEdges.[j k]))
                (Array.init n (fun k -> xEdges.[i k + 1]))
                (Array.init n (fun k -> yEdges.[j k + 1])))
            s
        |> withStyle (fun st -> { st with FillOpacity = 1.0 })
        |> colorBy uv values

    /// **A 2-D histogram**, drawn: a mesh of its counts, the empty bins (NaN) not drawn, with a
    /// colorbar of counts. `withDensity` reads it as a density instead.
    let ofBin2d (b: Stat.Bin2d<'ux, 'uy>) : Figure =
        mesh b.XUnit b.YUnit U.one b.XEdges b.YEdges (b.Counts |> Array.map tag<1>)
        |> withColorLabel "count"

    let internal hist2dWith (ux: U<'ux>) (uy: U<'uy>) (bins: int * int) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofBin2d (Stat.bin2dWith ux uy bins x y)

    let internal hist2d (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofBin2d (Stat.bin2d ux uy x y)

    /// **The last 2-D histogram as a density**: each bin's count over the points drawn times its
    /// area, in `1/(x·y)`, so the colours integrate to 1; the colorbar reads `p` in that unit.
    let withDensity (fig: Figure) : Figure =
        mapLastLayer
            (fun l ->
                match l.Geom, l.Channels |> Array.tryFindIndex (fun c -> match c.Map with ColorByValue _ -> true | _ -> false) with
                | GeomRect(x0, y0, x1, y1), Some ci ->
                    let ch = l.Channels.[ci]

                    let ramp =
                        match ch.Map with
                        | ColorByValue(_, r) -> r
                        | _ -> fig.Theme.Sequential

                    let finite (v: float) = not (System.Double.IsNaN v || System.Double.IsInfinity v)
                    let total = ch.Values |> Array.filter finite |> Array.sum

                    let density =
                        Array.init ch.Values.Length (fun k ->
                            let area = (float x1.[k] - float x0.[k]) * (float y1.[k] - float y0.[k])
                            if finite ch.Values.[k] && total > 0.0 then ch.Values.[k] / (total * area) else nan)

                    let recoloured =
                        l.Data.Accept
                            { new ISeriesConsumer<Channel> with
                                member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) =
                                    let u = U.recip (U.mul s.XScale.Unit s.YScale.Unit)
                                    let values = density |> Array.map LanguagePrimitives.FloatWithMeasure<1 / ('ux * 'uy)>

                                    let domain =
                                        match Scale.domainOf values with
                                        | Some d -> d
                                        | None -> LanguagePrimitives.FloatWithMeasure 0.0, LanguagePrimitives.FloatWithMeasure 1.0

                                    Channel.colorByValue "p" ramp (Scale.linear u domain) values }

                    { l with Channels = l.Channels |> Array.mapi (fun k c -> if k = ci then recoloured else c) }
                | _ -> invalidArg "fig" "Marey: withDensity needs a 2-D histogram last (Chart.hist2d or a mesh coloured by counts).")
            fig
        |> mapColourGroup (fun p -> { p with ColorAxis = { p.ColorAxis with Label = Some "p" } })

    /// **A hexbin**, drawn: one hexagon per occupied cell, coloured by its density along
    /// the theme's sequential ramp, with a colorbar in `1/('ux·'uy)`. Positions in metres give
    /// a bar in m⁻². The hexagons are polygons in data space, projected vertex by vertex, so they
    /// stay where their points are on a log axis.
    let ofHexbin (h: Stat.Hexbin<'ux, 'uy>) : Figure =
        let w = float h.Width / 2.0
        let r = float h.RowSpacing

        let corners (cx: float) (cy: float) =
            [| cx, cy + 2.0 * r / 3.0
               cx - w, cy + r / 3.0
               cx - w, cy - r / 3.0
               cx, cy - 2.0 * r / 3.0
               cx + w, cy - r / 3.0
               cx + w, cy + r / 3.0 |]

        let hexes = Array.map2 (fun (x: float<'ux>) (y: float<'uy>) -> corners (float x) (float y)) h.X h.Y
        let xs = hexes |> Array.map (Array.map fst)
        let ys = hexes |> Array.map (Array.map snd)

        let domain (cs: float[][]) (fallback: float * float) =
            let all = Array.concat cs
            if all.Length = 0 then fallback else Array.min all, Array.max all

        let x0, x1 = domain xs (0.0, 1.0)
        let y0, y1 = domain ys (0.0, 1.0)

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = h.X
              Y = h.Y
              XScale = Scale.linear h.XUnit (tag<'ux> x0, tag<'ux> x1)
              YScale = Scale.linear h.YUnit (tag<'uy> y0, tag<'uy> y1) }

        ofSeries (GeomPolygon(xs, ys)) s
        |> withStyle (fun st -> { st with FillOpacity = 1.0 })
        |> colorBy h.DensityUnit h.Density

    let internal hexbinWith (ux: U<'ux>) (uy: U<'uy>) (across: int) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofHexbin (Stat.hexbinWith ux uy across x y)

    let internal hexbin (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        ofHexbin (Stat.hexbin ux uy x y)

    let internal sizeByWith (smallest: float<px>) (largest: float<px>) (u: U<'u>) (values: float<'u>[]) (fig: Figure) : Figure =
        let domain =
            match Scale.domainOf values with
            | Some d -> d
            | None -> tag<'u> 0.0, tag<'u> 1.0

        withChannel "size" values.Length (Channel.sizeByValue "" smallest largest (Scale.linear u domain) values) fig

    let internal sizeBy (u: U<'u>) (values: float<'u>[]) (fig: Figure) : Figure =
        let m = fig.Theme.MarkerSize
        sizeByWith (m * 0.5) (m * 3.0) u values fig

    // ---- Axes ---------------------------------------------------------------------------------

    /// An axis configuration named after the quantity: the unit half of the title is never
    /// configured, only the quantity name.
    let axis (label: string) : AxisConfig = { Figure.axisConfig with Label = Some label }

    let withXAxis (cfg: AxisConfig) (fig: Figure) = mapLast (fun p -> { p with XAxis = cfg }) fig
    let withYAxis (cfg: AxisConfig) (fig: Figure) = mapLast (fun p -> { p with YAxis = cfg }) fig

    /// How much of the last panel's x axis is drawn: `AxisFull`, `AxisUntitled`, `AxisUnlabelled`,
    /// `AxisBare` or `AxisHidden`. Only what is drawn changes, so stated ticks, a prefix, a domain
    /// or a reversal set before or after it stay. A shared axis still hides the inner
    /// panels' numbers and title whatever their look.
    let withXLook (look: AxisLook) (fig: Figure) =
        mapLast (fun p -> { p with XAxis = Figure.withLook look p.XAxis }) fig

    /// How much of the last panel's y axis is drawn. See `withXLook`.
    let withYLook (look: AxisLook) (fig: Figure) =
        mapLast (fun p -> { p with YAxis = Figure.withLook look p.YAxis }) fig

    /// `withXLook` and `withYLook` at once: `withAxesLook AxisUntitled` is an inset whose axes are
    /// its host's quantities, `withAxesLook AxisHidden` an image without axes.
    let withAxesLook (look: AxisLook) (fig: Figure) = fig |> withXLook look |> withYLook look

    let withXLabel (l: string) (fig: Figure) =
        mapLast (fun p -> { p with XAxis = { p.XAxis with Label = Some l } }) fig

    let withYLabel (l: string) (fig: Figure) =
        mapLast (fun p -> { p with YAxis = { p.YAxis with Label = Some l } }) fig

    /// Render unit symbols in another typography — `Siunitx` for a figure destined for a LaTeX
    /// document, `Ascii` for a terminal.
    let withUnitStyle (s: UnitStyle) (fig: Figure) =
        mapLast
            (fun p ->
                { p with
                    XAxis = { p.XAxis with Style = Some s }
                    YAxis = { p.YAxis with Style = Some s } })
            fig

    /// The last panel's x scale, for every layer on it and every layer added to it later.
    let withXScaleKind (k: ScaleKind) (fig: Figure) =
        mapLast (fun p -> Figure.adoptKinds { p with XAxis = { p.XAxis with Kind = Some k } }) fig

    /// The last panel's left y scale, for its layers there and those added there later.
    let withYScaleKind (k: ScaleKind) (fig: Figure) =
        mapLast (fun p -> Figure.adoptKinds { p with YAxis = { p.YAxis with Kind = Some k } }) fig

    /// The last panel's right y scale, giving the panel a right axis if it has none.
    let withRightYScaleKind (k: ScaleKind) (fig: Figure) =
        mapLast
            (fun p -> Figure.adoptKinds { p with Y2Axis = Some { (defaultArg p.Y2Axis Figure.axisConfig) with Kind = Some k } })
            fig

    /// Put the x axis on a log scale. The domain is re-derived from the positive data, because a
    /// padded linear domain usually straddles zero and a log scale cannot. The scale is the
    /// panel's: a layer added later, a rule included, is drawn on it too.
    let withXLog (fig: Figure) = withXScaleKind (ScaleKind.Log 10.0) fig

    /// Put the left y axis on a log scale. The layers on a second axis keep theirs; see
    /// `withRightYLog`.
    let withYLog (fig: Figure) = withYScaleKind (ScaleKind.Log 10.0) fig

    /// Put the right y axis on a log scale, for the layers `withRightAxis` or `toRightAxis` put
    /// there.
    let withRightYLog (fig: Figure) = withRightYScaleKind (ScaleKind.Log 10.0) fig

    // ---- Time, logit and asinh axes ------------------------------------------------------

    /// **The x axis as a time axis**: its values are instants, seconds since 1970 (`Time.ofDates`),
    /// read on a calendar in `zone`. Calendar ticks fall on local midnights, month starts and
    /// whole hours of the zone; the labels are concise (`27`, `14:00`, `Mar`); the zone is in the
    /// title's bracket and what every tick shares after the label, `t, Mar 2026 [Europe/Berlin]`.
    /// The scale stays linear in seconds, so zoom, a shared x and a twin y work as on seconds. A
    /// layer of other numbers on it is refused, naming both kinds, and so is one in another zone.
    let withXTime (zone: Marey.TimeZone) (fig: Figure) = withXScaleKind (ScaleKind.Time zone) fig

    /// The left y axis as a time axis. See `withXTime`.
    let withYTime (zone: Marey.TimeZone) (fig: Figure) = withYScaleKind (ScaleKind.Time zone) fig

    /// The right y axis as a time axis, for the layers on a second axis. See `withXTime`.
    let withRightYTime (zone: Marey.TimeZone) (fig: Figure) = withRightYScaleKind (ScaleKind.Time zone) fig

    /// The x axis as a **logit** axis, `ln(p / (1 − p))`, for probabilities: ticks at
    /// `0.001 0.01 0.1 0.5 0.9 0.99 0.999` as the domain reaches them, and a readout in the
    /// probability. The axis must be dimensionless; values at 0, at 1 and outside are not drawn,
    /// and their count is written on the panel.
    let withXLogit (fig: Figure) = withXScaleKind ScaleKind.Logit fig

    /// The left y axis as a logit axis. See `withXLogit`.
    let withYLogit (fig: Figure) = withYScaleKind ScaleKind.Logit fig

    /// The x axis as an **asinh** axis, `asinh(x / linearWidth)`: linear within about
    /// `linearWidth` of zero and logarithmic beyond, without symlog's kink. Ticked at zero and
    /// ±10ᵏ. `linearWidth` is in the axis's own numbers; `Marey.UnitsOfMeasure` has the spelling
    /// that takes a witness and checks it.
    let withXAsinh (linearWidth: float) (fig: Figure) = withXScaleKind (ScaleKind.Asinh linearWidth) fig

    /// The left y axis as an asinh axis. See `withXAsinh`.
    let withYAsinh (linearWidth: float) (fig: Figure) = withYScaleKind (ScaleKind.Asinh linearWidth) fig

    /// The last panel's x domain, in raw numeric values of the axis's own unit. Raw because the
    /// measure has already been erased into the figure; use `Chart.ofSeries` with a hand-built
    /// scale when you want the domain checked. On a shared x it is the group's: every
    /// panel the axis is shared with takes it.
    let withXDomain (lo: float) (hi: float) (fig: Figure) =
        if fig.Panels.Length = 0 then
            fig
        else
            let last = fig.Panels.[lastPanel fig]
            Figure.withDomainsShared (fun p -> p.Row = last.Row && p.Col = last.Col) (Some(lo, hi)) None fig

    let withYDomain (lo: float) (hi: float) (fig: Figure) =
        if fig.Panels.Length = 0 then
            fig
        else
            let last = fig.Panels.[lastPanel fig]
            Figure.withDomainsShared (fun p -> p.Row = last.Row && p.Col = last.Col) None (Some(lo, hi)) fig

    /// The last panel's x domain between two instants: `withXTimeDomain (DateTime(2026, 3, 29,
    /// 12, 0, 0), DateTime(2026, 3, 29, 18, 0, 0))`. A `DateTime` of kind `Unspecified` is UTC.
    let withXTimeDomain (lo: DateTime, hi: DateTime) (fig: Figure) =
        withXDomain (float (Time.ofDate lo)) (float (Time.ofDate hi)) fig

    /// The last panel's y domain between two instants. See `withXTimeDomain`.
    let withYTimeDomain (lo: DateTime, hi: DateTime) (fig: Figure) =
        withYDomain (float (Time.ofDate lo)) (float (Time.ofDate hi)) fig

    // ---- Stated ticks, the prefix, reversal ------------------------------

    let internal withXTickSpec (ticks: TickSpec) (unit: U<1>) (fig: Figure) =
        mapLast (fun p -> { p with XAxis = { p.XAxis with Ticks = ticks; TickUnit = unit } }) fig

    let internal withYTickSpec (ticks: TickSpec) (unit: U<1>) (fig: Figure) =
        mapLast (fun p -> { p with YAxis = { p.YAxis with Ticks = ticks; TickUnit = unit } }) fig

    /// A tick at every multiple of `step` on the x axis, in the axis's own numbers (the
    /// unit its data is in, not the prefix it is labelled in): `withXTicksEvery 50e-9` on a
    /// wavelength axis in metres gives 400, 450, … under `λ [nm]`. More than 50 ticks is refused.
    /// `Marey.UnitsOfMeasure` has the spelling that takes a witness and checks it.
    let withXTicksEvery (step: float) (fig: Figure) = withXTickSpec (TicksEvery step) U.unspecified fig

    let withYTicksEvery (step: float) (fig: Figure) = withYTickSpec (TicksEvery step) U.unspecified fig

    /// Ticks at these values on the x axis, labelled as chosen ticks would be. Values
    /// outside the domain are left out.
    let withXTicksAt (values: seq<float>) (fig: Figure) = withXTickSpec (TicksAt(Array.ofSeq values)) U.unspecified fig

    let withYTicksAt (values: seq<float>) (fig: Figure) = withYTickSpec (TicksAt(Array.ofSeq values)) U.unspecified fig

    /// Ticks at these values on the x axis, each with its own label: the high-symmetry
    /// points of a band structure, `X`, `Γ`, `X`. The title keeps its unit, and a named tick is
    /// never dropped to make room (it may be tilted).
    let withXTicksNamed (ticks: seq<float * string>) (fig: Figure) = withXTickSpec (TicksNamed(Array.ofSeq ticks)) U.unspecified fig

    let withYTicksNamed (ticks: seq<float * string>) (fig: Figure) = withYTickSpec (TicksNamed(Array.ofSeq ticks)) U.unspecified fig

    /// **Calendar ticks on a time x axis**: every `count` units, counted from the start of the
    /// next unit up in the axis's zone. `withXTicksCalendar 6 CalendarUnit.Hour` ticks 00:00, 06:00,
    /// 12:00 and 18:00 of each day; `withXTicksCalendar 1 CalendarUnit.Month` each 1st. A calendar
    /// day across a change to summer time is 23 hours long, which a step of 86 400 s is not.
    let withXTicksCalendar (count: int) (unit: CalendarUnit) (fig: Figure) =
        withXTickSpec (TicksCalendar(count, unit)) U.unspecified fig

    let withYTicksCalendar (count: int) (unit: CalendarUnit) (fig: Figure) =
        withYTickSpec (TicksCalendar(count, unit)) U.unspecified fig

    /// A time x axis's labels in a stated pattern, `withXDateFormat "yyyy-MM-dd HH:mm"`, of
    /// `yyyy MMM MM dd HH mm ss fff`. Another letter raises, naming it. The title then has no
    /// context: the pattern says what each label says.
    let withXDateFormat (pattern: string) (fig: Figure) =
        Calendar.pattern pattern (Calendar.civilOfWall 0.0) |> ignore
        mapLast (fun p -> { p with XAxis = { p.XAxis with Format = FormatDate pattern } }) fig

    let withYDateFormat (pattern: string) (fig: Figure) =
        Calendar.pattern pattern (Calendar.civilOfWall 0.0) |> ignore
        mapLast (fun p -> { p with YAxis = { p.YAxis with Format = FormatDate pattern } }) fig

    /// Write the x axis in `prefix` rather than the one its domain selects:
    /// `withXPrefix Prefix.none` for an axis in plain metres, `Prefix.milli` for millimetres and
    /// `Prefix.centi` for centimetres whatever the data's range. The constants are `Prefix.nano` …
    /// `Prefix.giga` and the rest of the SI set; `Prefix.ofExponent` finds one from a power of ten.
    let withXPrefix (prefix: Prefix) (fig: Figure) = mapLast (fun p -> { p with XAxis = { p.XAxis with Prefix = Some prefix } }) fig

    /// Write the y axis in `prefix` rather than the one its domain selects:
    /// `withYPrefix Prefix.none` for an axis in plain units, `Prefix.micro` for µSv/h whatever the
    /// data's range. The constants are `Prefix.nano` … `Prefix.giga` and the rest of the SI set;
    /// `Prefix.ofExponent` finds one from a power of ten.
    let withYPrefix (prefix: Prefix) (fig: Figure) = mapLast (fun p -> { p with YAxis = { p.YAxis with Prefix = Some prefix } }) fig

    /// Run the x axis from its high end to its low end, over the domain it would have had.
    /// `withXDomain hi lo` reverses an axis too, over numbers you state.
    let withXReversed (fig: Figure) = mapLast (fun p -> { p with XAxis = { p.XAxis with Reversed = true } }) fig

    /// The y axis from its high end down: a depth below a surface, a magnitude.
    let withYReversed (fig: Figure) = mapLast (fun p -> { p with YAxis = { p.YAxis with Reversed = true } }) fig

    /// The x axis's minor ticks: `MinorOff`, `MinorCount 5`, `MinorEvery step` in the axis's
    /// own numbers, or `MinorAuto` to follow the theme. A stated step or count draws them under
    /// any theme.
    let withXMinorTicks (minor: MinorSpec) (fig: Figure) = mapLast (fun p -> { p with XAxis = { p.XAxis with Minor = minor } }) fig

    let withYMinorTicks (minor: MinorSpec) (fig: Figure) = mapLast (fun p -> { p with YAxis = { p.YAxis with Minor = minor } }) fig

    /// How the x axis's tick numbers are written: `FormatFixed 2`, `FormatPercent`,
    /// `FormatScientific` (a power of ten in the title, `x [10⁻³ m]`), or `TickFormat.custom f` of
    /// the number the label would show. Named ticks keep their names.
    let withXTickFormat (format: TickFormat) (fig: Figure) = mapLast (fun p -> { p with XAxis = { p.XAxis with Format = format } }) fig

    let withYTickFormat (format: TickFormat) (fig: Figure) = mapLast (fun p -> { p with YAxis = { p.YAxis with Format = format } }) fig

    let withGrid (x: bool) (y: bool) (fig: Figure) =
        mapLast
            (fun p ->
                { p with
                    XAxis = { p.XAxis with Grid = Some x }
                    YAxis = { p.YAxis with Grid = Some y } })
            fig

    /// Place the **last panel's** legend. Every panel has a legend of its own, at the top right
    /// unless placed, so after `beside` or `above` this moves one of them and leaves the others
    /// where they were: two panels with named series then show two legends. `LegendNone` takes
    /// one away. For one legend gathering every panel's entries, use `Chart.withFigureLegend`.
    let withLegend (placement: LegendPlacement) (fig: Figure) = mapLast (fun p -> { p with Legend = placement }) fig

    /// Lay the last panel's legend out in `columns` columns, filled down then across.
    let withLegendColumns (columns: int) (fig: Figure) = mapLast (fun p -> { p with LegendColumns = max 1 columns }) fig

    /// Draw the last panel's legend with or without its frame, whatever the theme says. Without
    /// one it has no background either, so it does not mask the data under it.
    let withLegendFrame (framed: bool) (fig: Figure) = mapLast (fun p -> { p with LegendFrame = Some framed }) fig

    let private mapNamed (name: string) (f: Layer -> Layer) (fig: Figure) =
        { fig with
            Panels =
                fig.Panels
                |> Array.map (fun p -> { p with Layers = p.Layers |> Array.map (fun l -> if l.Name = name then f l else l) }) }

    /// **Rename a legend entry**, by the text it shows now, on every panel: the statement a fit
    /// band or error bars put there, `Chart.renameLegendEntry "standard uncertainty of the fit"
    /// "1σ band"`, or any series' name. An entry of another text is left as it is.
    let renameLegendEntry (from: string) (into: string) (fig: Figure) = mapNamed from (fun l -> { l with Name = into }) fig

    /// **Take an entry out of the legend**, by the text it shows, on every panel. What it names is
    /// still drawn: `Chart.hideLegendEntry "standard uncertainty of the fit"` keeps the band.
    let hideLegendEntry (name: string) (fig: Figure) = mapNamed name (fun l -> { l with ShowInLegend = false }) fig

    /// **One legend for the whole figure**, beside or below its panels, gathering every
    /// panel's entries once each, in place of the panels' own. Applied when the figure is drawn,
    /// so panels added afterwards are gathered too. This, not `Chart.withLegend`, is the legend of
    /// a figure of several panels.
    let withFigureLegend (placement: FigureLegend) (fig: Figure) = { fig with Legend = Some placement }

    /// Swap the coordinate system. `Coord.polar` turns every geom on the panel polar and no
    /// geom finds out.
    let withCoord (c: Coord) (fig: Figure) = mapLast (fun p -> { p with Coord = c }) fig

    /// **Lay the last panel's bars on their side** (matplotlib's `barh`): its x axis up the left
    /// and its values along the bottom, by `Coord.flipped`. Box plots and violins turn with it.
    /// Each axis keeps its title, which names the quantity it reads, not the side it is on.
    let horizontal (fig: Figure) = withCoord (Coord.flipped Coord.cartesian) fig

    /// **Write each bar's value by it** (matplotlib's `bar_label`): above a bar that rises from its
    /// baseline and below one that falls, in the theme's text colour, as `format` writes it
    /// (`FormatAuto` takes each value's own decimals). A stacked part is labelled with its own
    /// height. Out of the legend. On the last layer, which must be bars.
    let addBarLabels (format: TickFormat) (fig: Figure) : Figure =
        let write (v: float) =
            match format with
            | FormatFixed d -> Ticks.format d v
            | FormatPercent -> Ticks.formatOwn (v * 100.0) + "%"
            | FormatCustom f -> f.Format v
            | FormatScientific -> Ticks.formatScientific 3 v
            | _ -> Ticks.formatOwn v

        mapLast
            (fun p ->
                if p.Layers.Length = 0 then
                    p
                else
                    let last = p.Layers.[p.Layers.Length - 1]

                    let ys =
                        last.Data.Accept
                            { new ISeriesConsumer<float[]> with
                                member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) = s.Y |> Array.map float }

                    let heights =
                        match last.Geom with
                        | GeomBar(baseline, _) -> ys |> Array.map (fun y -> y - float baseline)
                        | GeomBarOn(baselines, _) -> ys |> Array.mapi (fun i y -> y - float baselines.[i])
                        | _ -> invalidArg "fig" "Marey: addBarLabels labels bars, and the last layer is not bars."

                    let labelled (rising: bool) =
                        let labels = heights |> Array.map (fun h -> if (h >= 0.0) = rising then write h else "")

                        let geom =
                            if rising then Geom.text labels
                            else Geom.textAt AnchorMiddle BaselineHanging { X = 0.0<px>; Y = -7.0<px> } labels

                        // Unnamed, as error bars are: the bars' name stays theirs alone, for the
                        // legend and for `onLayer`.
                        { last with
                            Name = ""
                            Geom = geom
                            Channels = [||]
                            ShowInLegend = false
                            Addressed = [||]
                            Style = { last.Style with Color = fig.Theme.Foreground; Opacity = 1.0; Edge = None; Hollow = false } }

                    { p with Layers = Array.append p.Layers [| labelled true; labelled false |] })
            fig

    let withPanelTitle (t: string) (fig: Figure) = mapLast (fun p -> { p with Title = t }) fig

    // ---- Multi-panel ---------------------------------------------------------------------------

    /// Two figures' weights along the axis they are joined on: each side's, or ones where
    /// it states none, so a stated pair keeps its proportion beside an unstated panel.
    let private joined (aCount: int) (a: float[]) (bCount: int) (b: float[]) =
        if a.Length = 0 && b.Length = 0 then
            [||]
        else
            let fill n (ws: float[]) = if ws.Length = 0 then Array.create n 1.0 else ws
            Array.append (fill aCount a) (fill bCount b)

    /// The lines a side's rows end on, as fractions of the side: 0, its weights (ones where
    /// it states none) summed, 1.
    let private edgesOf (count: int) (weights: float[]) =
        let ws = Array.init count (fun i -> if i < weights.Length then weights.[i] else 1.0)
        let total = Array.sum ws
        Array.scan (+) 0.0 ws |> Array.map (fun e -> e / total)

    /// Two lines closer than this are one line.
    let private sameEdge (a: float) (b: float) = abs (a - b) < 1e-9

    /// **Two sides merged along the axis they stand side by side on.** Each side's
    /// rows end at the fractions its weights put them at, and the merged grid has a line wherever
    /// either side has one, so a stated proportion is a proportion of the grid and no line of one
    /// side has to fall between two of the other's. A side that states no weights, beside one with
    /// as many rows that does, takes the other's, and the two line up row by row.
    ///
    /// Returns the merged count, its weights (empty when every track is alike and neither side
    /// stated any), and, per side, where each of its old lines went.
    let private merge (aCount: int) (aWeights: float[]) (bCount: int) (bWeights: float[]) =
        let aWeights, bWeights =
            if aCount = bCount && aWeights.Length = 0 then bWeights, bWeights
            elif aCount = bCount && bWeights.Length = 0 then aWeights, aWeights
            else aWeights, bWeights

        let ea = edgesOf aCount aWeights
        let eb = edgesOf bCount bWeights

        let edges =
            Array.append ea eb
            |> Array.sort
            |> Array.fold
                (fun (acc: float list) e ->
                    match acc with
                    | last :: _ when sameEdge last e -> acc
                    | _ -> e :: acc)
                []
            |> List.rev
            |> Array.ofList

        let lineOf (e: float) = edges |> Array.findIndex (sameEdge e)
        let count = edges.Length - 1
        let sizes = Array.init count (fun i -> edges.[i + 1] - edges.[i])
        let mean = Array.average sizes

        let weights =
            if aWeights.Length = 0 && bWeights.Length = 0 && sizes |> Array.forall (fun w -> sameEdge w mean) then
                [||]
            else
                sizes |> Array.map (fun w -> w / mean)

        count, weights, Array.map lineOf ea, Array.map lineOf eb

    /// A panel moved onto the merged grid: it starts on the line its first row started on, and
    /// spans to the line its last row ended on.
    let private onLines (lines: int[]) (start: int) (span: int) =
        let first = lines.[start]
        first, lines.[start + max 1 span] - first

    /// Put `b`'s panels to the right of `a`'s. `b`'s figure-level title is dropped; use
    /// `withPanelTitle` for per-panel headings.
    ///
    /// **Read it in the pipe**: `left |> Chart.beside right`. Called with both arguments the
    /// order turns round, `Chart.beside right left`, so `Chart.beside a b` puts `b` on the left
    /// and `a` on the right.
    ///
    /// When the two have different numbers of rows, each side's panels span what their
    /// share covers, so a single panel beside a stack of two runs the height of both, and no cell
    /// is left empty. The rows are merged by where they end (`merge`), so a pair drawn
    /// 3 : 1 beside a stack of three keeps its 3 : 1.
    let beside (b: Figure) (a: Figure) : Figure =
        let b = Figure.offsetShares a b
        let rows, weights, la, lb = merge (max 1 a.Rows) a.RowWeights (max 1 b.Rows) b.RowWeights

        let place (lines: int[]) (dc: int) (p: Panel) =
            let row, span = onLines lines (max 0 p.Row) p.RowSpan
            { p with Row = row; RowSpan = span; Col = p.Col + dc }

        { a with
            Cols = a.Cols + b.Cols
            Rows = rows
            RowWeights = weights
            ColWeights = joined (max 1 a.Cols) a.ColWeights (max 1 b.Cols) b.ColWeights
            Panels = Array.append (a.Panels |> Array.map (place la 0)) (b.Panels |> Array.map (place lb a.Cols)) }

    /// Put `b`'s panels below `a`'s, their columns merged as `beside` merges rows.
    ///
    /// **Read it in the pipe**: `top |> Chart.above bottom`. `Chart.above a b` puts `b` on top
    /// and `a` below it.
    let above (b: Figure) (a: Figure) : Figure =
        let b = Figure.offsetShares a b
        let cols, weights, la, lb = merge (max 1 a.Cols) a.ColWeights (max 1 b.Cols) b.ColWeights

        let place (lines: int[]) (dr: int) (p: Panel) =
            let col, span = onLines lines (max 0 p.Col) p.ColSpan
            { p with Col = col; ColSpan = span; Row = p.Row + dr }

        { a with
            Rows = a.Rows + b.Rows
            Cols = cols
            ColWeights = weights
            RowWeights = joined (max 1 a.Rows) a.RowWeights (max 1 b.Rows) b.RowWeights
            Panels = Array.append (a.Panels |> Array.map (place la 0)) (b.Panels |> Array.map (place lb a.Rows)) }

    /// **A second y axis, on the right**: `left |> Chart.withRightAxis right` draws
    /// `right`'s layers on the last panel of `left`, against a y axis of their own on the right,
    /// titled from `right`'s y config. Each side is built as a figure of its own, in either mode.
    /// The two must agree on x, and each side's layers on their y; both are checked here, at the
    /// call, and a layer added to a side later is checked against that side when it is drawn.
    ///
    /// A side with exactly one series has its axis drawn in that series' colour, which is how a
    /// reader tells which curve belongs to which side. `right`'s layers take the next palette
    /// slots of `left`, unless their style was set.
    let withRightAxis (right: Figure) (fig: Figure) : Figure =
        if right.Panels.Length <> 1 then
            failwithf "Marey: the right axis takes a one-panel figure; this one has %d panels." right.Panels.Length

        let rp = right.Panels.[0]

        let merged =
            fig
            |> addLayers (fun i ->
                rp.Layers
                |> Array.mapi (fun j l ->
                    let style = if l.Style = Geom.styleOf right.Theme j l.Geom then Geom.styleOf fig.Theme (i + j) l.Geom else l.Style
                    { l with SecondaryY = true; Style = style }))
            |> mapLast (fun p -> { p with Y2Axis = Some rp.YAxis })

        Figure.unify merged.Panels.[lastPanel merged] |> ignore
        merged

    /// Move the last layer to the last panel's right y axis, giving the panel one if it
    /// has none.
    let toRightAxis (fig: Figure) : Figure =
        fig
        |> mapLastLayer (fun l -> { l with SecondaryY = true })
        |> mapLast (fun p -> { p with Y2Axis = Some(defaultArg p.Y2Axis Figure.axisConfig) })

    /// The last panel's right y domain, raw, in that axis's unit.
    let withRightYDomain (lo: float) (hi: float) (fig: Figure) : Figure =
        if fig.Panels.Length = 0 then
            fig
        else
            let p = fig.Panels.[lastPanel fig]
            Figure.withPanelDomainY2 (p.Row, p.Col) (lo, hi) fig

    /// The last panel's right y axis's name, in place of the one its unit suggests:
    /// the secondary axis's when it has one, otherwise the second y axis's.
    let withRightYLabel (label: string) (fig: Figure) : Figure =
        mapLast
            (fun p ->
                match p.YAxis.Secondary with
                | Some sa -> { p with YAxis = { p.YAxis with Secondary = Some { sa with Label = Some label } } }
                | None -> { p with Y2Axis = Some { (defaultArg p.Y2Axis Figure.axisConfig) with Label = Some label } })
            fig

    // ---- Aspect ----------------------------------------------------------------------

    /// **One unit as long on y as on x** on the last panel: the plot is shrunk to the
    /// domain's shape and centred in its cell. A frame of an animation or a zoom whose domains have
    /// another shape is widened to the plot's, so the plot does not move. Both axes must be linear
    /// and of one dimension, compared in SI; checked here and again when the figure is drawn.
    let withEqualAspect (fig: Figure) : Figure =
        let shaped = mapLast (fun p -> { p with Aspect = Some Aspect.Equal }) fig

        if shaped.Panels.Length > 0 then
            let p = Figure.unify shaped.Panels.[lastPanel shaped]

            if p.Layers.Length > 0 then
                let sx, sy = Figure.axisScalesErased p

                if sx.Dim <> sy.Dim then
                    failwithf
                        "Marey: equal aspect needs one dimension on both axes; this panel's x is in %s and its y in %s."
                        (Dim.show sx.Dim)
                        (Dim.show sy.Dim)

        shaped

    /// The last panel's plot at this height over its width, whatever its domains.
    let withBoxAspect (heightOverWidth: float) (fig: Figure) : Figure =
        if not (heightOverWidth > 0.0) || System.Double.IsInfinity heightOverWidth then
            failwithf "Marey: a box aspect is a positive height over width; got %g." heightOverWidth

        mapLast (fun p -> { p with Aspect = Some(Aspect.Box heightOverWidth) }) fig

    // ---- Canvases and shapes (M12b) -------------------------------------------------------

    let private finiteNum (x: float) = not (System.Double.IsNaN x || System.Double.IsInfinity x)

    /// **A canvas**: a panel for free objects (shapes, arrows, labels), in data coordinates
    /// in a unit, drawn edge to edge. Its axes are hidden, one unit is as long on y as on x, and
    /// the stated domain is the least it shows: at an extent of another shape the domain widens
    /// about its centre to fill it. A figure of canvases alone has no padding.
    ///
    /// Two units of different dimensions (a phase portrait in rad against rad/s) are allowed:
    /// one SI unit of each is then as long on the page.
    ///
    /// Layers added to a canvas (`addCircle`, `addArrow`, `addLine`, …) do not widen its domain.
    /// A canvas holds one layer of its own, which draws nothing and carries the domain.
    ///
    /// A canvas draws **no legend** unless `withLegend` asks for one: its layers are named to be
    /// placed against (`nextTo`) and told about (`h.Layer`), and a diagram labels its parts.
    let internal canvas (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, x1: float<'ux>) (y0: float<'uy>, y1: float<'uy>) : Figure =
        let ok (a: float) (b: float) = finiteNum a && finiteNum b && a < b

        if not (ok (float x0) (float x1)) || not (ok (float y0) (float y1)) then
            invalidArg "x0" (sprintf "Marey: a canvas needs two finite, increasing ranges; got (%g, %g) and (%g, %g)." (float x0) (float x1) (float y0) (float y1))

        let s: Series<'ux, 'uy> =
            { Name = ""
              X = [| x0; x1 |]
              Y = [| y0; y1 |]
              XScale = Scale.linear ux (x0, x1)
              YScale = Scale.linear uy (y0, y1) }

        ofSeries (GeomShape(ShapePath [||])) s
        |> withAxesLook AxisHidden
        |> mapLast (fun p -> { p with Canvas = true; Aspect = Some Aspect.Equal; Legend = LegendNone })

    /// The multiples of `step` from `lo` to `hi`, both ends kept when they fall on one.
    let private multiples (lo: float) (hi: float) (step: float) : float[] =
        let first = ceil (lo / step - 1e-9)
        let last = floor (hi / step + 1e-9)
        [| for k in first .. last -> k * step |]

    /// **A plane**: a canvas with a grid line at every multiple of `dx` across and of `dy` up,
    /// and the two axes drawn through the origin: a coordinate plane to put vectors and points
    /// on. The grid is one layer named "grid", in the theme's grid colour; the axes are one
    /// layer named "axes", in its foreground, and an axis whose zero is outside its range is left
    /// out. The grid covers the ranges stated; at an extent of another shape the canvas shows
    /// more, beyond the grid.
    let internal plane
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: float<'ux>, x1: float<'ux>)
        (y0: float<'uy>, y1: float<'uy>)
        (dx: float<'ux>)
        (dy: float<'uy>)
        : Figure =
        let fig = canvas ux uy (x0, x1) (y0, y1)
        let positive (d: float) = finiteNum d && d > 0.0

        if not (positive (float dx)) || not (positive (float dy)) then
            invalidArg "dx" (sprintf "Marey: a plane's grid steps are finite and positive; got %g and %g." (float dx) (float dy))

        let xs = multiples (float x0) (float x1) (float dx)
        let ys = multiples (float y0) (float y1) (float dy)

        if xs.Length + ys.Length > 2000 then
            invalidArg "dx" (sprintf "Marey: a plane's grid of %d lines is too fine; take larger steps than %g and %g." (xs.Length + ys.Length) (float dx) (float dy))

        let segments (across: float[]) (up: float[]) =
            let ax0 = Array.append across (Array.create up.Length (float x0))
            let ay0 = Array.append (Array.create across.Length (float y0)) up
            let ax1 = Array.append across (Array.create up.Length (float x1))
            let ay1 = Array.append (Array.create across.Length (float y1)) up
            let ofX (a: float[]) = a |> Array.map (fun v -> LanguagePrimitives.FloatWithMeasure<'ux> v)
            let ofY (a: float[]) = a |> Array.map (fun v -> LanguagePrimitives.FloatWithMeasure<'uy> v)
            ofX ax0, ofY ay0, ofX ax1, ofY ay1

        let styled (color: Color) (width: float<px>) (f: Figure) =
            f |> withStyle (fun st -> { st with Color = color; Width = width; Opacity = 1.0 })

        let gx0, gy0, gx1, gy1 = segments xs ys

        let withGrid =
            fig
            |> addSegment ux uy gx0 gy0 gx1 gy1
            |> withName "grid"
            |> styled fig.Theme.GridColor 1.0<px>

        let inside (lo: float) (hi: float) = lo <= 0.0 && 0.0 <= hi
        let axX = if inside (float x0) (float x1) then [| 0.0 |] else [||]
        let axY = if inside (float y0) (float y1) then [| 0.0 |] else [||]

        if axX.Length + axY.Length = 0 then
            withGrid
        else
            let ax0, ay0, ax1, ay1 = segments axX axY

            withGrid
            |> addSegment ux uy ax0 ay0 ax1 ay1
            |> withName "axes"
            |> styled fig.Theme.Foreground 1.5<px>

    /// A shape's series: its own points, which put it in the domain of a panel that is not a
    /// canvas.
    let private shapeSeries (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Series<'ux, 'uy> =
        { Name = ""
          X = x
          Y = y
          XScale = Scale.linear ux (paddedOr 0.05 x)
          YScale = Scale.linear uy (paddedOr 0.05 y) }

    let private shapeFigure (s: Series<'ux, 'uy>) (g: Geom) (style: GeomStyle -> GeomStyle) : Figure =
        ofSeries g s |> mapLastLayer (fun l -> { l with Style = style l.Style })

    let private addShapeLayer (s: Series<'ux, 'uy>) (g: Geom) (style: GeomStyle -> GeomStyle) (fig: Figure) : Figure =
        fig |> addLayers (fun i -> [| { layerOf "" fig.Theme i g (Erase.packSeries s) with Style = style (Geom.styleOf fig.Theme i g) } |])

    /// y's length for x's: a circle's radius, stated in x's unit, in y's. One SI unit of each is
    /// as long on an equal-aspect panel.
    let private acrossTo (ux: U<'ux>) (uy: U<'uy>) (r: float<'ux>) : float<'uy> =
        tag<'uy> (float r * ux.ToSI / uy.ToSI)

    let private ellipseParts (ux: U<'ux>) (uy: U<'uy>) (cx: float<'ux>, cy: float<'uy>) (rx: float<'ux>) (ry: float<'uy>) =
        if not (finiteNum (float rx) && finiteNum (float ry)) || float rx < 0.0 || float ry < 0.0 then
            invalidArg "r" (sprintf "Marey: a radius is finite and not negative; got %g and %g." (float rx) (float ry))

        shapeSeries ux uy [| cx - rx; cx + rx |] [| cy - ry; cy + ry |],
        GeomShape(ShapeEllipse(float cx, float cy, float rx, float ry))

    let private arcParts (ux: U<'ux>) (uy: U<'uy>) (cx: float<'ux>, cy: float<'uy>) (r: float<'ux>) (start: float<rad>) (sweep: float<rad>) =
        let ry = acrossTo ux uy r

        if not (finiteNum (float r)) || float r < 0.0 || not (finiteNum (float start)) || not (finiteNum (float sweep)) then
            invalidArg "r" "Marey: an arc needs a finite radius that is not negative, and a finite start and sweep."

        shapeSeries ux uy [| cx - r; cx + r |] [| cy - ry; cy + ry |],
        GeomShape(ShapeArc(float cx, float cy, float r, float ry, start, sweep))

    let private polygonParts (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) =
        if x.Length <> y.Length || x.Length < 3 then
            invalidArg "x" (sprintf "Marey: a polygon needs at least three vertices, as many x as y; got %d and %d." x.Length y.Length)

        shapeSeries ux uy x y, GeomShape(ShapePolygon(Array.map float x, Array.map float y))

    let private pathParts (ux: U<'ux>) (uy: U<'uy>) (segs: PathSeg[]) =
        let pts =
            segs
            |> Array.collect (function
                | MoveTo p
                | LineTo p -> [| p |]
                | CubicTo(a, b, c) -> [| a; b; c |]
                | ClosePath -> [||])

        if pts.Length = 0 then
            invalidArg "segments" "Marey: a path needs at least one point."

        shapeSeries ux uy (pts |> Array.map (fun p -> tag<'ux> (float p.X))) (pts |> Array.map (fun p -> tag<'uy> (float p.Y))),
        GeomShape(ShapePath segs)

    let private dotParts (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>, y: float<'uy>) (radius: float<px>) =
        if not (finiteNum (float radius)) || float radius < 0.0 then
            invalidArg "radius" (sprintf "Marey: a dot's radius is finite and not negative; got %g px." (float radius))

        shapeSeries ux uy [| x |] [| y |], GeomShape(ShapeDot(float x, float y, radius))

    let private arrowParts (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) =
        let s: Series<'ux, 'uy> =
            { Name = ""
              X = [| x0 |]
              Y = [| y0 |]
              XScale = Scale.linear ux (paddedOr 0.05 [| x0; x1 |])
              YScale = Scale.linear uy (paddedOr 0.05 [| y0; y1 |]) }

        s, Geom.segment s [| x1 |] [| y1 |]

    /// The head an arrow draws, for the width its style has.
    let private headed (st: GeomStyle) = { st with Head = Some(Geom.headFor st.Width) }

    /// A circle of radius `r` (in x's unit) about a point.
    let internal circle (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) : Figure =
        let s, g = ellipseParts ux uy centre r (acrossTo ux uy r)
        shapeFigure s g id

    let internal addCircle (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (fig: Figure) : Figure =
        let s, g = ellipseParts ux uy centre r (acrossTo ux uy r)
        addShapeLayer s g id fig

    /// An ellipse about a point, its radii along the axes.
    let internal ellipse (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (rx: float<'ux>) (ry: float<'uy>) : Figure =
        let s, g = ellipseParts ux uy centre rx ry
        shapeFigure s g id

    let internal addEllipse (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (rx: float<'ux>) (ry: float<'uy>) (fig: Figure) : Figure =
        let s, g = ellipseParts ux uy centre rx ry
        addShapeLayer s g id fig

    /// Part of a circle of radius `r` about a point, from the angle `start` by `sweep`.
    let internal arc (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (start: float<rad>) (sweep: float<rad>) : Figure =
        let s, g = arcParts ux uy centre r start sweep
        shapeFigure s g id

    let internal addArc (ux: U<'ux>) (uy: U<'uy>) (centre: float<'ux> * float<'uy>) (r: float<'ux>) (start: float<rad>) (sweep: float<rad>) (fig: Figure) : Figure =
        let s, g = arcParts ux uy centre r start sweep
        addShapeLayer s g id fig

    /// A closed polygon through its vertices.
    let internal polygon (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) : Figure =
        let s, g = polygonParts ux uy x y
        shapeFigure s g id

    let internal addPolygon (ux: U<'ux>) (uy: U<'uy>) (x: float<'ux>[]) (y: float<'uy>[]) (fig: Figure) : Figure =
        let s, g = polygonParts ux uy x y
        addShapeLayer s g id fig

    let private rectCorners (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) =
        [| x0; x1; x1; x0 |], [| y0; y0; y1; y1 |]

    /// A rectangle between two opposite corners.
    let internal rect (ux: U<'ux>) (uy: U<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) : Figure =
        let xs, ys = rectCorners a b
        polygon ux uy xs ys

    let internal addRect (ux: U<'ux>) (uy: U<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        let xs, ys = rectCorners a b
        addPolygon ux uy xs ys fig

    /// Any outline, its points in the axes' own numbers.
    let internal path (ux: U<'ux>) (uy: U<'uy>) (segments: PathSeg[]) : Figure =
        let s, g = pathParts ux uy segments
        shapeFigure s g id

    let internal addPath (ux: U<'ux>) (uy: U<'uy>) (segments: PathSeg[]) (fig: Figure) : Figure =
        let s, g = pathParts ux uy segments
        addShapeLayer s g id fig

    /// A dot of a radius on the page, at a point.
    let internal dot (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (radius: float<px>) : Figure =
        let s, g = dotParts ux uy at radius
        shapeFigure s g id

    let internal addDot (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (radius: float<px>) (fig: Figure) : Figure =
        let s, g = dotParts ux uy at radius
        addShapeLayer s g id fig

    /// An arrow from one point to another, its head at the second.
    let internal arrow (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        let s, g = arrowParts ux uy from ``to``
        shapeFigure s g headed

    let internal addArrow (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        let s, g = arrowParts ux uy from ``to``
        addShapeLayer s g headed fig

    /// **A vector**: an arrow from a point by a displacement, in the axes' units, as a force or a
    /// velocity is drawn where it acts.
    let internal vector (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (by: float<'ux> * float<'uy>) : Figure =
        let (x, y), (dx, dy) = at, by
        arrow ux uy at (x + dx, y + dy)

    let internal addVector (ux: U<'ux>) (uy: U<'uy>) (at: float<'ux> * float<'uy>) (by: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        let (x, y), (dx, dy) = at, by
        addArrow ux uy at (x + dx, y + dy) fig

    /// The last layer's arrowhead: `Some head` puts one on a segment, a line's last point or an
    /// annotation's arrow; `None` takes it off. See `Geom.headFor` for the one `arrow` draws.
    let withHead (head: ArrowHead option) (fig: Figure) : Figure =
        mapLastLayer (fun l -> { l with Style = { l.Style with Head = head } }) fig

    // ---- Marks (M12b) ----------------------------------------------------------------------

    /// A brace's depth, a ground's hatch and a spring's width, px; an angle's radius, px.
    let private braceDepth = 8.0<px>
    let private groundDepth = 8.0<px>
    let private springWidth = 10.0<px>
    let private angleRadius = 18.0<px>

    /// **A value in its unit, written as an axis writes it**: the prefix the axis compiler
    /// would choose for a range from 0 to the value, the number in that prefix, and the unit
    /// after it: `4.2 mm` for 0.0042 m. Six significant digits at most, trailing zeros dropped.
    let internal quantityText (u: U<'u>) (v: float<'u>) : string =
        let x = float v

        if not (finiteNum x) then
            invalidArg "v" (sprintf "Marey: a length to write must be finite; got %g." x)

        let spec = Axis.auto Unicode "" (Scale.linear u (tag<'u> 0.0, tag<'u> (if x = 0.0 then 1.0 else abs x)))
        let scaled = x / spec.Prefix.Factor / 10.0 ** float spec.Power
        let rounded = if scaled = 0.0 then 0.0 else let d = 6 - int (floor (log10 (abs scaled))) - 1 in System.Math.Round(scaled, max 0 (min 15 d))
        let number = Num.shortest rounded
        let power = if spec.Power = 0 then "" else "×10" + Num.superscript spec.Power

        match spec.UnitText with
        | "" -> number + power
        | unit -> number + power + " " + unit

    /// The length from one point to another in x's unit, or in y's for a vertical one. Along a
    /// slant the two units must be of one dimension, and y is converted to x's.
    let private lengthText (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) =
        let dx, dy = float (x1 - x0), float (y1 - y0)

        if dy = 0.0 then
            quantityText ux (tag<'ux> (abs dx))
        elif dx = 0.0 then
            quantityText uy (tag<'uy> (abs dy))
        elif ux.Dim = uy.Dim then
            let across = dy * uy.ToSI / ux.ToSI
            quantityText ux (tag<'ux> (sqrt (dx * dx + across * across)))
        else
            invalidArg
                "to"
                (sprintf
                    "Marey: a dimension along a slant needs one dimension on both axes, to have a length; got %s and %s. Measure along one axis."
                    ux.Symbol
                    uy.Symbol)

    let private markParts (ux: U<'ux>) (uy: U<'uy>) (xs: float<'ux>[]) (ys: float<'uy>[]) (mark: MarkOf<1>) =
        if xs |> Array.exists (float >> finiteNum >> not) || ys |> Array.exists (float >> finiteNum >> not) then
            invalidArg "from" "Marey: a mark's points must be finite."

        shapeSeries ux uy xs ys, GeomMark mark

    let private braceParts (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) (label: string) =
        markParts ux uy [| x0; x1 |] [| y0; y1 |] (MarkBrace(float x0, float y0, float x1, float y1, braceDepth, label))

    /// **A brace** from one point to another, its tip to the right of that direction on the
    /// page (below a brace drawn left to right), its label beyond the tip.
    let internal brace (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (label: string) : Figure =
        let s, g = braceParts ux uy from ``to`` label
        shapeFigure s g id

    let internal addBrace (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (label: string) (fig: Figure) : Figure =
        let s, g = braceParts ux uy from ``to`` label
        addShapeLayer s g id fig

    /// The extent in data of the last panel's layer named `key`: its points, a segment's other
    /// ends and a shape's own extent, which its points already are.
    let private boundsOf (key: string) (fig: Figure) : (float * float) * (float * float) =
        if fig.Panels.Length = 0 then
            invalidArg "fig" "Marey: a figure with no panel has no layer to brace."

        let p = fig.Panels.[lastPanel fig]
        let named = p.Layers |> Array.filter (fun l -> l.Name = key)

        let l =
            match named with
            | [| l |] -> l
            | [||] ->
                let names = p.Layers |> Array.map (fun l -> l.Name) |> Array.filter (fun n -> n <> "") |> Array.distinct
                invalidArg "key" (sprintf "Marey: no layer is named '%s' on the last panel; its named layers are [%s]. Name one with Chart.withName." key (String.concat "; " names))
            | many -> invalidArg "key" (sprintf "Marey: %d layers are named '%s' on the last panel; a brace needs one." many.Length key)

        let xs, ys =
            l.Data.Accept
                { new ISeriesConsumer<float[] * float[]> with
                    member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) = Array.map float s.X, Array.map float s.Y }

        let xs, ys =
            match l.Geom with
            | GeomSegment(x1, y1) -> Array.append xs (Array.map float x1), Array.append ys (Array.map float y1)
            | _ -> xs, ys

        let xs, ys = Array.filter finiteNum xs, Array.filter finiteNum ys

        if xs.Length = 0 || ys.Length = 0 then
            invalidArg "key" (sprintf "Marey: the layer '%s' has no finite point to brace." key)

        (Array.min xs, Array.max xs), (Array.min ys, Array.max ys)

    /// **A brace under a layer**: from the left to the right of the last panel's layer named
    /// `key` (`Chart.withName`), along its lowest point, with a label below. The extent is the
    /// layer's data (its points, a segment's ends, a shape's outline), known when the brace is
    /// added; a text layer's box is measured only at layout, so it is not braced by its text.
    let internal addBraceUnder (key: string) (label: string) (fig: Figure) : Figure =
        let (x0, x1), (y0, _) = boundsOf key fig
        let p = fig.Panels.[lastPanel fig]
        let l = p.Layers |> Array.find (fun l -> l.Name = key)
        let g = GeomMark(MarkBrace(x0, y0, x1, y0, braceDepth, label))

        let packed =
            l.Data.Accept
                { new ISeriesConsumer<PackedSeries> with
                    member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) =
                        Erase.packSeries
                            { Name = ""
                              X = [| tag<'ux> x0; tag<'ux> x1 |]
                              Y = [| tag<'uy> y0; tag<'uy> y0 |]
                              XScale = s.XScale
                              YScale = s.YScale } }

        fig |> addLayers (fun i -> [| { layerOf "" fig.Theme i g packed with Style = Geom.styleOf fig.Theme i g } |])

    let private angleParts (ux: U<'ux>) (uy: U<'uy>) (vx: float<'ux>, vy: float<'uy>) (ax: float<'ux>, ay: float<'uy>) (bx: float<'ux>, by: float<'uy>) (label: string) =
        markParts ux uy [| vx; ax; bx |] [| vy; ay; by |] (MarkAngle(float vx, float vy, float ax, float ay, float bx, float by, angleRadius, label))

    /// **An angle** at a vertex, from the ray through `a` to the ray through `b` the shorter way
    /// round, as an arc 18 px out, or a square corner when it is right on the page; its label
    /// beyond the arc's middle ("" for none).
    let internal angle (ux: U<'ux>) (uy: U<'uy>) (vertex: float<'ux> * float<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) (label: string) : Figure =
        let s, g = angleParts ux uy vertex a b label
        shapeFigure s g id

    let internal addAngle (ux: U<'ux>) (uy: U<'uy>) (vertex: float<'ux> * float<'uy>) (a: float<'ux> * float<'uy>) (b: float<'ux> * float<'uy>) (label: string) (fig: Figure) : Figure =
        let s, g = angleParts ux uy vertex a b label
        addShapeLayer s g id fig

    let private dimensionParts (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) =
        let label = lengthText ux uy (x0, y0) (x1, y1)
        markParts ux uy [| x0; x1 |] [| y0; y1 |] (MarkDimension(float x0, float y0, float x1, float y1, 0.0<px>, label))

    /// **A dimension line** between two points, heads at both ends, its length written beside
    /// its middle in its unit with the prefix an axis would choose: `4.2 mm` between 0 and
    /// 0.0042 m. `Chart.withMarkSize` sets it off from the points, with extension lines.
    let internal dimension (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        let s, g = dimensionParts ux uy from ``to``
        shapeFigure s g id

    let internal addDimension (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        let s, g = dimensionParts ux uy from ``to``
        addShapeLayer s g id fig

    let private numberLineParts
        (ux: U<'ux>)
        (uy: U<'uy>)
        (x0: float<'ux>, y0: float<'uy>)
        (x1: float<'ux>, y1: float<'uy>)
        (v: U<'v>)
        (lo: float<'v>, hi: float<'v>)
        (label: string)
        =
        if not (finiteNum (float lo) && finiteNum (float hi) && lo < hi) then
            invalidArg "lo" (sprintf "Marey: a number line runs over a finite, increasing range; got (%g, %g)." (float lo) (float hi))

        // The axis compiler's own ticks, prefix and title, so a number line reads as an axis does.
        let spec = Axis.auto Unicode label (Scale.linear v (lo, hi))
        let ticks = spec.Ticks |> Array.map (fun t -> float t.Position, t.Label)
        markParts ux uy [| x0; x1 |] [| y0; y1 |] (MarkNumberLine(float x0, float y0, float x1, float y1, ticks, spec.Title))

    /// **A number line**: an axis drawn as an object, from one point to another, over the
    /// values `lo` to `hi` in a unit of its own, ticked and labelled by the axis compiler (its
    /// prefix and title too), the labels on its side and the title past its end.
    let internal numberLine
        (ux: U<'ux>)
        (uy: U<'uy>)
        (from: float<'ux> * float<'uy>)
        (``to``: float<'ux> * float<'uy>)
        (v: U<'v>)
        (range: float<'v> * float<'v>)
        (label: string)
        : Figure =
        let s, g = numberLineParts ux uy from ``to`` v range label
        shapeFigure s g id

    let internal addNumberLine
        (ux: U<'ux>)
        (uy: U<'uy>)
        (from: float<'ux> * float<'uy>)
        (``to``: float<'ux> * float<'uy>)
        (v: U<'v>)
        (range: float<'v> * float<'v>)
        (label: string)
        (fig: Figure)
        : Figure =
        let s, g = numberLineParts ux uy from ``to`` v range label
        addShapeLayer s g id fig

    let private springParts (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) (coils: int) =
        if coils < 1 then
            invalidArg "coils" (sprintf "Marey: a spring has at least one coil; got %d." coils)

        markParts ux uy [| x0; x1 |] [| y0; y1 |] (MarkSpring(float x0, float y0, float x1, float y1, coils, springWidth))

    /// **A spring** of `coils` coils between two points, 10 px across, with a straight lead a
    /// tenth of its length at each end. It stretches with its ends, so a spring between a wall
    /// and a moving block is redrawn by moving its end.
    let internal spring (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (coils: int) : Figure =
        let s, g = springParts ux uy from ``to`` coils
        shapeFigure s g id

    let internal addSpring (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (coils: int) (fig: Figure) : Figure =
        let s, g = springParts ux uy from ``to`` coils
        addShapeLayer s g id fig

    let private groundParts (ux: U<'ux>) (uy: U<'uy>) (x0: float<'ux>, y0: float<'uy>) (x1: float<'ux>, y1: float<'uy>) =
        markParts ux uy [| x0; x1 |] [| y0; y1 |] (MarkGround(float x0, float y0, float x1, float y1, groundDepth))

    /// **A ground**: a line between two points, hatched 8 px deep on its side (below a ground
    /// drawn left to right), through the hatching filled marks use; `Chart.withHatch` changes
    /// the pattern.
    let internal ground (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) : Figure =
        let s, g = groundParts ux uy from ``to``
        shapeFigure s g id

    let internal addGround (ux: U<'ux>) (uy: U<'uy>) (from: float<'ux> * float<'uy>) (``to``: float<'ux> * float<'uy>) (fig: Figure) : Figure =
        let s, g = groundParts ux uy from ``to``
        addShapeLayer s g id fig

    /// **The last layer's mark, sized across**: a brace's depth, an angle's radius, a dimension
    /// line's offset from its points (negative: to the other side), a spring's width or a
    /// ground's depth, in px. A layer that is not one of those marks is refused.
    let withMarkSize (size: float<px>) (fig: Figure) : Figure =
        if not (finiteNum (float size)) then
            invalidArg "size" (sprintf "Marey: a mark's size is finite; got %g px." (float size))

        let needPositive () =
            if float size < 0.0 then
                invalidArg "size" (sprintf "Marey: only a dimension's offset may be negative; got %g px." (float size))

        mapLastLayer
            (fun l ->
                match l.Geom with
                | GeomMark m ->
                    let m' =
                        match m with
                        | MarkBrace(a, b, c, d, _, s) -> needPositive (); MarkBrace(a, b, c, d, size, s)
                        | MarkAngle(a, b, c, d, e, f, _, s) -> needPositive (); MarkAngle(a, b, c, d, e, f, size, s)
                        | MarkDimension(a, b, c, d, _, s) -> MarkDimension(a, b, c, d, size, s)
                        | MarkSpring(a, b, c, d, n, _) -> needPositive (); MarkSpring(a, b, c, d, n, size)
                        | MarkGround(a, b, c, d, _) -> needPositive (); MarkGround(a, b, c, d, size)
                        | MarkNumberLine _ -> invalidArg "fig" "Marey: a number line has no size across to set."

                    { l with Geom = GeomMark m' }
                | _ -> invalidArg "fig" "Marey: withMarkSize sizes a brace, an angle, a dimension, a spring or a ground, and the last layer is none.")
            fig

    // ---- Placement (M12b) -------------------------------------------------------------------

    let private placedAs (place: Place option) (l: Layer) =
        match place with
        | Some _ -> { l with Place = place; InDomain = (false, false) }
        | None -> { l with Place = None }

    let private checkKey (key: string) =
        if System.String.IsNullOrEmpty key then
            invalidArg "key" "Marey: a layer is placed against another by its name, and the name is empty. Name it with Chart.withName."

    /// **The last layer's place relative to another**, or `None` for where its data puts it.
    /// Resolved when the figure is laid out, against what each layer measures there, text
    /// included; see `Place`. A placed layer does not widen its panel's domain.
    let withPlace (place: Place option) (fig: Figure) : Figure =
        match place with
        | Some(Place.NextTo(key, _, gap)) ->
            checkKey key

            if not (finiteNum (float gap)) then
                invalidArg "gap" (sprintf "Marey: a gap is finite; got %g px." (float gap))
        | Some(Place.AlignTo(key, _)) -> checkKey key
        | Some(Place.At(x, y)) ->
            if not (finiteNum x && finiteNum y) then
                invalidArg "place" "Marey: a place is at a finite point."
        | _ -> ()

        mapLastLayer (placedAs place) fig

    /// **The last layer beside another**: on `side` of the layer named `key` (`Chart.withName`),
    /// `gap` px from its box and centred on it across, as measured at layout, so a label stays
    /// `gap` from an arrow's tip at any extent and in every frame of a film.
    let nextTo (key: string) (side: Side) (gap: float<px>) (fig: Figure) : Figure =
        withPlace (Some(Place.NextTo(key, side, gap))) fig

    /// **The last layer aligned to another**: moved across until `edge` of its box is on the
    /// same edge of the box of the layer named `key`.
    let alignTo (key: string) (edge: Edge) (fig: Figure) : Figure =
        withPlace (Some(Place.AlignTo(key, edge))) fig

    /// **Layers in a row**: each layer named in `keys` after the first is put on `side` of the one
    /// before it, `gap` px apart; the first stays where its data puts it. The layers are found on
    /// the last panel by name.
    let arrange (keys: seq<string>) (side: Side) (gap: float<px>) (fig: Figure) : Figure =
        let keys = Array.ofSeq keys
        keys |> Array.iter checkKey

        if keys.Length = 0 then
            fig
        else
            let p = fig.Panels.[lastPanel fig]

            for key in keys do
                match p.Layers |> Array.filter (fun l -> l.Name = key) |> Array.length with
                | 1 -> ()
                | 0 -> invalidArg "keys" (sprintf "Marey: no layer on the last panel is named '%s' to arrange." key)
                | k -> invalidArg "keys" (sprintf "Marey: %d layers on the last panel are named '%s'; arrange needs one." k key)

            let after = keys |> Array.pairwise |> Array.map (fun (a, b) -> b, a) |> Map.ofArray

            mapLast
                (fun p ->
                    { p with
                        Layers =
                            p.Layers
                            |> Array.map (fun l ->
                                match after.TryFind l.Name with
                                | Some before -> placedAs (Some(Place.NextTo(before, side, gap))) l
                                | None -> l) })
                fig

    // ---- Insets ------------------------------------------------------------------------

    /// **A one-panel figure drawn over the last panel's plot**, its own plot at
    /// `(x0, y0, x1, y1)` in fractions of the host's plot, y up (matplotlib's `inset_axes`). Its
    /// tick labels and titles stand round that rectangle, over the host. Its axes are its own, a
    /// zoom inside it zooms it, and its key is the host's with `inset-<i>` under it. It draws no
    /// colorbar. Refused for a figure of several panels, one with insets of its own, and one
    /// whose legend is outside.
    let withInset (x0: float, y0: float, x1: float, y1: float) (inset: Figure) (fig: Figure) : Figure =
        if inset.Panels.Length <> 1 then
            failwithf "Marey: an inset is a one-panel figure; this one has %d panels." inset.Panels.Length

        let ip = inset.Panels.[0]

        if ip.Insets.Length > 0 then
            failwith "Marey: an inset has no insets of its own."

        match ip.Legend with
        | LegendOutsideRight
        | LegendOutsideBottom -> failwith "Marey: an inset draws its legend in a corner; this one's is outside."
        | _ -> ()

        let inside (v: float) = v >= 0.0 && v <= 1.0

        if not (inside x0 && inside x1 && inside y0 && inside y1 && x1 > x0 && y1 > y0) then
            failwithf "Marey: an inset is placed at fractions of the host's plot, low before high, within 0 … 1; got (%g, %g, %g, %g)." x0 y0 x1 y1

        let at: Rect<nd> = { X0 = x0 * 1.0<nd>; Y0 = y0 * 1.0<nd>; X1 = x1 * 1.0<nd>; Y1 = y1 * 1.0<nd> }
        // An inset has no room for a colorbar: its colour keys leave the key, and its colours are
        // read against the host's bar when its domain is stated to match (`withColorDomain`).
        let quiet = ip.Layers |> Array.map (fun l -> if l.Channels.Length > 0 then { l with ShowInLegend = false } else l)

        let entry: Inset =
            { Panel = { ip with Layers = quiet; Legend = (if ip.Legend = LegendBest then LegendTopRight else ip.Legend) }
              At = at
              Indicate = false }
        mapLast (fun p -> { p with Insets = Array.append p.Insets [| entry |] }) fig

    /// Draw the last inset's domain on its host as a rectangle, joined to the inset by two
    /// lines (matplotlib's `indicate_inset_zoom`). The inset's axes must be in the host's
    /// dimensions; checked when the figure is drawn.
    let withInsetZoom (fig: Figure) : Figure =
        mapLast
            (fun p ->
                if p.Insets.Length = 0 then
                    failwith "Marey: `withInsetZoom` marks the last panel's last inset, and it has none."

                { p with Insets = p.Insets |> Array.mapi (fun i ins -> if i = p.Insets.Length - 1 then { ins with Indicate = true } else ins) })
            fig

    // ---- Secondary axes -------------------------------------------------------------

    let internal withSecondary (onX: bool) (u: U<1>) (map: SecondaryMap option) (fig: Figure) : Figure =
        let sa: SecondaryAxis = { Unit = u; Map = map; Label = None }

        mapLast
            (fun p ->
                if onX then
                    { p with XAxis = { p.XAxis with Secondary = Some sa } }
                else
                    { p with YAxis = { p.YAxis with Secondary = Some sa } })
            fig

    /// **The x axis again along the top, in another unit of its dimension**: inches over
    /// millimetres, °C over kelvin. The conversion is the units' own, offset included, so nothing
    /// is trusted; another dimension is refused when the figure is drawn, naming both. The ticks
    /// are chosen in the new unit.
    let withTopAxisIn (u: U<'v>) (fig: Figure) : Figure = withSecondary true (U.erase u) None fig

    /// The y axis again along the right, in another unit of its dimension.
    let withRightAxisIn (u: U<'v>) (fig: Figure) : Figure = withSecondary false (U.erase u) None fig

    /// **The x axis read along the top through a map**: photon energy over wavelength,
    /// period over frequency. `forward` takes the x axis's raw numbers to `u`'s and `inverse` takes
    /// them back. When the figure is drawn the pair is checked on 257 points of the domain —
    /// finite, strictly monotone, and `inverse (forward x)` back at `x` — and refused at the first
    /// point that fails. The ticks are chosen evenly in `u` and placed through `inverse`, so they
    /// fall unevenly along a reciprocal.
    let withTopAxisMapped (u: U<'v>) (forward: float -> float) (inverse: float -> float) (fig: Figure) : Figure =
        withSecondary true (U.erase u) (Some(SecondaryMap(forward, inverse))) fig

    /// The y axis read along the right through a map. See `withTopAxisMapped`.
    let withRightAxisMapped (u: U<'v>) (forward: float -> float) (inverse: float -> float) (fig: Figure) : Figure =
        withSecondary false (U.erase u) (Some(SecondaryMap(forward, inverse))) fig

    /// **Elapsed time along the top of a time x axis**: `withTopAxisElapsed U.hour start` reads
    /// the instants below as hours since `start`. A `DateTime` of kind `Unspecified` is UTC.
    let withTopAxisElapsed (u: U<'v>) (start: DateTime) (fig: Figure) : Figure =
        let unit = U.erase u

        if unit.Stated && unit.Dim <> Dim.time then
            invalidArg "u" (sprintf "Marey: elapsed time is a time, and %s is not a unit of one." unit.Symbol)

        let t0 = float (Time.ofDate start)
        let k = unit.ToSI
        withSecondary true unit (Some(SecondaryMap((fun t -> (t - t0) / k), (fun e -> t0 + e * k)))) fig

    /// **Instants along the top of an elapsed-time x axis**: `withTopAxisTime zone start` reads
    /// the x axis's elapsed time, in its own unit, as instants from `start`, written on a calendar
    /// in `zone` as `withXTime` writes them.
    let withTopAxisTime (zone: Marey.TimeZone) (start: DateTime) (fig: Figure) : Figure =
        let t0 = float (Time.ofDate start)

        // The elapsed axis's unit, from the layers it has now: hours read as hours.
        let k =
            match (if fig.Panels.Length = 0 then None else Array.tryHead fig.Panels.[lastPanel fig].Layers) with
            | Some l -> (fst (Erase.seriesScales l.Data)).ToSI
            | None -> 1.0

        withSecondary true (U.erase U.second) (Some(SecondaryMap((fun e -> t0 + e * k), (fun t -> (t - t0) / k), Some zone))) fig

    /// The secondary top axis's name, in place of the one its unit suggests.
    let withTopAxisLabel (label: string) (fig: Figure) : Figure =
        mapLast
            (fun p ->
                match p.XAxis.Secondary with
                | Some sa -> { p with XAxis = { p.XAxis with Secondary = Some { sa with Label = Some label } } }
                | None -> p)
            fig

    /// **Share the x axis of every panel the figure has now**, as a facet does: one
    /// domain, checked here for one dimension, and kept one afterwards. Only the outermost panel
    /// of each column writes its x tick labels and title. A panel composed in later is not part
    /// of the sharing; call `shareX` again to take it in.
    let shareX (fig: Figure) = Figure.shareRecorded ShareX fig

    /// `shareX` for y: only the leftmost panel of each row is labelled.
    let shareY (fig: Figure) = Figure.shareRecorded ShareY fig

    /// `shareX` and `shareY` at once.
    let shareAxes (fig: Figure) = Figure.shareRecorded ShareBoth fig

    /// Weights to the mean of 1, refused unless there is one per track and each is positive.
    let private weights (what: string) (count: int) (ws: float[]) =
        if ws.Length <> count then
            failwithf "Marey: %d %s weights for a figure of %d %s. Give one per %s." ws.Length what count what (what.TrimEnd 's')

        if ws |> Array.exists (fun w -> not (w > 0.0) || System.Double.IsInfinity w) then
            failwithf "Marey: %s weights must be positive and finite; got %s." what (ws |> Array.map string |> String.concat ", ")

        let mean = Array.average ws
        ws |> Array.map (fun w -> w / mean)

    /// **The rows' plot heights, relative**: `withRowHeights [| 3.0; 1.0 |]` draws the first
    /// row's plots three times as tall as the second's, whatever their gutters (matplotlib's
    /// `height_ratios`). One weight per row of the figure as composed so far.
    let withRowHeights (heights: seq<float>) (fig: Figure) =
        { fig with RowWeights = weights "rows" (max 1 fig.Rows) (Array.ofSeq heights) }

    /// The columns' plot widths, relative (matplotlib's `width_ratios`).
    let withColWidths (widths: seq<float>) (fig: Figure) =
        { fig with ColWeights = weights "columns" (max 1 fig.Cols) (Array.ofSeq widths) }

    /// **Panels laid out by a picture of the grid.** Each character of `layout` is a cell,
    /// rows separated by `;` or a newline, `.` an empty cell; every other character names a
    /// part, whose single panel covers the rectangle of cells that carry its character.
    /// `"AAB;DEB;DCC"` is a pinwheel of four panels around a fifth, a shape `beside` and `above`
    /// cannot nest into.
    ///
    /// Refused when a character's cells are not one rectangle, when the rows are not all the
    /// same length, when a character has no part or a part has no character, and when a part
    /// holds more than one panel.
    let mosaic (layout: string) (parts: (char * Figure) list) : Figure =
        let rows =
            layout.Split([| ';'; '\n' |], System.StringSplitOptions.RemoveEmptyEntries)
            |> Array.map (fun r -> r.Trim())
            |> Array.filter (fun r -> r.Length > 0)

        if rows.Length = 0 then
            failwith "Marey: a mosaic needs at least one row."

        let width = rows.[0].Length

        rows
        |> Array.iteri (fun i r ->
            if r.Length <> width then
                failwithf "Marey: mosaic row %d ('%s') has %d cells and row 0 ('%s') has %d. Every row needs the same number." i r r.Length rows.[0] width)

        let labels =
            rows |> Array.collect (fun r -> r.ToCharArray()) |> Array.filter (fun c -> c <> '.') |> Array.distinct

        let parts = Map.ofList parts

        for c in labels do
            if not (parts.ContainsKey c) then
                failwithf "Marey: mosaic cell '%c' has no part. Give one as ('%c', figure)." c c

        for KeyValue(c, f) in parts do
            if not (Array.contains c labels) then
                failwithf "Marey: the part '%c' has no cell in the mosaic \"%s\"." c layout

            if f.Panels.Length <> 1 then
                failwithf
                    "Marey: mosaic part '%c' is a %d-panel figure, and a mosaic cell holds one panel. Compose it with `beside` or `above` instead."
                    c
                    f.Panels.Length

        let panels =
            labels
            |> Array.map (fun c ->
                let cells =
                    [| for r in 0 .. rows.Length - 1 do
                           for k in 0 .. width - 1 do
                               if rows.[r].[k] = c then yield r, k |]

                let r0 = cells |> Array.map fst |> Array.min
                let r1 = cells |> Array.map fst |> Array.max
                let c0 = cells |> Array.map snd |> Array.min
                let c1 = cells |> Array.map snd |> Array.max

                if cells.Length <> (r1 - r0 + 1) * (c1 - c0 + 1) then
                    failwithf "Marey: mosaic cell '%c' does not cover a rectangle in \"%s\". A panel spans whole rows and columns." c layout

                { parts.[c].Panels.[0] with
                    XShare = 0
                    YShare = 0
                    ColorShare = 0
                    Row = r0
                    Col = c0
                    RowSpan = r1 - r0 + 1
                    ColSpan = c1 - c0 + 1 })

        { Figure.create panels with
            Rows = rows.Length
            Cols = width
            Theme = parts.[labels.[0]].Theme }

    // ---- Facets ----------------------------------------------------------------------

    /// The wrap width a facet takes when nobody states one: as square as the panel count allows,
    /// which is what keeps each panel's aspect ratio closest to the single-panel figure the
    /// caller was looking at a moment ago.
    let wrapCols (n: int) : int =
        if n <= 1 then 1 else int (ceil (sqrt (float n)))

    /// **The key is drawn once.** Every layer outside the first drawn panel leaves the legend and
    /// the colorbar.
    ///
    /// A facet's channels are built over the whole block and then sliced, so every panel's key is
    /// the same key. Repeating it says nothing the first one did not, and a colorbar repeated
    /// takes a column out of every panel to do it.
    let private keyOnFirstPanelOnly (fig: Figure) : Figure =
        let first =
            fig.Panels |> Array.tryFindIndex (fun p -> p.Layers.Length > 0)

        match first with
        | None -> fig
        | Some k ->
            { fig with
                Panels =
                    fig.Panels
                    |> Array.mapi (fun i p ->
                        if i = k then
                            p
                        else
                            { p with
                                Layers = p.Layers |> Array.map (fun l -> { l with ShowInLegend = false }) }) }

    /// **Lay independently built figures out as a facet**: a wrapped grid of panels
    /// over shared axes.
    ///
    /// This is the *hand-composed* facet, and it is the only one whose panels can disagree
    /// dimensionally — which makes it the one place the cross-panel `Dim` check can actually fire.
    /// The block's `facetWrap` splits one dataset by a key, so every panel there reads the same
    /// column under the same witness and a mismatch is unconstructible.
    ///
    /// Each part is a **single-panel** figure and a title for it. A multi-panel figure is refused
    /// rather than flattened: a facet cell holds one panel, and silently spreading two of them
    /// across the grid would put a caller's `beside` composition somewhere they did not ask for.
    let facetWith (mode: FacetScales) (cols: int) (parts: seq<string * Figure>) : Figure =
        let parts = Array.ofSeq parts
        if parts.Length = 0 then
            failwith "Marey: a facet needs at least one panel."

        parts
        |> Array.iteri (fun i (title, f) ->
            if f.Panels.Length <> 1 then
                failwithf
                    "Marey: facet cell %d ('%s') is a %d-panel figure, and a facet cell holds one panel. Compose it with `beside` or `above` instead, or facet the parts separately."
                    i
                    title
                    f.Panels.Length)

        let n = parts.Length
        let cols = max 1 (min cols n)

        let panels =
            parts
            |> Array.mapi (fun i (title, f) ->
                { f.Panels.[0] with
                    XShare = 0
                    YShare = 0
                    ColorShare = 0
                    Title = title
                    Row = i / cols
                    Col = i % cols })

        // A facet's panels show one quantity, so their colours are one scale with one bar, when
        // they have colour channels of one dimension.
        let shareColour (f: Figure) =
            let coloured =
                f.Panels
                |> Array.filter (fun p ->
                    p.Layers
                    |> Array.exists (fun l ->
                        l.Channels
                        |> Array.exists (fun c ->
                            match c.Map with
                            | ColorByValue _
                            | ColorByBins _ -> true
                            | _ -> false)))

            if coloured.Length < 2 then f
            else
                try
                    Figure.shareColorRecorded f
                with _ ->
                    f

        { Figure.create panels with
            Theme = (snd parts.[0]).Theme }
        |> Figure.shareRecorded mode
        |> keyOnFirstPanelOnly
        |> shareColour

    /// `facetWith` sharing both axes — what a facet means — over an automatic wrap width.
    let facet (parts: seq<string * Figure>) : Figure =
        let parts = Array.ofSeq parts
        facetWith ShareBoth (wrapCols parts.Length) parts

    /// `facet` at a stated wrap width.
    let facetIn (cols: int) (parts: seq<string * Figure>) : Figure =
        facetWith ShareBoth cols (Array.ofSeq parts)

    // ---- Output ---------------------------------------------------------------------------------

    /// The scene, measured with the zero-dependency default measurer.
    let toScene (extent: Extent<px>) (fig: Figure) : Node =
        Figure.toScene TextMeasure.approx extent fig

    let toSceneWith (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) : Node = Figure.toScene m extent fig

    // ---- Output, for something that moves ---------------------------------------------------

    /// The layout this figure would be drawn in. One shot, one sample.
    ///
    /// `Chart.arrangement` still hands out the outer grid on its own, which is the older and
    /// narrower question; this is the whole layout, including each panel's gutters, and it is
    /// what `toSceneIn` takes.
    let arrangeFor (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) : Shot =
        Figure.arrangeFor m extent fig

    /// **Lay out once for the whole shot, against the union of its sampled states.**
    ///
    /// The reason this exists rather than "just call `toScene` per frame": the plot
    /// rectangle is what is left after the widest tick label has taken its room, so a domain
    /// crossing `9.5 → 10.5` gains a digit on every label at once and the panel *breathes* while
    /// the data is the thing supposed to be moving. Sizing against the union gives an arrangement
    /// no frame can overflow, and tick labels still recompute per frame inside it.
    ///
    /// ```fsharp
    /// let shot = Chart.arrangeUnion 32 TextMeasure.approx extent (fun u -> Anim.atFraction u anim)
    /// let frame u = Chart.toSceneIn TextMeasure.approx shot (Anim.atFraction u anim)
    /// ```
    ///
    /// `samples` is stated because the union is only as good as it: an animation with a spike
    /// between two samples can still overflow. Thirty-two is the usual default and a good one.
    let arrangeUnion (samples: int) (m: ITextMeasurer) (extent: Extent<px>) (sample: float -> Figure) : Shot =
        Figure.arrangeUnion samples m extent sample

    /// **One layout over states a caller lists**: `arrangeUnion` without the clock. A
    /// widget passes the states its controls reach at their extremes.
    let arrangeOver (m: ITextMeasurer) (extent: Extent<px>) (states: seq<Figure>) : Shot =
        Figure.arrangeOver m extent (Array.ofSeq states)

    /// **Whether this figure's labels fit a layout already decided**, planned exactly as
    /// `toSceneIn` would plan them. A state that does not fit is drawn in a new arrangement, and
    /// the widget counts it.
    let fitsIn (m: ITextMeasurer) (shot: Shot) (fig: Figure) : bool = Figure.fitsIn m shot fig

    /// **Draw a figure inside a layout that is already decided.** The frame renderer's entry
    /// point, and the one function in this section that an animation calls per frame.
    ///
    /// No `Extent<px>`: the shot carries the surface it was arranged against, and a second one
    /// beside it could only ever disagree.
    let toSceneIn (m: ITextMeasurer) (shot: Shot) (fig: Figure) : Node = Figure.toSceneIn m shot fig

    /// **Where each panel's plot area is in a shot, with its coord and scales**, so a
    /// point on the surface can be read back as data (`PanelView.toData`) and a dragged
    /// rectangle as two domains (`PanelView.domainsOf`).
    let panelsIn (m: ITextMeasurer) (shot: Shot) (fig: Figure) : PanelView[] = Figure.panelsIn m shot fig

    /// State the domains of the panel at `(row, col)`, raw, in each axis's own unit. What
    /// `withXDomain` and `withYDomain` do to the last panel, for any panel.
    let withPanelDomains (row: int, col: int) (dx: (float * float) option) (dy: (float * float) option) (fig: Figure) =
        Figure.withPanelDomains (row, col) dx dy fig

    /// The outer grid `toScene` chose — the head row and the panel regions. For inspection.
    let arrangement (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) : Arrangement =
        Figure.arrangement m extent fig

    /// Drive any backend.
    ///
    /// This is the path that honours the backend contract in full: layout measures against the
    /// backend's **own** `ITextMeasurer` (the measure–arrange pass against
    /// `IBackend.MeasureText`), and the scene is then run through `Degrade.forCaps` and
    /// `Degrade.splitBatches` so a backend that cannot do gradients, dashes, clipping or
    /// unbounded batches gets a defensible approximation rather than wrong output.
    let renderTo (backend: IBackend) (extent: Extent<px>) (fig: Figure) : unit =
        let scene =
            Figure.toScene backend.Measurer extent fig
            |> Degrade.forCaps backend.Caps
            |> Degrade.splitBatches backend.Caps

        backend.Begin extent
        backend.Draw scene
        backend.Finish()

    /// Render with a plain scene renderer — `SvgBackend.render` has exactly this shape.
    ///
    /// `Marey.Plot` takes no backend dependency, on purpose: the DSLs sit above the IR and the
    /// backends below it, and a grammar package that references a renderer inverts
    /// that. Passing the renderer in costs one identifier and keeps the layering honest.
    ///
    /// **The return type is the renderer's, not `string`.** Every function-shaped entry
    /// point once named `string`, which is a claim about the *artifact* smuggled into the
    /// signature of a function that only forwards it. A PNG has no UTF-8 encoding and a PDF's is
    /// a lie, so a raster backend does not fit through a `string`-typed hole. One type parameter
    /// removes the claim without adding an entry point: `SvgBackend.render` still gives back a
    /// `string`, and a byte-producing renderer gives back a `byte[]`.
    ///
    /// The `IBackend` protocol never had this problem — `Finish` returns `unit` and the artifact
    /// is exposed by the concrete type — so `renderTo` needed no change and got none.
    let render (renderer: Extent<px> -> Node -> 'a) (extent: Extent<px>) (fig: Figure) : 'a =
        renderer extent (toScene extent fig)

    // File output is .NET's. A Fable build has no file system to write to, and these do not
    // compile there.
#if !FABLE_COMPILER
    /// One line to a file: `fig |> Chart.toFile SvgBackend.render "plot.svg" (Chart.size 800.0 500.0)`.
    ///
    /// UTF-8 without a byte-order mark, matching `SvgBackend.renderToFile`, because these files
    /// are golden masters and a BOM appearing would read as a whole-file diff.
    ///
    /// Backend-neutral by name as well as by shape: any `Extent<px> -> Node -> string` renderer
    /// fits, so this is equally the way to write a `.tex` file.
    let toFile (renderer: Extent<px> -> Node -> string) (path: string) (extent: Extent<px>) (fig: Figure) : unit =
        let text = render renderer extent fig
        System.IO.File.WriteAllText(path, text, System.Text.UTF8Encoding(false))

    /// `toFile` under its original name.
    ///
    /// Kept because it appears in the README and in early examples, and because renaming a
    /// public entry point is not worth a breaking change. It was always renderer-shaped rather
    /// than SVG-specific — the name was the only thing that said otherwise.
    let toSvg (renderer: Extent<px> -> Node -> string) (path: string) (extent: Extent<px>) (fig: Figure) : unit =
        toFile renderer path extent fig

    /// `toFile` for a renderer that produces bytes: `fig |> Chart.toFileBytes SkiaBackend.renderPng
    /// "plot.png" (Chart.size 800.0 500.0)`.
    ///
    /// This exists even though `render` is generic, because writing a `string` and writing a
    /// `byte[]` are different calls whatever the renderer's return type is — `WriteAllText` has
    /// an encoding and `WriteAllBytes` does not. Generalising `toFile` over the same `'a` would
    /// mean branching on the runtime type inside it, which is worse than two names.
    ///
    /// Deliberately *not* encoding-aware: the bytes are written exactly as the renderer produced
    /// them, because a PNG that gained a BOM would not open.
    let toFileBytes (renderer: Extent<px> -> Node -> byte[]) (path: string) (extent: Extent<px>) (fig: Figure) : unit =
        System.IO.File.WriteAllBytes(path, render renderer extent fig)
#endif

/// **The unit-optional front door**: data as `float[]`, and a unit per axis that may
/// be stated or left out.
///
/// ```fsharp
/// Chart.Line(ts, xs, xUnit = U.second, yUnit = U.metre)
/// |> Chart.withTitle "displacement"
///
/// Chart.Bar(quarters, revenue)          // no unit stated on either axis
/// ```
///
/// A static class beside `module Chart`, so that construction is a method and everything after
/// it stays curried: `Chart.Line(…)` resolves here and `Chart.withTitle` to the module, as
/// `String.Join` and `String.concat` do. A method because only a method can have optional
/// parameters, and a parameter that may be omitted is the whole of this mode.
///
/// An omitted unit is `U.unspecified`: no bracket, no prefix, and no claim for the
/// axis-sharing check to act on. A stated one gives the axis everything a witness gives it in
/// `Marey.UnitsOfMeasure` — the bracketed label, the prefix, a derived unit for a stat, and the
/// dimension check when two layers share an axis — except that the check runs when the figure is
/// compiled rather than when the call is.
///
/// Every member is one line over the curried, measure-generic implementation at measure 1
///: there is one implementation of each chart, and this is a way of reaching it.
///
/// The units are typed `IUnit` because an optional parameter cannot be measure-generic, and are
/// declared with `Optional` and a `null` default rather than as F#'s `?xUnit`, because that is
/// the form C# also reads as optional. F# inserts the coercion from `U<m>` at the argument.
[<AbstractClass; Sealed>]
type Chart =

    static member Line
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.line (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member Scatter
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.scatter (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member Area
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.area (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// Stems from zero to each point, a marker at each tip.
    static member Stem
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.stem (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// Stacked areas over one x, each named series on the ones before it.
    static member StackArea
        (
            x: seq<float>,
            series: seq<string * seq<float>>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.stackArea (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (series |> Seq.map (fun (n, ys) -> n, Array.ofSeq ys) |> Array.ofSeq)

    static member Bar
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.bar (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// `err` is in `y`'s unit.
    static member Errorbar
        (
            x: seq<float>,
            y: seq<float>,
            err: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.errorbar (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq err)

    static member Step
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.step (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member StepWith
        (
            align: StepAlign,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.stepWith align (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// `low` and `high` are in `y`'s unit.
    static member Ribbon
        (
            x: seq<float>,
            low: seq<float>,
            high: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.ribbon (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq low) (Array.ofSeq high)

    /// `width` is in `x`'s unit and `height` in `y`'s.
    static member Tile
        (
            width: float,
            height: float,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.tile (U.erase xUnit) (U.erase yUnit) width height (Array.ofSeq x) (Array.ofSeq y)

    static member Image
        (
            img: Image,
            x0: float,
            y0: float,
            x1: float,
            y1: float,
            smooth: bool,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.image (U.erase xUnit) (U.erase yUnit) img x0 y0 x1 y1 smooth

    static member Segment
        (
            x0: seq<float>,
            y0: seq<float>,
            x1: seq<float>,
            y1: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.segment (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x0) (Array.ofSeq y0) (Array.ofSeq x1) (Array.ofSeq y1)

    /// **A canvas** from `x0` to `x1` and `y0` to `y1`, in the units given or none: a panel of
    /// free objects, drawn edge to edge. Shapes are added to it with `Chart.add`. See
    /// `Marey.UnitsOfMeasure.Chart.canvas`.
    static member Canvas(x0: float, x1: float, y0: float, y1: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.canvas (U.erase xUnit) (U.erase yUnit) (x0, x1) (y0, y1)

    /// **A plane** from `x0` to `x1` and `y0` to `y1`: a canvas with a grid line every `dx` and
    /// `dy` and the axes through the origin. See `Marey.UnitsOfMeasure.Chart.plane`.
    static member Plane(x0: float, x1: float, y0: float, y1: float, dx: float, dy: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.plane (U.erase xUnit) (U.erase yUnit) (x0, x1) (y0, y1) dx dy

    /// A circle of radius `r`, in x's unit, about (`cx`, `cy`).
    static member Circle(cx: float, cy: float, r: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.circle (U.erase xUnit) (U.erase yUnit) (cx, cy) r

    /// An ellipse about (`cx`, `cy`), its radii along the axes.
    static member Ellipse(cx: float, cy: float, rx: float, ry: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.ellipse (U.erase xUnit) (U.erase yUnit) (cx, cy) rx ry

    /// Part of a circle of radius `r` about (`cx`, `cy`), from the angle `start` by `sweep`, in radians.
    static member Arc(cx: float, cy: float, r: float, start: float, sweep: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.arc (U.erase xUnit) (U.erase yUnit) (cx, cy) r (start * 1.0<rad>) (sweep * 1.0<rad>)

    /// A closed polygon through its vertices.
    static member Polygon(x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.polygon (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// A rectangle between (`x0`, `y0`) and (`x1`, `y1`).
    static member Rect(x0: float, y0: float, x1: float, y1: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.rect (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1)

    /// Any outline, its points in the axes' own numbers.
    static member Path(segments: seq<PathSeg>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.path (U.erase xUnit) (U.erase yUnit) (Array.ofSeq segments)

    /// A dot at (`x`, `y`), `radius` px across from its centre.
    static member Dot(x: float, y: float, radius: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.dot (U.erase xUnit) (U.erase yUnit) (x, y) (radius * 1.0<px>)

    /// An arrow from (`x0`, `y0`) to (`x1`, `y1`), its head at the second.
    static member Arrow(x0: float, y0: float, x1: float, y1: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.arrow (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1)

    /// An arrow from (`x`, `y`) by (`dx`, `dy`): a force or a velocity where it acts.
    static member Vector(x: float, y: float, dx: float, dy: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.vector (U.erase xUnit) (U.erase yUnit) (x, y) (dx, dy)

    /// A brace from (`x0`, `y0`) to (`x1`, `y1`), its tip to the right of that direction (below
    /// a brace drawn left to right), its label beyond.
    static member Brace(x0: float, y0: float, x1: float, y1: float, label: string, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.brace (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1) label

    /// The angle at (`vx`, `vy`) from the ray through (`ax`, `ay`) to the ray through (`bx`, `by`),
    /// the shorter way round, with its label ("" for none).
    static member Angle(vx: float, vy: float, ax: float, ay: float, bx: float, by: float, label: string, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.angle (U.erase xUnit) (U.erase yUnit) (vx, vy) (ax, ay) (bx, by) label

    /// A dimension line from (`x0`, `y0`) to (`x1`, `y1`), its length written in its unit with a prefix.
    static member Dimension(x0: float, y0: float, x1: float, y1: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.dimension (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1)

    /// A number line from (`x0`, `y0`) to (`x1`, `y1`) over `lo` to `hi` in `unit`, ticked as an axis.
    static member NumberLine
        (
            x0: float,
            y0: float,
            x1: float,
            y1: float,
            lo: float,
            hi: float,
            [<Optional; DefaultParameterValue("")>] label: string,
            [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.numberLine (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1) (U.erase unit) (lo, hi) (if isNull label then "" else label)

    /// A spring of `coils` coils from (`x0`, `y0`) to (`x1`, `y1`).
    static member Spring(x0: float, y0: float, x1: float, y1: float, coils: int, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.spring (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1) coils

    /// A ground from (`x0`, `y0`) to (`x1`, `y1`), hatched on its side (below, drawn left to right).
    static member Ground(x0: float, y0: float, x1: float, y1: float, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit) : Figure =
        Chart.ground (U.erase xUnit) (U.erase yUnit) (x0, y0) (x1, y1)

    static member Text
        (
            x: seq<float>,
            y: seq<float>,
            labels: seq<string>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.text (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq labels)

    /// **Formulas** from TeX sources, centred on their points. See
    /// `Marey.UnitsOfMeasure.Chart.formulaIn`.
    static member Formula
        (
            x: seq<float>,
            y: seq<float>,
            sources: seq<string>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.formula (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq sources)

    /// A horizontal rule at `y`, across whatever panel it is `add`ed to, without moving
    /// that panel's domain. `unit` is checked against the y axis when the figure is compiled.
    static member HLine(y: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.hLine (U.erase unit) y

    /// A vertical rule at `x`. See `HLine`.
    static member VLine(x: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.vLine (U.erase unit) x

    /// A horizontal band between `lo` and `hi`. See `HLine`.
    static member HSpan(lo: float, hi: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.hSpan (U.erase unit) lo hi

    /// A vertical band between `lo` and `hi`. See `HLine`.
    static member VSpan(lo: float, hi: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.vSpan (U.erase unit) lo hi

    /// The line through (`x`, `y`) with `slope`, in y's unit per x's, to both edges of the panel.
    static member LineThrough
        (
            x: float,
            y: float,
            slope: float,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.lineThrough (U.erase xUnit) (U.erase yUnit) x y slope

    /// Text marking the point (`x`, `y`), to `add` over a figure, without moving its
    /// domain. Offset, arrow and placement are `Chart.withTextOffset`, `withArrow`, `withTextAt`.
    static member Annotation
        (
            x: float,
            y: float,
            text: string,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.annotation (U.erase xUnit) (U.erase yUnit) x y text

    /// A least-squares line, to `add` over the data it was fitted to.
    static member Fit
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.fit (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member Loess
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.loess (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member LoessWith
        (
            span: float,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.loessWith span (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// Counts per bin. The y axis is a count whatever `unit` is.
    static member Histogram(x: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.histogram (U.erase unit) (Array.ofSeq x)

    static member HistogramWith(bins: int, x: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.histogramWith (U.erase unit) bins (Array.ofSeq x)

    /// A kernel density estimate. The y axis is in the reciprocal of `unit`, derived at run time,
    /// so a density over metres reads `m⁻¹`.
    static member Density(x: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.density (U.erase unit) (Array.ofSeq x)

    static member Ecdf(x: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure =
        Chart.ecdf (U.erase unit) (Array.ofSeq x)

    /// `z` at each `(x, y)` in `valueUnit`: over a full lattice a field heatmap (cells with
    /// midpoint edges where it is uneven), otherwise one tile per point.
    static member Heatmap
        (
            x: seq<float>,
            y: seq<float>,
            z: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] valueUnit: IUnit
        ) : Figure =
        Chart.heatmap (U.erase xUnit) (U.erase yUnit) (U.erase valueUnit) (Array.ofSeq x) (Array.ofSeq y) (Array.ofSeq z)

    static member Hexbin
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.hexbin (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    static member HexbinWith
        (
            across: int,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.hexbinWith (U.erase xUnit) (U.erase yUnit) across (Array.ofSeq x) (Array.ofSeq y)

    /// A rectangle per cell between stated edges, coloured by `values[j * nx + i]` in `valueUnit`.
    static member Mesh
        (
            xEdges: seq<float>,
            yEdges: seq<float>,
            values: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] valueUnit: IUnit
        ) : Figure =
        Chart.mesh (U.erase xUnit) (U.erase yUnit) (U.erase valueUnit) (Array.ofSeq xEdges) (Array.ofSeq yEdges) (Array.ofSeq values)

    /// A 2-D histogram, its empty bins not drawn.
    static member Hist2d
        (x: seq<float>, y: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit, [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit)
        : Figure =
        Chart.hist2d (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    /// A 2-D histogram of `nx` by `ny` bins over the data's range.
    static member Hist2dWith
        (
            nx: int,
            ny: int,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Figure =
        Chart.hist2dWith (U.erase xUnit) (U.erase yUnit) (nx, ny) (Array.ofSeq x) (Array.ofSeq y)

    /// The typed series under the axes, for `Chart.ofSeries` and the stats that take one.
    static member Series
        (
            name: string,
            x: seq<float>,
            y: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] xUnit: IUnit,
            [<Optional; DefaultParameterValue(null: IUnit)>] yUnit: IUnit
        ) : Series<1, 1> =
        Chart.series name (U.erase xUnit) (U.erase yUnit) (Array.ofSeq x) (Array.ofSeq y)

    // ---- Channels that take data -------------------------------------------------------
    //
    // A method that returns the combinator, so that it pipes as the curried form does:
    // `fig |> Chart.ColorBy(temps, unit = U.kelvin)`.

    /// Colour the last layer's marks by `values` in `unit`, on the theme's sequential ramp.
    static member ColorBy(values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.colorBy (U.erase unit) (Array.ofSeq values)

    static member ColorByWith
        (ramp: Ramp, values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit)
        : Figure -> Figure =
        Chart.colorByWith ramp (U.erase unit) (Array.ofSeq values)

    /// State the last layer's colour domain. With a unit, the ends are converted into the
    /// channel's; with none, or on an unstated channel, they are the numbers given.
    static member WithColorDomain
        (lo: float, hi: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit)
        : Figure -> Figure =
        Chart.withColorDomain (U.erase unit) lo hi

    /// Ticks every `step` on the colorbar. With a unit, the step is converted into the
    /// channel's; one of another dimension is refused.
    static member WithColorTicksEvery(step: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.withColorTickSpec (TicksEvery step) (U.erase unit)

    /// Ticks at these values on the colorbar, in `unit` when one is given.
    static member WithColorTicksAt(values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.withColorTickSpec (TicksAt(Array.ofSeq values)) (U.erase unit)

    /// Ticks at these values on the colorbar, each with its own label, in `unit` when one is given.
    static member WithColorTicksNamed
        (ticks: seq<float * string>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit)
        : Figure -> Figure =
        Chart.withColorTickSpec (TicksNamed(Array.ofSeq ticks)) (U.erase unit)

    /// The value the last layer's colour ramp puts its middle at: a diverging ramp's neutral at
    /// 0 K on a domain of −1 … 3 K. With a unit, converted into the channel's; one of another
    /// dimension is refused.
    static member WithColorCentre(value: float, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.withColorCentreIn (U.erase unit :> IUnit) value

    /// Bins at stated edges on the last layer's colour channel, in `unit` when one is given,
    /// coloured from its ramp.
    static member WithColorBins(edges: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.withColorBinsIn (U.erase unit :> IUnit) (Array.ofSeq edges) None

    /// Bins at stated edges, each in a colour given: one fewer colour than edges.
    static member WithColorBins
        (edges: seq<float>, colors: seq<Color>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit)
        : Figure -> Figure =
        Chart.withColorBinsIn (U.erase unit :> IUnit) (Array.ofSeq edges) (Some(Array.ofSeq colors))

    static member SizeBy(values: seq<float>, [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit) : Figure -> Figure =
        Chart.sizeBy (U.erase unit) (Array.ofSeq values)

    static member SizeByWith
        (
            smallest: float<px>,
            largest: float<px>,
            values: seq<float>,
            [<Optional; DefaultParameterValue(null: IUnit)>] unit: IUnit
        ) : Figure -> Figure =
        Chart.sizeByWith smallest largest (U.erase unit) (Array.ofSeq values)
