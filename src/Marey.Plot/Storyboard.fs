namespace Marey

open Microsoft.FSharp.Data.UnitSystems.SI.UnitSymbols

// ======================================================================================
// THE STORYBOARD
//
// The shape it was first sketched in:
//
//     let! axes  = draw (Axes.cartesian xScale yScale) |> over 0.8<s>
//     let! curve = draw (Plot.line data)               |> over 1.2<s>
//     do! parallel' [ curve |> morphTo (Plot.line data2) |> over 2.0<s>
//                     axes  |> zoomTo (0.0<m>, 5.0<m>)   |> over 2.0<s> ]
//     do! highlight curve.[42] |> over 0.6<s>
//
// The shape survives; three of the nouns moved, and each move is a sentence about the library
// rather than a rename.
//
// **There is no `Axes.cartesian`, and it takes a `let!` with it.** A `Figure` carries its own
// axes, scales, theme and legend, so there is nothing to draw separately and nothing to bind.
// The block gets shorter, which is the sign the nouns are right. `zoomTo` is `zoomToX`/`zoomToY`
// — the still version is `Chart.withXDomain`, and naming the axis in the function name is that
// spelling.
//
// **`morphTo` interpolates the data, not the drawn geometry** — and that is a finding, not a
// convenience. A `Figure` carries its own scales, so two figures are two coordinate systems:
// morphing a's path into b's path would put half of a's geometry on b's axes, and the tick
// labels would be telling the truth about neither. Interpolating the *series* instead —
// `Erase.tweenSeries` — leaves a real `Figure` at every instant, whose domain, ticks and unit
// prefix are all derived from the numbers actually being shown. `Morph.paths` is still the right
// tool one layer down, for two paths in one coordinate system.
//
// **`highlight curve.[42]` needs a scatter, though the sketch highlights a line.** A line is one
// `Path`: point 42 has no node, and splitting a polyline in three changes the joins between the
// pieces rather than naming one of them. Batching is what makes a mark addressable at all, and
// `Markers` is the node that batches. So the example scatters, which is what the sentence meant
// — highlighting a *datum* is a scatter's idea.
//
// ### What `let!` binds, and why it is not the animation
//
// A `Handle`: a `Key`, plus the duration it was introduced over. Not an `Anim<Node>` — the sketch
// uses `curve` twice after binding it, both times to refer to something already on stage, and a
// handle that was the animation would make `morphTo` composition rather than reference. The IR
// resolves this tension the same way: the handle is a *name*, the scene is a *value*, and the
// storyboard is a function from time to a scene in which that name resolves.
//
// The duration is not decoration. It is every verb's **default**: `do! highlight curve.[42]`
// with no `over` runs for as long as `curve` took to arrive. A default that comes from the
// storyboard beats a constant chosen in this file.
//
// ### What the block accumulates
//
// Not *"a writer monad accumulating `Anim<Scene>` under `andThen`/`map2`"*: it cannot be.
// `Anim.andThen a b` reaches `b` with no knowledge of `a`, so the second step of a storyboard
// would draw its own contribution on an empty stage and everything drawn before it would
// vanish. The accumulator is `Anim<Stage -> Stage>` — an animation of *what the stage becomes*
// — and sequential composition threads the first act's final stage into the second:
//
//     andThen act1 (Anim.map (fun g -> g << act1.At act1.Duration) act2)
//
// Parallel composition is then `Anim.map2 (>>)` with nothing added, which is the part that
// makes this worth doing: `map2`'s duration is the maximum and `At`'s clamp makes the shorter
// branch *hold its final value* through the tail. That is exactly what a storyboard wants from
// `parallel'`, and it is inherited rather than re-implemented.
// ======================================================================================

/// What is on stage at one instant.
///
/// One figure at a time, deliberately. The library already spells "two charts on one surface"
/// (`Chart.beside`, `Chart.above`, `Chart.facet`) and it spells it as *one* `Figure` with two
/// panels; a second composition mechanism inside the storyboard would be a second layout
/// system, and the keys are rooted at `figure`, so two figures on one stage would answer to
/// the same names. A storyboard that shows two things shows a two-panel figure.
///
/// `Edits` are rewrites applied to the compiled scene, each naming the subtree it changes.
/// They are functions, which is the one place in this library where that is allowed: closures
/// stay out of the *scene*, because a scene is a value that has to diff and compare. A
/// stage is neither — it is the storyboard's own intermediate, thrown away one frame later. A
/// closed `Edit` union would be a second IR, and the constraint on the IR is that it does not
/// grow to fit whatever arrives.
[<NoComparison; NoEquality>]
type Stage =
    { Figure: Figure option
      Edits: (Key * (Node -> Node))[]
      /// Where the frame camera looks (`Storyboard.cameraTo`, `focus`, `cameraReset`): resolved
      /// against each frame's layout, after the edits, as one magnification of the whole frame.
      /// `Camera.frame`, the whole frame as laid out, until a camera verb moves it.
      Camera: Camera }

/// **Where the frame camera looks**, as the storyboard states it: the whole frame, a rectangle of
/// a panel's data, a key's bounds with a margin, or a stage of a move between two of these. A
/// statement, not a rectangle: the rectangle on the page is found per frame, in the frame's
/// layout, so a camera on a moving part follows it.
and [<NoComparison; NoEquality>] Camera =
    internal
    | CameraFrame
    | CameraOnData of scope: Key * x: (float * float) * y: (float * float)
    | CameraOnKey of key: Key * margin: float
    | CameraBetween of from: Camera * until: Camera * u: float

/// The frame camera's values.
[<RequireQualifiedAccess>]
module Camera =

    /// The whole frame, as laid out: no camera.
    let frame: Camera = CameraFrame

/// The storyboard's stage: what is on it at an instant.
[<RequireQualifiedAccess>]
module Stage =

    /// Nothing drawn yet. Every storyboard starts here.
    let empty: Stage = { Figure = None; Edits = [||]; Camera = CameraFrame }


/// Which mark a handle names: a row of the layer, or — when the data supplied keys — the
/// datum with that key, wherever it sits.
[<RequireQualifiedAccess>]
type internal MarkRef =
    | Row of int
    | Datum of string

/// A name for something on stage, and the duration it arrived over.
[<NoComparison>]
type Handle =
    internal
        { /// The subtree this handle names.
          Key: Key

          /// How long it was introduced over. The default duration of every verb applied to it,
          /// which is what stops those verbs needing a constant of their own.
          Introduced: float<s>

          /// The layer `.[i]` counts marks within. `None` when there is no single layer to count
          /// in — a figure with two scatters has two mark 42s and this refuses to guess.
          MarkLayer: Key option

          /// The layer and mark this handle names, when it names one **mark** rather than a
          /// subtree. What `highlight` needs, and what tells `curve.[42]` apart from `curve`.
          Mark: (Key * MarkRef) option

          /// The keys of `MarkLayer`'s rows when it was drawn, or empty when its data
          /// supplied none. With keys, `curve.[42]` names the datum that was row 42, and keeps
          /// naming it after a morph has moved it.
          MarkKeys: string[]

          /// The figure the handle was drawn or staged from, which `h.Layer "name"` finds a
          /// layer in. `None` for a handle made by hand.
          Cast: Figure option }

    /// **`h.Layer "F"`** — the layer named `F` (`Chart.withName`) in the figure this handle was
    /// drawn or staged from, within the subtree it names: what `reveal`, `drawOn`, `moveBy`,
    /// `indicate` and the other verbs then act on alone. A name no layer has, or two have, is
    /// refused, listing the names there are.
    member this.Layer(name: string) : Handle =
        match this.Cast with
        | None -> invalidOp "Marey: this handle was not drawn from a figure, so it has no layers to name. Use the handle `draw` or `stage` returns."
        | Some fig ->
            let found =
                [| for p in fig.Panels do
                       let pk = Keys.panel p.Row p.Col

                       for i in 0 .. p.Layers.Length - 1 do
                           let lk = Keys.layer pk i

                           if Keys.covers this.Key lk && p.Layers.[i].Name = name then
                               yield lk, p.Layers.[i] |]

            match found with
            | [| lk, l |] ->
                { this with
                    Key = lk
                    MarkLayer = (match l.Geom with GeomPoint -> Some lk | _ -> None)
                    Mark = None
                    MarkKeys = (match l.Geom with GeomPoint -> l.RowKeys | _ -> [||]) }
            | [||] ->
                let names =
                    fig.Panels |> Array.collect (fun p -> p.Layers |> Array.map (fun l -> l.Name)) |> Array.filter (fun n -> n <> "") |> Array.distinct

                invalidArg "name" (sprintf "Marey: no layer is named '%s' here; the named layers are [%s]. Name one with Chart.withName." name (String.concat "; " names))
            | many -> invalidArg "name" (sprintf "Marey: %d layers are named '%s'; a handle names one." many.Length name)

    /// **`h.Part "lhs"`** — the part `\mpart{lhs}{…}` of the formula this handle names: of a
    /// formula layer's one formula (`h.Layer "euler"`), or inside the part this handle names
    /// already (`(h.Part "lhs").Part "exp"`). What `write`, `indicate`, `morphTo` and the other
    /// verbs then act on alone. Parts are nodes when the figure is compiled with a typesetter;
    /// with none, a formula is its plain text and a part names nothing drawn.
    member this.Part(name: string) : Handle =
        if not (Tex.isPartName name) then
            invalidArg "name" (sprintf "Marey: '%s' cannot name a part: a part's name is ASCII letters, digits, '_', '.' and '-'." name)

        let formulaRows =
            match this.Cast with
            | None -> None
            | Some fig ->
                fig.Panels
                |> Array.tryPick (fun p ->
                    let pk = Keys.panel p.Row p.Col

                    p.Layers
                    |> Array.indexed
                    |> Array.tryPick (fun (i, l) ->
                        match l.Geom with
                        | GeomFormula(sources, _, _, _) when Keys.layer pk i = this.Key -> Some sources.Length
                        | _ -> None))

        match formulaRows with
        | Some 1 -> { this with Key = Keys.part (Keys.mark this.Key 0) name; MarkLayer = None; Mark = None; MarkKeys = [||] }
        | Some n -> invalidOp (sprintf "Marey: this layer sets %d formulas, so a part of one is ambiguous; name the row: h.Part(row, \"%s\")." n name)
        | None -> { this with Key = Keys.part this.Key name; MarkLayer = None; Mark = None; MarkKeys = [||] }

    /// **`h.Part(2, "lhs")`** — the part `lhs` of the formula in row 2 of the formula layer this
    /// handle names.
    member this.Part(row: int, name: string) : Handle =
        if not (Tex.isPartName name) then
            invalidArg "name" (sprintf "Marey: '%s' cannot name a part: a part's name is ASCII letters, digits, '_', '.' and '-'." name)

        { this with Key = Keys.part (Keys.mark this.Key row) name; MarkLayer = None; Mark = None; MarkKeys = [||] }

    /// **`curve.[42]`** — the storyboard's most quotable line, and the one batching makes
    /// structurally impossible without addressing. It resolves to `Keys.mark`'s spelling of row 42
    /// of the layer this handle counts in; addressing it is what splits that layer's `MarkerBatch`
    /// three ways.
    ///
    /// The row is the datum's **original** row, not its position among the drawn marks. A
    /// non-finite point earlier in the series is not drawn, and counting drawn marks would
    /// name a different datum from that point on — a defect the addressing rule forbids and
    /// `Geom.compileFor` obeys.
    member this.Item
        with get (row: int): Handle =
            match this.MarkLayer with
            | Some _ when this.MarkKeys.Length > 0 ->
                if row < 0 || row >= this.MarkKeys.Length then
                    invalidArg "row" (sprintf "Marey: the scatter drawn has %d rows; there is no row %d." this.MarkKeys.Length row)

                this.[this.MarkKeys.[row]]
            | Some layer ->
                { this with
                    Key = Keys.mark layer row
                    Mark = Some(layer, MarkRef.Row row) }
            | None ->
                invalidOp
                    "Marey: this handle does not name a single scatter, so mark 42 is ambiguous. Only a layer drawn with GeomPoint has addressable marks."

    /// **`curve.["Bern"]`** — the mark whose datum has this key. It names the datum rather
    /// than a row, so it stays on the same station when an earlier one is filtered out. Needs a
    /// scatter whose data supplied keys (`Chart.withKeys`, or `key` in the encoding block).
    member this.Item
        with get (key: string): Handle =
            match this.MarkLayer with
            | Some layer when this.MarkKeys.Length > 0 ->
                { this with
                    Key = Keys.datum layer key
                    Mark = Some(layer, MarkRef.Datum key) }
            | Some _ ->
                invalidOp
                    "Marey: this scatter's rows have no keys, so a mark cannot be named by one. Give them keys with `Chart.withKeys` or `key` in the encoding block, or name the row: `curve.[42]`."
            | None ->
                invalidOp
                    "Marey: this handle does not name a single scatter, so a mark is ambiguous. Only a layer drawn with GeomPoint has addressable marks."


