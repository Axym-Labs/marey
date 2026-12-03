namespace Marey

// ======================================================================================
// THE SCENE IR
//
// "The most important constraint in the project: this type is small, closed, total, and
//  backend-agnostic. Every addition costs you six backend implementations."
//
// Read this before adding anything below:
//
//   What is deliberately NOT here: axes, legends, titles, colorbars, facets, error
//   bars, box plots. Those are *compiled into* Path/Text/Markers by the layer above. "If you
//   find yourself wanting `| Axis of ...`, the design has failed."
//
// Two departures from the design sketch, both forced by other parts of the same design:
//
//   1. `Transform` carries an `Affine<nd,nd>`, not a function. A closure has reference
//      equality, which would silently destroy the structural-equality diffing that scene
//      updates depend on, and it cannot be serialized. See Affine.fs.
//
//   2. Collections are arrays, not lists. Per-frame allocation of records would destroy
//      a 60 fps loop. The hot path (scene -> backend, particle stepping) must be struct/array
//      -based, not list-based." A 100 000-segment path as a cons list is 100 000 heap objects.
//
// Group opacity is a node of its own (`Opacity`). `Color.A` covers the common case, and the
// two differ only where a group's own shapes overlap, so the node had to earn its place: one
// variant, six backends.
//
// It earned it. Fading a group in is what a storyboard asks for, and per-shape alpha cannot
// express it: the moment two shapes in the group overlap, the fade shows a seam that is not in
// the figure. The node costs what it was quoted at — one variant, one `Capabilities` field, one
// `Degrade` rule — and nothing else was let in alongside it.
// ======================================================================================

/// A stop in a gradient ramp. `Offset` is in [0,1] along the gradient axis.
[<Struct>]
type GradientStop = { Offset: float; Color: Color }

/// How a region is filled.
///
/// `Capabilities.Gradients` exists because TikZ's gradient support is genuinely weaker than
/// SVG's, and the compiler layer queries capabilities and *degrades* rather than silently
/// producing wrong output.
///
/// **An open union**: a minor release may add a case, for a new kind of fill, so a `match` over it
/// keeps a wildcard case.
[<NoComparison>]
type Paint =
    | Solid of Color
    /// Axis given by two points in panel space.
    | LinearGradient of from: Vec2<nd> * until: Vec2<nd> * stops: GradientStop[]
    /// Centre, radius in panel space, stops from centre outward.
    | RadialGradient of centre: Vec2<nd> * radius: float<nd> * stops: GradientStop[]

/// How an open stroke ends.
type LineCap =
    | Butt
    | Round
    | Square

/// How two segments of a stroke meet.
type LineJoin =
    | Miter
    | RoundJoin
    | Bevel

/// How the interior of a self-intersecting path is decided. Marching-squares contours with
/// holes and any star polygon need `EvenOdd`; everything else wants `NonZero`.
type FillRule =
    | NonZero
    | EvenOdd

/// How an outline is drawn: paint, width in px, dashes, caps and joins.
[<NoComparison>]
type Stroke =
    { Paint: Paint
      /// Stroke width is in **px**, not `nd`: a hairline must stay a hairline when the figure
      /// is rendered at 4K. This is the one place device units legitimately appear inside an
      /// otherwise resolution-independent IR, and it is why `Extent<px>` reaches the backend.
      Width: float<px>
      Dash: float<px>[]
      DashOffset: float<px>
      Cap: LineCap
      Join: LineJoin
      MiterLimit: float }

/// Path segments. Four cases, and it stays four cases.
///
/// **A closed union**: no 1.x release adds a case, so a `match` over it may name all four.
///
/// No arcs and no quadratic curves: both are exactly representable (arcs to within any
/// tolerance) as cubics, and every extra case is a case in six backends. Polar gridlines,
/// rounded corners and circular markers all flatten to cubics one layer up.
[<NoComparison>]
type PathSeg =
    | MoveTo of Vec2<nd>
    | LineTo of Vec2<nd>
    | CubicTo of c1: Vec2<nd> * c2: Vec2<nd> * until: Vec2<nd>
    | ClosePath

/// A font request. Resolution to an actual face is the backend's business, which is why
/// `ITextShaper` is a capability precisely because the answer differs per target.
[<Struct>]
type FontSpec =
    { Family: string
      Size: float<pt>
      /// CSS-style numeric weight: 400 normal, 700 bold.
      Weight: int
      Italic: bool }

/// Where a text run's anchor point sits along its advance.
type TextAnchor =
    | AnchorStart
    | AnchorMiddle
    | AnchorEnd

/// Which line of a text run its anchor point sits on.
type TextBaseline =
    | BaselineAlphabetic
    | BaselineMiddle
    | BaselineHanging

/// A run of text in the scene: its plain and optional TeX form, position, font, paint, anchor,
/// baseline and rotation.
[<NoComparison>]
type TextRun =
    { /// The plain-Unicode form of this run. **Always set**, even when `Tex` is present.
      ///
      /// This is the single source of truth for measurement — `ITextMeasurer` measures this and
      /// nothing else — and it is what every backend that is not a typesetter draws. A run whose
      /// meaning lives only in `Tex` is a run that cannot be laid out and cannot be rendered to
      /// SVG, PNG or a canvas, so this field is not optional and must not be left empty as a
      /// shortcut.
      Text: string
      /// Optional TeX source for this run, for backends that can typeset it.
      ///
      /// The problem this solves: `Chart.withUnitStyle Siunitx` produces axis titles like
      /// `\qty{}{\metre\per\second\squared}`, and a TeX backend must escape ordinary text
      /// (`%`, `_`, `&`, `#`, `$` and backslashes all break a document) while passing that
      /// through verbatim. One figure legitimately contains both, so the distinction has to be
      /// per-run and cannot be a per-render switch.
      ///
      /// No `Capabilities` flag guards this, deliberately: `Text` is always present, so a
      /// backend that cannot typeset TeX has a lossless-enough fallback by construction and
      /// there is nothing to degrade. That is what keeps `Capabilities` at ten fields.
      ///
      /// Every route to mathematical typesetting reads this one field — shelling out
      /// to LaTeX, MathJax/KaTeX on the web backend, and native OpenType MATH layout at
      /// Which is why it is worth a field now rather than a migration later.
      ///
      /// **Known imprecision:** layout is measured against `Text` while a TeX backend typesets
      /// `Tex`, and the two have different widths. Axis titles and tick labels are
      /// anchor-placed so a small error shifts nothing into a collision, and the tick-label
      /// collision ladder only ever coarsens, so an under-measured label cannot produce an
      /// overlapping plan. Bounded, not eliminated.
      Tex: string option
      At: Vec2<nd>
      Font: FontSpec
      Paint: Paint
      Anchor: TextAnchor
      Baseline: TextBaseline
      /// Rotation about `At`. Measured, so a degrees/radians mix-up is a compile error.
      Rotation: float<rad> }

