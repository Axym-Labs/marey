namespace Marey

/// The shape of an arrowhead.
///
/// **An open union**: a minor release may add a case, for another head, so a `match` over it
/// keeps a wildcard case.
type HeadShape =
    /// A filled triangle, the head a streamline and an annotation's arrow already draw.
    | HeadTriangle
    /// Two strokes from the tip, unfilled: a chevron.
    | HeadOpen

/// Which ends of a mark carry a head.
type HeadEnd =
    /// The end the mark runs to: a segment's second point, a line's last.
    | HeadAtEnd
    /// The end it starts from.
    | HeadAtStart
    /// Both, as a dimension line's.
    | HeadAtBoth

/// **An arrowhead, sized on the page**: a force drawn on a diagram in metres and one in
/// micrometres have heads of the same size, as a marker's size does not follow the data.
///
/// Read by segments (`Chart.arrow`, `Chart.vector`, `Chart.segment`), lines (at a run's last
/// point) and annotations (whose `ArrowStyle` still bends the shaft). The head's tip is the
/// mark's own end, and the shaft stops under the head, so neither a butt end nor a wide stroke
/// shows past the tip.
[<NoComparison>]
type ArrowHead =
    { Shape: HeadShape
      /// Tip to base.
      Length: float<px>
      /// Across the base.
      Width: float<px>
      At: HeadEnd }

/// Everything a geom needs to know about how it looks, resolved. Same rule as `Theme`: concrete
/// values, no lookups.
[<NoComparison>]
type GeomStyle =
    { Color: Color
      Width: float<px>
      Dash: float<px>[]
      /// Multiplies `Color.A` for strokes and marks.
      Opacity: float
      /// Multiplies `Color.A` for area and bar fills.
      FillOpacity: float
      Shape: MarkerShape
      MarkerSize: float<px>
      Cap: LineCap
      Join: LineJoin
      /// The face a `GeomText` layer's labels are set in.
      ///
      /// A resolved value like every other field here, taken from the theme's *tick* font
      /// rather than a font of its own: a data label sits inside the plot area at the same
      /// visual weight as the numbers on the axis, and giving it a seventh theme font would be
      /// one more thing to keep in step for no difference anyone can see. `Geom.withFont`
      /// overrides it per layer.
      Font: FontSpec
      /// The outline of every filled mark (marker, bar, area, rectangle, polygon, box, violin),
      /// drawn in this colour, with `Color` the fill. `None` draws each as it always was.
      Edge: Color option
      /// The outline's width; `None` takes the series width.
      EdgeWidth: float<px> option
      /// No fill: the outline alone, in `Edge` when there is one and in `Color` otherwise. A
      /// hollow marker beside a filled one is the second series a greyscale page can still tell.
      Hollow: bool
      /// Lines over every filled mark, clipped to it: hatched bars for a page printed in grey.
      Hatch: Hatch option
      /// An arrowhead on a segment, a line or an annotation; `None` draws none (an
      /// annotation then keeps the head it always had). `Chart.arrow` and `Chart.vector` set one.
      Head: ArrowHead option }

/// Where the riser of a step function goes, relative to the two points it joins.
///
/// Three cases, because the choice is a claim about the data rather than a style: a
/// sampled-and-held signal changes *at* the sample it was read at (`StepAfter`), a value
/// reported for the interval that ends at its timestamp changes at the previous one
/// (`StepBefore`), and a quantity known only to have changed somewhere between two samples is
/// conventionally drawn as changing halfway (`StepMid`). There is no default that is right for
/// all three, so the geom carries it.
type StepAlign =
    /// The value holds from this point to the next: across, then up.
    | StepAfter
    /// The value holds from the previous point: up, then across.
    | StepBefore
    /// The riser is halfway between the two points.
    | StepMid