/// The CE's value. A function from the stage a story starts on to whatever it binds and
/// an animation of what the stage becomes.
[<NoComparison; NoEquality>]
type Story<'a> = internal Story of (Stage -> 'a * Anim<Stage -> Stage> * OutlineStep list)

/// **One step of a storyboard, as a timeline shows it** (`Storyboard.outline`): the verb, the
/// keys it acts on, when it starts and how long it runs, in seconds from the story's start.
and [<NoComparison>] OutlineStep =
    { Verb: string
      Keys: Key[]
      Start: float<s>
      Duration: float<s> }

/// A step whose duration has not been chosen yet. `over` chooses it; the CE uses `Default`
/// when it is not written, and `Default` is the handle's own introduction.
[<NoComparison; NoEquality>]
type Step<'a> =
    internal
        { Default: float<s>
          Build: float<s> -> Story<'a> }


/// **How each kind of layer is drawn on**: a rewrite of the layer's compiled subtree for a fraction
/// `u` of the reveal. Chosen by the layer's geom, read from the figure on stage, because the subtree
/// alone does not say whether a path is a series in data order or a contour.
[<RequireQualifiedAccess>]
module internal Reveal =

    let private clamp (u: float) = if u < 0.0 then 0.0 elif u > 1.0 then 1.0 else u

    /// Piece `i` of `n`'s own fraction when the whole is at `u` and each piece starts `lag` of a
    /// piece's duration after the one before (0: all together; 1: one after another).
    let staggered (lag: float) (n: int) (i: int) (u: float) =
        if n <= 1 || lag <= 0.0 then clamp u else clamp (u * (1.0 + lag * float (n - 1)) - lag * float i)

    /// A rewrite of every node under `n`, keeping what it leaves alone by reference.
    let rec private mapLeaves (f: Node -> Node) (n: Node) : Node =
        let inline same (a: obj) (b: obj) = System.Object.ReferenceEquals(a, b)

        match n with
        | Group ns ->
            let out = Array.map (mapLeaves f) ns
            if Array.forall2 (fun (a: Node) (b: Node) -> same a b) ns out then n else Group out
        | Transform(a, c) -> Transform(a, mapLeaves f c)
        | Clip(p, c) -> f (Clip(p, mapLeaves f c))
        | Opacity(a, c) -> Opacity(a, mapLeaves f c)
        | Keyed(k, c) -> Keyed(k, mapLeaves f c)
        | Annotated(s, c) -> Annotated(s, mapLeaves f c)
        | leaf -> f leaf

    /// The subpaths of a path, each its own array.
    let subpaths (segs: PathSeg[]) : PathSeg[][] = PathSeg.subpaths segs

    // ---- Data order ---------------------------------------------------------------------

    /// A line drawn in **data order** as far as `u` of its travel along x: the points in the order
    /// they were given, cut where the summed |Δx| reaches `u` of its total, the cut point
    /// interpolated on its segment. A jump between runs (a gap in the data) takes its x travel too
    /// and draws nothing. A path with curves in it, or with no x travel at all, is cut by arc length.
    let dataOrder (u: float) (segs: PathSeg[]) : PathSeg[] =
        let curved = segs |> Array.exists (function CubicTo _ | ClosePath -> true | _ -> false)
        let pointOf (s: PathSeg) = match s with MoveTo p | LineTo p -> p | CubicTo(_, _, p) -> p | ClosePath -> { X = 0.0<nd>; Y = 0.0<nd> }

        let total =
            let mutable acc = 0.0

            for i in 1 .. segs.Length - 1 do
                acc <- acc + abs (float ((pointOf segs.[i]).X - (pointOf segs.[i - 1]).X))

            acc

        if curved || not (total > 0.0) then
            PathSeg.trim (0.0, u) segs
        elif u >= 1.0 then
            segs
        elif u <= 0.0 then
            [||]
        else
            let target = u * total
            let out = ResizeArray<PathSeg>()
            let mutable at = 0.0
            let mutable i = 0
            let mutable go = true

            if segs.Length > 0 then
                out.Add(MoveTo(pointOf segs.[0]))

            i <- 1

            while go && i < segs.Length do
                let p = pointOf segs.[i - 1]
                let q = pointOf segs.[i]
                let dx = abs (float (q.X - p.X))

                if at + dx <= target then
                    out.Add segs.[i]
                    at <- at + dx
                    i <- i + 1
                else
                    match segs.[i] with
                    | LineTo _ ->
                        let f = (target - at) / dx
                        out.Add(LineTo { X = p.X + (q.X - p.X) * f; Y = p.Y + (q.Y - p.Y) * f })
                    | _ -> ()

                    go <- false

            // A run whose only point is the last MoveTo draws nothing; drop it.
            match out.Count with
            | n when n > 0 && (match out.[n - 1] with MoveTo _ -> true | _ -> false) -> out.RemoveAt(n - 1)
            | _ -> ()

            out.ToArray()

    /// Every series path under `n` drawn on in data order.
    let lines (u: float) (n: Node) : Node =
        n
        |> mapLeaves (function
            | Path(segs, s, f, r) -> Path(dataOrder u segs, s, f, r)
            | other -> other)

    /// The points of every path under `n`, for its extent.
    let private bounds (n: Node) =
        Scene.fold
            (fun (x0, x1, y0, y1) node ->
                match node with
                | Path(segs, _, _, _) ->
                    segs
                    |> Array.fold
                        (fun (x0, x1, y0, y1) s ->
                            match s with
                            | MoveTo p
                            | LineTo p
                            | CubicTo(_, _, p) -> min x0 (float p.X), max x1 (float p.X), min y0 (float p.Y), max y1 (float p.Y)
                            | ClosePath -> x0, x1, y0, y1)
                        (x0, x1, y0, y1)
                | _ -> x0, x1, y0, y1)
            (infinity, -infinity, infinity, -infinity)
            n

    /// A band revealed in data order: clipped to the part of the panel the data has crossed by
    /// `u`, swept the way the band's first edge runs.
    let sweep (u: float) (n: Node) : Node =
        let x0, x1, y0, y1 = bounds n

        if not (x1 >= x0) then
            n
        else
            let forward =
                n
                |> Scene.fold
                    (fun acc node ->
                        match acc, node with
                        | None, Path(segs, _, _, _) when segs.Length >= 2 ->
                            match segs.[0], segs.[1] with
                            | MoveTo p, LineTo q -> Some(q.X >= p.X)
                            | _ -> acc
                        | _ -> acc)
                    None
                |> Option.defaultValue true

            let u = clamp u
            let edge = if forward then x0 + (x1 - x0) * u else x1 - (x1 - x0) * u
            let lo, hi = if forward then x0 - 1.0, edge else edge, x1 + 1.0
            let v (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }
            Clip([| MoveTo(v lo (y0 - 1.0)); LineTo(v hi (y0 - 1.0)); LineTo(v hi (y1 + 1.0)); LineTo(v lo (y1 + 1.0)); ClosePath |], n)

    /// Marks in data order, each appearing whole: of every path the first subpaths, of the
    /// marker batches and the text runs the first marks counted across them. The `i`-th of `n`
    /// appears once the reveal is `i / (n - 1)` of the way, so marks spread evenly along x arrive
    /// with a line drawn over them, and none shows before the reveal starts.
    let marks (u: float) (n: Node) : Node =
        let u = clamp u
        let markers, texts =
            Scene.fold
                (fun (m, t) node ->
                    match node with
                    | Markers b -> m + b.Points.Length, t
                    | Text _ -> m, t + 1
                    | _ -> m, t)
                (0, 0)
                n

        let shown (total: int) =
            if u <= 0.0 then 0
            elif total <= 1 then total
            else min total (int (floor (u * float (total - 1))) + 1)
        let keepMarks = shown markers
        let keepTexts = shown texts
        let seenMarks = ref 0
        let seenTexts = ref 0

        n
        |> mapLeaves (function
            | Path(segs, s, f, r) ->
                let subs = subpaths segs
                Path(Array.concat subs.[.. shown subs.Length - 1], s, f, r)
            | Markers b ->
                let first = seenMarks.Value
                seenMarks.Value <- first + b.Points.Length
                let k = max 0 (min b.Points.Length (keepMarks - first))
                if k = b.Points.Length then Markers b else Markers { b with Points = b.Points.[.. k - 1] }
            | Text t ->
                seenTexts.Value <- seenTexts.Value + 1
                if seenTexts.Value <= keepTexts then Text t else Scene.empty
            | other -> other)

    // ---- Bars ---------------------------------------------------------------------------

    /// A bar as the compiler draws it: four corners, the first two on the baseline, closed.
    let private bar (sub: PathSeg[]) =
        match sub with
        | [| MoveTo a; LineTo b; LineTo c; LineTo d; ClosePath |] -> Some(a, b, c, d)
        | _ -> None

    /// Bars grown from their baselines, the `i`-th of `n` starting `lag` of a bar's time after the
    /// one before. Their outlines as clips grow with them, so a hatching stays inside its bar.
    let bars (lag: float) (u: float) (n: Node) : Node =
        let count =
            Scene.fold
                (fun acc node ->
                    match node with
                    | Path(segs, _, _, _) -> acc + (subpaths segs |> Array.filter (bar >> Option.isSome) |> Array.length)
                    | _ -> acc)
                0
                n

        let next = ref 0

        let grow (segs: PathSeg[]) (counted: bool) =
            let mutable i = next.Value

            let out =
                subpaths segs
                |> Array.collect (fun sub ->
                    match bar sub with
                    | Some(a, b, c, d) ->
                        let g = staggered lag count i u
                        i <- i + 1

                        if g <= 0.0 then
                            [||]
                        elif g >= 1.0 then
                            sub
                        else
                            [| MoveTo a; LineTo b; LineTo(b + (c - b) * g); LineTo(a + (d - a) * g); ClosePath |]
                    | None -> sub)

            if counted then next.Value <- i
            out

        // A clip's outline is the same bars as the path inside it, so it is grown with the same
        // stagger and does not advance the count.
        n
        |> mapLeaves (function
            | Path(segs, s, f, r) -> Path(grow segs true, s, f, r)
            | Clip(p, c) ->
                let before = next.Value
                // The child was rewritten first; rewind to grow the outline in step with it.
                next.Value <- max 0 (before - (subpaths p |> Array.filter (bar >> Option.isSome) |> Array.length))
                let p' = grow p true
                next.Value <- before
                Clip(p', c)
            | other -> other)

    // ---- Outlines -----------------------------------------------------------------------

    /// Drawn by arc length: every stroked subpath trimmed to its own fraction, staggered by `lag`
    /// across the layer; a closed shape's fill faded in over the last fifth once its border is
    /// drawn; markers and text faded in over that fifth too. A path that is only filled fades in
    /// over the last fifth when `shapes` is false (an arrowhead at the end of its line), over the
    /// whole reveal when it is true (a tile has no border to wait for).
    let outlines (shapes: bool) (lag: float) (u: float) (n: Node) : Node =
        let u = clamp u
        let border = clamp (u / 0.8)
        let fill = clamp ((u - 0.8) / 0.2)

        let count =
            Scene.fold
                (fun acc node ->
                    match node with
                    | Path(segs, Some _, _, _) -> acc + (subpaths segs).Length
                    | _ -> acc)
                0
                n

        let next = ref 0

        let trimmed (segs: PathSeg[]) =
            subpaths segs
            |> Array.collect (fun sub ->
                let g = staggered lag count next.Value border
                next.Value <- next.Value + 1
                PathSeg.trim (0.0, g) sub)

        n
        |> mapLeaves (function
            | Path(segs, Some s, None, r) -> Path(trimmed segs, Some s, None, r)
            | Path(segs, Some s, Some f, r) -> Group [| Scene.opacity fill (Path(segs, None, Some f, r)); Path(trimmed segs, Some s, None, r) |]
            | Path(_, None, Some _, _) as p -> Scene.opacity (if shapes then u else fill) p
            | Markers _ as m -> Scene.opacity fill m
            | Text _ as t -> Scene.opacity fill t
            | other -> other)

    /// **Written**, as a hand writes a formula: every filled outline (a glyph, a fraction bar)
    /// stroked on along its length in its own fill's paint, one after another by `lag`, over the
    /// first four fifths, and then filled over the last fifth as the stroke fades; plain text fades in over that
    /// fifth. Finished, it is the node as it was.
    let write (lag: float) (u: float) (n: Node) : Node =
        let u = clamp u

        if u >= 1.0 then
            n
        else
            let border = clamp (u / 0.8)
            let fill = clamp ((u - 0.8) / 0.2)

            let count =
                Scene.fold
                    (fun acc node ->
                        match node with
                        | Path(segs, None, Some _, _) -> acc + (subpaths segs).Length
                        | _ -> acc)
                    0
                    n

            let next = ref 0

            let trimmed (segs: PathSeg[]) =
                subpaths segs
                |> Array.collect (fun sub ->
                    let g = staggered lag count next.Value border
                    next.Value <- next.Value + 1
                    PathSeg.trim (0.0, g) sub)

            let pen (paint: Paint) : Stroke =
                { Paint = paint
                  Width = 0.6<px>
                  Dash = [||]
                  DashOffset = 0.0<px>
                  Cap = Round
                  Join = RoundJoin
                  MiterLimit = 4.0 }

            n
            |> mapLeaves (function
                | Path(segs, None, Some f, r) ->
                    Group [| Scene.opacity fill (Path(segs, None, Some f, r)); Scene.opacity (1.0 - fill) (Path(trimmed segs, Some(pen f), None, r)) |]
                | Text _ as t -> Scene.opacity fill t
                | other -> other)

    /// The reveal a layer drawing `geom` gets, as a function of the fraction.
    let ofGeom (lag: float) (geom: Geom) : float -> Node -> Node =
        match geom with
        | GeomLine
        | GeomStep _ -> lines
        | GeomArea _
        | GeomRibbon _ -> sweep
        | GeomPoint
        | GeomStem _
        | GeomErrorY _
        | GeomErrorX _
        | GeomText _ -> marks
        | GeomBar _
        | GeomBarOn _ -> bars lag
        | GeomSegment _
        | GeomRule(RuleH _ | RuleV _ | RuleThrough _)
        | GeomField(_, (FieldContours _ | FieldContoursLabelled _ | FieldStreamlines _ | FieldQuiver _ | FieldDirections))
        | GeomTri(_, (FieldContours _ | FieldContoursLabelled _)) -> outlines false lag
        | GeomRect _
        | GeomPolygon _
        | GeomBox _
        | GeomViolin _
        // A shape is created: its border by arc length, its fill over the last fifth. An arc or
        // an open outline has no fill and is only drawn on.
        | GeomShape _ -> outlines true lag
        // A mark is drawn on by arc length, its heads and its text over the last fifth.
        | GeomMark _ -> outlines false lag
        // A formula is written.
        | GeomFormula _ -> write lag
        | _ -> fun u n -> Scene.opacity u n

/// The storyboard.
///
/// **Meant to be opened.** `scene { let! curve = draw fig |> over 1.2<s> }` is the shape the
/// storyboard is written in and `Storyboard.draw fig |> Storyboard.over 1.2<s>` is not, so this
/// module is not `RequireQualifiedAccess` and the names inside it are chosen to survive an `open`.
///
/// ```fsharp
/// open Marey
/// open Marey.Storyboard
///
/// let intro =
///     scene {
///         let! curve = draw (Chart.scatterIn U.second U.metre t y) |> over 1.2<s>
///         do! wait 0.5<s>
///         do! parallel' [ curve |> morphTo grown |> over 2.0<s>
///                         curve |> zoomToX (0.0, 5.0) |> over 2.0<s> ]
///         do! highlight curve.[42] |> over 0.6<s>
///     }
///
/// let anim = animate 32 (Chart.size 640.0 400.0) intro
/// ```
module Storyboard =

    let private unwrap (Story f) = f

    /// A step's story, told: one outline entry for the verb, starting where the step starts.
    let private told (verb: string) (key: Key) (d: float<s>) (f: Stage -> 'a * Anim<Stage -> Stage>) : Story<'a> =
        Story(fun s0 ->
            let a, act = f s0
            a, act, [ { Verb = verb; Keys = [| key |]; Start = 0.0<s>; Duration = d } ])

    let private identity: Stage -> Stage = id

    // ---- The monad -------------------------------------------------------------------------

    let private ret (v: 'a) : Story<'a> =
        Story(fun _ -> v, Anim.constant identity, [])

    /// Sequential composition, and the whole of why the accumulator is a *function* of the
    /// stage: `act2` is reached having already been composed with where `act1` left the stage.
    let private bind (m: Story<'a>) (f: 'a -> Story<'b>) : Story<'b> =
        Story(fun s0 ->
            let a, act1, told1 = unwrap m s0
            // Evaluated once, not per frame. The stage a step *ends* on is static — which
            // figure is on stage and which edits stand does not depend on the clock, only the
            // numbers inside them do.
            let after = act1.At act1.Duration
            let b, act2, told2 = unwrap (f a) (after s0)
            let later = told2 |> List.map (fun e -> { e with Start = e.Start + act1.Duration })
            b, Anim.andThen act1 (Anim.map (fun g -> g << after) act2), told1 @ later)

    /// The builder behind `scene { … }`.
    [<Sealed>]
    type Builder() =
        member _.Bind(m: Story<'a>, f: 'a -> Story<'b>) : Story<'b> = bind m f

        /// `let! x = draw fig` with no `over`: the step takes its own default.
        member _.Bind(s: Step<'a>, f: 'a -> Story<'b>) : Story<'b> = bind (s.Build s.Default) f

        member _.Return(v: 'a) : Story<'a> = ret v
        member _.ReturnFrom(m: Story<'a>) : Story<'a> = m
        member _.ReturnFrom(s: Step<'a>) : Story<'a> = s.Build s.Default
        member _.Zero() : Story<unit> = ret ()
        member _.Delay(f: unit -> Story<'a>) : Story<'a> = Story(fun s -> unwrap (f ()) s)
        member _.Combine(a: Story<unit>, b: Story<'a>) : Story<'a> = bind a (fun () -> b)

    /// The storyboard CE.
    let scene = Builder()

    // ---- Timing ----------------------------------------------------------------------------

    /// **`draw fig |> over 1.2<s>`** — how long a step takes.
    let over (d: float<s>) (step: Step<'a>) : Story<'a> = step.Build d

    /// Hold the stage. The one verb that is a `Story` rather than a `Step`, because a wait
    /// with no duration is not a wait.
    let wait (d: float<s>) : Story<unit> =
        Story(fun _ -> (), Anim.ofSeconds d (fun _ -> identity), [])

    /// **Reparameterise a step's clock.** `|> ease Ease.cubicInOut`, and `Anim.ease` with
    /// nothing added — so the result of `f` is **not** clamped here either, and an easing
    /// that leaves `[0, 1]` reaches the interpolation underneath and extrapolates. A morph eased
    /// with `Ease.backOut` overshoots its target and settles back onto it.
    let ease (f: float -> float) (story: Story<'a>) : Story<'a> =
        Story(fun s0 ->
            let a, act, told = unwrap story s0
            a, Anim.ease f act, told)

    /// Run every branch from the same starting stage, at the same time.
    ///
    /// The duration is the longest branch and the short ones **hold their final state** —
    /// which is `Anim.map2`'s rule, not a rule invented here. `At` clamps the seek so that a
    /// component reached past its end gives its last frame, and that is exactly what a
    /// storyboard means by "the fade finished while the zoom was still going".
    ///
    /// Branches compose left to right, onto the stage as it stands, so two branches that write
    /// the same property end with the later one's answer. The common case — a morph beside a zoom —
    /// composes: the morph writes each layer's values and the zoom writes its domain. They meet
    /// on the domain, because a morph's domain follows its own data, and there the later branch
    /// wins. Order the pair the way you want that read.
    let parallel' (branches: Story<unit> list) : Story<unit> =
        Story(fun s0 ->
            let runs = branches |> List.map (fun b -> unwrap b s0)
            let acts = runs |> List.map (fun (_, act, _) -> act)
            let told = runs |> List.collect (fun (_, _, t) -> t)

            (), acts |> List.fold (fun acc a -> Anim.map2 (fun f g -> f >> g) acc a) (Anim.constant identity), told)

    // ---- Reading the stage -----------------------------------------------------------------

    let private markLayerOf (fig: Figure) : (Key * string[]) option =
        let candidates =
            [| for p in fig.Panels do
                   for i in 0 .. p.Layers.Length - 1 do
                       match p.Layers.[i].Geom with
                       | GeomPoint -> yield Keys.layer (Keys.panel p.Row p.Col) i, p.Layers.[i].RowKeys
                       | _ -> () |]

        if candidates.Length = 1 then Some candidates.[0] else None

    let private onStage (what: string) (s: Stage) : Figure =
        match s.Figure with
        | Some f -> f
        | None -> invalidOp (sprintf "Marey: %s needs something on stage — `draw` first." what)

    /// Every layer the key covers, each with its own key. `Keys.covers` is a segment-wise
    /// prefix test, so a figure key covers everything, a panel key covers that panel, and a
    /// layer key covers exactly itself — which makes this both the scope walk and the lookup.
    let private layersIn (scope: Key) (fig: Figure) : (Key * Layer)[] =
        [| for p in fig.Panels do
               let pk = Keys.panel p.Row p.Col

               for i in 0 .. p.Layers.Length - 1 do
                   let lk = Keys.layer pk i

                   if Keys.covers scope lk then
                       yield lk, p.Layers.[i] |]

    /// The layer another figure holds at the same address, if it holds one. `layersIn` with a
    /// layer key covers exactly that layer, so this is a lookup written as a scope.
    let private counterpart (other: Figure) (lk: Key) : Layer option =
        layersIn lk other |> Array.tryHead |> Option.map snd

    /// Rewrite every layer the key covers. The one traversal `morphTo`, `zoomTo` and
    /// `highlight` share.
    let private overLayers (scope: Key) (f: Key -> Layer -> Layer) (fig: Figure) : Figure =
        { fig with
            Panels =
                fig.Panels
                |> Array.map (fun p ->
                    let pk = Keys.panel p.Row p.Col

                    { p with
                        Layers =
                            p.Layers
                            |> Array.mapi (fun i l ->
                                let lk = Keys.layer pk i
                                if Keys.covers scope lk then f lk l else l) }) }

    // ---- The verbs -------------------------------------------------------------------------

    /// Put a figure on stage and reveal it over the step's duration.
    ///
    /// Replaces whatever was there — see `Stage` on why there is one. A zero-duration draw is
    /// a cut: the figure is simply there, at full opacity, on the first frame.
    let draw (fig: Figure) : Step<Handle> =
        { Default = 0.0<s>
          Build =
            fun d ->
                told "draw" Keys.figure d (fun _ ->
                    let marks = markLayerOf fig

                    { Key = Keys.figure
                      Introduced = d
                      MarkLayer = marks |> Option.map fst
                      Mark = None
                      MarkKeys = marks |> Option.map snd |> Option.defaultValue [||]
                      Cast = Some fig },

                    Anim.ofFraction d (fun u ->
                        fun s ->
                            { s with
                                Figure = Some fig
                                // A completed reveal contributes *nothing*, rather than an
                                // `Opacity(1.0, _)` that would sit over the figure for the rest
                                // of the storyboard and make a drawn frame structurally unlike
                                // the same figure rendered on its own. The camera stays where
                                // it was: a cut is not a camera move.
                                Edits =
                                  if d > 0.0<s> && u < 1.0 then
                                      [| Keys.figure, Scene.opacity u |]
                                  else
                                      [||] })) }

    /// The stage without what earlier steps left standing on these keys — a `fadeOut`'s zero
    /// opacity above all. A step that shows a key afresh starts from the key as drawn.
    let private clearing (keys: Key[]) (s: Stage) : Stage =
        { s with Edits = s.Edits |> Array.filter (fun (k, _) -> not (Array.contains k keys)) }

    /// Fade a named subtree in — a layer, a panel, or the whole figure. What earlier steps left
    /// standing on the same key is dropped first, so a subtree faded out fades back in.
    let fadeIn (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "fadeIn" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = clearing [| h.Key |] s

                            if d > 0.0<s> && u < 1.0 then
                                { s with Edits = Array.append s.Edits [| h.Key, Scene.opacity u |] }
                            else
                                s)) }

    /// **Fade a named subtree out**, and leave it hidden: the zero opacity it ends on stands for
    /// the rest of the storyboard, until a `fadeIn` or a `drawOn` of the same key shows it again.
    /// Over no time it is a cut, which hides a layer until it is drawn on.
    let fadeOut (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "fadeOut" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let alpha = if d > 0.0<s> then 1.0 - u else 0.0
                            { s with Edits = Array.append s.Edits [| h.Key, Scene.opacity alpha |] })) }

    /// **Draw the layers a handle names on**, each the way its kind of mark is drawn, with the
    /// bars and lines of a layer staggered by `lag`: each starts `lag` of its own time after the
    /// one before, so 0 draws them together and 1 one after another.
    ///
    /// | Layer | Drawn on |
    /// |---|---|
    /// | line, step | in data order: the line as far as `u` of its travel along x, cut at the point interpolated there |
    /// | area, ribbon | in data order, the band uncovered across x the way its data runs |
    /// | scatter, stem, error bars, labels | marks in data order, each appearing whole |
    /// | bars, histograms | each bar grown from its baseline |
    /// | contours, streamlines, quiver, segments, rules | each line by arc length; heads, labels and fills fade in over the last fifth |
    /// | rectangles, polygons, boxes, violins | the border by arc length, then the fill faded in over the last fifth |
    /// | anything else | faded in |
    ///
    /// The axes, titles and legend are not layers and are left as they are, so the usual shape is
    /// `draw fig` with no duration, then `drawOn` over the layers. What earlier steps left standing
    /// on a layer (a `fadeOut`) is dropped first. A finished reveal leaves nothing behind: the
    /// frame after it is the figure as drawn on its own.
    let drawOnWith (lag: float) (h: Handle) : Step<unit> =
        if System.Double.IsNaN lag || System.Double.IsInfinity lag || lag < 0.0 then
            invalidArg "lag" (sprintf "Marey: a stagger is zero or more, and finite, not %g." lag)

        { Default = h.Introduced
          Build =
            fun d ->
                told "drawOn" h.Key d (fun s0 ->
                    let reveals =
                        layersIn h.Key (onStage "drawOn" s0)
                        |> Array.map (fun (lk, l) -> lk, Reveal.ofGeom lag l.Geom)

                    if reveals.Length = 0 then
                        invalidOp "Marey: drawOn names a figure, a panel or a layer. A mark is not drawn on; highlight it."

                    let keys = Array.append [| h.Key |] (reveals |> Array.map fst)

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = clearing keys s

                            if d > 0.0<s> && u < 1.0 then
                                { s with Edits = Array.append s.Edits (reveals |> Array.map (fun (k, reveal) -> k, reveal u)) }
                            else
                                s)) }

    /// `drawOnWith 0.0`: every bar and line of a layer drawn on together.
    let drawOn (h: Handle) : Step<unit> = drawOnWith 0.0 h

    // ---- The storyboard over parts ---------------------------------------------------------

    /// The one edit that hides a layer cast by `stage` or hidden by `hide`. One closure, so that
    /// `reveal` can tell it from every other edit by reference and drop it alone.
    let private hidden: Node -> Node = fun n -> Scene.opacity 0.0 n

    /// **Put a figure on stage with every layer hidden**: cast, not yet shown, so that each
    /// part can be revealed, drawn on or moved in turn while the layout stays the whole
    /// figure's. Every layer's key is on every frame, at opacity 0 until it is shown. The axes,
    /// titles and legend are not layers and show at once. `h.Layer "name"` names a part.
    let stage (fig: Figure) : Step<Handle> =
        let cast = layersIn Keys.figure fig |> Array.map (fun (k, _) -> k, hidden)

        { Default = 0.0<s>
          Build =
            fun d ->
                told "stage" Keys.figure d (fun _ ->
                    let marks = markLayerOf fig

                    { Key = Keys.figure
                      Introduced = d
                      MarkLayer = marks |> Option.map fst
                      Mark = None
                      MarkKeys = marks |> Option.map snd |> Option.defaultValue [||]
                      Cast = Some fig },
                    Anim.ofFraction d (fun _ -> fun s -> { s with Figure = Some fig; Edits = cast })) }

    /// The stage without what hid a part under `scope`, and without what earlier steps left on
    /// `scope` itself (a `fadeOut`).
    let private unhiding (scope: Key) (s: Stage) : Stage =
        { s with
            Edits =
                s.Edits
                |> Array.filter (fun (k, f) -> not (k = scope || (Keys.covers scope k && obj.ReferenceEquals(f, hidden)))) }

    /// **Show a part**: at once over no time, faded in over a duration. What hid it (`stage`,
    /// `hide`, `fadeOut`) is dropped, so a revealed layer is drawn as it is in the figure.
    let reveal (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "reveal" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = unhiding h.Key s

                            if d > 0.0<s> && u < 1.0 then
                                { s with Edits = Array.append s.Edits [| h.Key, Scene.opacity u |] }
                            else
                                s)) }

    /// **Write a formula**, as a hand writes one: each glyph and rule stroked on along its outline
    /// in its own colour, glyph after glyph `lag` of a glyph's time apart (0: all together; 1: one
    /// after another), then filled over the last fifth (manim's `Write`). Names a formula layer
    /// (`h.Layer "euler"`) or a part of one (`h.Part "lhs"`); what hid it (`stage`, `hide`) is
    /// dropped. Plain text, where nothing typeset the formula, fades in.
    let writeWith (lag: float) (h: Handle) : Step<unit> =
        if System.Double.IsNaN lag || System.Double.IsInfinity lag || lag < 0.0 then
            invalidArg "lag" (sprintf "Marey: a stagger is zero or more, and finite, not %g." lag)

        { Default = h.Introduced
          Build =
            fun d ->
                told "write" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = unhiding h.Key s

                            if d > 0.0<s> && u < 1.0 then
                                { s with Edits = Array.append s.Edits [| h.Key, Reveal.write lag u |] }
                            else
                                s)) }

    /// `writeWith 0.5`: each glyph starting halfway through the one before.
    let write (h: Handle) : Step<unit> = writeWith 0.5 h

    /// **Hide a part** again: at once, or faded out over a duration, and hidden until a
    /// `reveal`, `fadeIn` or `drawOn` shows it.
    let hide (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "hide" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = unhiding h.Key s
                            let edit = if d > 0.0<s> && u < 1.0 then Scene.opacity (1.0 - u) else hidden
                            { s with Edits = Array.append s.Edits [| h.Key, edit |] })) }

    /// A uniform scale by `k` about a point, in the panel's nd: as uniform on the page, since
    /// nd runs along each axis linearly.
    let private about (x: float<nd>, y: float<nd>) (k: float) : Affine<nd, nd> =
        { M11 = k
          M12 = 0.0
          M21 = 0.0
          M22 = k
          Dx = x * (1.0 - k)
          Dy = y * (1.0 - k) }

    /// The points a subtree draws at: its paths' ends and control points, its markers, its text
    /// anchors, through its transforms.
    let rec private pointsIn (t: Affine<nd, nd>) (n: Node) : Vec2<nd> list =
        match n with
        | Path(segs, _, _, _) ->
            segs
            |> Array.toList
            |> List.collect (function
                | MoveTo p
                | LineTo p -> [ Affine.apply t p ]
                | CubicTo(a, b, c) -> [ Affine.apply t a; Affine.apply t b; Affine.apply t c ]
                | ClosePath -> [])
        | Markers b -> b.Points |> Array.toList |> List.map (Affine.apply t)
        | Text r -> [ Affine.apply t r.At ]
        | Group ns -> ns |> Array.toList |> List.collect (pointsIn t)
        | Transform(t', c) -> pointsIn (Affine.compose t' t) c
        | Clip(_, c)
        | Opacity(_, c)
        | Keyed(_, c)
        | Annotated(_, c) -> pointsIn t c
        | _ -> []

    let private centreOf (n: Node) =
        match pointsIn Affine.identity n with
        | [] -> None
        | ps ->
            let xs, ys = ps |> List.map (fun p -> float p.X), ps |> List.map (fun p -> float p.Y)
            Some((List.min xs + List.max xs) / 2.0 * 1.0<nd>, (List.min ys + List.max ys) / 2.0 * 1.0<nd>)

    /// **Grow a part from the first point it draws** (an arrow from its tail, a line from its
    /// start, a circle from its first quadrant point), scaled from nothing to its own size.
    /// A finished growth leaves nothing behind.
    let growFrom (h: Handle) : Step<unit> =
        let grow (u: float) (n: Node) =
            match pointsIn Affine.identity n with
            | p :: _ -> Transform(about (p.X, p.Y) (max 0.0 u), n)
            | [] -> n

        { Default = h.Introduced
          Build =
            fun d ->
                told "growFrom" h.Key d (fun _ ->
                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let s = unhiding h.Key s

                            if d > 0.0<s> && u < 1.0 then
                                { s with Edits = Array.append s.Edits [| h.Key, grow u |] }
                            else
                                s)) }

    /// Every paint in a subtree mixed `w` of the way to `c`.
    let rec private tint (c: Color) (w: float) (n: Node) : Node =
        let paint (p: Paint) =
            match p with
            | Solid k -> Solid(Color.withAlpha k.A (Color.mix w k c))
            | other -> other

        match n with
        | Path(segs, st, f, r) -> Path(segs, st |> Option.map (fun x -> { x with Paint = paint x.Paint }), f |> Option.map paint, r)
        | Markers b ->
            Markers
                { b with
                    Fill = b.Fill |> Option.map paint
                    Stroke = b.Stroke |> Option.map (fun x -> { x with Paint = paint x.Paint }) }
        | Text r -> Text { r with Paint = paint r.Paint }
        | Group ns -> Group(Array.map (tint c w) ns)
        | Transform(t, x) -> Transform(t, tint c w x)
        | Clip(p, x) -> Clip(p, tint c w x)
        | Opacity(a, x) -> Opacity(a, tint c w x)
        | Keyed(k, x) -> Keyed(k, tint c w x)
        | Annotated(a, x) -> Annotated(a, tint c w x)
        | other -> other

    /// **Indicate a part**: scaled up a fifth about its centre and back, its colours pulsing
    /// towards the theme's second series colour and back, over the step. Any layer, any geom.
    /// It ends where it began, and leaves nothing behind.
    let indicate (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "indicate" h.Key d (fun s0 ->
                    let theme = (onStage "indicate" s0).Theme
                    let accent = (Geom.styleOf theme 1 GeomLine).Color

                    let pulse (u: float) (n: Node) =
                        let w = sin (System.Math.PI * (min 1.0 (max 0.0 u)))

                        match centreOf n with
                        | Some c -> Transform(about c (1.0 + 0.2 * w), tint accent w n)
                        | None -> n

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            if d > 0.0<s> && u > 0.0 && u < 1.0 then
                                { s with Edits = Array.append s.Edits [| h.Key, pulse u |] }
                            else
                                s)) }

    /// A layer moved by (dx, dy) in its axes' own numbers: its points, and the positions its
    /// geom carries (a segment's ends, a shape, a mark, rectangles and polygons).
    let private shifted (dx: float) (dy: float) (l: Layer) : Layer =
        let data =
            l.Data.Accept
                { new ISeriesConsumer<PackedSeries> with
                    member _.Apply<[<Measure>] 'ux, [<Measure>] 'uy>(s: Series<'ux, 'uy>) =
                        // The domain goes with the data. One that was only the padding a series
                        // is given is given afresh around the moved data, as a lone point's is not
                        // its padding shifted, and an axis reads a padding it does not recognise
                        // as a domain to keep (a dot at t = 0.3 s held the axis open to −1 s).
                        // Any other domain, stated or widened, moves by the displacement.
                        let move (sc: Scale<'u>) (xs: float<'u>[]) (xs': float<'u>[]) (d: float<'u>) =
                            match sc.Kind, Scale.paddedDomain 0.05 xs, Scale.paddedDomain 0.05 xs' with
                            | ScaleKind.Linear, Some auto, Some auto' when auto = sc.Domain -> Scale.withDomain auto' sc
                            | ScaleKind.Linear, _, _ -> Scale.withDomain (fst sc.Domain + d, snd sc.Domain + d) sc
                            | _ -> sc

                        let ddx = LanguagePrimitives.FloatWithMeasure<'ux> dx
                        let ddy = LanguagePrimitives.FloatWithMeasure<'uy> dy
                        let x' = s.X |> Array.map (fun x -> x + ddx)
                        let y' = s.Y |> Array.map (fun y -> y + ddy)

                        Erase.packSeries
                            { s with
                                X = x'
                                Y = y'
                                XScale = move s.XScale s.X x' ddx
                                YScale = move s.YScale s.Y y' ddy } }

        let px (x: float<'p>) = x + LanguagePrimitives.FloatWithMeasure<'p> dx
        let py (y: float<'p>) = y + LanguagePrimitives.FloatWithMeasure<'p> dy
        let pt (p: Vec2<nd>) : Vec2<nd> = { X = p.X + dx * 1.0<nd>; Y = p.Y + dy * 1.0<nd> }

        let geom =
            match l.Geom with
            | GeomSegment(x1, y1) -> GeomSegment(Array.map px x1, Array.map py y1)
            | GeomRect(x0, y0, x1, y1) -> GeomRect(Array.map px x0, Array.map py y0, Array.map px x1, Array.map py y1)
            | GeomPolygon(xs, ys) -> GeomPolygon(Array.map (Array.map px) xs, Array.map (Array.map py) ys)
            | GeomShape shape ->
                GeomShape(
                    match shape with
                    | ShapeEllipse(cx, cy, rx, ry) -> ShapeEllipse(px cx, py cy, rx, ry)
                    | ShapeArc(cx, cy, rx, ry, a, sweep) -> ShapeArc(px cx, py cy, rx, ry, a, sweep)
                    | ShapePolygon(xs, ys) -> ShapePolygon(Array.map px xs, Array.map py ys)
                    | ShapeDot(x, y, r) -> ShapeDot(px x, py y, r)
                    | ShapePath segs ->
                        ShapePath(
                            segs
                            |> Array.map (function
                                | MoveTo p -> MoveTo(pt p)
                                | LineTo p -> LineTo(pt p)
                                | CubicTo(a, b, c) -> CubicTo(pt a, pt b, pt c)
                                | ClosePath -> ClosePath)
                        )
                )
            | GeomMark mark ->
                GeomMark(
                    match mark with
                    | MarkBrace(x0, y0, x1, y1, dd, lb) -> MarkBrace(px x0, py y0, px x1, py y1, dd, lb)
                    | MarkAngle(cx, cy, x0, y0, x1, y1, r, lb) -> MarkAngle(px cx, py cy, px x0, py y0, px x1, py y1, r, lb)
                    | MarkDimension(x0, y0, x1, y1, o, lb) -> MarkDimension(px x0, py y0, px x1, py y1, o, lb)
                    | MarkNumberLine(x0, y0, x1, y1, t, lb) -> MarkNumberLine(px x0, py y0, px x1, py y1, t, lb)
                    | MarkSpring(x0, y0, x1, y1, n, w) -> MarkSpring(px x0, py y0, px x1, py y1, n, w)
                    | MarkGround(x0, y0, x1, y1, dd) -> MarkGround(px x0, py y0, px x1, py y1, dd)
                )
            | g -> g

        { l with Data = data; Geom = geom }

    /// **Move a part by a displacement** in its axes' own numbers, over the step, and leave it
    /// there. The move is made to the figure on stage, not to its drawing, so the layout places
    /// it afresh on every frame: a label set `nextTo` the moved part (`Chart.nextTo`) moves
    /// with it. On a canvas the domain stays; over a plot the shot's union holds the whole move.
    let moveBy (dx: float, dy: float) (h: Handle) : Step<unit> =
        let finite (x: float) = not (System.Double.IsNaN x || System.Double.IsInfinity x)

        if not (finite dx && finite dy) then
            invalidArg "dx" (sprintf "Marey: a move is by a finite displacement; got (%g, %g)." dx dy)

        { Default = h.Introduced
          Build =
            fun d ->
                told "moveBy" h.Key d (fun s0 ->
                    // The layers as they stood when the step began, as a zoom reads its start.
                    let start = layersIn h.Key (onStage "moveBy" s0) |> Map.ofArray

                    if start.IsEmpty then
                        invalidOp "Marey: moveBy names a figure, a panel or a layer, and this one names none."

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let k = if d > 0.0<s> then min 1.0 (max 0.0 u) else 1.0

                            let moved =
                                onStage "moveBy" s
                                |> overLayers h.Key (fun lk l ->
                                    match start.TryFind lk with
                                    | Some l0 -> { shifted (dx * k) (dy * k) l0 with Style = l.Style }
                                    | None -> l)

                            { s with Figure = Some moved })) }

    /// A source channel value as another map reads it. A level is matched by name,
    /// because the two figures numbered their levels separately; a level the map does not
    /// have is NaN, which is not drawn and is counted, as any unmapped value is. A value map's
    /// numbers are raw in the channel's unit and pass through.
    let private translateChannel (src: ChannelMap) (dst: ChannelMap) (v: float) : float =
        let byName (levels: string[]) (levels': string[]) =
            let i = int v

            if float i = v && i >= 0 && i < levels.Length then
                match System.Array.IndexOf(levels', levels.[i]) with
                | -1 -> nan
                | j -> float j
            else
                nan

        match src, dst with
        | ColorByLevel(levels, _), ColorByLevel(levels', _)
        | ShapeByLevel(levels, _), ShapeByLevel(levels', _)
        | HollowByLevel(levels, _), HollowByLevel(levels', _) -> byName levels levels'
        | _ -> v

    let private sameKind (a: ChannelMap) (b: ChannelMap) =
        match a, b with
        | ColorByLevel _, ColorByLevel _
        | ShapeByLevel _, ShapeByLevel _
        | HollowByLevel _, HollowByLevel _
        | ColorByValue _, ColorByValue _
        | SizeByValue _, SizeByValue _ -> true
        | _ -> false

    /// **A scatter morphed by key.** Each of the target's rows, in the target's order,
    /// paired with the source row of the same key or with nothing; then the source rows whose
    /// key the target does not have. Returned as the pairing for `Erase.tweenRows`, the keys in
    /// that order, and how many of them are the target's.
    ///
    /// `None` unless both layers are scatters with keys and their channels line up kind for kind:
    /// only a scatter has a node per mark to fade, and a channel of another kind has no
    /// value to carry a row across in. The morph then pairs by index, as it always did.
    let private pairByKey (src: Layer) (dst: Layer) : (struct (int * int)[] * string[] * int) option =
        let scatter (l: Layer) =
            match l.Geom with
            | GeomPoint -> l.RowKeys.Length > 0
            | _ -> false

        let channelsAlign =
            src.Channels.Length = dst.Channels.Length
            && Array.forall2 (fun (a: Channel) (b: Channel) -> sameKind a.Map b.Map) src.Channels dst.Channels

        if not (scatter src && scatter dst && channelsAlign) then
            None
        else
            let srcRow =
                src.RowKeys |> Array.mapi (fun i k -> k, i) |> dict

            let inDst = System.Collections.Generic.HashSet<string>(dst.RowKeys)

            let rows =
                Array.append
                    (dst.RowKeys
                     |> Array.mapi (fun j k ->
                         match srcRow.TryGetValue k with
                         | true, i -> struct (i, j)
                         | _ -> struct (-1, j)))
                    [| for i in 0 .. src.RowKeys.Length - 1 do
                           if not (inDst.Contains src.RowKeys.[i]) then
                               yield struct (i, -1) |]

            let keys =
                rows
                |> Array.map (fun (struct (i, j)) -> if j >= 0 then dst.RowKeys.[j] else src.RowKeys.[i])

            Some(rows, keys, dst.RowKeys.Length)

    /// One frame of a keyed morph: the layer, and the fades its entering and leaving marks need.
    let private morphByKey
        (lk: Key)
        (src: Layer)
        (dst: Layer)
        (rows: struct (int * int)[], keys: string[], kept: int)
        (u: float)
        : Layer * (Key * (Node -> Node))[] =
        // Past the end the leaving marks have faded out; drop them, and the layer is the target's
        // rows in the target's order.
        let final = u >= 1.0
        let rows, keys = if final then Array.sub rows 0 kept, Array.sub keys 0 kept else rows, keys

        // While a level is leaving, the map holds it too: the target's levels, then the source's
        // that the target does not have, in the source's colours or shapes. A station filtered
        // out with its whole region then fades in its own colour instead of vanishing. At the
        // end the map is the target's.
        let during (cs: ChannelMap) (cd: ChannelMap) =
            let extra (levels: string[]) (levels': string[]) =
                [| for i in 0 .. levels.Length - 1 do
                       if not (Array.contains levels.[i] levels') then
                           yield i |]

            match cs, cd with
            | ColorByLevel(levels, colors), ColorByLevel(levels', colors') ->
                let add = extra levels levels'
                ColorByLevel(Array.append levels' (add |> Array.map (fun i -> levels.[i])), Array.append colors' (add |> Array.map (fun i -> colors.[i])))
            | ShapeByLevel(levels, shapes), ShapeByLevel(levels', shapes') ->
                let add = extra levels levels'
                ShapeByLevel(Array.append levels' (add |> Array.map (fun i -> levels.[i])), Array.append shapes' (add |> Array.map (fun i -> shapes.[i])))
            | HollowByLevel(levels, hollow), HollowByLevel(levels', hollow') ->
                let add = extra levels levels'
                HollowByLevel(Array.append levels' (add |> Array.map (fun i -> levels.[i])), Array.append hollow' (add |> Array.map (fun i -> hollow.[i])))
            | _ -> cd

        let channels =
            Array.map2
                (fun (cs: Channel) (cd: Channel) ->
                    let map = if final then cd.Map else during cs.Map cd.Map

                    { cd with
                        Map = map
                        Values =
                            rows
                            |> Array.map (fun (struct (i, j)) ->
                                if j >= 0 then cd.Values.[j] else translateChannel cs.Map map cs.Values.[i]) })
                src.Channels
                dst.Channels

        let entering = [| for r in 0 .. rows.Length - 1 do match rows.[r] with struct (-1, _) -> yield r | _ -> () |]
        let leaving = [| kept .. rows.Length - 1 |]

        // A mark the source had addressed — a highlight — follows its key to its new row.
        let carried =
            src.Addressed
            |> Array.choose (fun r ->
                if r < src.RowKeys.Length then
                    match System.Array.IndexOf(keys, src.RowKeys.[r]) with
                    | -1 -> None
                    | i -> Some i
                else
                    None)

        let layer =
            { src with
                Data = Erase.tweenRows rows src.Data dst.Data u
                RowKeys = keys
                Channels = channels
                Addressed = Array.distinct (Array.concat [ carried; (if final then [||] else entering); (if final then [||] else leaving) ]) }

        let fades =
            if final then
                [||]
            else
                Array.append
                    (entering |> Array.map (fun r -> Keys.datum lk keys.[r], Scene.opacity u))
                    (leaving |> Array.map (fun r -> Keys.datum lk keys.[r], Scene.opacity (1.0 - u)))

        layer, fades

    /// **A shape layer morphed into another shape layer**: both outlines, in the data's
    /// coordinates, through `Morph.paths` with aligned starts, so a square into a circle does not
    /// twist; the style through `Interpolate` (colours in Oklab, widths and opacities
    /// linearly, a dash and the rest switching at ½). At u = 1 the layer is the target's, exactly.
    /// Two dots move and resize together. `None` for anything else (a dot and an outline, a
    /// point layer), which morphs by its data as before.
    let private shapeMorph (src: Layer) (dst: Layer) : (float -> Layer) option =
        let lerp (x: float) (y: float) (u: float) = x + (y - x) * u

        let styled u =
            let st, sd = src.Style, dst.Style

            { (if u < 0.5 then st else sd) with
                Color = Interp.between st.Color sd.Color u
                Width = Interp.between st.Width sd.Width u
                Opacity = lerp st.Opacity sd.Opacity u
                FillOpacity = lerp st.FillOpacity sd.FillOpacity u }

        match src.Geom, dst.Geom with
        | GeomShape(ShapeDot(x0, y0, r0)), GeomShape(ShapeDot(x1, y1, r1)) ->
            // A dot's place is its geom's, its radius on the page: both move together.
            Some(fun u ->
                if u >= 1.0 then
                    dst
                else
                    { src with
                        Geom = GeomShape(ShapeDot(Interp.between x0 x1 u, Interp.between y0 y1 u, Interp.between r0 r1 u))
                        Data = Erase.tweenSeries src.Data dst.Data u
                        Style = styled u })
        | GeomShape a, GeomShape b ->
            match Geom.outlineOf a, Geom.outlineOf b with
            | Some pa, Some pb ->
                let prepared = Morph.anim Morph.defaults 1.0<s> pa pb

                Some(fun u ->
                    if u >= 1.0 then
                        dst
                    else
                        { src with
                            Geom = GeomShape(ShapePath(prepared.AtFraction u))
                            Data = Erase.tweenSeries src.Data dst.Data u
                            RowKeys = [||]
                            Style = styled u })
            | _ -> None
        | _ -> None

    // ---- Formulas, matched ----------------------------------------------------------

    /// One drawn subpath of a formula: the row and the outermost part it lies in, its fill, and
    /// its segments in the coordinates of the layer's own node.
    [<NoComparison; NoEquality>]
    type private Glyph =
        { Row: int
          Part: string option
          Fill: Paint
          Segs: PathSeg[] }

    let private boxOfSegs (segs: PathSeg[]) =
        let pts =
            segs
            |> Array.collect (function
                | MoveTo p
                | LineTo p -> [| p |]
                | CubicTo(a, b, c) -> [| a; b; c |]
                | ClosePath -> [||])

        if pts.Length = 0 then
            (0.0, 0.0, 0.0, 0.0)
        else
            let xs, ys = pts |> Array.map (fun p -> float p.X), pts |> Array.map (fun p -> float p.Y)
            Array.min xs, Array.min ys, Array.max xs, Array.max ys

    let private within (x0, y0, x1, y1) (a0, b0, a1, b1) =
        x0 >= a0 && y0 >= b0 && x1 <= a1 && y1 <= b1

    /// The glyphs of a formula layer's node, transforms beneath it applied.
    let private glyphsOf (layerKey: Key) (rows: int) (node: Node) : Glyph[] =
        let (Key layerName) = layerKey
        let rowNames = Array.init rows (fun i -> let (Key k) = Keys.mark layerKey i in k)
        let out = ResizeArray<Glyph>()

        let rec walk (t: Affine<nd, nd>) (row: int) (part: string option) (n: Node) =
            match n with
            | Keyed(Key k, c) ->
                let row' =
                    match Array.tryFindIndex ((=) k) rowNames with
                    | Some i -> i
                    | None -> row

                // The outermost part under the row: `…/mark-i/part-name`, with no further level.
                let part' =
                    if part.IsNone && row' >= 0 && k.StartsWith(rowNames.[row'] + "/part-") then
                        Some(k.Substring(rowNames.[row'].Length + 1))
                    else
                        part

                walk t row' part' c
            | Path(segs, _, Some fill, _) when row >= 0 ->
                let p = Affine.apply t

                let moved (sub: PathSeg[]) =
                    sub
                    |> Array.map (function
                        | MoveTo a -> MoveTo(p a)
                        | LineTo a -> LineTo(p a)
                        | CubicTo(a, b, c) -> CubicTo(p a, p b, p c)
                        | ClosePath -> ClosePath)

                // A glyph is its outline and the counters inside it (the hole of an `o`), which
                // must stay one path to stay holes: a subpath whose box nests with the box of the
                // glyph before, either way round (a counter may come first), joins it.
                let glyphs = ResizeArray<PathSeg[]>()

                for sub in PathSeg.subpaths segs |> Array.map moved do
                    if
                        glyphs.Count > 0
                        && (let a, b = boxOfSegs sub, boxOfSegs glyphs.[glyphs.Count - 1] in within a b || within b a)
                    then
                        glyphs.[glyphs.Count - 1] <- Array.append glyphs.[glyphs.Count - 1] sub
                    else
                        glyphs.Add sub

                for g in glyphs do
                    out.Add
                        { Row = row
                          Part = part
                          Fill = fill
                          Segs = g }
            | Transform(t', c) -> walk (Affine.compose t' t) row part c
            | Group ns -> ns |> Array.iter (walk t row part)
            | Opacity(_, c)
            | Annotated(_, c)
            | Clip(_, c) -> walk t row part c
            | _ -> ()

        ignore layerName
        walk Affine.identity -1 None node
        out.ToArray()

    let private firstPoint (segs: PathSeg[]) =
        segs
        |> Array.tryPick (function
            | MoveTo p
            | LineTo p
            | CubicTo(_, _, p) -> Some p
            | ClosePath -> None)
        |> Option.defaultValue { X = 0.0<nd>; Y = 0.0<nd> }

    /// Whether two subpaths are one shape, wherever each stands: the same segments, every point
    /// at the same offset from its first, to 1e-6 of the panel.
    let private sameShape (a: PathSeg[]) (b: PathSeg[]) =
        a.Length = b.Length
        && (let pa, pb = firstPoint a, firstPoint b

            let near (p: Vec2<nd>) (q: Vec2<nd>) =
                abs (float (p.X - pa.X) - float (q.X - pb.X)) < 1e-6 && abs (float (p.Y - pa.Y) - float (q.Y - pb.Y)) < 1e-6

            Array.forall2
                (fun x y ->
                    match x, y with
                    | MoveTo p, MoveTo q
                    | LineTo p, LineTo q -> near p q
                    | CubicTo(p1, p2, p3), CubicTo(q1, q2, q3) -> near p1 q1 && near p2 q2 && near p3 q3
                    | ClosePath, ClosePath -> true
                    | _ -> false)
                a
                b)

    /// **Glyphs paired across two formulas**: a named part with the part of the same name (in
    /// order when the two are the same glyphs, else by shape), and the glyphs no part names by
    /// shape, each with the nearest unpaired glyph of its shape. Row with row. What is left on
    /// either side is unpaired.
    let private pairGlyphs (src: Glyph[]) (dst: Glyph[]) : (int * int)[] =
        let taken = Array.zeroCreate dst.Length
        let pairs = ResizeArray<int * int>()

        let byShape (from: int[]) (into: int[]) =
            for i in from do
                let p0 = firstPoint src.[i].Segs

                let best =
                    into
                    |> Array.filter (fun j -> not taken.[j] && sameShape src.[i].Segs dst.[j].Segs)
                    |> Array.sortBy (fun j ->
                        let q0 = firstPoint dst.[j].Segs
                        let dx, dy = float (q0.X - p0.X), float (q0.Y - p0.Y)
                        dx * dx + dy * dy)
                    |> Array.tryHead

                match best with
                | Some j ->
                    taken.[j] <- true
                    pairs.Add(i, j)
                | None -> ()

        let rows = Array.append (src |> Array.map (fun g -> g.Row)) (dst |> Array.map (fun g -> g.Row)) |> Array.distinct

        for row in rows do
            let inRow (gs: Glyph[]) (part: string option) =
                gs |> Array.indexed |> Array.filter (fun (_, g) -> g.Row = row && g.Part = part) |> Array.map fst

            let names =
                src |> Array.choose (fun g -> if g.Row = row then g.Part else None) |> Array.distinct

            for name in names do
                let a, b = inRow src (Some name), inRow dst (Some name)

                if a.Length = b.Length && Array.forall2 (fun i j -> sameShape src.[i].Segs dst.[j].Segs) a b then
                    for i, j in Array.zip a b do
                        taken.[j] <- true
                        pairs.Add(i, j)
                else
                    byShape a b

            byShape (inRow src None) (inRow dst None)

        pairs.ToArray()

    let private lerpSegs (u: float) (a: PathSeg[]) (b: PathSeg[]) =
        let l (p: Vec2<nd>) (q: Vec2<nd>) : Vec2<nd> = { X = p.X + (q.X - p.X) * u; Y = p.Y + (q.Y - p.Y) * u }

        Array.map2
            (fun x y ->
                match x, y with
                | MoveTo p, MoveTo q -> MoveTo(l p q)
                | LineTo p, LineTo q -> LineTo(l p q)
                | CubicTo(p1, p2, p3), CubicTo(q1, q2, q3) -> CubicTo(l p1 q1, l p2 q2, l p3 q3)
                | _ -> x)
            a
            b

    let private lerpPaint (u: float) (a: Paint) (b: Paint) =
        match a, b with
        | Solid c, Solid d -> Solid(Color.mix u c d)
        | _ -> if u < 0.5 then a else b

    /// **A formula morphed into another at `u`**, in a panel's node that holds both: the source
    /// layer's node becomes the paired glyphs moving to their places and the rest fading, out of
    /// the source and into the target, and the target's own node is not drawn.
    let private matchFormulas (srcKey: Key) (dstKey: Key) (rows: int) (u: float) (panel: Node) : Node =
        match Scene.tryFindKey srcKey panel, Scene.tryFindKey dstKey panel with
        | Some srcNode, Some dstNode ->
            let src = glyphsOf srcKey rows srcNode
            let dst = glyphsOf dstKey rows dstNode
            let pairs = pairGlyphs src dst
            let paired = pairs |> Array.map fst |> Set.ofArray
            let arrived = pairs |> Array.map snd |> Set.ofArray

            let fill (g: Glyph) = Path(g.Segs, None, Some g.Fill, NonZero)

            let moving =
                pairs
                |> Array.map (fun (i, j) -> Path(lerpSegs u src.[i].Segs dst.[j].Segs, None, Some(lerpPaint u src.[i].Fill dst.[j].Fill), NonZero))

            let leaving =
                src |> Array.indexed |> Array.filter (fun (i, _) -> not (paired.Contains i)) |> Array.map (snd >> fill)

            let coming =
                dst |> Array.indexed |> Array.filter (fun (j, _) -> not (arrived.Contains j)) |> Array.map (snd >> fill)

            panel
            |> Scene.mapKey srcKey (fun _ -> Group [| Group moving; Scene.opacity (1.0 - u) (Group leaving); Scene.opacity u (Group coming) |])
            |> Scene.mapKey dstKey (fun _ -> Scene.empty)
        | _ -> panel

    /// **Morph what is on stage into another figure**, by interpolating the data underneath it.
    ///
    /// The handle's key chooses the scope: a figure handle morphs every layer, a panel handle
    /// morphs that panel's, a layer handle morphs one. Layers are paired by panel position and
    /// ordinal — a key's identity, and the same by-index rule a path morph takes for subpaths — and
    /// a layer with no counterpart is left alone rather than guessed at.
    ///
    /// The two sides need not have the same number of points: both are resampled to the longer
    /// of the two by index fraction. They *do* need matching dimensions, and the units may
    /// differ: `Erase.tweenSeries` converts through SI, so morphing kilometres into metres is a
    /// morph and not a factor of a thousand.
    ///
    /// **A scatter whose rows have keys on both sides is paired by key**, not by index. A
    /// datum moves to where the datum of the same name is going; one only the target has fades
    /// in where it is going, and one only the source has fades out where it was. That is what
    /// makes a filter animate truthfully: a station that was dropped leaves, and nothing slides
    /// into its place. The layer ends as the target's rows, in the target's order, with the
    /// target's channels. Every other layer pairs by index.
    let morphTo (target: Figure) (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "morphTo" h.Key d (fun s0 ->
                    let from = onStage "morphTo" s0

                    // Shape pairs are prepared once here, not on every frame: flattening and
                    // resampling both outlines is the costly half of a morph.
                    let shapes =
                        layersIn h.Key from
                        |> Array.choose (fun (lk, src) ->
                            counterpart target lk |> Option.bind (shapeMorph src) |> Option.map (fun f -> lk, f))
                        |> dict

                    // A formula into a formula: matched glyph by glyph on the compiled scene, with
                    // the target staged beside the source for the morph's length.
                    let formulas =
                        [| for p in from.Panels do
                               let pk = Keys.panel p.Row p.Col

                               for i in 0 .. p.Layers.Length - 1 do
                                   let lk = Keys.layer pk i

                                   if Keys.covers h.Key lk then
                                       match p.Layers.[i].Geom, counterpart target lk with
                                       | GeomFormula(a, _, _, _), Some({ Geom = GeomFormula(b, _, _, _) } as dst) ->
                                           yield (p.Row, p.Col), lk, dst, max a.Length b.Length
                                       | _ -> () |]

                    let formulaTargets = formulas |> Array.map (fun (_, lk, dst, _) -> lk, dst) |> dict

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            // Written onto the stage as it *stands*, with the two endpoints
                            // read from where the step started. A morph running in `parallel'`
                            // beside a zoom must not discard the zoom, and a morph whose source
                            // was re-read every frame would chase its own output.
                            let fades = ResizeArray()

                            let blended =
                                onStage "morphTo" s
                                |> overLayers h.Key (fun lk l ->
                                    match counterpart from lk, counterpart target lk with
                                    | Some _, Some _ when formulaTargets.ContainsKey lk ->
                                        if u >= 1.0 then
                                            { formulaTargets.[lk] with Name = l.Name; ShowInLegend = l.ShowInLegend; Place = l.Place }
                                        else
                                            l
                                    | Some _, Some _ when shapes.ContainsKey lk ->
                                        let m = shapes.[lk] u
                                        { m with Name = l.Name; ShowInLegend = l.ShowInLegend; Place = l.Place }
                                    | Some src, Some dst ->
                                        match pairByKey src dst with
                                        | Some pairing ->
                                            let layer, fs = morphByKey lk src dst pairing u
                                            fades.AddRange fs
                                            { layer with Style = l.Style; Name = l.Name; ShowInLegend = l.ShowInLegend }
                                        | None ->
                                            let data = Erase.tweenSeries src.Data dst.Data u

                                            // Resampled to another length, the rows have no names
                                            // left to keep: index pairing does not know which is
                                            // which.
                                            { l with
                                                Data = data
                                                RowKeys =
                                                    if Erase.seriesLength data = l.RowKeys.Length then l.RowKeys else [||] }
                                    | _ -> l)

                            // Each target formula staged as one more layer of its panel, unnamed,
                            // and a rewrite of the panel that morphs one into the other.
                            let blended, matching =
                                if u >= 1.0 || formulas.Length = 0 then
                                    blended, [||]
                                else
                                    let mutable fig = blended
                                    let edits = ResizeArray<Key * (Node -> Node)>()

                                    for rc, lk, dst, rows in formulas do
                                        let at = fig.Panels |> Array.findIndex (fun p -> (p.Row, p.Col) = rc)
                                        let p = fig.Panels.[at]
                                        let pk = Keys.panel p.Row p.Col
                                        let dk = Keys.layer pk p.Layers.Length

                                        fig <-
                                            { fig with
                                                Panels =
                                                    fig.Panels
                                                    |> Array.mapi (fun k q ->
                                                        if k = at then
                                                            { q with Layers = Array.append q.Layers [| { dst with Name = ""; ShowInLegend = false } |] }
                                                        else
                                                            q) }

                                        edits.Add(pk, matchFormulas lk dk rows u)

                                    fig, edits.ToArray()

                            { s with
                                Figure = Some blended
                                Edits = Array.concat [ s.Edits; fades.ToArray(); matching ] })) }

    /// **Zoom an axis**, by animating its domain. The axis is in the name because that is how
    /// the still version is spelled (`Chart.withXDomain`).
    ///
    /// The domain is raw numbers in the axis's own unit, for the same reason `Chart.withXDomain`
    /// takes them raw: the measure was erased into the figure and there is nothing left to check
    /// it against.
    let private zoom (name: string) (onX: bool) (target: float * float) (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told name h.Key d (fun s0 ->
                    let fig = onStage name s0

                    // Read once, at build time, from the stage this step *starts* on — not per
                    // frame from the stage as it stands. A zoom running in `parallel'` with a
                    // morph would otherwise chase the morph's own changing domain and never
                    // arrive.
                    // The target is in the first layer's unit, and each layer reads it in its own.
                    let start, reference =
                        match layersIn h.Key fig |> Array.tryHead with
                        | Some(_, l) ->
                            let sx, sy = Erase.seriesScales l.Data
                            if onX then sx.Domain, sx else sy.Domain, sy
                        | None -> invalidOp (sprintf "Marey: %s names no layer with an axis to zoom." name)

                    let mix (a: float) (b: float) (u: float) = a + (b - a) * u

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let dom =
                                Some((mix (fst start) (fst target) u, mix (snd start) (snd target) u), reference)

                            let zoomed =
                                onStage name s
                                |> overLayers h.Key (fun _ l ->
                                    { l with
                                        Data =
                                            if onX then
                                                Figure.withDomainsIn dom None l.Data
                                            else
                                                Figure.withDomainsIn None dom l.Data })

                            { s with Figure = Some zoomed })) }

    let zoomToX (domain: float * float) (h: Handle) : Step<unit> = zoom "zoomToX" true domain h
    let zoomToY (domain: float * float) (h: Handle) : Step<unit> = zoom "zoomToY" false domain h

    // ---- The frame camera -----------------------------------------------------------------
    //
    // Two cameras, named apart. `zoomToX/Y` re-draw the data at a new domain: data lengths grow,
    // px sizes (heads, widths, markers, text) do not, and the ticks re-read the numbers. The frame
    // camera magnifies the frame as drawn, all of it, as a lens would: one uniform affine over the
    // composed frame after layout, with every px size scaled by the same factor. The shot is not
    // touched, so a film's layout is the same with the camera or without it.

    /// A camera move from wherever the camera stands when the step starts to `target`, over the
    /// step, the rectangle in view running straight between the two.
    let private cameraMove (verb: string) (key: Key) (default': float<s>) (target: Camera) : Step<unit> =
        { Default = default'
          Build =
            fun d ->
                told verb key d (fun s0 ->
                    // Read once, from the stage the step starts on, as a zoom reads its start.
                    let start = s0.Camera

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let k = if d > 0.0<s> then u else 1.0

                            { s with
                                Camera =
                                    match start, target with
                                    | CameraFrame, CameraFrame -> CameraFrame
                                    | _ when k = 1.0 -> target
                                    | _ -> CameraBetween(start, target, k) })) }

    let private finite (x: float) = not (System.Double.IsNaN x || System.Double.IsInfinity x)

    /// **Point the frame camera at a rectangle of a panel's data**, `(x0, x1)` by `(y0, y1)` in its
    /// axes' own numbers, over the step: the rectangle fills the panel's plot area, the whole frame
    /// magnified with it, text, strokes, arrowheads and markers included, its aspect kept (the
    /// rectangle is centred and fitted). The handle names the panel: a panel's layer, or a figure
    /// of one panel. Unlike `zoomToX`/`zoomToY`, nothing is re-drawn: a field's samples spread
    /// apart and a hairline thickens, as under a lens. `cameraReset` takes it back.
    let cameraTo (x0: float, x1: float) (y0: float, y1: float) (h: Handle) : Step<unit> =
        if not (finite x0 && finite x1 && finite y0 && finite y1) || x0 = x1 || y0 = y1 then
            invalidArg "x0" (sprintf "Marey: a camera looks at a rectangle of finite numbers with some width and height; got (%g, %g) by (%g, %g)." x0 x1 y0 y1)

        cameraMove "cameraTo" h.Key h.Introduced (CameraOnData(h.Key, (min x0 x1, max x0 x1), (min y0 y1, max y0 y1)))

    /// **Point the frame camera at a part**: its bounds on the page, with a tenth of their size
    /// as a margin on every side, fill the plot area of the panel it is in (the whole frame, for a
    /// figure), the frame magnified with them. The bounds are read on every frame, so a camera
    /// focused on a part that moves follows it.
    let focus (h: Handle) : Step<unit> = cameraMove "focus" h.Key h.Introduced (CameraOnKey(h.Key, 0.1))

    /// **Take the frame camera back** to the whole frame, over the step. The handle sets the
    /// default duration only.
    let cameraReset (h: Handle) : Step<unit> = cameraMove "cameraReset" h.Key h.Introduced CameraFrame

    /// Clamped, unlike a tween, and for `Scene.opacity`'s reason rather than in spite of unclamped
    /// easing: a marker of negative size has no picture to draw, so an overshooting easing has
    /// nowhere to put its overshoot. The rule is that the *interpolation* does not clamp; a style
    /// ramp with a floor is not an interpolation between two styles.
    let private emphasise (theme: Theme) (u: float) (n: Node) : Node =
        let k =
            if u < 0.0 then 0.0
            elif u > 1.0 then 1.0
            else u

        match n with
        | Markers b when k > 0.0 ->
            Markers
                { b with
                    Size = b.Size * (1.0 + 1.5 * k)
                    Stroke = Some(Stroke.solid theme.Foreground (2.0<px> * k)) }
        // At `k = 0` the node is returned untouched rather than restyled with a zero-width
        // stroke, so the first frame of a highlight is the picture that was already there.
        | other -> other

    /// **`highlight curve.[42]`** — grow one mark and ring it in the theme's foreground.
    ///
    /// Two things happen, and the first is the one that matters: the row is **addressed**, which
    /// splits its layer's `MarkerBatch` into before / the mark / after so that there is a
    /// subtree with that name to rewrite at all. The addressing persists for the rest of the
    /// storyboard, and so does the highlight — a highlight that undid itself at the end of its
    /// own step would be a flash, not a highlight.
    let highlight (h: Handle) : Step<unit> =
        { Default = h.Introduced
          Build =
            fun d ->
                told "highlight" h.Key d (fun s0 ->
                    let layerKey, mark =
                        match h.Mark with
                        | Some lm -> lm
                        | None ->
                            invalidOp "Marey: highlight names one mark. Write `curve.[42]`, not `curve`."

                    let theme = (onStage "highlight" s0).Theme

                    // A datum is found by its key on the stage as it stands, so a highlight
                    // after a morph lands on the same datum at its new row. One that is not on
                    // stage when the step starts is refused, by name, rather than ringing nothing.
                    match mark with
                    | MarkRef.Datum k when
                        layersIn layerKey (onStage "highlight" s0)
                        |> Array.forall (fun (_, l) -> not (Array.contains k l.RowKeys))
                        ->
                        invalidOp (sprintf "Marey: highlight names the datum \"%s\", and the scatter on stage has no row with that key." k)
                    | _ -> ()

                    let rowIn (l: Layer) =
                        match mark with
                        | MarkRef.Row r -> Some r
                        | MarkRef.Datum k ->
                            match System.Array.IndexOf(l.RowKeys, k) with
                            | -1 -> None
                            | r -> Some r

                    (),
                    Anim.ofFraction d (fun u ->
                        fun s ->
                            let addressed =
                                s.Figure
                                |> Option.map (
                                    overLayers layerKey (fun lk l ->
                                        match rowIn l with
                                        | Some row when lk = layerKey && not (Array.contains row l.Addressed) ->
                                            { l with Addressed = Array.append l.Addressed [| row |] }
                                        | _ -> l)
                                )

                            { s with
                                Figure = addressed
                                Edits = Array.append s.Edits [| h.Key, emphasise theme u |] })) }

    // ---- Output ----------------------------------------------------------------------------

    /// A rectangle on the page, px, y down: (x0, y0, x1, y1).
    type private PageRect = float * float * float * float

    /// The rectangle of the frame in view, px, y down, for a camera stated against this frame:
    /// `None` for the whole frame. Every camera is resolved to the part of the laid-out frame that
    /// fills the surface, which is what two cameras are interpolated between.
    let rec private inView (m: ITextMeasurer) (shot: Shot) (fig: Figure) (scene: Node) (camera: Camera) : PageRect option =
        let ext = shot.Outer.Extent
        let w, hgt = float ext.Width, float ext.Height

        let views () =
            Figure.panelsIn m shot fig |> Array.filter (fun v -> v.Inset.IsNone)

        // The panel a key is in, or the one panel of a figure of one.
        let panelOf (key: Key) =
            let vs = views ()

            match vs |> Array.tryFind (fun v -> Keys.covers (Keys.panel v.Row v.Col) key) with
            | Some v -> Some v
            | None when vs.Length = 1 && Keys.covers key (Keys.panel vs.[0].Row vs.[0].Col) -> Some vs.[0]
            | None -> None

        let plotOf (v: PanelView) : PageRect =
            float v.Plot.X0, float v.Plot.Y0, float v.Plot.X1, float v.Plot.Y1

        // `src` fitted into `dst`, centred, one scale for both axes: the part of the frame then in
        // view. A source with no extent either way names no view.
        let fit ((sx0, sy0, sx1, sy1): PageRect) ((dx0, dy0, dx1, dy1): PageRect) : PageRect option =
            let sw, sh = sx1 - sx0, sy1 - sy0
            let kx = if sw > 0.0 then (dx1 - dx0) / sw else infinity
            let ky = if sh > 0.0 then (dy1 - dy0) / sh else infinity
            let k = min kx ky

            if not (finite k) || k <= 0.0 then
                None
            else
                let scx, scy = (sx0 + sx1) / 2.0, (sy0 + sy1) / 2.0
                let dcx, dcy = (dx0 + dx1) / 2.0, (dy0 + dy1) / 2.0
                Some(scx + (0.0 - dcx) / k, scy + (0.0 - dcy) / k, scx + (w - dcx) / k, scy + (hgt - dcy) / k)

        match camera with
        | CameraFrame -> None
        | CameraOnData(scope, (x0, x1), (y0, y1)) ->
            match panelOf scope with
            | None -> None
            | Some v ->
                let corner (x: float) (y: float) =
                    let u: Vec2<nd> = { X = v.X.Project x; Y = v.Y.Project y }
                    let p = if Coord.isIdentity v.Coord then u else v.Coord.ToPanel u
                    let px0, py0, px1, py1 = plotOf v
                    px0 + float p.X * (px1 - px0), py1 - float p.Y * (py1 - py0)

                let cs = [ corner x0 y0; corner x0 y1; corner x1 y0; corner x1 y1 ]
                let xs, ys = cs |> List.map fst, cs |> List.map snd

                if List.forall finite (xs @ ys) then
                    fit (List.min xs, List.min ys, List.max xs, List.max ys) (plotOf v)
                else
                    None
        | CameraOnKey(key, margin) ->
            // The key's subtree, through the transforms above it, measured as placement measures.
            let rec find (toPx: Vec2<nd> -> float * float) (n: Node) =
                match n with
                | Keyed(k, c) when k = key -> Placement.boxOf m toPx c
                | Keyed(_, c)
                | Clip(_, c)
                | Opacity(_, c)
                | Annotated(_, c) -> find toPx c
                | Transform(t, c) -> find (fun p -> toPx (Affine.apply t p)) c
                | Group ns -> ns |> Array.tryPick (find toPx)
                | _ -> None

            match find (fun p -> float p.X * w, float p.Y * hgt) scene with
            | None -> None
            | Some b ->
                let bw, bh = b.X1 - b.X0, b.Y1 - b.Y0
                let mx, my = margin * max bw bh, margin * max bw bh
                // The box is y up; the page is y down.
                let box = b.X0 - mx, hgt - b.Y1 - my, b.X1 + mx, hgt - b.Y0 + my

                let dst =
                    if key = Keys.figure then (0.0, 0.0, w, hgt)
                    else match panelOf key with Some v -> plotOf v | None -> (0.0, 0.0, w, hgt)

                fit box dst
        | CameraBetween(a, b, u) ->
            let whole = Some(0.0, 0.0, w, hgt)

            match inView m shot fig scene a |> Option.orElse whole, inView m shot fig scene b |> Option.orElse whole with
            | Some(a0, a1, a2, a3), Some(b0, b1, b2, b3) ->
                let mix (p: float) (q: float) = p + (q - p) * u
                Some(mix a0 b0, mix a1 b1, mix a2 b2, mix a3 b3)
            | _ -> None

    /// Every px size in a subtree times `k`: stroke widths and dashes, marker sizes, font sizes.
    /// What makes the frame camera a lens rather than a zoom, since a `Transform` moves geometry
    /// and leaves px sizes as they are.
    let private magnify (k: float) (n: Node) : Node =
        let stroke (st: Stroke) =
            { st with
                Width = st.Width * k
                Dash = st.Dash |> Array.map (fun x -> x * k)
                DashOffset = st.DashOffset * k }

        n
        |> Scene.transform (function
            | Path(segs, st, fill, rule) -> Path(segs, Option.map stroke st, fill, rule)
            | Markers b ->
                Markers
                    { b with
                        Size = b.Size * k
                        Stroke = Option.map stroke b.Stroke }
            | Text r -> Text { r with Font = { r.Font with Size = r.Font.Size * k } }
            | other -> other)

    /// The frame through the camera: the part in view fills the surface, magnified. The whole
    /// frame is the frame unchanged, node for node, so a story whose camera comes back draws its
    /// last frame as it would have with none.
    let private throughCamera (m: ITextMeasurer) (shot: Shot) (fig: Figure) (camera: Camera) (scene: Node) : Node =
        let ext = shot.Outer.Extent
        let w, hgt = float ext.Width, float ext.Height

        match inView m shot fig scene camera with
        | Some(x0, y0, x1, y1) when x1 > x0 && y1 > y0 && (x0, y0, x1, y1) <> (0.0, 0.0, w, hgt) ->
            // To the scene's nd, y up.
            let src: Rect<nd> =
                { X0 = x0 / w * 1.0<nd>
                  X1 = x1 / w * 1.0<nd>
                  Y0 = (1.0 - y1 / hgt) * 1.0<nd>
                  Y1 = (1.0 - y0 / hgt) * 1.0<nd> }

            let k = w / (x1 - x0)

            // Clipped to the surface, so the frame stays a frame wherever it is placed (a contact
            // sheet, an inset): what the camera has pushed past the edges is not drawn.
            let edge =
                [| MoveTo { X = 0.0<nd>; Y = 0.0<nd> }
                   LineTo { X = 1.0<nd>; Y = 0.0<nd> }
                   LineTo { X = 1.0<nd>; Y = 1.0<nd> }
                   LineTo { X = 0.0<nd>; Y = 1.0<nd> }
                   ClosePath |]

            Clip(
                edge,
                Group
                    [| Scene.rect None (Some(Solid fig.Theme.Background)) Rect.unit
                       Transform(Affine.fromRects src Rect.unit, magnify k scene) |]
            )
        | _ -> scene


    /// The storyboard as an animation of stages — the thing everything below is built on, and
    /// what to reach for when the picture is not what you want to produce.
    let stages (story: Story<unit>) : Anim<Stage> =
        let _, act, _ = unwrap story Stage.empty
        Anim.map (fun (f: Stage -> Stage) -> f Stage.empty) act

    /// **The storyboard as a timeline**, for a timeline view: every step in the order it
    /// starts, with its verb, the keys it acts on, its start and its duration, read by running the
    /// story's builder once against an empty stage, as `duration` is, and drawing nothing. Waits
    /// are the gaps between steps; branches of `parallel'` start together. `duration` is where
    /// the last of them ends, or later after a final `wait`.
    let outline (story: Story<unit>) : OutlineStep[] =
        let _, _, told = unwrap story Stage.empty
        told |> List.sortBy (fun e -> e.Start) |> Array.ofList

    /// How long the storyboard runs.
    let duration (story: Story<unit>) : float<s> = (stages story).Duration

    /// **The storyboard as a shot and its scenes** — one function, two answers, for
    /// `compilePanel`'s reason: the layout the whole film is drawn inside, and the frames drawn
    /// inside it. Handing back only the second would make a renderer that needs the surface
    /// take it as a second argument, and a second extent beside a decided layout is a second
    /// chance to disagree with nothing able to notice. `Film` is built from this pair.
    ///
    /// `samples` is the shot's union: the storyboard is sampled that many times, every state is
    /// arranged, and the gutters are the componentwise maximum, so the panel does not breathe
    /// while the data moves. There is deliberately no default — 32 is a good number and it
    /// belongs at the call site, where a reader can see it.
    ///
    /// **The union pass is where the fonts are resolved**, and that matters to a parallel
    /// render: it runs here, once, on the calling thread, before any frame exists. So a
    /// measurer that resolves a face against the machine has done all of its resolving
    /// by the time `Array.Parallel.map` starts, and `ResolvedFaces` is in first-seen order
    /// rather than in whichever order sixteen threads happened to ask.
    let shoot (samples: int) (m: ITextMeasurer) (extent: Extent<px>) (story: Story<unit>) : Shot * Anim<Node> =
        let st = stages story
        let total = st.Duration

        // The surface before the first `draw`, and after a storyboard that never draws. It
        // wears the theme of whatever the storyboard ends on, so that an empty opening frame is
        // the right colour rather than the default one.
        let blank =
            let b = Figure.create [| Figure.panelOf [||] |]

            match (st.At total).Figure with
            | Some f -> { b with Theme = f.Theme }
            | None -> b

        let figureAt (t: float<s>) =
            match (st.At t).Figure with
            | Some f -> f
            | None -> blank

        let shot =
            Figure.arrangeUnion samples m extent (fun u -> figureAt (u * total))

        shot,
        Anim.ofSeconds total (fun t ->
            let stage = st.At t
            let fig = figureAt t
            let scene = Figure.toSceneIn m shot fig

            stage.Edits
            |> Array.fold (fun n (k, f) -> Scene.mapKey k f n) scene
            |> throughCamera m shot fig stage.Camera)

    /// **The storyboard as an animation of scenes**, laid out once for the whole shot.
    ///
    /// `shoot` without the layout, for a caller who only wants the picture.
    let animateWith (samples: int) (m: ITextMeasurer) (extent: Extent<px>) (story: Story<unit>) : Anim<Node> =
        snd (shoot samples m extent story)

    /// `animateWith`, measured with the zero-dependency default measurer — the same
    /// relationship as `Chart.toScene`'s to `Chart.toSceneWith`.
    let animate (samples: int) (extent: Extent<px>) (story: Story<unit>) : Anim<Node> =
        animateWith samples TextMeasure.approx extent story