/// Marker shapes.
///
/// The design's node is `Markers of Vec2<nd>[] * float<px> * Paint` — no shape. Shape is a
/// standard encoding channel and the *only* redundant encoding for colour, so a
/// colour-blind-safe scatter needs it. Without a shape field the compiler layer has to
/// emit one `Path` per point to vary it, which defeats batching, the single biggest
/// performance decision in the IR, in the exact case that motivated batching.
///
/// A union on an existing node is the cheap way to have it: no new backend dispatch, just a
/// shape table each backend fills once.
///
/// **An open union**: a minor release may add a case, for a new shape, so a `match` over it keeps a
/// wildcard case.
type MarkerShape =
    | MarkCircle
    | MarkSquare
    | MarkDiamond
    | MarkTriangleUp
    | MarkTriangleDown
    | MarkCross
    | MarkPlus
    /// A five-pointed star (matplotlib's `*`).
    | MarkStar
    /// A pentagon, a vertex up (`p`).
    | MarkPentagon
    /// A hexagon, a vertex up (`h`).
    | MarkHexagon
    /// A triangle pointing left (`<`).
    | MarkTriangleLeft
    /// A triangle pointing right (`>`).
    | MarkTriangleRight
    /// An upright bar, the plus's arm (`|`).
    | MarkVLine
    /// A lying bar, the plus's arm (`_`).
    | MarkHLine

/// **The outlines of the shapes every backend draws from one table**, in device space (y down)
/// about the mark's centre, for a mark `size` across.
///
/// The first seven shapes are written out in each backend; the seven added since are computed here
/// once, so six backends cannot draw six different stars. Their vertices are on the circle of
/// radius `size / 2`, as the triangles' and the diamond's are, and the two bars are a plus's arms:
/// filled, `size / 3` thick, so they take a fill and an edge like every other shape.
[<RequireQualifiedAccess>]
module MarkerOutline =

    /// The inner radius of the star over its outer: a regular pentagram's.
    [<Literal>]
    let StarInner = 0.38196601125010515

    let private onCircle (r: float) (degrees: float) =
        let a = degrees * System.Math.PI / 180.0
        r * cos a, r * sin a

    /// The vertices of `shape` for a mark `size` across, or `None` for a shape a backend writes
    /// itself (the circle, the square, the diamond, the two upright triangles, plus and cross).
    let points (shape: MarkerShape) (size: float) : (float * float)[] option =
        let r = size / 2.0
        let t = r / 3.0
        // An angle of -90 degrees is straight up in device space.
        let regular (n: int) (first: float) = Array.init n (fun k -> onCircle r (first + 360.0 * float k / float n))

        match shape with
        | MarkStar ->
            Some(
                Array.init 10 (fun k ->
                    let radius = if k % 2 = 0 then r else r * StarInner
                    onCircle radius (-90.0 + 36.0 * float k))
            )
        | MarkPentagon -> Some(regular 5 -90.0)
        | MarkHexagon -> Some(regular 6 -90.0)
        | MarkTriangleLeft -> Some(regular 3 180.0)
        | MarkTriangleRight -> Some(regular 3 0.0)
        | MarkVLine -> Some [| (-t, -r); (t, -r); (t, r); (-t, r) |]
        | MarkHLine -> Some [| (-r, -t); (r, -t); (r, t); (-r, t) |]
        | MarkCircle
        | MarkSquare
        | MarkDiamond
        | MarkTriangleUp
        | MarkTriangleDown
        | MarkCross
        | MarkPlus -> None

/// "A 100 000-point scatter must be *one* IR node, not 100 000 `Path` nodes."
///
/// The GPU backend turns this into one instanced draw call; SVG into a `<use>`/`<symbol>`
/// pair. Any geometry that can appear ten thousand times gets a batched node.
[<NoComparison>]
type MarkerBatch =
    { Points: Vec2<nd>[]
      Shape: MarkerShape
      /// Diameter in px — device units, for the same reason as `Stroke.Width`.
      Size: float<px>
      Fill: Paint option
      Stroke: Stroke option }

/// Raw RGBA8 pixels, row-major, top row first.
///
/// Note that structural equality on this is O(pixels), which makes a `Raster` an expensive
/// thing to diff. A key does not help: two rasters under the same key are not therefore
/// the same raster, and `Scene.diff` compares what is under a key. Only **reference** equality
/// lets a diff skip the bytes, so a producer that wants an unchanged raster skipped has to hand
/// back the same array, which `mapKey`'s sharing does and a field recomputed for a new state
/// does not.
[<NoComparison>]
type Image =
    { Width: int
      Height: int
      Rgba: byte[] }

/// Building images.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Image =