/// One box of a box plot — the five-number summary after `Geom.boxplot` has spent the measures
/// on it. In the series' data space on a `Geom`, and in panel-local nd once `Geom.project` has
/// put it on a panel.
[<NoComparison>]
type BoxSpan<[<Measure>] 'p> =
    { Lower: float<'p>
      Q1: float<'p>
      Median: float<'p>
      Q3: float<'p>
      Upper: float<'p>
      /// Everything outside the whiskers, drawn as points. The library's rule, one geom down: a
      /// datum the box cannot describe is still drawn, because a box plot that quietly discards its
      /// tails is a summary of a sample nobody measured.
      Outliers: float<'p>[] }

/// One violin of a violin plot: sample positions on the panel's y axis, and the half-width of
/// the profile at each of them.
///
/// `Width` is a **fraction of the band, normalised across every profile in the layer**
/// (`Geom.violin`), not per violin. A violin scaled to its own peak draws a group of four and
/// a group of four hundred at exactly the same width, which erases the comparison the plot
/// exists to make.
[<NoComparison>]
type ViolinProfile<[<Measure>] 'p> =
    { At: float<'p>[]
      Width: float[] }

/// A mark across the whole panel: `axhline`, `axvline`, `axline`, `axhspan`, `axvspan`.
///
/// Each says where it is on **one** axis (or through two points), and nothing about where it
/// ends, because it ends where the panel does. That is only known once the panel's domain is
/// final — after `unify`, a facet's sharing, a stated domain, the union over a shot, a zoom — so
/// a rule is carried in data space like every geom here and laid across the panel when it
/// is compiled.
[<NoComparison>]
type RuleSpec<[<Measure>] 'p> =
    /// Constant y, across the panel.
    | RuleH of y: float<'p>
    /// Constant x, up the panel.
    | RuleV of x: float<'p>
    /// The line through two points, to both edges of the panel. On a log axis it is straight on
    /// the page between where the two points land, as matplotlib's `axline` is.
    | RuleThrough of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p>
    /// The band between two y values, across the panel.
    | SpanH of lo: float<'p> * hi: float<'p>
    /// The band between two x values, up the panel.
    | SpanV of lo: float<'p> * hi: float<'p>

/// Where an annotation's text stands.
[<NoComparison>]
type TextPlacement<[<Measure>] 'p> =
    /// A device offset from the point it marks, y up — matplotlib's `textcoords='offset
    /// points'`, and the default, because it survives a zoom and a change of figure size where
    /// a place in data space drifts across the label.
    | TextOffset of Vec2<px>
    /// A second place in data space.
    | TextAt of x: float<'p> * y: float<'p>
    /// A place in the plot area, as fractions of its width and height from the bottom
    /// left, with no point to mark: a panel's "(a)", a note in a corner. It ignores the coord.
    | TextInPanel of x: float * y: float

/// **A shape on a panel**, in the series' data space on a `Geom` and in panel-local nd once
/// `Geom.project` has put it there: `Chart.circle`, `ellipse`, `arc`, `polygon`, `rect` and
/// `path`, on a canvas (`Chart.canvas`) or over a plot.
///
/// Every number is a position, or a length along one axis, in that axis's own numbers, so the
/// shape is projected as its points are and a circle drawn in metres is round on an
/// equal-aspect panel. A length is projected as the distance between two projected positions,
/// which is exact on the linear axes a diagram stands on.
///
/// **A closed union**: no 1.x release adds a case, so a `match` over it may name all five.
[<NoComparison>]
type ShapeOf<[<Measure>] 'p> =
    /// An ellipse about a centre, its radii along the axes. A circle has the two equal.
    | ShapeEllipse of cx: float<'p> * cy: float<'p> * rx: float<'p> * ry: float<'p>
    /// Part of an ellipse's outline: from the angle `start`, by `sweep` (positive turns from x
    /// towards y, counter-clockwise on an axis that is not reversed). Open, so stroked only.
    | ShapeArc of cx: float<'p> * cy: float<'p> * rx: float<'p> * ry: float<'p> * start: float<rad> * sweep: float<rad>
    /// A closed polygon through its vertices; a rectangle is one with four.
    | ShapePolygon of xs: float<'p>[] * ys: float<'p>[]
    /// **Any outline**, as `PathSeg`s whose points are read in the panel's data coordinates (on
    /// a `Geom`) or its nd (once projected), not the surface's. Filled when it is closed.
    | ShapePath of segments: PathSeg[]
    /// **A dot**, a disc of a radius on the page about a point: the size of a marker, which
    /// does not follow the data, carried by the shape so that it survives `Chart.add`.
    | ShapeDot of x: float<'p> * y: float<'p> * radius: float<px>

/// **A mark a physics or engineering figure draws** (M12b): a brace, an angle, a dimension line,
/// a number line, a spring, a ground. Its positions are in the series' data space on a `Geom`
/// and in panel-local nd once projected; its sizes across (a brace's depth, a spring's width) are
/// on the page, in px, as an arrowhead's are, so a mark reads the same at any domain.
///
/// A mark runs from its first point to its second. Its *side* is to the right of that
/// direction on the page: below a mark drawn left to right, as a brace under a span is.
///
/// **An open union**: a minor release may add a case, for another mark, so a `match` over it
/// keeps a wildcard case.
[<NoComparison>]
type MarkOf<[<Measure>] 'p> =
    /// A curly brace from one point to another, its tip `depth` px to the side, the label beyond.
    | MarkBrace of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> * depth: float<px> * label: string
    /// The angle at a vertex from the ray through a first point to the ray through a second,
    /// the shorter way round, as an arc of `radius` px (a square corner for a right angle on the
    /// page), the label beyond its middle.
    | MarkAngle of
        cx: float<'p> *
        cy: float<'p> *
        x0: float<'p> *
        y0: float<'p> *
        x1: float<'p> *
        y1: float<'p> *
        radius: float<px> *
        label: string
    /// A dimension line between two points, `offset` px to the side (negative: the other side),
    /// with extension lines back to the points when offset, heads at both ends and its length
    /// written beside its middle.
    | MarkDimension of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> * offset: float<px> * label: string
    /// A number line from one point to another: ticks at fractions along it, each with its
    /// label on the side, and a title past its end.
    | MarkNumberLine of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> * ticks: (float * string)[] * title: string
    /// A spring of `coils` coils between two points, `width` px across.
    | MarkSpring of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> * coils: int * width: float<px>
    /// A ground: a line between two points, hatched `depth` px deep on its side.
    | MarkGround of x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> * depth: float<px>

/// The arrow from an annotation's text to the point it marks.
type ArrowStyle =
    | ArrowNone
    | ArrowStraight
    /// A quadratic arc bent by `bend` times the arrow's length to its left, as matplotlib's
    /// `connectionstyle="arc3,rad=…"`.
    | ArrowArc of bend: float

/// The geoms.
///
/// **`'p` is the space the numeric payloads live in**, and there are exactly two. A `Geom` —
/// `GeomOf<1>`, what every constructor returns and every `Layer` holds — carries them in the
/// series' **data space**, as plain numbers whose measure was spent by a *typed* constructor.
/// That is what forces an error bar's magnitude to share the y axis's measure: `Geom.errorY`
/// takes `float('uy)[]` against a `Series('ux,'uy)`, so handing it seconds for a metre axis is a
/// compile error, and by the time the value reaches this DU the measure has done its job.
/// `GeomOf<nd>` is the same geom put on a panel by `Geom.project`, and it is what the compiler
/// draws.
///
/// **Projected when the points are, not when the geom is built.** Until 0.3.1 the payloads
/// went to `nd` at construction, through the series' scales as they were then, while the
/// layer's points were projected at compile time through the scales the panel ended up with. A
/// second layer (`Figure.unify`), `Chart.withXDomain` or a switch to a log axis moved the points
/// and left the geom's own arrays behind: a ±0.5 m error bar added to a 0–10 m line spanned
/// 0–10 m. Carrying data and projecting once, beside the points, leaves nothing to remember.
///
/// **An open union**: a minor release may add a case, for a new mark, so a `match` over it
/// keeps a wildcard case.
[<NoComparison>]
type GeomOf<[<Measure>] 'p> =
    | GeomLine
    | GeomPoint
    /// Filled between the data and a baseline, in the series' data space; `Geom.project` clamps it into the panel.
    | GeomArea of baseline: float<'p>
    /// Bars from a baseline, width as a fraction of the median x spacing.
    | GeomBar of baseline: float<'p> * widthFraction: float
    /// **Bars each from a baseline of its own**, as wide as `width` in the x axis's own numbers
    /// (a band is 1 on a categorical axis): a stacked bar's parts, each starting where the part
    /// below it ends, and a grouped bar's, a group's share of a band. The width is stated rather
    /// than read off the points' spacing, so a group that lacks a key keeps its bars the width
    /// of the others'.
    | GeomBarOn of baselines: float<'p>[] * width: float
    /// Vertical error bars: low and high y, per point.
    | GeomErrorY of low: float<'p>[] * high: float<'p>[]
    /// Horizontal error bars: low and high x, per point.
    | GeomErrorX of low: float<'p>[] * high: float<'p>[]
    /// A staircase rather than a polyline: the same points, with the claim that nothing
    /// happened between them.
    | GeomStep of align: StepAlign
    /// A filled band between two y values per point.
    ///
    /// The band and nothing else — no line through the middle of it, because a confidence
    /// band wants the fit drawn over it and a min/max band usually wants nothing. Two layers
    /// say that; a geom that decided for you cannot.
    | GeomRibbon of low: float<'p>[] * high: float<'p>[]
    /// Axis-aligned rectangles given by opposite corners.
    ///
    /// `Geom.rect` builds them from data corners and `Geom.tile` from centres and one size,
    /// and both land here: a tile *is* a rectangle once the measures have been spent, and a
    /// second case would be a second branch in every consumer for no difference in what is
    /// drawn.
    | GeomRect of x0: float<'p>[] * y0: float<'p>[] * x1: float<'p>[] * y1: float<'p>[]
    /// A closed polygon per point, its vertices in data space and projected one by one,
    /// so a hexagon's edges are straight on the panel whatever the axes. Filled and edged in the
    /// fill's own paint, as a tile is, because polygons that tessellate must not draw a grid.
    | GeomPolygon of xs: float<'p>[][] * ys: float<'p>[][]
    /// A line from each point to a second point.
    | GeomSegment of x1: float<'p>[] * y1: float<'p>[]
    /// A label per point, offset from it by a device-space vector.
    | GeomText of labels: string[] * anchor: TextAnchor * baseline: TextBaseline * offset: Vec2<px>
    /// A formula per point, its TeX source set by the compile measurer's typesetter
    /// (`ITypesetter`) and drawn as its outline, each `\mpart{name}{…}` a node of its own; with
    /// no typesetter, its plain text, carrying the source for a backend or pass that sets TeX.
    | GeomFormula of sources: string[] * anchor: TextAnchor * baseline: TextBaseline * offset: Vec2<px>
    /// Box-and-whisker summaries, one per point; width as a fraction of the median x spacing.
    | GeomBox of spans: BoxSpan<'p>[] * widthFraction: float
    /// Mirrored density profiles, one per point; width as a fraction of the median x spacing.
    | GeomViolin of profiles: ViolinProfile<'p>[] * widthFraction: float
    /// A user-supplied RGBA image filling a box.
    ///
    /// The one geom in this file that does **not** bottom out in `Path`, `Markers` or `Text`:
    /// it is the only producer of the IR's `Raster` node anywhere above the IR, and so the
    /// customer `renderWithAssets` exists for.
    ///
    /// **The row-renumbering hazard does not apply here, and the reason is worth stating.** Every
    /// other geom carrying its own payload carries a per-*point* array and must be told which rows
    /// a channel batch renumbered it to. This one carries a whole image and one box — scalars, not
    /// arrays — so a batched subset draws the same image in the same place, which is correct rather
    /// than lucky. A channel over an image layer has nothing to say.
    | GeomImage of image: Image * bounds: Rect<'p> * smooth: bool
    /// A field: a grid of values, drawn as a heatmap, contour lines or filled bands. The
    /// one geom computed on the panel rather than from its points, because a raster's pixels and
    /// a contour's vertices depend on where the panel's final scales put the nodes. The layer's
    /// points are the nodes, so the axes cover the grid and a colour channel over the values
    /// gets its colorbar exactly as a scatter's would.
    | GeomField of field: FieldPayload<'p> * mark: FieldMark
    /// A rule or a span, laid across the panel when it is compiled. The layer's points
    /// are not drawn; they are there so that its unit is checked against the axes like any
    /// layer's, and so that `withDomainIncluded` has a value to put in the domain.
    | GeomRule of RuleSpec<'p>
    /// One piece of text, at a place relative to the layer's one point (the
    /// point it marks) or in the plot area, with an optional arrow to the point.
    | GeomAnnotation of text: string * placement: TextPlacement<'p> * arrow: ArrowStyle
    /// A stem per point, from the baseline to the point, a marker at each tip and the baseline
    /// drawn once under them all: matplotlib's `stem`, as one layer with one legend entry.
    | GeomStem of baseline: float<'p>
    /// A field over a triangulation: contours and bands by marching triangles, a heatmap
    /// flat per triangle or interpolated across each. The field marks it takes are
    /// `FieldContours`, `FieldBands` and `FieldHeatmap`.
    | GeomTri of tri: TriPayload<'p> * mark: FieldMark
    /// **A shape**: one circle, ellipse, arc, polygon or outline per layer, stroked in the
    /// style's colour (its `Edge`, when set) and filled in it at `FillOpacity`, which a shape
    /// starts at 0. The layer's points are the shape's own (a bounding box's corners, or its
    /// vertices), so a shape over a plot stays in its domain.
    | GeomShape of shape: ShapeOf<'p>
    /// **A mark** (`MarkOf`): a brace, an angle, a dimension, a number line, a spring or a
    /// ground, stroked in the style's colour, its text in the style's font. The layer's points
    /// are the mark's own ends, so a mark over a plot stays in its domain.
    | GeomMark of mark: MarkOf<'p>

/// A geom in the series' data space — what every constructor returns and every `Layer` holds.
type Geom = GeomOf<1>

/// **"error bars … are compiled into `Path`/`Text`/`Markers` by the layer above."**
///
/// Every geom in this module bottoms out in `Path` or `Markers`. There is no error-bar node, no
/// bar node and no area node, and the whole file is the argument that none is needed.
///
/// ### Why geoms consume `PackedSeries` and not `Series('ux,'uy)`
///
/// A geom needs positions, and positions are `Vec2(nd)` — the measures are gone by then, by
/// construction: measures are erased *once*, at the point where a series becomes a scale. Making
/// geoms measure-generic would push two type parameters through `Layer`, `Panel` and `Figure`,
/// and a figure with a metres panel beside a joules panel could then never be one value. That
/// is the exact problem the rank-2 encoding exists to solve, so geoms take the erased side of
/// it and `Erase.projectXY` is the whole of the conversion.
///
/// The measures are not thrown away, though — they are *spent* first. Everything that needs
/// them (the domain, the baseline of an area, the span of an error bar) is computed by a typed
/// constructor below while the `Series('ux,'uy)` is still in hand, so the dimensional check
/// happens where the user writes the code rather than where the library draws it.
[<RequireQualifiedAccess>]
module Geom =

    let private nd (x: float) : float<nd> = x * 1.0<nd>

    let private finiteNum (x: float) =
        not (System.Double.IsNaN x) && not (System.Double.IsInfinity x)

    let private finite (p: Vec2<nd>) = finiteNum (float p.X) && finiteNum (float p.Y)

    /// A point of the layer, paired with a y taken from one of the geom's own arrays.
    let private at (x: float<nd>) (y: float<nd>) : Vec2<nd> = { X = x; Y = y }

    // ---- Styles -------------------------------------------------------------------------

    let style (theme: Theme) (color: Color) : GeomStyle =
        { Color = color
          Width = theme.SeriesWidth
          Dash = [||]
          Opacity = 1.0
          FillOpacity = theme.FillOpacity
          Shape = MarkCircle
          MarkerSize = theme.MarkerSize
          Cap = Round
          Join = RoundJoin
          Font = theme.TickFont
          Edge = None
          EdgeWidth = None
          Hollow = false
          Hatch = None
          Head = None }

    /// Style for series `i` of a theme: colour and marker shape cycle together, so that shape is
    /// a redundant encoding of colour rather than a decoration.
    let internal styleFor (theme: Theme) (i: int) : GeomStyle =
        { style theme (Palette.pick theme.Categorical i) with
            Shape =
                if theme.MarkerShapes.Length = 0 then
                    MarkCircle
                else
                    theme.MarkerShapes.[((i % theme.MarkerShapes.Length) + theme.MarkerShapes.Length) % theme.MarkerShapes.Length] }

    /// The style a rule or a span starts with. It is furniture rather than data, so it
    /// takes no palette colour: a rule is drawn in the theme's axis colour at the axis's width,
    /// dashed, and a span is the foreground at a tenth of its strength.
    let internal ruleStyle (theme: Theme) (rule: RuleSpec<'p>) : GeomStyle =
        match rule with
        | SpanH _
        | SpanV _ -> { style theme theme.Foreground with FillOpacity = 0.1 }
        | RuleH _
        | RuleV _
        | RuleThrough _ ->
            { style theme theme.AxisColor with
                Width = theme.AxisWidth
                Dash = [| 4.0<px>; 3.0<px> |]
                Cap = Butt }

    /// The style an annotation starts with: the theme's foreground, in the tick face, its
    /// arrow as wide as the axis. An annotation is read with the axes, not as a series, so it
    /// takes no palette colour.
    let internal annotationStyle (theme: Theme) : GeomStyle =
        { style theme theme.Foreground with
            Width = theme.AxisWidth
            Cap = Butt }

    /// The style a layer drawing `geom` starts with in palette slot `i`: what a constructor gives
    /// it, and what `Chart.withTheme` compares against to tell a default from a choice.
    ///
    /// Tiles and polygons fill opaquely. They tessellate and their colour is read against a
    /// colorbar, so the theme's translucent area fill, meant for a band over a line, would wash
    /// every colour out, and each cell's outline, in the fill's paint, would overlap its
    /// neighbour's and draw a grid.
    let internal styleOf (theme: Theme) (i: int) (geom: GeomOf<'p>) : GeomStyle =
        match geom with
        | GeomRule r -> ruleStyle theme r
        | GeomAnnotation _ -> annotationStyle theme
        | GeomRect _
        | GeomPolygon _ -> { styleFor theme i with FillOpacity = 1.0 }
        // An outline: a shape on a diagram is drawn, and filled only when asked.
        | GeomShape(ShapeDot _) -> { styleFor theme i with FillOpacity = 1.0 }
        | GeomShape _ -> { styleFor theme i with FillOpacity = 0.0 }
        // A mark annotates the drawing, in the theme's ink as an annotation is, not a series' colour.
        | GeomMark _ -> { annotationStyle theme with Cap = Round }
        | _ -> styleFor theme i

    let withColor (c: Color) (s: GeomStyle) = { s with Color = c }
    let withWidth (w: float<px>) (s: GeomStyle) = { s with Width = w }
    let withDash (d: seq<float<px>>) (s: GeomStyle) = { s with Dash = Array.ofSeq d }
    let withOpacity (o: float) (s: GeomStyle) = { s with Opacity = o }
    let withShape (sh: MarkerShape) (s: GeomStyle) = { s with Shape = sh }
    let withMarkerSize (sz: float<px>) (s: GeomStyle) = { s with MarkerSize = sz }
    let withFillOpacity (o: float) (s: GeomStyle) = { s with FillOpacity = o }
    let withFont (f: FontSpec) (s: GeomStyle) = { s with Font = f }
    let withHead (h: ArrowHead option) (s: GeomStyle) = { s with Head = h }

    /// **The head `Chart.arrow` and `Chart.vector` draw**: a filled triangle at the end, as long
    /// as the head a streamline of the same stroke width has (`3 + 2 × width` px), and four
    /// fifths of that across.
    let headFor (width: float<px>) : ArrowHead =
        let length = (3.0 + 2.0 * float width) * 1.0<px>
        { Shape = HeadTriangle
          Length = length
          Width = 0.8 * length
          At = HeadAtEnd }

    // ---- Typed constructors: the last place the measures are alive -----------------------

    /// A baseline's position on the panel, clamped into it.
    ///
    /// An area filled to "the bottom of the panel" is a different chart from one filled to zero,
    /// and only the latter is honest about magnitudes. When zero is outside the domain the
    /// clamp puts the baseline on the nearer edge, which is the conventional compromise; a log
    /// axis, where zero projects to minus infinity or NaN, gets the bottom edge.
    let private clampBaseline (z: float<nd>) : float<nd> =
        let v = float z

        if System.Double.IsNaN v then 0.0<nd>
        elif v < 0.0 then 0.0<nd>
        elif v > 1.0 then 1.0<nd>
        else z

    /// Where zero on this scale falls in panel space, clamped into the panel.
    ///
    /// Not what `area` and `bar` store: they store the data value zero and
    /// `project` clamps it against the panel's final scale, because a baseline computed here is
    /// computed against a domain the panel may yet widen past zero.
    let internal baselineOf (scale: Scale<'u>) : float<nd> =
        clampBaseline (scale.Forward(LanguagePrimitives.FloatWithMeasure<'u> 0.0))

    /// Symmetric error bars on y.
    ///
    /// **The signature is the point.** `err` is `float('uy)[]` — the same measure as the y data
    /// — so an uncertainty in seconds on a displacement axis does not compile. Projection uses
    /// the series' own y scale, so a log axis gets asymmetric-looking bars, correctly.
    let errorY (s: Series<'ux, 'uy>) (err: seq<float<'uy>>) : Geom =
        let err = Array.ofSeq err
        if err.Length <> s.Y.Length then
            invalidArg "err" (sprintf "Marey: series '%s' has %d y values and %d error values." s.Name s.Y.Length err.Length)

        GeomErrorY(
            Array.init s.Y.Length (fun i -> float (s.Y.[i] - err.[i])),
            Array.init s.Y.Length (fun i -> float (s.Y.[i] + err.[i]))
        )

    /// Asymmetric error bars on y, given as absolute low and high values in the y unit.
    let errorYBetween (s: Series<'ux, 'uy>) (low: seq<float<'uy>>) (high: seq<float<'uy>>) : Geom =
        let low = Array.ofSeq low
        let high = Array.ofSeq high
        if low.Length <> s.Y.Length || high.Length <> s.Y.Length then
            invalidArg "low" (sprintf "Marey: series '%s' has %d y values; low/high must match." s.Name s.Y.Length)

        GeomErrorY(Array.map float low, Array.map float high)

    /// Symmetric error bars on x. Same dimensional guarantee, other axis.
    let errorX (s: Series<'ux, 'uy>) (err: seq<float<'ux>>) : Geom =
        let err = Array.ofSeq err
        if err.Length <> s.X.Length then
            invalidArg "err" (sprintf "Marey: series '%s' has %d x values and %d error values." s.Name s.X.Length err.Length)

        GeomErrorX(
            Array.init s.X.Length (fun i -> float (s.X.[i] - err.[i])),
            Array.init s.X.Length (fun i -> float (s.X.[i] + err.[i]))
        )

    let area (_s: Series<'ux, 'uy>) : Geom = GeomArea 0.0

    let bar (widthFraction: float) (_s: Series<'ux, 'uy>) : Geom =
        GeomBar(0.0, max 0.05 (min 1.0 widthFraction))

    // ---- Phase 6's typed constructors ----------------------------------------------------
    //
    // Same rule as the four above: the measures are spent here, where the caller wrote the
    // code, and what reaches the DU is the data value with its measure stripped. Every one of
    // these takes the series it will be drawn against, so the arrays it is handed are checked
    // against that series' units by the compiler. They are projected by the scales the panel
    // ends up with, beside the points -- which is what makes a ribbon on a log axis
    // asymmetric, correctly, and a tile on one the right size.

    let private lengthCheck (s: Series<'ux, 'uy>) (field: string) (n: int) =
        if n <> s.X.Length then
            invalidArg
                field
                (sprintf "Marey: series '%s' has %d points, but '%s' has %d values." s.Name s.X.Length field n)

    /// A filled band between two y series, given as absolute values in the y unit.
    ///
    /// The band alone. `Chart.ribbon` draws the middle line as a second layer, which is the
    /// composition rather than a decision this geom makes.
    let ribbon (s: Series<'ux, 'uy>) (low: seq<float<'uy>>) (high: seq<float<'uy>>) : Geom =
        let low = Array.ofSeq low
        let high = Array.ofSeq high
        lengthCheck s "low" low.Length
        lengthCheck s "high" high.Length
        GeomRibbon(Array.map float low, Array.map float high)

    /// A band of `y +/- err`. The signature `errorY` has, and the same guarantee: an
    /// uncertainty in seconds around a displacement does not compile.
    let ribbonAround (s: Series<'ux, 'uy>) (err: seq<float<'uy>>) : Geom =
        let err = Array.ofSeq err
        lengthCheck s "err" err.Length

        GeomRibbon(
            Array.init s.Y.Length (fun i -> float (s.Y.[i] - err.[i])),
            Array.init s.Y.Length (fun i -> float (s.Y.[i] + err.[i]))
        )

    /// Rectangles from opposite corners, in the series' own units. Both measures are checked,
    /// so a rectangle cannot be given its width in the y unit.
    let rect (s: Series<'ux, 'uy>) (x0: seq<float<'ux>>) (y0: seq<float<'uy>>) (x1: seq<float<'ux>>) (y1: seq<float<'uy>>) : Geom =
        let x0 = Array.ofSeq x0
        let y0 = Array.ofSeq y0
        let x1 = Array.ofSeq x1
        let y1 = Array.ofSeq y1
        lengthCheck s "x0" x0.Length
        lengthCheck s "y0" y0.Length
        lengthCheck s "x1" x1.Length
        lengthCheck s "y1" y1.Length

        GeomRect(
            Array.map float x0,
            Array.map float y0,
            Array.map float x1,
            Array.map float y1
        )

    /// Tiles of one size in the data's own units, centred on the series' points -- the heatmap
    /// geom, and the one a 2-D bin will hand its cells to.
    ///
    /// **Each corner is projected separately** rather than a half-width being converted once,
    /// and that is the whole content of the function. On a log axis a constant width in data
    /// units is not a constant width on the panel; converting once would draw every tile the
    /// size of the one at the centre of the domain, and the tiles at the ends would overlap or
    /// leave gaps that look like missing data.
    let tile (w: float<'ux>) (h: float<'uy>) (s: Series<'ux, 'uy>) : Geom =
        let hw = w * 0.5
        let hh = h * 0.5

        GeomRect(
            s.X |> Array.map (fun x -> float (x - hw)),
            s.Y |> Array.map (fun y -> float (y - hh)),
            s.X |> Array.map (fun x -> float (x + hw)),
            s.Y |> Array.map (fun y -> float (y + hh))
        )

    /// An RGBA image filling a box given in the series' own units.
    ///
    /// Both measures are checked, so the box cannot be given its width in the y unit — the same
    /// guarantee `rect` makes, for the same reason and by the same route.
    ///
    /// The box is projected corner by corner rather than as an origin plus a size, which is the
    /// correction for rectangles applied before it can become a bug: on a log axis a size in data
    /// units is not a size on the panel, so an image placed by one corner and a width would be the
    /// right size only in the middle of the domain.
    let image (_s: Series<'ux, 'uy>) (img: Image) (x0: float<'ux>) (y0: float<'uy>) (x1: float<'ux>) (y1: float<'uy>) (smooth: bool) : Geom =
        GeomImage(
            img,
            { X0 = float x0
              Y0 = float y0
              X1 = float x1
              Y1 = float y1 },
            smooth
        )

    /// A line from each of the series' points to a second point, in the series' own units.
    let segment (s: Series<'ux, 'uy>) (x2: seq<float<'ux>>) (y2: seq<float<'uy>>) : Geom =
        let x2 = Array.ofSeq x2
        let y2 = Array.ofSeq y2
        lengthCheck s "x2" x2.Length
        lengthCheck s "y2" y2.Length
        GeomSegment(Array.map float x2, Array.map float y2)

    /// Labels at the series' points, set just above them.
    ///
    /// **The one geom constructor that takes no series**, because a string is not a quantity and
    /// there is no measure to spend. Worth being explicit that this is not a hole in the
    /// pattern: everything else here exists to turn a measured value into `nd` with a scale, and
    /// a label has no value to turn.
    let text (labels: seq<string>) : GeomOf<'p> =
        GeomText(Array.ofSeq labels, AnchorMiddle, BaselineAlphabetic, { X = 0.0<px>; Y = 7.0<px> })

    /// Labels with their placement stated. The offset is a **device** length, so a label sits
    /// the same distance off its mark on a tall panel and a wide one.
    let textAt (anchor: TextAnchor) (baseline: TextBaseline) (offset: Vec2<px>) (labels: seq<string>) : GeomOf<'p> =
        GeomText(Array.ofSeq labels, anchor, baseline, offset)

    /// Formulas at the series' points, from TeX sources (`"$\\frac{a}{b}$"`), set beside the
    /// point by `anchor` and `baseline` and moved by a device-space `offset`.
    let formulaAt (anchor: TextAnchor) (baseline: TextBaseline) (offset: Vec2<px>) (sources: seq<string>) : GeomOf<'p> =
        GeomFormula(Array.ofSeq sources, anchor, baseline, offset)

    /// Box plots, one per point of the series, from summaries in the **y** unit.
    ///
    /// `Stat.Summary<'uy>` is what carries the guarantee: a summary is entirely in the unit of
    /// the sample it was taken from, so a box plot of metres cannot be drawn against a joule
    /// axis, and the whiskers and the outliers are projected by the same scale as the box.
    let boxplot (widthFraction: float) (s: Series<'ux, 'uy>) (summaries: seq<Stat.Summary<'uy>>) : Geom =
        let summaries = Array.ofSeq summaries
        lengthCheck s "summaries" summaries.Length

        GeomBox(
            summaries
            |> Array.map (fun q ->
                { Lower = float q.LowerWhisker
                  Q1 = float q.Q1
                  Median = float q.Median
                  Q3 = float q.Q3
                  Upper = float q.UpperWhisker
                  Outliers = q.Outliers |> Array.map float }),
            max 0.05 (min 1.0 widthFraction)
        )

    /// Violins, one per point of the series, from kernel density estimates over the y unit.
    ///
    /// **One normaliser for the whole layer.** The widest point of any profile becomes a full
    /// band and every other width is measured against it, so a sparse group draws a thin violin
    /// and a populous one a fat violin. Normalising each violin to its own peak -- which is what
    /// falls out of doing it inside the map -- makes every group exactly the same width and
    /// throws away the only thing a row of violins is read for.
    ///
    /// The densities' `X` is the *sample* axis and therefore the panel's **y**: a violin is a
    /// density turned on its side, which is why `d.X` goes through `s.YScale`.
    let violin (widthFraction: float) (s: Series<'ux, 'uy>) (densities: seq<Stat.Density<'uy>>) : Geom =
        let densities = Array.ofSeq densities
        lengthCheck s "densities" densities.Length

        let peak =
            densities
            |> Array.fold
                (fun acc d ->
                    d.Y
                    |> Array.fold (fun a v -> if finiteNum (float v) then max a (float v) else a) acc)
                0.0

        let inv = if peak > 0.0 then 1.0 / peak else 0.0

        GeomViolin(
            densities
            |> Array.map (fun d ->
                { At = d.X |> Array.map float
                  Width = d.Y |> Array.map (fun v -> float v * inv) }),
            max 0.05 (min 1.0 widthFraction)
        )

    // ---- Projection, through the panel's final scales ------------------------------------

    /// Put a geom on a panel: every payload through the panel's **final** scales, the ones the
    /// layer's points are projected through, at the same moment.
    ///
    /// `fx` and `fy` are the layer's erased `Project`s after `Figure.unify`. A baseline is
    /// clamped into the panel here rather than at construction, because only now is it known
    /// whether the domain reaches zero.
    let internal project (fx: float -> float<nd>) (fy: float -> float<nd>) (geom: Geom) : GeomOf<nd> =
        match geom with
        | GeomLine -> GeomLine
        | GeomPoint -> GeomPoint
        | GeomArea baseline -> GeomArea(clampBaseline (fy baseline))
        | GeomStem baseline -> GeomStem(clampBaseline (fy baseline))
        | GeomTri(t, mark) ->
            GeomTri(
                { Xs = Array.map fx t.Xs
                  Ys = Array.map fy t.Ys
                  Triangles = t.Triangles
                  Values = t.Values },
                mark
            )
        | GeomBar(baseline, w) -> GeomBar(clampBaseline (fy baseline), w)
        // The width is carried in x's numbers and turned into the panel's by x's own projection,
        // which is linear on the axes a bar stands on.
        | GeomBarOn(baselines, w) -> GeomBarOn(baselines |> Array.map (fun b -> clampBaseline (fy b)), float (fx w - fx 0.0))
        | GeomErrorY(low, high) -> GeomErrorY(Array.map fy low, Array.map fy high)
        | GeomErrorX(low, high) -> GeomErrorX(Array.map fx low, Array.map fx high)
        | GeomStep align -> GeomStep align
        | GeomRibbon(low, high) -> GeomRibbon(Array.map fy low, Array.map fy high)
        | GeomRect(x0, y0, x1, y1) -> GeomRect(Array.map fx x0, Array.map fy y0, Array.map fx x1, Array.map fy y1)
        | GeomPolygon(xs, ys) -> GeomPolygon(Array.map (Array.map fx) xs, Array.map (Array.map fy) ys)
        | GeomSegment(x1, y1) -> GeomSegment(Array.map fx x1, Array.map fy y1)
        | GeomText(labels, anchor, baseline, offset) -> GeomText(labels, anchor, baseline, offset)
        | GeomFormula(sources, anchor, baseline, offset) -> GeomFormula(sources, anchor, baseline, offset)
        | GeomShape shape ->
            // A length along an axis is the distance between two projected positions: exact on a
            // linear axis, and signed, so a reversed axis mirrors the shape as it does the points.
            let lenX (c: float) (r: float) = fx (c + r) - fx c
            let lenY (c: float) (r: float) = fy (c + r) - fy c
            let point (p: Vec2<nd>) : Vec2<nd> = { X = fx (float p.X); Y = fy (float p.Y) }

            GeomShape(
                match shape with
                | ShapeEllipse(cx, cy, rx, ry) -> ShapeEllipse(fx cx, fy cy, lenX cx rx, lenY cy ry)
                | ShapeArc(cx, cy, rx, ry, a, sweep) -> ShapeArc(fx cx, fy cy, lenX cx rx, lenY cy ry, a, sweep)
                | ShapePolygon(xs, ys) -> ShapePolygon(Array.map fx xs, Array.map fy ys)
                | ShapeDot(x, y, r) -> ShapeDot(fx x, fy y, r)
                | ShapePath segs ->
                    ShapePath(
                        segs
                        |> Array.map (function
                            | MoveTo p -> MoveTo(point p)
                            | LineTo p -> LineTo(point p)
                            | CubicTo(a, b, c) -> CubicTo(point a, point b, point c)
                            | ClosePath -> ClosePath)
                    )
            )
        | GeomMark mark ->
            // Positions only: a mark's sizes across are px, and its text is text.
            GeomMark(
                match mark with
                | MarkBrace(x0, y0, x1, y1, d, l) -> MarkBrace(fx x0, fy y0, fx x1, fy y1, d, l)
                | MarkAngle(cx, cy, x0, y0, x1, y1, r, l) -> MarkAngle(fx cx, fy cy, fx x0, fy y0, fx x1, fy y1, r, l)
                | MarkDimension(x0, y0, x1, y1, o, l) -> MarkDimension(fx x0, fy y0, fx x1, fy y1, o, l)
                | MarkNumberLine(x0, y0, x1, y1, t, l) -> MarkNumberLine(fx x0, fy y0, fx x1, fy y1, t, l)
                | MarkSpring(x0, y0, x1, y1, n, w) -> MarkSpring(fx x0, fy y0, fx x1, fy y1, n, w)
                | MarkGround(x0, y0, x1, y1, d) -> MarkGround(fx x0, fy y0, fx x1, fy y1, d)
            )
        | GeomBox(spans, w) ->
            GeomBox(
                spans
                |> Array.map (fun b ->
                    { Lower = fy b.Lower
                      Q1 = fy b.Q1
                      Median = fy b.Median
                      Q3 = fy b.Q3
                      Upper = fy b.Upper
                      Outliers = Array.map fy b.Outliers }),
                w
            )
        | GeomViolin(profiles, w) ->
            GeomViolin(profiles |> Array.map (fun v -> { At = Array.map fy v.At; Width = v.Width }), w)
        | GeomImage(img, r, smooth) ->
            GeomImage(
                img,
                { X0 = fx r.X0
                  Y0 = fy r.Y0
                  X1 = fx r.X1
                  Y1 = fy r.Y1 },
                smooth
            )
        | GeomField(f, mark) ->
            // A vector's components become its direction on the panel: each times its scale's
            // derivative at the node, by a central difference a thousandth of the node spacing
            // wide. Linear axes make that a constant; a log axis makes it 1/x, which is what keeps
            // an arrow tangent to the streamline through its node.
            let slope (forward: float -> float<nd>) (nodes: float[]) =
                nodes
                |> Array.mapi (fun i c ->
                    let near =
                        [| if i > 0 then yield c - nodes.[i - 1]
                           if i < nodes.Length - 1 then yield nodes.[i + 1] - c |]
                        |> Array.min

                    let hh = 1e-3 * near
                    float (forward (c + hh) - forward (c - hh)) / (2.0 * hh))

            let nx = f.Xs.Length

            let u, w =
                if f.U.Length = 0 then
                    [||], [||]
                else
                    let sx = slope fx f.Xs
                    let sy = slope fy f.Ys
                    Array.init f.U.Length (fun k -> f.U.[k] * sx.[k % nx]), Array.init f.W.Length (fun k -> f.W.[k] * sy.[k / nx])

            GeomField(
                { Xs = Array.map fx f.Xs
                  Ys = Array.map fy f.Ys
                  Values = f.Values
                  U = u
                  W = w },
                mark
            )
        | GeomAnnotation(text, placement, arrow) ->
            let placement =
                match placement with
                | TextAt(x, y) -> TextAt(fx x, fy y)
                | TextOffset o -> TextOffset o
                | TextInPanel(x, y) -> TextInPanel(x, y)

            GeomAnnotation(text, placement, arrow)
        | GeomRule r ->
            GeomRule(
                match r with
                | RuleH y -> RuleH(fy y)
                | RuleV x -> RuleV(fx x)
                | RuleThrough(x0, y0, x1, y1) -> RuleThrough(fx x0, fy y0, fx x1, fy y1)
                | SpanH(lo, hi) -> SpanH(fy lo, fy hi)
                | SpanV(lo, hi) -> SpanV(fx lo, fx hi)
            )

    /// A geom put on the panel its **own** series' scales describe — what a figure would give it
    /// if nothing else shared the panel. For drawing a geom outside a figure; inside one,
    /// `Figure.fs` projects through the panel's final scales instead, which is the point of
    /// projecting late.
    let internal onSeries (s: Series<'ux, 'uy>) (geom: Geom) : GeomOf<nd> =
        project
            (fun v -> s.XScale.Forward(LanguagePrimitives.FloatWithMeasure<'ux> v))
            (fun v -> s.YScale.Forward(LanguagePrimitives.FloatWithMeasure<'uy> v))
            geom

    // ---- Compilation ---------------------------------------------------------------------

    /// Draw a field layer, given the colour each value takes. `Figure.fs` passes the
    /// layer's colour channel through its own quantiser, so the heatmap, its contours and its
    /// colorbar take every colour from the same call. Without a channel, every
    /// value is the layer's colour. `colourOf` gives colours before the layer's opacity, which
    /// is applied here.
    ///
    /// `plotSize`, `measurer` and `background` are for the arrows: the quiver's length
    /// scale is chosen in pixels against the grid's pitch, and its key is measured and set on a
    /// box of the panel's colour.
    let internal compileField
        (coord: Coord)
        (plotSize: Extent<px>)
        (measurer: ITextMeasurer)
        (background: Color)
        (st: GeomStyle)
        (colourOf: float -> Color option)
        (field: FieldPayload<nd>)
        (mark: FieldMark)
        : Node =
        let mapPt (v: Vec2<nd>) = if Coord.isIdentity coord then v else coord.ToPanel v

        // Every mark paints with `colourOf`, not with `stroke`, so the opacity goes in here.
        let colourOf (v: float) = colourOf v |> Option.map (fun c -> Color.withAlpha (c.A * st.Opacity) c)

        let stroke =
            { Paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)
              Width = st.Width
              Dash = st.Dash
              DashOffset = 0.0<px>
              Cap = st.Cap
              Join = st.Join
              MiterLimit = 4.0 }

        match mark with
        | FieldQuiver key -> FieldMarks.arrows mapPt measurer plotSize background stroke st.Font colourOf false key field
        | FieldDirections -> FieldMarks.arrows mapPt measurer plotSize background stroke st.Font colourOf true None field
        | FieldStreamlines separation -> FieldMarks.streamlines mapPt plotSize stroke colourOf separation field
        | FieldLic options -> FieldMarks.lic measurer plotSize colourOf options field
        | FieldHeatmap smooth -> FieldMarks.heatmap colourOf smooth field
        | FieldContours levels ->
            FieldMarks.contours
                mapPt
                { Paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)
                  Width = st.Width
                  Dash = st.Dash
                  DashOffset = 0.0<px>
                  Cap = st.Cap
                  Join = st.Join
                  MiterLimit = 4.0 }
                colourOf
                levels
                field
        | FieldBands levels -> FieldMarks.bands mapPt st.FillOpacity colourOf levels field
        | FieldContoursLabelled(levels, labels) ->
            FieldMarks.contoursLabelled mapPt measurer plotSize stroke st.Font colourOf levels labels field

    /// Draw a triangulation's layer, given the colour each value takes, as `compileField` draws
    /// a grid's. Contours, bands and the heatmap; any other field mark draws nothing.
    let internal compileTri
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (colourOf: float -> Color option)
        (tri: TriPayload<nd>)
        (mark: FieldMark)
        : Node =
        let mapPt (v: Vec2<nd>) = if Coord.isIdentity coord then v else coord.ToPanel v
        let colourOf (v: float) = colourOf v |> Option.map (fun c -> Color.withAlpha (c.A * st.Opacity) c)

        match mark with
        | FieldContours levels ->
            FieldMarks.triContours
                mapPt
                { Paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)
                  Width = st.Width
                  Dash = st.Dash
                  DashOffset = 0.0<px>
                  Cap = st.Cap
                  Join = st.Join
                  MiterLimit = 4.0 }
                levels
                tri
        | FieldBands levels -> FieldMarks.triBands mapPt colourOf levels tri
        | FieldHeatmap smooth -> FieldMarks.triHeatmap mapPt plotSize colourOf smooth tri
        | _ -> Scene.empty

    let private strokeOf (st: GeomStyle) =
        { Paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)
          Width = st.Width
          Dash = st.Dash
          DashOffset = 0.0<px>
          Cap = st.Cap
          Join = st.Join
          MiterLimit = 4.0 }

    let private fillOf (st: GeomStyle) =
        Solid(Color.withAlpha (st.Color.A * st.FillOpacity) st.Color)

    /// **A filled mark's outline and fill under its style's edge and hollowness**: `plain`, the
    /// outline the mark draws with neither, and the fill `fill`. An edge replaces the outline
    /// with one in `Edge`; hollow drops the fill and, without an edge, outlines in `Color`. Neither
    /// set returns `plain` and `fill` as they are, so a figure that sets neither draws as before.
    let private paintsOf (st: GeomStyle) (plain: Stroke option) (fill: Paint) : Stroke option * Paint option =
        let outlineIn (c: Color) =
            { strokeOf st with
                Paint = Solid(Color.withAlpha (c.A * st.Opacity) c)
                Width = defaultArg st.EdgeWidth st.Width
                Dash = [||] }

        let stroke =
            match st.Edge with
            | Some c -> Some(outlineIn c)
            | None when st.Hollow -> Some(outlineIn st.Color)
            | None -> plain

        stroke, (if st.Hollow then None else Some fill)

    /// **A filled mark, drawn**: its fill, then its hatch clipped to its outline, then its
    /// outline over both. Without a hatch it is the one `Path` it always was.
    let private filledMark (plotSize: Extent<px>) (st: GeomStyle) (plain: Stroke option) (fillPaint: Paint) (segs: PathSeg[]) : Node =
        let outline, fill = paintsOf st plain fillPaint

        match st.Hatch with
        | None -> Path(segs, outline, fill, NonZero)
        | Some h ->
            // Panel nd to device px, y down, with the plot's top-left corner as every hatch's
            // origin, so the lines of two marks that share an edge continue across it.
            let w, hgt = float plotSize.Width, float plotSize.Height
            let toPx (p: Vec2<nd>) : Vec2<px> = { X = float p.X * w * 1.0<px>; Y = (1.0 - float p.Y) * hgt * 1.0<px> }
            let toNd (p: Vec2<px>) : Vec2<nd> = { X = float p.X / w * 1.0<nd>; Y = (1.0 - float p.Y / hgt) * 1.0<nd> }

            let corners =
                segs
                |> Array.collect (function
                    | MoveTo p
                    | LineTo p -> [| toPx p |]
                    | CubicTo(a, b, c) -> [| toPx a; toPx b; toPx c |]
                    | ClosePath -> [||])

            if corners.Length = 0 || w <= 0.0 || hgt <= 0.0 then
                Path(segs, outline, fill, NonZero)
            else
                let box: Rect<px> =
                    { X0 = corners |> Array.map (fun p -> p.X) |> Array.min
                      Y0 = corners |> Array.map (fun p -> p.Y) |> Array.min
                      X1 = corners |> Array.map (fun p -> p.X) |> Array.max
                      Y1 = corners |> Array.map (fun p -> p.Y) |> Array.max }

                let colour = Hatching.colourOf h st.Color st.Edge st.Hollow

                Group
                    [| if fill.IsSome then Path(segs, None, fill, NonZero)
                       Clip(segs, Hatching.lines h colour { X = 0.0<px>; Y = 0.0<px> } box toNd)
                       if outline.IsSome then Path(segs, outline, None, NonZero) |]

    /// Contiguous runs of finite points. A NaN is a gap in the data and must break the line
    /// rather than being drawn through — one of the small correctness details that separates a
    /// plotting library from a polyline renderer.
    let private runsWhere (n: int) (ok: int -> bool) =
        [| let mutable start = -1

           for i in 0 .. n - 1 do
               if ok i then
                   if start < 0 then start <- i
               else if start >= 0 then
                   yield struct (start, i - 1)
                   start <- -1

           if start >= 0 then
               yield struct (start, n - 1) |]

    let private runsOf (pts: Vec2<nd>[]) =
        runsWhere pts.Length (fun i -> finite pts.[i])
        |> Array.map (fun (struct (a, b)) -> pts.[a..b])

    let private samplesFor (coord: Coord) = if Coord.isIdentity coord then 1 else 16

    let private warp (coord: Coord) (pts: Vec2<nd>[]) =
        if Coord.isIdentity coord then
            pts
        else
            Coord.warpPolyline coord (samplesFor coord) pts

    /// Median spacing between consecutive x positions. Bar width comes from the data's own
    /// rhythm rather than from a magic constant.
    let private medianSpacing (pts: Vec2<nd>[]) =
        if pts.Length < 2 then
            0.5
        else
            let gaps =
                Array.init (pts.Length - 1) (fun i -> abs (float pts.[i + 1].X - float pts.[i].X))
                |> Array.filter (fun g -> g > 0.0)

            if gaps.Length = 0 then
                0.5
            else
                let sorted = Array.sort gaps
                sorted.[sorted.Length / 2]

    /// Lay a rule across the panel, or `None` when it falls outside it, which the caller
    /// counts. The rule has been put on the panel by `project`, so the panel is the unit
    /// square here. Under a coord that is not the identity the path is sampled before it is
    /// warped, so a horizontal rule under `Coord.polar` is a circle rather than a chord.
    let internal compileRule (coord: Coord) (st: GeomStyle) (rule: RuleSpec<nd>) : Node option =
        let edge = 1e-9
        let inside (v: float) = v >= -edge && v <= 1.0 + edge
        let pt (x: float) (y: float) : Vec2<nd> = at (nd x) (nd y)

        let segs (closed: bool) (pts: Vec2<nd>[]) =
            let pts = if closed then Array.append pts [| pts.[0] |] else pts
            let w = if Coord.isIdentity coord then pts else Coord.warpPolyline coord 64 pts

            [| yield MoveTo w.[0]
               for i in 1 .. w.Length - 1 do
                   yield LineTo w.[i]
               if closed then
                   yield ClosePath |]

        let line (pts: Vec2<nd>[]) =
            Some(Path(segs false pts, Some(strokeOf st), None, NonZero))

        // A band clamped to the panel, or nothing when no part of it is inside.
        let band (a: float) (b: float) (corners: float -> float -> Vec2<nd>[]) =
            if not (finiteNum a && finiteNum b) then
                None
            else
                let lo = max 0.0 (min a b)
                let hi = min 1.0 (max a b)

                if lo > hi then
                    None
                else
                    Some(Path(segs true (corners lo hi), None, Some(fillOf st), NonZero))

        match rule with
        | RuleH y when inside (float y) -> line [| pt 0.0 (float y); pt 1.0 (float y) |]
        | RuleV x when inside (float x) -> line [| pt (float x) 0.0; pt (float x) 1.0 |]
        | RuleH _
        | RuleV _ -> None
        | SpanH(a, b) -> band (float a) (float b) (fun lo hi -> [| pt 0.0 lo; pt 1.0 lo; pt 1.0 hi; pt 0.0 hi |])
        | SpanV(a, b) -> band (float a) (float b) (fun lo hi -> [| pt lo 0.0; pt hi 0.0; pt hi 1.0; pt lo 1.0 |])
        | RuleThrough(x0, y0, x1, y1) ->
            let x0, y0 = float x0, float y0
            let dx, dy = float x1 - x0, float y1 - y0

            if not (finiteNum x0 && finiteNum y0 && finiteNum dx && finiteNum dy) || (dx = 0.0 && dy = 0.0) then
                None
            else
                // Liang–Barsky on the infinite line: the parameter range inside 0 ≤ x, y ≤ 1.
                let range (p: float) (d: float) =
                    if d = 0.0 then
                        if inside p then -infinity, infinity else infinity, -infinity
                    else
                        let a, b = (0.0 - p) / d, (1.0 - p) / d
                        min a b, max a b

                let ax, bx = range x0 dx
                let ay, by = range y0 dy
                let t0, t1 = max ax ay, min bx by

                if t1 - t0 < edge then
                    None
                else
                    line [| pt (x0 + t0 * dx) (y0 + t0 * dy); pt (x0 + t1 * dx) (y0 + t1 * dy) |]

    /// The corners of a head in px, tip first: a triangle's three, or a chevron's two arms
    /// around the tip.
    let private headCorners (h: ArrowHead) (tx: float, ty: float) (dx: float, dy: float) =
        let l, w = float h.Length, float h.Width
        let bx, by = tx - dx * l, ty - dy * l
        let nx, ny = -dy * w / 2.0, dx * w / 2.0
        (tx, ty), (bx + nx, by + ny), (bx - nx, by - ny)

    /// One annotation: its text, and an arrow from the text to the point it marks,
    /// or `None` when that point is outside the panel (counted by the caller). Text placed
    /// in the panel (`TextInPanel`) marks no point and is always drawn.
    ///
    /// The text is anchored on the side facing the point: offset up and to the right, it starts
    /// at its place and sits on it, so the place is the corner of its box nearest the point and
    /// the arrow can leave from there without measuring the text. The arrow stops 3 px short of
    /// the point, and its head is the streamlines' (`FieldMarks.arrowhead`).
    let internal compileAnnotation
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (text: string)
        (placement: TextPlacement<nd>)
        (arrow: ArrowStyle)
        (anchor: Vec2<nd>)
        : Node option =
        let w, h = float plotSize.Width, float plotSize.Height
        let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)

        let label (at: Vec2<nd>) (anchor: TextAnchor) (baseline: TextBaseline) =
            Text
                { Text = text
                  Tex = None
                  At = at
                  Font = st.Font
                  Paint = paint
                  Anchor = anchor
                  Baseline = baseline
                  Rotation = 0.0<rad> }

        let side (v: float) (low: 'a) (middle: 'a) (high: 'a) =
            if v < 1.0 / 3.0 then low elif v > 2.0 / 3.0 then high else middle

        let inside (p: Vec2<nd>) =
            let x, y = float p.X, float p.Y
            x >= -1e-9 && x <= 1.0 + 1e-9 && y >= -1e-9 && y <= 1.0 + 1e-9

        match placement with
        | TextInPanel(x, y) ->
            Some(label (at (nd x) (nd y)) (side x AnchorStart AnchorMiddle AnchorEnd) (side y BaselineAlphabetic BaselineMiddle BaselineHanging))
        | _ when not (finite anchor) || not (inside anchor) || w <= 0.0 || h <= 0.0 -> None
        | _ ->
            let mapPt (v: Vec2<nd>) = if Coord.isIdentity coord then v else coord.ToPanel v
            let toPx (v: Vec2<nd>) = float v.X * w, float v.Y * h
            let toNd (x: float, y: float) = at (nd (x / w)) (nd (y / h))
            let ax, ay = toPx (mapPt anchor)

            let tx, ty =
                match placement with
                | TextOffset o -> ax + float o.X, ay + float o.Y
                | TextAt(x, y) -> toPx (mapPt (at x y))
                | TextInPanel _ -> ax, ay

            let dx, dy = tx - ax, ty - ay
            let d = sqrt (dx * dx + dy * dy)

            let anchorH =
                if d = 0.0 then AnchorMiddle
                elif dx > 0.25 * d then AnchorStart
                elif dx < -0.25 * d then AnchorEnd
                else AnchorMiddle

            let baselineV =
                if d = 0.0 then BaselineMiddle
                elif dy > 0.25 * d then BaselineAlphabetic
                elif dy < -0.25 * d then BaselineHanging
                else BaselineMiddle

            let text = label (toNd (tx, ty)) anchorH baselineV

            let head =
                match st.Head with
                | Some h -> float h.Length
                | None -> FieldMarks.arrowheadLength st.Width

            match arrow with
            | ArrowNone -> Some text
            | _ when d < 2.0 + 3.0 + 1.5 * head -> Some text
            | _ ->
                let ux, uy = -dx / d, -dy / d
                let sx, sy = tx + 2.0 * ux, ty + 2.0 * uy
                let ex, ey = ax - 3.0 * ux, ay - 3.0 * uy

                // The shaft, and the direction it arrives in.
                let shaft, (hx, hy) =
                    match arrow with
                    | ArrowArc bend ->
                        let cx = (sx + ex) / 2.0 - bend * (ey - sy)
                        let cy = (sy + ey) / 2.0 + bend * (ex - sx)
                        let c1 = toNd (sx + 2.0 / 3.0 * (cx - sx), sy + 2.0 / 3.0 * (cy - sy))
                        let c2 = toNd (ex + 2.0 / 3.0 * (cx - ex), ey + 2.0 / 3.0 * (cy - ey))
                        let n = sqrt ((ex - cx) ** 2.0 + (ey - cy) ** 2.0)
                        [| MoveTo(toNd (sx, sy)); CubicTo(c1, c2, toNd (ex, ey)) |], ((ex - cx) / n, (ey - cy) / n)
                    | _ ->
                        // Stopped at the middle of the head, so a butt end cannot show past its tip.
                        [| MoveTo(toNd (sx, sy)); LineTo(toNd (ex - ux * head / 2.0, ey - uy * head / 2.0)) |], (ux, uy)

                // A stated head is drawn at its own width; without one, the head annotations have
                // always had, the streamlines' shape.
                let (x0, y0), (x1, y1), (x2, y2) =
                    match st.Head with
                    | Some h -> headCorners h (ex, ey) (hx, hy)
                    | None ->
                        let corners = FieldMarks.arrowhead head (ex, ey) (hx, hy)
                        let struct (x0, y0) = corners.[0]
                        let struct (x1, y1) = corners.[1]
                        let struct (x2, y2) = corners.[2]
                        (x0, y0), (x1, y1), (x2, y2)

                Some(
                    Group
                        [| Path(shaft, Some { strokeOf st with Dash = [||] }, None, NonZero)
                           Path([| MoveTo(toNd (x0, y0)); LineTo(toNd (x1, y1)); LineTo(toNd (x2, y2)); ClosePath |], None, Some paint, NonZero)
                           text |]
                )

    // ---- Shapes and arrowheads ----------------------------------------------------------

    /// 4/3 · tan(θ/4) for a quarter turn: the control distance that puts a cubic on a unit
    /// circle's quarter to 2.7e-4 of its radius, the standard four-cubic circle.
    let private arcK (theta: float) = 4.0 / 3.0 * tan (theta / 4.0)

    /// An elliptical arc as cubics, a quarter turn or less each, starting with a `MoveTo` when
    /// `first`. Signed radii mirror it, as a reversed axis does.
    let private arcSegs (cx: float, cy: float) (rx: float, ry: float) (start: float) (sweep: float) (first: bool) : PathSeg[] =
        let pieces = max 1 (int (ceil (abs sweep / (System.Math.PI / 2.0) - 1e-12)))
        let step = sweep / float pieces
        let k = arcK step
        let pt (a: float) (dx: float) (dy: float) : Vec2<nd> = { X = nd (cx + rx * (cos a + dx)); Y = nd (cy + ry * (sin a + dy)) }

        [| if first then
               yield MoveTo(pt start 0.0 0.0)

           for i in 0 .. pieces - 1 do
               let a = start + step * float i
               let b = a + step
               yield CubicTo(pt a (-k * sin a) (k * cos a), pt b (k * sin b) (-k * cos b), pt b 0.0 0.0) |]

    /// A projected shape's outline, in panel nd, and whether it is closed (and so filled).
    let private shapeSegs (plotSize: Extent<px>) (shape: ShapeOf<nd>) : PathSeg[] * bool =
        match shape with
        | ShapeDot(x, y, r) ->
            let w, h = float plotSize.Width, float plotSize.Height

            if w <= 0.0 || h <= 0.0 then
                [||], false
            else
                Array.append (arcSegs (float x, float y) (float r / w, float r / h) 0.0 (2.0 * System.Math.PI) true) [| ClosePath |], true
        | ShapeEllipse(cx, cy, rx, ry) ->
            Array.append (arcSegs (float cx, float cy) (float rx, float ry) 0.0 (2.0 * System.Math.PI) true) [| ClosePath |], true
        | ShapeArc(cx, cy, rx, ry, a, sweep) -> arcSegs (float cx, float cy) (float rx, float ry) (float a) (float sweep) true, false
        | ShapePolygon(xs, ys) ->
            let n = min xs.Length ys.Length

            if n < 2 then
                [||], false
            else
                [| yield MoveTo(at xs.[0] ys.[0])
                   for i in 1 .. n - 1 do
                       yield LineTo(at xs.[i] ys.[i])
                   yield ClosePath |],
                true
        | ShapePath segs -> segs, (segs |> Array.exists (fun s -> s = ClosePath))

    /// A shape's outline in its own coordinates (the data's, on a `Geom`), for `morphTo`: what
    /// `shapeSegs` draws, before projection. A dot has none, its radius being on the page.
    let internal outlineOf (shape: ShapeOf<1>) : PathSeg[] option =
        let v (x: float) (y: float) : Vec2<nd> = { X = nd x; Y = nd y }

        match shape with
        | ShapeEllipse(cx, cy, rx, ry) ->
            Some(Array.append (arcSegs (float cx, float cy) (float rx, float ry) 0.0 (2.0 * System.Math.PI) true) [| ClosePath |])
        | ShapeArc(cx, cy, rx, ry, a, sweep) -> Some(arcSegs (float cx, float cy) (float rx, float ry) (float a) (float sweep) true)
        | ShapePolygon(xs, ys) when min xs.Length ys.Length >= 2 ->
            let n = min xs.Length ys.Length

            Some
                [| yield MoveTo(v (float xs.[0]) (float ys.[0]))
                   for i in 1 .. n - 1 do
                       yield LineTo(v (float xs.[i]) (float ys.[i]))
                   yield ClosePath |]
        | ShapePath segs when segs.Length > 0 -> Some segs
        | _ -> None

    /// **A polyline with heads**: the shaft, cut back under each head so neither a butt end nor a
    /// wide stroke shows past the tip, and each head's outline, in panel nd. The tip is the
    /// run's own end point, exactly; directions are read on the page (px), where the head is
    /// sized. A run shorter than its head keeps its shaft whole.
    let private headed (plotSize: Extent<px>) (h: ArrowHead) (run: Vec2<nd>[]) : Vec2<nd>[] * PathSeg[] =
        let w, hgt = float plotSize.Width, float plotSize.Height

        if run.Length < 2 || w <= 0.0 || hgt <= 0.0 then
            run, [||]
        else
            let toPx (p: Vec2<nd>) = float p.X * w, float p.Y * hgt
            let toNd (x: float, y: float) : Vec2<nd> = { X = nd (x / w); Y = nd (y / hgt) }

            // The direction a run arrives at index `tip` from, skipping points on top of it.
            let arriving (tip: int) (towards: int) =
                let tx, ty = toPx run.[tip]
                let mutable j = tip - towards
                let mutable found = None

                while found.IsNone && j >= 0 && j < run.Length do
                    let x, y = toPx run.[j]
                    let d = sqrt ((tx - x) ** 2.0 + (ty - y) ** 2.0)
                    if d > 1e-9 then found <- Some((tx - x) / d, (ty - y) / d, d)
                    j <- j - towards

                found

            let shaft = Array.copy run
            let heads = ResizeArray<PathSeg>()

            let headAt (tip: int) (towards: int) =
                match arriving tip towards with
                | None -> ()
                | Some(dx, dy, d) ->
                    let (tx, ty), c1, c2 = headCorners h (toPx run.[tip]) (dx, dy)

                    match h.Shape with
                    | HeadOpen ->
                        heads.Add(MoveTo(toNd c1))
                        heads.Add(LineTo(toNd (tx, ty)))
                        heads.Add(LineTo(toNd c2))
                    | _ ->
                        heads.Add(MoveTo(toNd (tx, ty)))
                        heads.Add(LineTo(toNd c1))
                        heads.Add(LineTo(toNd c2))
                        heads.Add ClosePath

                        // Under a filled head the shaft stops halfway along it.
                        let back = float h.Length / 2.0

                        if d > back then
                            shaft.[tip] <- toNd (tx - dx * back, ty - dy * back)

            match h.At with
            | HeadAtEnd -> headAt (run.Length - 1) 1
            | HeadAtStart -> headAt 0 -1
            | _ ->
                headAt (run.Length - 1) 1
                headAt 0 -1

            shaft, heads.ToArray()

    /// The heads of a layer as one node: filled triangles, or stroked chevrons.
    let private headNode (st: GeomStyle) (h: ArrowHead) (heads: PathSeg[]) : Node =
        let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)

        match h.Shape with
        | HeadOpen -> Path(heads, Some { strokeOf st with Dash = [||] }, None, NonZero)
        | _ -> Path(heads, None, Some paint, NonZero)

    /// Polylines drawn as one stroked path, with the style's heads on each when it has them.
    let private strokedRuns (plotSize: Extent<px>) (st: GeomStyle) (stroke: Stroke) (runs: Vec2<nd>[][]) : Node =
        let polyline (w: Vec2<nd>[]) =
            [| if w.Length > 0 then
                   yield MoveTo w.[0]

                   for i in 1 .. w.Length - 1 do
                       yield LineTo w.[i] |]

        match st.Head with
        | None -> Path(runs |> Array.collect polyline, Some stroke, None, NonZero)
        | Some h ->
            let parts = runs |> Array.map (headed plotSize h)
            let shafts = parts |> Array.collect (fst >> polyline)
            let heads = parts |> Array.collect snd

            if heads.Length = 0 then
                Path(shafts, Some stroke, None, NonZero)
            else
                Group [| Path(shafts, Some stroke, None, NonZero); headNode st h heads |]

    // ---- Marks (M12b) --------------------------------------------------------------------

    /// Between a mark and its text, px.
    let private markGap = 4.0

    /// A tick of a number line, px to its side.
    let private markTick = 5.0

    /// **A mark, drawn.** Its geometry is laid out on the page (px, y up, the plot's corner at
    /// the origin), where its sizes across are stated, and the result is put back in panel nd.
    /// The side of a mark is to the right of its direction there.
    let private markNode (plotSize: Extent<px>) (coord: Coord) (st: GeomStyle) (stroke: Stroke) (mark: MarkOf<nd>) : Node =
        let w, hgt = float plotSize.Width, float plotSize.Height

        if w <= 0.0 || hgt <= 0.0 then
            Scene.empty
        else
            let place (x: float<nd>) (y: float<nd>) =
                let v = at x y
                let v = if Coord.isIdentity coord then v else coord.ToPanel v
                float v.X * w, float v.Y * hgt

            let toNd (x: float, y: float) : Vec2<nd> = { X = nd (x / w); Y = nd (y / hgt) }
            let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)

            // Text at a point, set off from it towards (nx, ny).
            let text (x: float, y: float) (nx: float, ny: float) (s: string) =
                if System.String.IsNullOrEmpty s then
                    None
                else
                    let anchor = if nx > 0.3 then AnchorStart elif nx < -0.3 then AnchorEnd else AnchorMiddle
                    let baseline = if ny < -0.3 then BaselineHanging elif ny > 0.3 then BaselineAlphabetic else BaselineMiddle

                    Some(
                        Text
                            { Text = s
                              Tex = None
                              At = toNd (x, y)
                              Font = st.Font
                              Paint = paint
                              Anchor = anchor
                              Baseline = baseline
                              Rotation = 0.0<rad> }
                    )

            let polyline (pts: (float * float)[]) =
                [| if pts.Length > 0 then
                       yield MoveTo(toNd pts.[0])

                       for i in 1 .. pts.Length - 1 do
                           yield LineTo(toNd pts.[i]) |]

            // The direction from a to b, its length, and the side's normal (its right).
            let frame (ax: float, ay: float) (bx: float, by: float) =
                let dx, dy = bx - ax, by - ay
                let l = sqrt (dx * dx + dy * dy)
                if not (l > 1e-9) then None else Some(dx / l, dy / l, l, dy / l, -dx / l)

            let group (nodes: Node option list) =
                match List.choose id nodes with
                | [] -> Scene.empty
                | [ n ] -> n
                | ns -> Group(Array.ofList ns)

            let stroked (segs: PathSeg[]) = Path(segs, Some stroke, None, NonZero)

            match mark with
            | MarkBrace(x0, y0, x1, y1, depth, label) ->
                let (ax, ay), b = place x0 y0, place x1 y1

                match frame (ax, ay) b with
                | None -> Scene.empty
                | Some(dx, dy, l, nx, ny) ->
                    // Along `t`, across `s`: two halves, each a rounded corner, a straight run and
                    // a turn into the tip at the middle.
                    let h = float depth
                    let r = min (h / 2.0) (l / 4.0)
                    let m = l / 2.0
                    let p (t: float) (s: float) = toNd (ax + dx * t + nx * s, ay + dy * t + ny * s)
                    let half = h / 2.0

                    let segs =
                        [| MoveTo(p 0.0 0.0)
                           CubicTo(p 0.0 half, p 0.0 half, p r half)
                           LineTo(p (m - r) half)
                           CubicTo(p m half, p m half, p m h)
                           CubicTo(p m half, p m half, p (m + r) half)
                           LineTo(p (l - r) half)
                           CubicTo(p l half, p l half, p l 0.0) |]

                    let off = h + markGap
                    group [ Some(stroked segs); text (ax + dx * m + nx * off, ay + dy * m + ny * off) (nx, ny) label ]

            | MarkAngle(cx, cy, x0, y0, x1, y1, radius, label) ->
                let vx, vy = place cx cy
                let px, py = place x0 y0
                let qx, qy = place x1 y1

                if (px = vx && py = vy) || (qx = vx && qy = vy) then
                    Scene.empty
                else
                    let a0 = atan2 (py - vy) (px - vx)
                    let a1 = atan2 (qy - vy) (qx - vx)
                    let turn = 2.0 * System.Math.PI
                    // The shorter way round, in (−π, π].
                    let sweep = let s = a1 - a0 in s - turn * round (s / turn)
                    let r = float radius
                    let mid = a0 + sweep / 2.0
                    let ux, uy = cos mid, sin mid
                    let at' (a: float) (d: float) = vx + d * cos a, vy + d * sin a

                    let body =
                        if abs (abs sweep - System.Math.PI / 2.0) < 1e-6 then
                            // A right angle on the page is marked by a square corner.
                            let k = r * 0.75
                            let e0x, e0y = cos a0, sin a0
                            let e1x, e1y = cos a1, sin a1
                            polyline [| (vx + k * e0x, vy + k * e0y); (vx + k * (e0x + e1x), vy + k * (e0y + e1y)); (vx + k * e1x, vy + k * e1y) |]
                        else
                            let pieces = max 1 (int (ceil (abs sweep / (System.Math.PI / 2.0) - 1e-12)))
                            let step = sweep / float pieces
                            let k = 4.0 / 3.0 * tan (step / 4.0)

                            [| yield MoveTo(toNd (at' a0 r))

                               for i in 0 .. pieces - 1 do
                                   let a = a0 + step * float i
                                   let b = a + step

                                   yield
                                       CubicTo(
                                           toNd (vx + r * (cos a - k * sin a), vy + r * (sin a + k * cos a)),
                                           toNd (vx + r * (cos b + k * sin b), vy + r * (sin b - k * cos b)),
                                           toNd (at' b r)
                                       ) |]

                    group [ Some(stroked body); text (at' mid (r + markGap)) (ux, uy) label ]

            | MarkDimension(x0, y0, x1, y1, offset, label) ->
                let (ax, ay), (bx, by) = place x0 y0, place x1 y1

                match frame (ax, ay) (bx, by) with
                | None -> Scene.empty
                | Some(_, _, _, nx, ny) ->
                    let o = float offset
                    let sgn = if o < 0.0 then -1.0 else 1.0
                    let a', b' = (ax + nx * o, ay + ny * o), (bx + nx * o, by + ny * o)
                    let h = { (defaultArg st.Head (headFor st.Width)) with At = HeadAtBoth }
                    let shaft, heads = headed plotSize h [| toNd a'; toNd b' |]

                    // Extension lines from just off each point to just past the dimension line.
                    let extensions =
                        if abs o < 1e-9 then
                            [||]
                        else
                            let from, past = sgn * 2.0, o + sgn * 3.0

                            Array.append
                                (polyline [| (ax + nx * from, ay + ny * from); (ax + nx * past, ay + ny * past) |])
                                (polyline [| (bx + nx * from, by + ny * from); (bx + nx * past, by + ny * past) |])

                    let shaftSegs = [| yield MoveTo shaft.[0]; for i in 1 .. shaft.Length - 1 do yield LineTo shaft.[i] |]
                    let mx, my = (fst a' + fst b') / 2.0 + nx * sgn * markGap, (snd a' + snd b') / 2.0 + ny * sgn * markGap

                    group
                        [ Some(stroked (Array.append shaftSegs extensions))
                          (if heads.Length = 0 then None else Some(headNode st h heads))
                          text (mx, my) (nx * sgn, ny * sgn) label ]

            | MarkNumberLine(x0, y0, x1, y1, ticks, title) ->
                let (ax, ay), (bx, by) = place x0 y0, place x1 y1

                match frame (ax, ay) (bx, by) with
                | None -> Scene.empty
                | Some(dx, dy, l, nx, ny) ->
                    let along (f: float) = ax + dx * l * f, ay + dy * l * f

                    let tickSegs =
                        ticks
                        |> Array.collect (fun (f, _) ->
                            let tx, ty = along f
                            polyline [| (tx, ty); (tx + nx * markTick, ty + ny * markTick) |])

                    let labels =
                        ticks
                        |> Array.toList
                        |> List.map (fun (f, s) ->
                            let tx, ty = along f
                            let off = markTick + markGap / 2.0
                            text (tx + nx * off, ty + ny * off) (nx, ny) s)

                    group (
                        Some(stroked (Array.append (polyline [| (ax, ay); (bx, by) |]) tickSegs))
                        :: labels
                        @ [ text (bx + dx * markGap * 2.0, by + dy * markGap * 2.0) (dx, dy) title ]
                    )

            | MarkSpring(x0, y0, x1, y1, coils, width) ->
                let (ax, ay), b = place x0 y0, place x1 y1

                match frame (ax, ay) b with
                | None -> Scene.empty
                | Some(dx, dy, l, nx, ny) ->
                    // A straight lead a tenth long at each end, and two strokes a coil between.
                    let lead = l * 0.1
                    let n = 2 * max 1 coils
                    let half = float width / 2.0
                    let p (t: float) (s: float) = ax + dx * t + nx * s, ay + dy * t + ny * s

                    stroked (
                        polyline
                            [| yield p 0.0 0.0
                               yield p lead 0.0

                               for k in 0 .. n - 1 do
                                   yield p (lead + (l - 2.0 * lead) * (float k + 0.5) / float n) (if k % 2 = 0 then half else -half)

                               yield p (l - lead) 0.0
                               yield p l 0.0 |]
                    )

            | MarkGround(x0, y0, x1, y1, depth) ->
                let (ax, ay), (bx, by) = place x0 y0, place x1 y1

                match frame (ax, ay) (bx, by) with
                | None -> Scene.empty
                | Some(_, _, _, nx, ny) ->
                    let d = float depth
                    let strip = polyline [| (ax, ay); (bx, by); (bx + nx * d, by + ny * d); (ax + nx * d, ay + ny * d) |]
                    let strip = Array.append strip [| ClosePath |]

                    // The hatch is the one fills use, under a clip of the strip, in device px (y down), anchored
                    // at the plot's corner as a hatched bar's is.
                    let hatch = defaultArg st.Hatch (Hatch.ofPattern HatchPattern.Diagonal)
                    let colour = defaultArg hatch.Color st.Color
                    let down (x: float, y: float) : Vec2<px> = { X = x * 1.0<px>; Y = (hgt - y) * 1.0<px> }
                    let fromDown (p: Vec2<px>) : Vec2<nd> = toNd (float p.X, hgt - float p.Y)
                    let corners = [| (ax, ay); (bx, by); (bx + nx * d, by + ny * d); (ax + nx * d, ay + ny * d) |] |> Array.map down

                    let box: Rect<px> =
                        { X0 = corners |> Array.map (fun p -> p.X) |> Array.min
                          Y0 = corners |> Array.map (fun p -> p.Y) |> Array.min
                          X1 = corners |> Array.map (fun p -> p.X) |> Array.max
                          Y1 = corners |> Array.map (fun p -> p.Y) |> Array.max }

                    Group
                        [| Clip(strip, Hatching.lines hatch colour { X = 0.0<px>; Y = 0.0<px> } box fromDown)
                           stroked (polyline [| (ax, ay); (bx, by) |]) |]

    // ---- Formulas ----------------------------------------------------------------------

    /// A formula's plain text, for a run nothing typesets: its source with the math shifts
    /// dropped and each `\mpart{name}{…}` written as what it wraps.
    let internal formulaPlain (source: string) : string =
        let sb = System.Text.StringBuilder(source.Length)
        let macro = "\\mpart{"
        let mutable i = 0

        while i < source.Length do
            if System.String.CompareOrdinal(source, i, macro, 0, macro.Length) = 0 then
                // Skip the name, and keep the body's braces' contents.
                let close = source.IndexOf('}', i + macro.Length)

                if close < 0 then
                    i <- source.Length
                else
                    i <- close + 1
                    if i < source.Length && source.[i] = '{' then i <- i + 1
            elif source.[i] = '$' then
                i <- i + 1
            else
                sb.Append(source.[i]) |> ignore
                i <- i + 1

        // The braces the parts opened leave closing ones behind; a plain run has no groups.
        sb.ToString().Replace("{", "").Replace("}", "")

    /// A formula's run, as plain text carrying its source.
    let private formulaRun (st: GeomStyle) (paint: Paint) (at: Vec2<nd>) (anchor: TextAnchor) (baseline: TextBaseline) (source: string) : Node =
        Text
            { Text = formulaPlain source
              Tex = Some source
              At = at
              Font = st.Font
              Paint = paint
              Anchor = anchor
              Baseline = baseline
              Rotation = 0.0<rad> }

    /// **A typeset formula as nodes**, its anchor at `at` (panel nd): the outline placed by its box
    /// as a run of text would be, pieces filled in their own colour or `paint`, and each named part
    /// keyed under `key` (`Keys.part`), a part inside a part keyed under it.
    let internal formulaNode
        (plotSize: Extent<px>)
        (paint: Paint)
        (opacity: float)
        (at: Vec2<nd>)
        (anchor: TextAnchor)
        (baseline: TextBaseline)
        (key: Key)
        (f: Formula)
        : Node =
        let w, h = float plotSize.Width, float plotSize.Height

        if w <= 0.0 || h <= 0.0 then
            Scene.empty
        else
            let ox =
                match anchor with
                | AnchorStart -> 0.0
                | AnchorMiddle -> -float f.Width / 2.0
                | AnchorEnd -> -float f.Width

            // Where the baseline sits, y up, from the anchor point.
            let oy =
                match baseline with
                | BaselineAlphabetic -> 0.0
                | BaselineMiddle -> -(float f.Ascent - float f.Descent) / 2.0
                | BaselineHanging -> -float f.Ascent

            let point (p: Vec2<px>) : Vec2<nd> =
                { X = at.X + nd ((ox + float p.X) / w)
                  Y = at.Y + nd ((oy + float p.Y) / h) }

            let segs (ss: FormulaSeg[]) =
                ss
                |> Array.map (function
                    | FormulaSeg.MoveTo p -> MoveTo(point p)
                    | FormulaSeg.LineTo p -> LineTo(point p)
                    | FormulaSeg.CubicTo(a, b, c) -> CubicTo(point a, point b, point c)
                    | FormulaSeg.ClosePath -> ClosePath)

            let pieceNode (pc: FormulaPiece) =
                let fill =
                    match pc.Color with
                    | Some c -> Solid(Color.withAlpha (c.A * opacity) c)
                    | None -> paint

                Path(segs pc.Segments, None, Some fill, NonZero)

            // Pieces in drawing order, gathered under their parts by first appearance.
            let rec build (depth: int) (parent: Key) (pieces: FormulaPiece list) : Node[] =
                let out = ResizeArray<Node>()
                let mutable rest = pieces

                while not rest.IsEmpty do
                    let pc = rest.Head

                    if pc.Parts.Length <= depth then
                        out.Add(pieceNode pc)
                        rest <- rest.Tail
                    else
                        let name = pc.Parts.[depth]
                        let inPart, others = rest |> List.partition (fun q -> q.Parts.Length > depth && q.Parts.[depth] = name)
                        let k = Keys.part parent name
                        out.Add(Keyed(k, Group(build (depth + 1) k inPart)))
                        rest <- others

                out.ToArray()

            Keyed(key, Group(build 0 key (List.ofArray f.Pieces)))

    /// **A formula layer**: each row's source set by `ts` and drawn as its outline under
    /// `Keys.mark layerKey row`, or, where nothing typesets it, as its plain text under the same
    /// key. Also what it counts: rows typeset, rows left plain, and the first reason one would not
    /// typeset.
    let internal compileFormulaLayer
        (ts: ITypesetter option)
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (layerKey: Key)
        (sources: string[])
        (anchor: TextAnchor)
        (baseline: TextBaseline)
        (offset: Vec2<px>)
        (pts: Vec2<nd>[])
        : Node * (string * string)[] =
        let dx = if plotSize.Width = 0.0<px> then 0.0 else float (offset.X / plotSize.Width)
        let dy = if plotSize.Height = 0.0<px> then 0.0 else float (offset.Y / plotSize.Height)
        let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)
        let mutable typeset = 0
        let mutable plain = 0
        let mutable firstFailure = None

        let nodes =
            [| for i in 0 .. pts.Length - 1 do
                   if i < sources.Length && not (System.String.IsNullOrEmpty sources.[i]) && finite pts.[i] then
                       let q = if Coord.isIdentity coord then pts.[i] else coord.ToPanel pts.[i]
                       let a = at (q.X + nd dx) (q.Y + nd dy)
                       let key = Keys.mark layerKey i

                       let asText () =
                           plain <- plain + 1
                           Keyed(key, formulaRun st paint a anchor baseline sources.[i])

                       match ts with
                       | None -> yield asText ()
                       | Some t ->
                           match t.Typeset st.Font sources.[i] with
                           | ValueSome(Ok f) ->
                               typeset <- typeset + 1
                               yield formulaNode plotSize paint st.Opacity a anchor baseline key f
                           | ValueSome(Error why) ->
                               if firstFailure.IsNone then firstFailure <- Some why
                               yield asText ()
                           | ValueNone -> yield asText () |]

        let counts =
            [| "typeset", string typeset
               "plain", string plain
               match firstFailure with
               | Some why -> "untypeset", why
               | None -> () |]

        (if nodes.Length = 0 then Scene.empty else Group nodes), counts

    /// The body of `compile`, with two parameters `compile` does not expose.
    ///
    /// `spacing` overrides the rhythm a bar's width is taken from. `None` means "the points
    /// you were given", which is right for a whole layer and wrong for one channel batch of
    /// one — three coloured batches of a bar chart are not three bar charts, and each would
    /// otherwise measure its own width from the gaps between its own bars. See `compileSubset`.
    ///
    /// `sel` is the **row each drawn point came from**, or `None` when `pts` is the whole
    /// layer — and it is the correctness half of the same argument. Every geom that carries a
    /// per-point array of its own (an error bar's span, a ribbon's edges, a rectangle's
    /// corners, a label, a box) indexes that array *by row*, while a channel batch hands this
    /// function a subset of the rows renumbered from zero. Without the indirection the second
    /// colour batch of an error bar reads the first batch's spans: every bar is still drawn,
    /// the figure looks entirely reasonable, and every uncertainty belongs to a different
    /// point. The hazard exists for every geom that carries its own per-point array.
    let rec private compileWith
        (address: ((int -> Key) * int[]) option)
        (spacing: float option)
        (sel: int[] option)
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (geom: GeomOf<nd>)
        (pts: Vec2<nd>[])
        : Node =
        if pts.Length = 0 then
            Scene.empty
        else
            let stroke = strokeOf st

            let inline row i =
                match sel with
                | Some s -> s.[i]
                | None -> i

            let inline mapPt (v: Vec2<nd>) =
                if Coord.isIdentity coord then v else coord.ToPanel v

            match geom with

            | GeomLine ->
                let runs = runsOf pts

                if runs.Length = 0 then
                    Scene.empty
                else
                    strokedRuns plotSize st stroke (runs |> Array.map (warp coord) |> Array.filter (fun w -> w.Length > 0))

            // "a 100 000-point scatter must be *one* IR node". One `Markers`, always —
            // unless a row was **addressed**, and then it is three, which is the whole
            // cost of being able to name a single mark.
            | GeomPoint ->
                // The row travels beside the point because the filter below destroys the
                // correspondence otherwise: a non-finite y in the middle of a series shifts
                // every later mark's position within the batch by one, and a key built from
                // that position names a different datum. The rule this obeys is that a mark's
                // key is its original row.
                let kept =
                    [| for i in 0 .. pts.Length - 1 do
                           if finite pts.[i] then
                               yield row i, (if Coord.isIdentity coord then pts.[i] else coord.ToPanel pts.[i]) |]

                let markerStroke, markerFill =
                    paintsOf st None (Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color))

                let batch (points: Vec2<nd>[]) =
                    Markers
                        { Points = points
                          Shape = st.Shape
                          Size = st.MarkerSize
                          Fill = markerFill
                          Stroke = markerStroke }

                if kept.Length = 0 then
                    Scene.empty
                else
                    match address with
                    | None -> batch (kept |> Array.map snd)
                    | Some(_, rows) when rows.Length = 0 -> batch (kept |> Array.map snd)
                    | Some(markKey, rows) ->
                        let wanted = Set.ofArray rows
                        let out = ResizeArray<Node>()
                        let run = ResizeArray<Vec2<nd>>()

                        let flush () =
                            if run.Count > 0 then
                                out.Add(batch (run.ToArray()))
                                run.Clear()

                        for r, p in kept do
                            if wanted.Contains r then
                                flush ()
                                out.Add(Keyed(markKey r, batch [| p |]))
                            else
                                run.Add p

                        flush ()

                        // One addressed mark in the middle of a scatter is three nodes; one at
                        // either end is two. **One node is one node**: a layer whose addressed
                        // rows were all filtered out, or were never in the data, is the batch it
                        // always was rather than a `Group` around it. Asking for a row that is
                        // not drawn must not change the picture, and a wrapper is a change.
                        if out.Count = 1 then out.[0] else Group(out.ToArray())

            | GeomArea baseline ->
                let runs = runsOf pts

                let segs =
                    [| for run in runs do
                           if run.Length >= 2 then
                               let top = warp coord run

                               let bottom =
                                   run
                                   |> Array.map (fun p -> { X = p.X; Y = baseline })
                                   |> Array.rev
                                   |> warp coord

                               yield MoveTo top.[0]

                               for i in 1 .. top.Length - 1 do
                                   yield LineTo top.[i]

                               for p in bottom do
                                   yield LineTo p

                               yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    // An edge is the area's line, in the edge's colour and width.
                    let lineStyle =
                        match st.Edge with
                        | Some c -> { st with Color = c; Width = defaultArg st.EdgeWidth st.Width }
                        | None -> st

                    Group
                        [| Path(segs, None, (if st.Hollow then None else Some(fillOf st)), NonZero)
                           compileWith address spacing sel coord plotSize lineStyle GeomLine pts |]

            | GeomBar(baseline, widthFraction) ->
                let half = (defaultArg spacing (medianSpacing pts)) * widthFraction * 0.5

                let segs =
                    [| for p in pts do
                           if finite p then
                               let x0 = p.X - nd half
                               let x1 = p.X + nd half

                               let corners =
                                   [| { X = x0; Y = baseline }
                                      { X = x1; Y = baseline }
                                      { X = x1; Y = p.Y }
                                      { X = x0; Y = p.Y } |]

                               let w = if Coord.isIdentity coord then corners else Array.map coord.ToPanel corners

                               yield MoveTo w.[0]
                               yield LineTo w.[1]
                               yield LineTo w.[2]
                               yield LineTo w.[3]
                               yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    filledMark plotSize st (Some { stroke with Width = stroke.Width * 0.6 }) (fillOf st) segs

            | GeomBarOn(baselines, width) ->
                let half = abs width * 0.5

                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let p = pts.[i]
                           let k = row i

                           if finite p && k < baselines.Length && finiteNum (float baselines.[k]) then
                               let x0 = p.X - nd half
                               let x1 = p.X + nd half
                               let b = baselines.[k]

                               let corners =
                                   [| { X = x0; Y = b }
                                      { X = x1; Y = b }
                                      { X = x1; Y = p.Y }
                                      { X = x0; Y = p.Y } |]

                               let w = if Coord.isIdentity coord then corners else Array.map coord.ToPanel corners

                               yield MoveTo w.[0]
                               yield LineTo w.[1]
                               yield LineTo w.[2]
                               yield LineTo w.[3]
                               yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    filledMark plotSize st (Some { stroke with Width = stroke.Width * 0.6 }) (fillOf st) segs

            // The textbook example of a compiled geom: three line segments per point in one `Path`.
            | GeomErrorY(low, high) ->
                let capHalf =
                    if plotSize.Width = 0.0<px> then
                        0.0
                    else
                        float (st.MarkerSize / 2.0 / plotSize.Width)

                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let p = pts.[i]
                           let k = row i

                           if
                               k < low.Length
                               && k < high.Length
                               && finite p
                               && finite (at p.X low.[k])
                               && finite (at p.X high.[k])
                           then
                               let a = at p.X low.[k]
                               let b = at p.X high.[k]

                               yield MoveTo(mapPt a)
                               yield LineTo(mapPt b)
                               yield MoveTo(mapPt (at (p.X - nd capHalf) a.Y))
                               yield LineTo(mapPt (at (p.X + nd capHalf) a.Y))
                               yield MoveTo(mapPt (at (p.X - nd capHalf) b.Y))
                               yield LineTo(mapPt (at (p.X + nd capHalf) b.Y)) |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    Path(segs, Some { stroke with Cap = Butt }, None, NonZero)

            | GeomErrorX(low, high) ->
                let capHalf =
                    if plotSize.Height = 0.0<px> then
                        0.0
                    else
                        float (st.MarkerSize / 2.0 / plotSize.Height)

                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let p = pts.[i]
                           let k = row i

                           if
                               k < low.Length
                               && k < high.Length
                               && finite p
                               && finite (at low.[k] p.Y)
                               && finite (at high.[k] p.Y)
                           then
                               let a = at low.[k] p.Y
                               let b = at high.[k] p.Y

                               yield MoveTo(mapPt a)
                               yield LineTo(mapPt b)
                               yield MoveTo(mapPt (at a.X (p.Y - nd capHalf)))
                               yield LineTo(mapPt (at a.X (p.Y + nd capHalf)))
                               yield MoveTo(mapPt (at b.X (p.Y - nd capHalf)))
                               yield LineTo(mapPt (at b.X (p.Y + nd capHalf))) |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    Path(segs, Some { stroke with Cap = Butt }, None, NonZero)

            // ---- Phase 6 -----------------------------------------------------------------
            //
            // Seven geoms, and every one of them still bottoms out in `Path`, `Markers` or
            // `Text`. No `Node` case was added and none was wanted, which is the standing claim
            // tested rather than repeated.

            | GeomStep align ->
                // The staircase is built in data space and then warped, so a step under a polar
                // coordinate is an arc and a radius rather than two chords.
                let staircase (run: Vec2<nd>[]) =
                    [| yield run.[0]

                       for i in 1 .. run.Length - 1 do
                           let a = run.[i - 1]
                           let b = run.[i]

                           match align with
                           | StepAfter -> yield at b.X a.Y
                           | StepBefore -> yield at a.X b.Y
                           | StepMid ->
                               let m = (a.X + b.X) * 0.5
                               yield at m a.Y
                               yield at m b.Y

                           yield b |]

                let segs =
                    [| for run in runsOf pts do
                           let w = warp coord (staircase run)

                           if w.Length > 0 then
                               yield MoveTo w.[0]

                               for i in 1 .. w.Length - 1 do
                                   yield LineTo w.[i] |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    Path(segs, Some stroke, None, NonZero)

            | GeomRibbon(low, high) ->
                // A run is broken by a gap in *either* bound as well as by a gap in x. A band
                // drawn across a missing bound asserts a spread that was never measured, which
                // is the argument `runsOf` already makes for a line with two more arrays in it.
                let ok i =
                    let k = row i

                    k < low.Length
                    && k < high.Length
                    && finite pts.[i]
                    && finiteNum (float low.[k])
                    && finiteNum (float high.[k])

                let segs =
                    [| for struct (a, b) in runsWhere pts.Length ok do
                           if b > a then
                               let top =
                                   warp coord (Array.init (b - a + 1) (fun k -> at pts.[a + k].X high.[row (a + k)]))

                               let bottom =
                                   warp coord (Array.init (b - a + 1) (fun k -> at pts.[b - k].X low.[row (b - k)]))

                               yield MoveTo top.[0]

                               for i in 1 .. top.Length - 1 do
                                   yield LineTo top.[i]

                               for q in bottom do
                                   yield LineTo q

                               yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    filledMark plotSize st None (fillOf st) segs

            | GeomRect(x0, y0, x1, y1) ->
                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < x0.Length && k < y0.Length && k < x1.Length && k < y1.Length then
                               let a = at x0.[k] y0.[k]
                               let b = at x1.[k] y1.[k]

                               if finite a && finite b then
                                   yield MoveTo(mapPt a)
                                   yield LineTo(mapPt (at b.X a.Y))
                                   yield LineTo(mapPt b)
                                   yield LineTo(mapPt (at a.X b.Y))
                                   yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    // **The outline is the fill's own paint**, unlike a bar's, and the
                    // difference is the mark rather than the taste. Bars are separated marks
                    // and a darker edge reads as a border; tiles tessellate, so an edge in the
                    // stroke colour draws a grid over a heatmap that nobody asked for. Stroking
                    // in the fill is still needed: without it, adjacent tiles leave a hairline
                    // of background wherever the renderer antialiases a shared edge, and a
                    // reader takes those seams for structure in the data.
                    filledMark
                        plotSize
                        st
                        (Some
                            { stroke with
                                Paint = fillOf st
                                Width = stroke.Width * 0.5 })
                        (fillOf st)
                        segs

            | GeomPolygon(xs, ys) ->
                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < xs.Length && k < ys.Length && xs.[k].Length = ys.[k].Length && xs.[k].Length >= 3 then
                               let corners = Array.map2 at xs.[k] ys.[k]

                               if Array.forall finite corners then
                                   yield MoveTo(mapPt corners.[0])

                                   for c in 1 .. corners.Length - 1 do
                                       yield LineTo(mapPt corners.[c])

                                   yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    // The fill's paint on the edge too, for `GeomRect`'s reason.
                    filledMark
                        plotSize
                        st
                        (Some
                            { stroke with
                                Paint = fillOf st
                                Width = stroke.Width * 0.5 })
                        (fillOf st)
                        segs

            | GeomStem baseline ->
                let tips = pts |> Array.filter finite

                if tips.Length = 0 then
                    Scene.empty
                else
                    let stems =
                        [| for p in tips do
                               let w = warp coord [| at p.X baseline; p |]
                               yield MoveTo w.[0]

                               for j in 1 .. w.Length - 1 do
                                   yield LineTo w.[j] |]

                    // Once, across the stems: a baseline per stem would draw it under each tip
                    // only, as many paths as there are points.
                    let xs = tips |> Array.map (fun p -> p.X)
                    let ground = warp coord [| at (Array.min xs) baseline; at (Array.max xs) baseline |]

                    let groundPath =
                        [| yield MoveTo ground.[0]
                           for j in 1 .. ground.Length - 1 do
                               yield LineTo ground.[j] |]

                    Group
                        [| Path(groundPath, Some { stroke with Dash = [||] }, None, NonZero)
                           Path(stems, Some stroke, None, NonZero)
                           compileWith address spacing sel coord plotSize st GeomPoint pts |]

            | GeomSegment(x1s, y1s) ->
                let runs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < x1s.Length && k < y1s.Length then
                               let a = pts.[i]
                               let b = at x1s.[k] y1s.[k]

                               if finite a && finite b then
                                   yield warp coord [| a; b |] |]

                if runs.Length = 0 then
                    Scene.empty
                else
                    strokedRuns plotSize st stroke runs

            | GeomShape shape ->
                // One shape per layer: the layer's points only say where it is for the domain.
                let segs, closed = shapeSegs plotSize shape
                let segs =
                    if Coord.isIdentity coord then
                        segs
                    else
                        segs
                        |> Array.map (function
                            | MoveTo p -> MoveTo(coord.ToPanel p)
                            | LineTo p -> LineTo(coord.ToPanel p)
                            | CubicTo(c1, c2, p) -> CubicTo(coord.ToPanel c1, coord.ToPanel c2, coord.ToPanel p)
                            | ClosePath -> ClosePath)

                if segs.Length = 0 then
                    Scene.empty
                elif closed && st.FillOpacity > 0.0 then
                    filledMark plotSize st (Some stroke) (fillOf st) segs
                elif closed && st.Edge.IsSome then
                    fst (paintsOf st (Some stroke) (fillOf st)) |> fun outline -> Path(segs, outline, None, NonZero)
                else
                    Path(segs, Some stroke, None, NonZero)

            | GeomMark mark -> markNode plotSize coord st stroke mark

            | GeomText(labels, anchor, baseline, offset) ->
                // The offset is a device length and this function's output is about to be
                // scaled by the panel transform, so it is divided by the panel's own pixel
                // size -- the correction an error bar's cap makes, for the same reason.
                let dx =
                    if plotSize.Width = 0.0<px> then
                        0.0
                    else
                        float (offset.X / plotSize.Width)

                let dy =
                    if plotSize.Height = 0.0<px> then
                        0.0
                    else
                        float (offset.Y / plotSize.Height)

                let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)

                let runs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < labels.Length && not (System.String.IsNullOrEmpty labels.[k]) && finite pts.[i] then
                               let q = mapPt pts.[i]

                               yield
                                   Text
                                       { Text = labels.[k]
                                         Tex = None
                                         At = at (q.X + nd dx) (q.Y + nd dy)
                                         Font = st.Font
                                         Paint = paint
                                         Anchor = anchor
                                         Baseline = baseline
                                         Rotation = 0.0<rad> } |]

                if runs.Length = 0 then Scene.empty else Group runs

            | GeomFormula(sources, anchor, baseline, offset) ->
                let dx = if plotSize.Width = 0.0<px> then 0.0 else float (offset.X / plotSize.Width)
                let dy = if plotSize.Height = 0.0<px> then 0.0 else float (offset.Y / plotSize.Height)
                let paint = Solid(Color.withAlpha (st.Color.A * st.Opacity) st.Color)

                let runs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < sources.Length && not (System.String.IsNullOrEmpty sources.[k]) && finite pts.[i] then
                               let q = mapPt pts.[i]
                               yield formulaRun st paint (at (q.X + nd dx) (q.Y + nd dy)) anchor baseline sources.[k] |]

                if runs.Length = 0 then Scene.empty else Group runs

            | GeomBox(spans, widthFraction) ->
                let half = (defaultArg spacing (medianSpacing pts)) * widthFraction * 0.5
                let capHalf = half * 0.5

                // Three nodes rather than one, and the split is not cosmetic: a `Path` carrying
                // both a fill and the whisker segments fills the whiskers too. They are
                // degenerate and so fill nothing today, but that is an accident of their being
                // straight, and a reviewer reading a golden cannot see which subpath a fill
                // belongs to.
                let boxes = ResizeArray<PathSeg>()
                let rules = ResizeArray<PathSeg>()
                let outliers = ResizeArray<Vec2<nd>>()

                for i in 0 .. pts.Length - 1 do
                    let k = row i

                    if k < spans.Length && finite pts.[i] then
                        let q = spans.[k]
                        let x = pts.[i].X
                        let x0 = x - nd half
                        let x1 = x + nd half

                        if finiteNum (float q.Q1) && finiteNum (float q.Q3) then
                            boxes.Add(MoveTo(mapPt (at x0 q.Q1)))
                            boxes.Add(LineTo(mapPt (at x1 q.Q1)))
                            boxes.Add(LineTo(mapPt (at x1 q.Q3)))
                            boxes.Add(LineTo(mapPt (at x0 q.Q3)))
                            boxes.Add ClosePath

                        if finiteNum (float q.Median) then
                            rules.Add(MoveTo(mapPt (at x0 q.Median)))
                            rules.Add(LineTo(mapPt (at x1 q.Median)))

                        for (near, far) in [ q.Q3, q.Upper; q.Q1, q.Lower ] do
                            if finiteNum (float near) && finiteNum (float far) then
                                rules.Add(MoveTo(mapPt (at x near)))
                                rules.Add(LineTo(mapPt (at x far)))
                                rules.Add(MoveTo(mapPt (at (x - nd capHalf) far)))
                                rules.Add(LineTo(mapPt (at (x + nd capHalf) far)))

                        for o in q.Outliers do
                            if finiteNum (float o) then
                                outliers.Add(mapPt (at x o))

                Scene.group
                    [ if boxes.Count > 0 then
                          filledMark plotSize st (Some stroke) (fillOf st) (boxes.ToArray())
                      if rules.Count > 0 then
                          Path(rules.ToArray(), Some { stroke with Cap = Butt }, None, NonZero)
                      // Hollow, so an outlier sitting on a whisker cap is still countable -- and
                      // one `Markers` node for every outlier in the layer, because batching
                      // does not stop applying just because the points are meant to be rare.
                      if outliers.Count > 0 then
                          Markers
                              { Points = outliers.ToArray()
                                Shape = st.Shape
                                Size = st.MarkerSize
                                Fill = None
                                Stroke = Some { stroke with Width = stroke.Width * 0.75 } } ]

            | GeomImage(image, bounds, smooth) ->
                // The only `Raster` this library produces above the IR.
                //
                // **The pixels are not warped, and that is a limit rather than an oversight.**
                // `RasterNode.Bounds` is an axis-aligned `Rect<nd>` by construction, so under a
                // non-identity coordinate — a polar panel — the box's corners are mapped and
                // their bounding box is used, and the image inside it is *not* resampled along
                // the warp. Doing that honestly needs a resampler, which is a rasteriser inside
                // a zero-dependency package, which is ruled out.
                // Under the identity coord, which is every Cartesian figure and so every figure
                // `Chart.image` is for, this is exact.
                let corners =
                    [| { X = bounds.X0; Y = bounds.Y0 }
                       { X = bounds.X1; Y = bounds.Y0 }
                       { X = bounds.X1; Y = bounds.Y1 }
                       { X = bounds.X0; Y = bounds.Y1 } |]
                    |> Array.map mapPt

                let box: Rect<nd> =
                    { X0 = corners |> Array.map (fun p -> p.X) |> Array.min
                      Y0 = corners |> Array.map (fun p -> p.Y) |> Array.min
                      X1 = corners |> Array.map (fun p -> p.X) |> Array.max
                      Y1 = corners |> Array.map (fun p -> p.Y) |> Array.max }

                if image.Width <= 0 || image.Height <= 0 then
                    // Both backends already say so in their output when handed one, so nothing
                    // is gained by emitting a node whose only effect is a diagnostic comment.
                    Scene.empty
                else
                    Raster
                        { Image = image
                          Bounds = box
                          Smooth = smooth }

            | GeomField(field, mark) ->
                // Without a channel to colour it, a field is drawn in the layer's own colour.
                // `Figure.fs` routes a channelled field layer to `compileField` directly, so that
                // it is drawn once rather than once per colour batch.
                compileField coord plotSize TextMeasure.approx Color.white st (fun v -> if finiteNum v then Some st.Color else None) field mark

            | GeomTri(tri, mark) -> compileTri coord plotSize st (fun v -> if finiteNum v then Some st.Color else None) tri mark

            // `Figure.fs` draws a rule layer through `compileRule` itself, to count one that
            // falls outside the panel; this is the same drawing for a geom compiled alone.
            | GeomRule rule -> compileRule coord st rule |> Option.defaultValue Scene.empty

            | GeomAnnotation(text, placement, arrow) ->
                compileAnnotation coord plotSize st text placement arrow pts.[0] |> Option.defaultValue Scene.empty

            | GeomViolin(profiles, widthFraction) ->
                let half = (defaultArg spacing (medianSpacing pts)) * widthFraction * 0.5

                let segs =
                    [| for i in 0 .. pts.Length - 1 do
                           let k = row i

                           if k < profiles.Length && finite pts.[i] then
                               let prof = profiles.[k]
                               let x = pts.[i].X
                               let n = min prof.At.Length prof.Width.Length

                               let keep =
                                   [| for j in 0 .. n - 1 do
                                          if finiteNum (float prof.At.[j]) && finiteNum prof.Width.[j] then
                                              yield j |]

                               if keep.Length >= 2 then
                                   let side (sign: float) (j: int) =
                                       mapPt (at (x + nd (sign * half * prof.Width.[j])) prof.At.[j])

                                   yield MoveTo(side 1.0 keep.[0])

                                   for j in 1 .. keep.Length - 1 do
                                       yield LineTo(side 1.0 keep.[j])

                                   for j in keep.Length - 1 .. -1 .. 0 do
                                       yield LineTo(side -1.0 keep.[j])

                                   yield ClosePath |]

                if segs.Length = 0 then
                    Scene.empty
                else
                    filledMark plotSize st (Some { stroke with Width = stroke.Width * 0.75 }) (fillOf st) segs

    /// **The one compile**, with the two things a whole unaddressed layer does not have.
    ///
    /// `plotSize` is the plot area's device size, and it is here for exactly one reason: an error
    /// bar's cap is `px` wide while this function's output is about to be scaled by the
    /// panel transform. Dividing by the panel's own pixel size is what makes a 3 px cap 3 px
    /// wide after that scaling, on both a wide panel and a tall one.
    ///
    /// `indices` is a **channel batch**: the rows this call draws, out of `all`. `None`
    /// draws the whole layer, which is not the same thing as `Some [| 0 .. n - 1 |]` — see the
    /// spacing note below.
    ///
    /// `address` is the storyboard's **named rows**, with the key each one's node carries:
    /// `Keys.mark` by row, or `Keys.datum` when the data supplied keys. Only `GeomPoint` can honour
    /// it, because `Markers` is the only node in this file that batches N data points into one; a
    /// `Path` is one shape, not a batch of marks, and splitting it in three would change the joins
    /// between the pieces rather than name one of them.
    ///
    /// `compile` and `compileSubset` are this function with one or both of them absent. They
    /// are two names for one body rather than two bodies, which is the shape `Figure.fs`
    /// arrived at the hard way.
    let internal compileFor
        (address: ((int -> Key) * int[]) option)
        (indices: int[] option)
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (geom: GeomOf<nd>)
        (all: Vec2<nd>[])
        : Node =
        match indices with
        | None -> compileWith address None None coord plotSize st geom all
        | Some ix ->
            // Only a bar reads the layer's rhythm, and reading it is a sort of every gap in the
            // series. Computing it for a geom that will not look at it would put that sort inside
            // the per-batch loop, which is 256 sorts of 100 000 gaps for one continuous colour
            // channel — measured at 1.5 s against 4 ms.
            let spacing =
                match geom with
                | GeomBar _
                | GeomBox _
                | GeomViolin _ -> Some(medianSpacing all)
                | GeomBarOn _
                | GeomLine
                | GeomPoint
                | GeomArea _
                | GeomErrorY _
                | GeomErrorX _
                | GeomStep _
                | GeomRibbon _
                | GeomRect _
                | GeomPolygon _
                | GeomSegment _
                | GeomText _
                | GeomFormula _
                // An image occupies a stated box and has no rhythm to read, and a field is drawn
                // from its grid rather than from its points.
                | GeomImage _
                | GeomField _
                | GeomRule _
                | GeomAnnotation _
                | GeomStem _
                | GeomTri _
                | GeomShape _
                | GeomMark _ -> None

            compileWith address spacing (Some ix) coord plotSize st geom (ix |> Array.map (fun i -> all.[i]))

    /// A whole layer, nothing addressed. The path every static figure takes.
    let internal compile (coord: Coord) (plotSize: Extent<px>) (st: GeomStyle) (geom: GeomOf<nd>) (pts: Vec2<nd>[]) : Node =
        compileFor None None coord plotSize st geom pts

    /// **One channel batch of a layer**: the points named by `indices`, drawn with
    /// everything that belongs to the *layer* still taken from the layer.
    ///
    /// Only bar width is such a thing today, and it is enough to justify the second entry
    /// point: split a four-band bar chart into two coloured batches and each batch would read
    /// the gaps between its own two bars as the data's rhythm, so the bars would come out
    /// twice as wide as an uncoloured chart's. The geometry a channel changes is the paint,
    /// not the layout.
    let internal compileSubset
        (coord: Coord)
        (plotSize: Extent<px>)
        (st: GeomStyle)
        (geom: GeomOf<nd>)
        (all: Vec2<nd>[])
        (indices: int[])
        : Node =
        compileFor None (Some indices) coord plotSize st geom all

    /// The legend swatch that matches a geom. Derived, never chosen separately.
    /// A style's edge as a legend swatch draws it: its colour and width.
    let internal legendEdge (st: GeomStyle) : (Color * float<px>) option =
        st.Edge |> Option.map (fun c -> c, defaultArg st.EdgeWidth st.Width)

    let internal legendMark (geom: GeomOf<'p>) (st: GeomStyle) : LegendMark =
        match geom with
        | GeomLine -> LegendLine st.Dash
        | GeomPoint -> LegendMarker st.Shape
        | GeomStep _
        | GeomSegment _ -> LegendLine st.Dash
        // An outline is a line in the legend; a filled shape is its fill.
        | GeomShape _ when st.FillOpacity <= 0.0 -> LegendLine st.Dash
        | GeomShape _ -> LegendSwatch
        | GeomMark _ -> LegendLine st.Dash
        | GeomArea _
        | GeomBar _
        | GeomBarOn _
        | GeomRibbon _
        | GeomRect _
        | GeomPolygon _
        | GeomBox _
        | GeomViolin _ -> LegendSwatch
        // A text layer's mark is its colour and nothing else: the labels *are* the data, so a
        // line or a marker in the legend would be a swatch for a shape the layer never draws.
        | GeomText _
        | GeomFormula _ -> LegendSwatch
        | GeomErrorY _
        | GeomErrorX _
        | GeomStem _ -> LegendLineMarker(st.Dash, st.Shape)
        // An image carries no series colour, so a swatch of the layer's paint would name a
        // colour that appears nowhere in what was drawn. `Chart.image` gives its layer no name,
        // and an unnamed layer gets no legend entry, so this is reached only by a caller who
        // named one deliberately — and a swatch is then the least wrong of the four marks.
        | GeomImage _ -> LegendSwatch
        // Contour lines are lines; a heatmap and its bands are areas of colour. A field layer is
        // usually unnamed and so absent from the legend — its colour is the colorbar's to explain.
        | GeomTri(_, FieldContours _) -> LegendLine st.Dash
        | GeomTri _ -> LegendSwatch
        | GeomField(_, FieldContours _)
        | GeomField(_, FieldContoursLabelled _)
        | GeomField(_, FieldQuiver _)
        | GeomField(_, FieldDirections)
        | GeomField(_, FieldStreamlines _) -> LegendLine st.Dash
        | GeomField _ -> LegendSwatch
        // A rule is a line and a span is an area, whichever way they run.
        | GeomRule(SpanH _)
        | GeomRule(SpanV _) -> LegendSwatch
        | GeomRule _ -> LegendLine st.Dash
        // Unnamed and out of the legend unless a caller names it, as a text layer is.
        | GeomAnnotation _ -> LegendSwatch