#if !FABLE_COMPILER
    /// **An image from colour bytes** as a camera or numpy holds them, `a.[row, col, channel]`,
    /// row 0 at the top: three channels (red, green, blue; opaque) or four (and alpha). Not
    /// under Fable, which has no 3-D arrays.
    let ofRgb (a: byte[,,]) : Image =
        let h, w, c = Array3D.length1 a, Array3D.length2 a, Array3D.length3 a

        if c <> 3 && c <> 4 then
            invalidArg "a" (sprintf "Marey: an image's pixels have 3 channels (RGB) or 4 (RGBA), not %d." c)

        { Width = w
          Height = h
          Rgba =
            Array.init (w * h * 4) (fun k ->
                let p, ch = k / 4, k % 4
                let row, col = p / w, p % w
                if ch < c then a.[row, col, ch] elif ch = 3 then 255uy else 0uy) }
#else
    let private placeholder = ()
#endif

/// An image drawn into a box in panel space.
[<NoComparison>]
type RasterNode =
    { Image: Image
      /// Destination box in panel space.
      Bounds: Rect<nd>
      /// Bilinear when true, nearest-neighbour when false. False is right for heatmaps of
      /// discrete data, where smoothing invents values that were never measured.
      Smooth: bool }

/// Stable identity for diffing.
///
/// "Scene graphs are immutable F# values with structural equality. Re-render on interaction =
/// build a new `Scene`, diff against the previous one, emit only the changed subtrees.
/// `Keyed` supplies React-style stable identity so the diff is O(changed) rather than
/// O(scene)."
[<Struct>]
type Key = Key of string

/// What a shape *means*.
///
/// "Hit-testing, tooltips, `aria-label`s on SVG output, and clickable legends all need the IR
/// to remember what a shape means, not just where it is. Retrofitting this is painful; it
/// costs almost nothing now."
type SemanticRole =
    | RoleSeries
    | RoleDatum
    | RoleAxis
    | RoleLegend
    | RoleAnnotation
    /// Gridlines, panel frames — everything a screen reader should skip.
    | RoleDecoration
    | RoleOther of string

/// What a subtree means — its role, a readable label and metadata — for accessibility and hit
/// testing, carried by `Annotated`.
[<NoComparison>]
type Semantics =
    { Role: SemanticRole
      /// Human-readable description. Becomes `aria-label` on SVG.
      Label: string
      /// Free-form metadata: the data value behind a mark, a series id for legend linking, a
      /// tooltip template. Array of pairs rather than a Map so the node stays structurally
      /// comparable and Fable-friendly.
      Data: (string * string)[] }

/// The IR. Ten cases. Guard it obsessively.
///
/// **An open union**: a minor release may add a case, for a new kind of drawing, so a `match` over
/// it keeps a wildcard case.
[<NoComparison>]
type Node =
    | Path of segments: PathSeg[] * stroke: Stroke option * fill: Paint option * rule: FillRule
    | Text of TextRun
    | Markers of MarkerBatch
    | Raster of RasterNode
    | Group of Node[]
    | Transform of Affine<nd, nd> * Node
    | Clip of PathSeg[] * Node
    /// Uniform opacity over the **composited** subtree. In [0,1]; `Scene.opacity` clamps.
    ///
    /// Not the same thing as multiplying `Color.A` through the subtree, and the difference is
    /// exactly where the group's own shapes overlap: with per-shape alpha an overlap shows both
    /// shapes through each other and reads darker, while group opacity composites the subtree
    /// first and fades the result, so the overlap reads like the rest of the group. A single
    /// shape does not overlap itself, which is why `Color.A` stays the right tool for one shape
    /// and this node exists for a group.
    ///
    /// `Capabilities.GroupOpacity` guards it, and `Degrade.forCaps` folds it into paint alpha
    /// for a backend that cannot composite — the approximation above, applied deliberately and
    /// with its failure mode named, rather than a silently wrong picture.
    | Opacity of alpha: float * Node
    | Keyed of Key * Node
    | Annotated of Semantics * Node

/// What changed between two scenes, as replacements at the keys that hold them.
[<NoComparison>]
type Patch =
    /// Put each node under its key, in place of what is there now: the **child** of the
    /// `Keyed` node, as `Scene.mapKey` takes it. Empty when the two scenes draw the same thing.
    | Replace of (Key * Node)[]
    /// A change no key encloses, or one a key cannot address unambiguously. Only the whole
    /// new scene describes it.
    | Whole of Node

/// Stroke constructors.
[<RequireQualifiedAccess>]
module Stroke =

    let solid (c: Color) (w: float<px>) =
        { Paint = Solid c
          Width = w
          Dash = [||]
          DashOffset = 0.0<px>
          Cap = Butt
          Join = Miter
          MiterLimit = 4.0 }

    let dashed (c: Color) (w: float<px>) (pattern: float<px>[]) = { solid c w with Dash = pattern }

/// **Measuring a path along its length, and cutting it there.** What drawing a path on is made of:
/// a path drawn to a fraction `u` of its length is `trim (0.0, u)` of it.
///
/// The cut is exact. A line is cut where the fraction falls on it, and a cubic is split by de
/// Casteljau's construction at the parameter that has that much of its length behind it, so the
/// part kept is the original curve and not a polyline near it: every backend draws it with the
/// curve code it already has, TikZ included.
///
/// Length is measured in the coordinates the path is written in. For a path in a scene that is
/// `nd`, which is normalised per axis: on a surface that is not square, a vertical stretch takes a
/// larger share of the length than a horizontal one as long on the page. A path written inside a
/// `Transform` is measured in its own coordinates, before the transform.
///
/// The arithmetic is additions, multiplications, divisions and square roots, all of which IEEE 754
/// rounds the same way everywhere, so a trim gives the same `PathSeg` values in .NET and in
/// JavaScript, bit for bit.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module PathSeg =

    // Eight-point Gauss–Legendre: the positive nodes on [-1, 1] and their weights. The speed of a
    // cubic is the square root of a quartic, smooth wherever the curve does not stop, so eight
    // points over an interval that has passed the test below carry its length to the last digits.
    let private nodes = [| 0.18343464249564980; 0.52553240991632899; 0.79666647741362674; 0.96028985649753623 |]
    let private weights = [| 0.36268378337836198; 0.31370664587788729; 0.22238103445337447; 0.10122853629037626 |]

    /// A cubic as the differences its speed is made of: B'(t) = 3((1-t)² d0 + 2(1-t)t d1 + t² d2).
    [<Struct>]
    type private Cubic =
        { X0: float; Y0: float; X1: float; Y1: float; X2: float; Y2: float; X3: float; Y3: float }

    let private speed (c: Cubic) (t: float) =
        let s = 1.0 - t
        let a = s * s
        let b = 2.0 * s * t
        let d = t * t
        let x = a * (c.X1 - c.X0) + b * (c.X2 - c.X1) + d * (c.X3 - c.X2)
        let y = a * (c.Y1 - c.Y0) + b * (c.Y2 - c.Y1) + d * (c.Y3 - c.Y2)
        3.0 * sqrt (x * x + y * y)

    /// The length of the cubic between parameters `a` and `b`, by one eight-point rule.
    let private gauss (c: Cubic) (a: float) (b: float) =
        let h = 0.5 * (b - a)
        let m = 0.5 * (a + b)
        let mutable acc = 0.0

        for i in 0..3 do
            let dx = h * nodes.[i]
            acc <- acc + weights.[i] * (speed c (m - dx) + speed c (m + dx))

        h * acc

    /// The cubic's length table: parameter intervals, each with its length, halved until the rule
    /// on an interval agrees with the rule on its two halves to 1e-12 of their sum. A cusp, where
    /// the speed falls to zero and its square root has a corner, is what gets halved.
    let private table (c: Cubic) : (float * float * float)[] =
        let out = ResizeArray<float * float * float>()

        let rec go (a: float) (b: float) (whole: float) (depth: int) =
            let m = 0.5 * (a + b)
            let l = gauss c a m
            let r = gauss c m b
            let both = l + r

            if depth >= 30 || abs (both - whole) <= 1e-12 * both then
                out.Add((a, b, both))
            else
                go a m l (depth + 1)
                go m b r (depth + 1)

        go 0.0 1.0 (gauss c 0.0 1.0) 0
        out.ToArray()

    let private tableLength (t: (float * float * float)[]) =
        let mutable acc = 0.0

        for (_, _, l) in t do
            acc <- acc + l

        acc

    /// The parameter at which `s` of the cubic's length lies behind, for `s` inside the table:
    /// Newton's method on the length, kept inside a bracket that bisection narrows when a step
    /// would leave it.
    let private parameterAt (c: Cubic) (t: (float * float * float)[]) (s: float) =
        let mutable before = 0.0
        let mutable k = 0

        while k < t.Length - 1 && (let (_, _, l) = t.[k] in before + l < s) do
            let (_, _, l) = t.[k]
            before <- before + l
            k <- k + 1

        let a, b, l = t.[k]

        if not (l > 0.0) then
            a
        else
            let mutable lo = a
            let mutable hi = b
            let mutable x = a + (b - a) * ((s - before) / l)
            let mutable go = true
            let mutable i = 0

            while go && i < 60 do
                let f = before + gauss c a x - s

                // A residual of exactly zero is the answer, and must not narrow the bracket onto
                // itself: the step below would then fall on its edge and be bisected away.
                if f = 0.0 then
                    go <- false
                else
                    if f > 0.0 then hi <- x else lo <- x

                    let v = speed c x
                    let mutable next = if v > 0.0 then x - f / v else 0.5 * (lo + hi)

                    if not (next > lo && next < hi) then
                        next <- 0.5 * (lo + hi)

                    go <- abs (next - x) > 1e-16
                    x <- next

                i <- i + 1

            if x < 0.0 then 0.0
            elif x > 1.0 then 1.0
            else x

    let private v (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }

    let private cubicOf (p: Vec2<nd>) (c1: Vec2<nd>) (c2: Vec2<nd>) (q: Vec2<nd>) : Cubic =
        { X0 = float p.X; Y0 = float p.Y; X1 = float c1.X; Y1 = float c1.Y
          X2 = float c2.X; Y2 = float c2.Y; X3 = float q.X; Y3 = float q.Y }

    /// The left part of de Casteljau's split at `t`.
    let private leftOf (c: Cubic) (t: float) : Cubic =
        let inline mix (a: float) (b: float) = a + (b - a) * t
        let x01, y01 = mix c.X0 c.X1, mix c.Y0 c.Y1
        let x12, y12 = mix c.X1 c.X2, mix c.Y1 c.Y2
        let x23, y23 = mix c.X2 c.X3, mix c.Y2 c.Y3
        let x012, y012 = mix x01 x12, mix y01 y12
        let x123, y123 = mix x12 x23, mix y12 y23
        { X0 = c.X0; Y0 = c.Y0; X1 = x01; Y1 = y01; X2 = x012; Y2 = y012; X3 = mix x012 x123; Y3 = mix y012 y123 }

    /// The right part of de Casteljau's split at `t`.
    let private rightOf (c: Cubic) (t: float) : Cubic =
        let inline mix (a: float) (b: float) = a + (b - a) * t
        let x01, y01 = mix c.X0 c.X1, mix c.Y0 c.Y1
        let x12, y12 = mix c.X1 c.X2, mix c.Y1 c.Y2
        let x23, y23 = mix c.X2 c.X3, mix c.Y2 c.Y3
        let x012, y012 = mix x01 x12, mix y01 y12
        let x123, y123 = mix x12 x23, mix y12 y23
        { X0 = mix x012 x123; Y0 = mix y012 y123; X1 = x123; Y1 = y123; X2 = x23; Y2 = y23; X3 = c.X3; Y3 = c.Y3 }

    /// The cubic between parameters `t0` and `t1`, its ends taken from the original where they
    /// are the original's.
    let private between (c: Cubic) (t0: float) (t1: float) : Cubic =
        let upTo = if t1 >= 1.0 then c else leftOf c t1
        if t0 <= 0.0 then upTo
        elif t1 >= 1.0 then rightOf c t0
        else rightOf upTo (t0 / t1)

    /// What the walk knows about one segment: where it starts, how long it is, which subpath it
    /// belongs to, and a cubic's length table.
    [<NoComparison; NoEquality>]
    type private Measured =
        { From: Vec2<nd>
          Length: float
          Subpath: int
          /// The point a `ClosePath` returns to; the subpath's start for every segment.
          Start: Vec2<nd>
          Table: (float * float * float)[] }

    let private origin: Vec2<nd> = { X = 0.0<nd>; Y = 0.0<nd> }

    /// One pass over the segments, with the rules `Morph` and the backends follow: a `LineTo` or
    /// `CubicTo` with no subpath open starts one where the pen is (the origin at first), and a
    /// `ClosePath` with nothing open is ignored.
    let private measure (segs: PathSeg[]) : Measured[] =
        let out = Array.zeroCreate segs.Length
        let mutable cur = origin
        let mutable start = origin
        let mutable isOpen = false
        let mutable sub = -1

        let openAt () =
            if not isOpen then
                isOpen <- true
                start <- cur
                sub <- sub + 1

        for i in 0 .. segs.Length - 1 do
            match segs.[i] with
            | MoveTo p ->
                isOpen <- true
                sub <- sub + 1
                start <- p
                out.[i] <- { From = cur; Length = 0.0; Subpath = sub; Start = p; Table = [||] }
                cur <- p
            | LineTo p ->
                openAt ()
                out.[i] <- { From = cur; Length = float (Vec2.norm (p - cur)); Subpath = sub; Start = start; Table = [||] }
                cur <- p
            | CubicTo(c1, c2, p) ->
                openAt ()
                let t = table (cubicOf cur c1 c2 p)
                out.[i] <- { From = cur; Length = tableLength t; Subpath = sub; Start = start; Table = t }
                cur <- p
            | ClosePath ->
                if isOpen then
                    out.[i] <- { From = cur; Length = float (Vec2.norm (start - cur)); Subpath = sub; Start = start; Table = [||] }
                    cur <- start
                    isOpen <- false
                else
                    out.[i] <- { From = cur; Length = 0.0; Subpath = -1; Start = start; Table = [||] }

        out

    /// The subpaths of a path, each its own array, split at every `MoveTo` after the first.
    let internal subpaths (segs: PathSeg[]) : PathSeg[][] =
        let starts =
            [| for i in 1 .. segs.Length - 1 do
                   match segs.[i] with
                   | MoveTo _ -> yield i
                   | _ -> () |]

        let bounds = Array.concat [ [| 0 |]; starts; [| segs.Length |] ]
        Array.init (bounds.Length - 1) (fun k -> segs.[bounds.[k] .. bounds.[k + 1] - 1]) |> Array.filter (fun s -> s.Length > 0)

    /// **The length of a path**, every subpath's, closing edges included: what `trim`'s fractions
    /// are fractions of.
    let length (segs: PathSeg[]) : float<nd> =
        let mutable acc = 0.0

        for m in measure segs do
            acc <- acc + m.Length

        acc * 1.0<nd>

    /// **The part of a path between two fractions of its length**, `u0` and `u1` in [0, 1].
    ///
    /// The subpaths are kept in order. A subpath the range covers whole is returned as it was
    /// written, `ClosePath` and all; one the range cuts is opened, its closing edge drawn as a
    /// line as far as the cut. A trim to (0, 1), or anything wider, returns the input array itself,
    /// and a range that is empty or reversed returns no segments. Fractions outside [0, 1] are
    /// clamped; NaN is refused, as it is for an opacity.
    let trim (u0: float, u1: float) (segs: PathSeg[]) : PathSeg[] =
        if System.Double.IsNaN u0 || System.Double.IsNaN u1 then
            invalidArg "u0" "Marey: a trim of NaN has no nearest fraction of the path to clamp to."

        let clamp (u: float) = if u < 0.0 then 0.0 elif u > 1.0 then 1.0 else u
        let u0 = clamp u0
        let u1 = clamp u1

        if u0 <= 0.0 && u1 >= 1.0 then
            segs
        elif u1 <= u0 then
            [||]
        else
            let ms = measure segs
            let mutable total = 0.0

            for m in ms do
                total <- total + m.Length

            let s0 = u0 * total
            let s1 = u1 * total
            let out = ResizeArray<PathSeg>()
            let mutable i = 0
            let mutable at = 0.0

            while i < segs.Length do
                // One subpath, from segment `i` to `j - 1`, covering [at, finish] of the length.
                let sub = ms.[i].Subpath
                let mutable j = i + 1

                while j < segs.Length && ms.[j].Subpath = sub && (match segs.[j] with MoveTo _ -> false | _ -> true) do
                    j <- j + 1

                let mutable finish = at

                for k in i .. j - 1 do
                    finish <- finish + ms.[k].Length

                if sub < 0 then
                    () // a `ClosePath` with nothing open: nothing to draw, nothing to keep
                elif at >= s0 && finish <= s1 then
                    match segs.[i] with
                    | MoveTo _ -> ()
                    | _ -> out.Add(MoveTo ms.[i].From)

                    for k in i .. j - 1 do
                        out.Add segs.[k]
                elif finish > s0 && at < s1 then
                    let mutable a = at
                    let mutable started = false

                    for k in i .. j - 1 do
                        let m = ms.[k]
                        let lo = max a s0
                        let hi = min (a + m.Length) s1

                        if hi > lo then
                            match segs.[k] with
                            | CubicTo(c1, c2, p) ->
                                let c = cubicOf m.From c1 c2 p
                                let t0 = if lo <= a then 0.0 else parameterAt c m.Table (lo - a)
                                let t1 = if hi >= a + m.Length then 1.0 else parameterAt c m.Table (hi - a)
                                let part = between c t0 t1

                                if not started then
                                    out.Add(MoveTo(if t0 <= 0.0 then m.From else v part.X0 part.Y0))
                                    started <- true

                                out.Add(
                                    CubicTo(
                                        v part.X1 part.Y1,
                                        v part.X2 part.Y2,
                                        if t1 >= 1.0 then p else v part.X3 part.Y3
                                    )
                                )
                            | LineTo _
                            | ClosePath ->
                                let p =
                                    match segs.[k] with
                                    | LineTo p -> p
                                    | _ -> m.Start

                                let along (s: float) =
                                    let f = (s - a) / m.Length
                                    { X = m.From.X + (p.X - m.From.X) * f; Y = m.From.Y + (p.Y - m.From.Y) * f }

                                if not started then
                                    out.Add(MoveTo(if lo <= a then m.From else along lo))
                                    started <- true

                                out.Add(LineTo(if hi >= a + m.Length then p else along hi))
                            | MoveTo _ -> ()

                        a <- a + m.Length

                at <- finish
                i <- j

            out.ToArray()

/// Building and walking scenes: a constructor per node, folds, rewrites by key, diffs and
/// pruning.
[<RequireQualifiedAccess>]
module Scene =

    /// The `Semantics.Data` entry, reserved, that marks a subtree to be drawn as one image at the
    /// resolution its value states, in dots per inch: a dense layer a vector output keeps
    /// light. A backend that cannot rasterise draws the subtree as it is.
    let internal RasterizeMark = "marey:rasterize"

    /// The identity of the `Group` monoid, and the right answer for "draw nothing".
    let empty = Group [||]

    let group (ns: Node seq) = Group(Array.ofSeq ns)

    let keyed (name: string) (n: Node) = Keyed(Key name, n)

    /// Fade a whole subtree, clamping `alpha` into [0,1].
    ///
    /// Clamped here rather than at each backend: an opacity of 1.4 has no compositing meaning,
    /// and three backends left to their own devices would invent three different answers to it
    /// — SVG clamps, Skia truncates a byte, TikZ passes it to a driver. One answer, at the
    /// constructor, is the only way the IR stays the thing all three agree about.
    ///
    /// **NaN is refused rather than clamped**, because it fails both comparisons a clamp is made
    /// of and would otherwise reach the IR untouched. A translucent value has a nearest legal
    /// opacity; NaN has none, which is `Anim`'s reason for validating a duration rather than
    /// clamping one.
    let opacity (alpha: float) (n: Node) =
        if System.Double.IsNaN alpha then
            invalidArg "alpha" "Marey: an opacity of NaN has no nearest value in [0,1] to clamp to."

        Opacity((if alpha < 0.0 then 0.0
                 elif alpha > 1.0 then 1.0
                 else alpha),
                n)

    let annotate (role: SemanticRole) (label: string) (n: Node) =
        Annotated({ Role = role; Label = label; Data = [||] }, n)

    /// Polyline through the given panel-space points. The single most-used constructor in
    /// the library, so it builds its array in one pass with no intermediate list.
    let polyline (stroke: Stroke) (pts: Vec2<nd>[]) =
        if pts.Length = 0 then
            empty
        else
            let segs = Array.zeroCreate pts.Length
            segs.[0] <- MoveTo pts.[0]

            for i in 1 .. pts.Length - 1 do
                segs.[i] <- LineTo pts.[i]

            Path(segs, Some stroke, None, NonZero)

    let polygon (stroke: Stroke option) (fill: Paint option) (pts: Vec2<nd>[]) =
        if pts.Length = 0 then
            empty
        else
            let segs = Array.zeroCreate (pts.Length + 1)
            segs.[0] <- MoveTo pts.[0]

            for i in 1 .. pts.Length - 1 do
                segs.[i] <- LineTo pts.[i]

            segs.[pts.Length] <- ClosePath
            Path(segs, stroke, fill, NonZero)

    let rect (stroke: Stroke option) (fill: Paint option) (r: Rect<nd>) =
        polygon
            stroke
            fill
            [| { X = r.X0; Y = r.Y0 }
               { X = r.X1; Y = r.Y0 }
               { X = r.X1; Y = r.Y1 }
               { X = r.X0; Y = r.Y1 } |]

    /// Bottom-up rewrite. The basis for theming passes, clip hoisting, and the scene diff.
    let rec transform (f: Node -> Node) (n: Node) : Node =
        match n with
        | Group ns -> f (Group(Array.map (transform f) ns))
        | Transform(a, c) -> f (Transform(a, transform f c))
        | Clip(p, c) -> f (Clip(p, transform f c))
        | Opacity(a, c) -> f (Opacity(a, transform f c))
        | Keyed(k, c) -> f (Keyed(k, transform f c))
        | Annotated(s, c) -> f (Annotated(s, transform f c))
        | leaf -> f leaf

    /// Pre-order fold over every node, containers included.
    let rec fold (f: 'a -> Node -> 'a) (state: 'a) (n: Node) : 'a =
        let state = f state n

        match n with
        | Group ns -> Array.fold (fold f) state ns
        | Transform(_, c)
        | Clip(_, c)
        | Opacity(_, c)
        | Keyed(_, c)
        | Annotated(_, c) -> fold f state c
        | Path _
        | Text _
        | Markers _
        | Raster _ -> state

    /// The subtree a key names, or `None`.
    ///
    /// Returns the **child** of the matching `Keyed` node, not the node itself, so that it
    /// pairs with `mapKey`: what you can read is what you can replace, and neither can lose
    /// the key by accident.
    ///
    /// **The first match in pre-order**, and that is a statement about scenes rather than a
    /// hedge. Keys are meant to be unique and nothing enforces it — `Keyed(Key "panel", …)`
    /// twice is a legal scene, and the SVG backend deduplicates the resulting ids by suffixing
    /// rather than refusing. So the question genuinely has more than one answer sometimes, and
    /// taking the first is the answer a diff and an animation both want: the one that was
    /// drawn first.
    ///
    /// Groups are searched left to right and abandoned as soon as something is found, which is
    /// what keeps addressing a mark cheaper than walking the figure.
    let tryFindKey (key: Key) (n: Node) : Node option =
        let rec go (n: Node) =
            match n with
            | Keyed(k, c) when k = key -> Some c
            | Group ns ->
                let mutable found = None
                let mutable i = 0

                while found.IsNone && i < ns.Length do
                    found <- go ns.[i]
                    i <- i + 1

                found
            | Transform(_, c)
            | Clip(_, c)
            | Opacity(_, c)
            | Keyed(_, c)
            | Annotated(_, c) -> go c
            | Path _
            | Text _
            | Markers _
            | Raster _ -> None

        go n

    /// Rewrite the subtree a key names, leaving the rest of the scene alone.
    ///
    /// `f` is applied to the *child* of the matching `Keyed` node and the wrapper is put back,
    /// so a rewrite cannot drop the key it was addressed by. This is what an animation holds a
    /// key for: `mapKey k (Scene.opacity 0.3)` fades one layer of one panel and touches nothing
    /// else.
    ///
    /// **Every subtree that was not rewritten is returned by reference.** That is the property
    /// worth having and not an optimisation detail: it is what makes a per-frame rewrite cost
    /// the *path* to the key rather than the figure, and what lets a structural diff of two
    /// consecutive frames stop at the first shared reference. Only the containers along that
    /// path are rebuilt.
    ///
    /// **Every** node carrying the key is rewritten, where `tryFindKey` returns only the first.
    /// The asymmetry is the honest one: "find one of them" has to pick, and "rewrite the thing
    /// named X" should not leave a second thing named X behind. On the unique keys the producer
    /// emits the two agree, and on a duplicate they each do the useful thing.
    ///
    /// Recursion stops at a match, so a duplicate key *inside* a subtree that was just replaced
    /// is not visited: rewriting the inside of something already rewritten is not a coherent
    /// request — `f` was handed that subtree and can do as it likes with it.
    let mapKey (key: Key) (f: Node -> Node) (n: Node) : Node =
        let inline same (a: Node) (b: Node) = System.Object.ReferenceEquals(a, b)

        let rec go (n: Node) =
            match n with
            | Keyed(k, c) when k = key -> Keyed(k, f c)
            | Group ns ->
                let out = Array.map go ns
                if Array.forall2 same ns out then n else Group out
            | Transform(a, c) ->
                let c' = go c
                if same c c' then n else Transform(a, c')
            | Clip(p, c) ->
                let c' = go c
                if same c c' then n else Clip(p, c')
            | Opacity(a, c) ->
                let c' = go c
                if same c c' then n else Opacity(a, c')
            | Keyed(k, c) ->
                let c' = go c
                if same c c' then n else Keyed(k, c')
            | Annotated(s, c) ->
                let c' = go c
                if same c c' then n else Annotated(s, c')
            | leaf -> leaf

        go n

    /// **The diff.** Walk both scenes together, and answer with the smallest
    /// set of keyed subtrees whose replacement turns `before` into `after`.
    ///
    /// - A **reference-equal** pair is skipped without looking inside. That is what makes a
    ///   rewrite through `mapKey` cost the path to the key rather than the scene.
    /// - A `Keyed` pair with the same key is recursed into, and so is every container whose own
    ///   fields agree (`Group` of the same length, `Transform`, `Clip`, `Opacity`, `Annotated`).
    /// - Anything else is compared structurally, and a difference replaces the **nearest
    ///   enclosing key** whole. Replacements found deeper inside that key are subsumed by it.
    ///
    /// A difference with no key above it is `Whole`. So is a replacement whose key does not
    /// occur exactly once in each scene, because `mapKey` rewrites every node carrying a key
    /// and an id addresses one element.
    ///
    /// A scene rebuilt from data shares no references with the last one, so the walk falls back
    /// to structural equality: O(scene), float arrays compared element by element. Its cost is
    /// measured by a test rather than assumed.
    let diff (before: Node) (after: Node) : Patch =
        let same (a: Node) (b: Node) = System.Object.ReferenceEquals(a, b)

        // `(replacements, dirty)`: the keyed replacements found below, and whether a difference
        // was found that no key below encloses — which the nearest key above has to absorb.
        let rec walk (a: Node) (b: Node) : (Key * Node) list * bool =
            if same a b then
                [], false
            else
                match a, b with
                | Keyed(ka, ca), Keyed(kb, cb) when ka = kb ->
                    match walk ca cb with
                    | _, true -> [ kb, cb ], false
                    | reps, false -> reps, false
                | Group xs, Group ys when xs.Length = ys.Length ->
                    let mutable reps = []
                    let mutable dirty = false
                    let mutable i = 0

                    while not dirty && i < xs.Length do
                        let r, d = walk xs.[i] ys.[i]
                        reps <- r @ reps
                        dirty <- d
                        i <- i + 1

                    (if dirty then [] else reps), dirty
                | Transform(ta, ca), Transform(tb, cb) when ta = tb -> walk ca cb
                | Clip(pa, ca), Clip(pb, cb) when pa = pb -> walk ca cb
                | Opacity(oa, ca), Opacity(ob, cb) when oa = ob -> walk ca cb
                | Annotated(sa, ca), Annotated(sb, cb) when sa = sb -> walk ca cb
                | _ -> [], a <> b

        match walk before after with
        | _, true -> Whole after
        | reps, false ->
            let reps = List.rev reps |> Array.ofList

            let occurrences (k: Key) (n: Node) =
                fold
                    (fun acc node ->
                        match node with
                        | Keyed(k', _) when k' = k -> acc + 1
                        | _ -> acc)
                    0
                    n

            if reps |> Array.forall (fun (k, _) -> occurrences k before = 1 && occurrences k after = 1) then
                Replace reps
            else
                Whole after

    /// A patch applied to the scene it was taken against. `apply (diff a b) a` draws what `b`
    /// draws, and is `b` structurally.
    let apply (patch: Patch) (before: Node) : Node =
        match patch with
        | Whole n -> n
        | Replace reps -> reps |> Array.fold (fun n (k, child) -> mapKey k (fun _ -> child) n) before

    /// Total number of nodes. A cheap sanity check in tests, and the denominator when
    /// arguing that the diff is actually O(changed).
    let count (n: Node) = fold (fun acc _ -> acc + 1) 0 n

    /// Number of *drawn primitives*, counting a batch as its element count. This is the
    /// number that predicts render cost — and the gap between it and `count` is exactly the
    /// win batching buys.
    let primitiveCount (n: Node) =
        fold
            (fun acc node ->
                match node with
                | Markers b -> acc + b.Points.Length
                | Path _
                | Text _
                | Raster _ -> acc + 1
                | _ -> acc)
            0
            n

    /// **Every line under a node trimmed on its own**: each subpath of each path cut to the
    /// fractions of its own length that `f` gives it (`PathSeg.trim`). `f` is handed the subpath's
    /// place among all the node's subpaths, counted from zero in drawing order, so a reveal can
    /// stagger them, or send a short stretch along each line, as a field's streamlines want: they
    /// are many lines in one path.
    ///
    /// Clip outlines are not trimmed: a clip is a region, not something drawn. A filled path cut
    /// open is filled as an open path is, closed by a straight line from its end to its start.
    /// Everything a trim leaves as it was is returned by reference, as `mapKey` returns it.
    let trimBy (f: int -> float * float) (n: Node) : Node =
        let index = ref 0
        let inline same (a: obj) (b: obj) = System.Object.ReferenceEquals(a, b)

        let rec go (n: Node) =
            match n with
            | Path(segs, stroke, fill, rule) ->
                let subs = PathSeg.subpaths segs

                let kept =
                    subs
                    |> Array.map (fun sub ->
                        let u0, u1 = f index.Value
                        index.Value <- index.Value + 1
                        PathSeg.trim (u0, u1) sub)

                if Array.forall2 (fun (a: PathSeg[]) (b: PathSeg[]) -> same a b) subs kept then n
                else Path(Array.concat kept, stroke, fill, rule)
            | Group ns ->
                let out = Array.map go ns
                if Array.forall2 (fun (a: Node) (b: Node) -> same a b) ns out then n else Group out
            | Transform(a, c) ->
                let c' = go c
                if same c c' then n else Transform(a, c')
            | Clip(p, c) ->
                let c' = go c
                if same c c' then n else Clip(p, c')
            | Opacity(a, c) ->
                let c' = go c
                if same c c' then n else Opacity(a, c')
            | Keyed(k, c) ->
                let c' = go c
                if same c c' then n else Keyed(k, c')
            | Annotated(s, c) ->
                let c' = go c
                if same c c' then n else Annotated(s, c')
            | leaf -> leaf

        go n

    /// **Every path under a node trimmed** to the part between `u0` and `u1` of its own length,
    /// its subpaths in order: `trim (0.0, u)` is the node drawn on as far as `u`, each path from
    /// its start to its end. A trim to (0, 1) returns the node itself. `trimBy` cuts each subpath
    /// on its own instead.
    let trim (u0: float, u1: float) (n: Node) : Node =
        let inline same (a: obj) (b: obj) = System.Object.ReferenceEquals(a, b)

        let rec go (n: Node) =
            match n with
            | Path(segs, stroke, fill, rule) ->
                let kept = PathSeg.trim (u0, u1) segs
                if same kept segs then n else Path(kept, stroke, fill, rule)
            | Group ns ->
                let out = Array.map go ns
                if Array.forall2 (fun (a: Node) (b: Node) -> same a b) ns out then n else Group out
            | Transform(a, c) ->
                let c' = go c
                if same c c' then n else Transform(a, c')
            | Clip(p, c) ->
                let c' = go c
                if same c c' then n else Clip(p, c')
            | Opacity(a, c) ->
                let c' = go c
                if same c c' then n else Opacity(a, c')
            | Keyed(k, c) ->
                let c' = go c
                if same c c' then n else Keyed(k, c')
            | Annotated(s, c) ->
                let c' = go c
                if same c c' then n else Annotated(s, c')
            | leaf -> leaf

        go n

    /// Drop subtrees that draw nothing. Worth running before diffing: an empty group compares
    /// unequal to a missing one, and generators produce plenty of both.
    let rec prune (n: Node) : Node =
        match n with
        | Group ns ->
            let kept = ns |> Array.map prune |> Array.filter (fun c -> c <> empty)
            if kept.Length = 0 then empty else Group kept
        | Transform(a, c) ->
            match prune c with
            | c when c = empty -> empty
            | c -> Transform(a, c)
        | Clip(p, c) ->
            match prune c with
            | c when c = empty -> empty
            | c -> Clip(p, c)
        // **`Opacity(0.0, _)` is not pruned**, and the temptation to prune it is a trap an
        // animation walks straight into. A group fading in from zero would have its whole subtree
        // vanish at t = 0 and reappear at the next frame, so the node count would change between
        // two frames that differ only in a float — which is exactly the diff instability keyed
        // diffing exists to prevent. `prune` drops what *cannot* draw; a transparent subtree is one
        // that is not drawing *yet*.
        | Opacity(a, c) ->
            match prune c with
            | c when c = empty -> empty
            | c -> Opacity(a, c)
        | Keyed(k, c) ->
            match prune c with
            | c when c = empty -> empty
            | c -> Keyed(k, c)
        | Annotated(s, c) ->
            match prune c with
            | c when c = empty -> empty
            | c -> Annotated(s, c)
        | Path(segs, _, _, _) when segs.Length = 0 -> empty
        | Markers b when b.Points.Length = 0 -> empty
        // Both forms must be empty before a run is dropped. Testing `Text` alone would delete
        // every TeX-only run — a run whose `Text` fallback was left blank still draws on a
        // typesetting backend, and pruning it here would make it vanish from that backend only,
        // which is the worst possible shape for the bug.
        | Text t when
            System.String.IsNullOrEmpty t.Text
            && t.Tex |> Option.forall System.String.IsNullOrEmpty
            ->
            empty
        | leaf -> leaf
