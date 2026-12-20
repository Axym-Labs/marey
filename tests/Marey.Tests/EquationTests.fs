module Marey.Tests.EquationTests

// M12c *Equations* (m12-plan.md §4): a typesetter as a capability of compilation, the parts of a
// formula, writing and matching.

open System
open Xunit
open Marey
open Marey.UnitsOfMeasure

let private available =
    lazy ((Typeset.toolchain ()).IsAvailable)

/// Run a gate that needs LaTeX and dvisvgm, or say loudly that it was not run (`TypesetTests`'
/// rule: a formula typeset and one not typeset both render).
let private withTex (body: unit -> unit) =
    if available.Force() then body () else Console.WriteLine("SKIPPED: " + Typeset.report ())

let private layer i = Keys.layer (Keys.panel 0 0) i

/// Panel-local nd (y up) to the surface's px (y down), through the plot rectangle.
let private toPx (v: PanelView) (p: Vec2<nd>) =
    let w, h = float (v.Plot.X1 - v.Plot.X0), float (v.Plot.Y1 - v.Plot.Y0)
    float v.Plot.X0 + float p.X * w, float v.Plot.Y1 - float p.Y * h

/// The ink box of every path under a key, px, y down, after the translations above them: curves
/// sampled finely, so a control point off the ink does not widen it.
let private inkBox (v: PanelView) (key: Key) (scene: Node) =
    let pts = ResizeArray<float * float>()

    let rec walk (t: Affine<nd, nd>) (n: Node) =
        match n with
        | Path(segs, _, _, _) ->
            let mutable last = None

            for s in segs do
                match s with
                | MoveTo p
                | LineTo p ->
                    let q = Affine.apply t p
                    pts.Add(toPx v q)
                    last <- Some q
                | CubicTo(a, b, c) ->
                    match last with
                    | Some p0 ->
                        let a, b, c = Affine.apply t a, Affine.apply t b, Affine.apply t c

                        for i in 1..64 do
                            let u = float i / 64.0
                            let r = 1.0 - u
                            let x = r ** 3.0 * float p0.X + 3.0 * r * r * u * float a.X + 3.0 * r * u * u * float b.X + u ** 3.0 * float c.X
                            let y = r ** 3.0 * float p0.Y + 3.0 * r * r * u * float a.Y + 3.0 * r * u * u * float b.Y + u ** 3.0 * float c.Y
                            pts.Add(toPx v { X = x * 1.0<nd>; Y = y * 1.0<nd> })
                    | None -> ()

                    last <- Some(Affine.apply t c)
                | ClosePath -> ()
        | Transform(t', c) -> walk (Affine.compose t' t) c
        | Group ns -> ns |> Array.iter (walk t)
        | Keyed(_, c)
        | Annotated(_, c)
        | Opacity(_, c)
        | Clip(_, c) -> walk t c
        | _ -> ()

    match Scene.tryFindKey key scene with
    | Some n -> walk Affine.identity n
    | None -> failwithf "no node keyed %A" key

    if pts.Count = 0 then failwithf "no ink under %A" key
    let xs, ys = pts |> Seq.map fst |> Array.ofSeq, pts |> Seq.map snd |> Array.ofSeq
    Array.min xs, Array.min ys, Array.max xs, Array.max ys

/// The surface box of the one text run under a key, after its translation, measured by `m`.
let private textBox (m: ITextMeasurer) (v: PanelView) (key: Key) (scene: Node) =
    let rec find (t: Affine<nd, nd>) (n: Node) =
        match n with
        | Text r -> Some(t, r)
        | Transform(t', c) -> find (Affine.compose t' t) c
        | Group ns -> ns |> Array.tryPick (find t)
        | Keyed(_, c)
        | Annotated(_, c)
        | Opacity(_, c)
        | Clip(_, c) -> find t c
        | _ -> None

    match Scene.tryFindKey key scene |> Option.bind (find Affine.identity) with
    | Some(t, r) ->
        let ax, ay = toPx v (Affine.apply t r.At)
        let b = TextMeasure.bounds m r.Font r.Anchor r.Baseline r.Rotation r.Text
        ax + float b.X0, ay + float b.Y0, ax + float b.X1, ay + float b.Y1
    | None -> failwithf "no text under %A" key

let private sceneWith (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) =
    let shot = Chart.arrangeFor m extent fig
    (Chart.panelsIn m shot fig).[0], Chart.toSceneIn m shot fig

// ======================================================================================
// The typesetter capability (phase C1)
// ======================================================================================

module Capability =

    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

    let private dEdt = "$\\frac{\\partial E}{\\partial t}$"

    let private labelled =
        canvas
        |> Chart.addFormulaIn U.metre U.metre [ -0.5<m> ] [ 0.2<m> ] [ dEdt ]
        |> Chart.withName "f"
        |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "rate" ]
        |> Chart.nextTo "f" Side.Right 8.0<px>

    /// **Gate C1 (true box).** A label `nextTo` the formula ∂E/∂t sits 8 px from the outline's
    /// right edge to 0.5 px, and is centred on its ink, when the figure is compiled with a
    /// typesetter. With the plain measurer the formula is its plain text and the label sits beside
    /// that, far from where the ink would be. *Break:* compile the formula layer without the
    /// measurer's typesetter (placement then measures the plain text).
    [<Fact>]
    let ``a label next to a formula sits beside its ink (gate C1)`` () =
        withTex (fun () ->
            let ts = TexTypesetter(TextMeasure.approx)
            let v, scene = sceneWith ts (Chart.size 640.0 360.0) labelled
            let _, fy0, fx1, fy1 = inkBox v (layer 1) scene
            let lx0, ly0, _, ly1 = textBox ts v (layer 2) scene
            // Gaps are to the box TeX reports, which is the ink's plus the fraction's null
            // delimiter space (1.2 pt a side): placement measures paths, so the ink itself.
            Assert.InRange(lx0 - (fx1 + 8.0), -0.5, 0.5)
            Assert.InRange((ly0 + ly1) / 2.0 - (fy0 + fy1) / 2.0, -0.5, 0.5)

            // And the plain measurer places the label beside the plain text, elsewhere.
            let pv, plainScene = sceneWith TextMeasure.approx (Chart.size 640.0 360.0) labelled
            let px0, _, _, _ = textBox TextMeasure.approx pv (layer 2) plainScene
            Assert.True(abs (px0 - lx0) > 20.0, sprintf "plain placement at %.1f px, typeset at %.1f px" px0 lx0))

    /// A formula is one keyed node per row, its outline filled in the layer's colour; with the
    /// plain measurer it is its plain text, carrying the source.
    [<Fact>]
    let ``a formula is its outline with a typesetter and its plain text without`` () =
        let fig = canvas |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$" ]
        let _, plain = sceneWith TextMeasure.approx (Chart.size 640.0 360.0) fig

        match Scene.tryFindKey (Keys.mark (layer 1) 0) plain with
        | Some(Text r) ->
            Assert.Equal("e^i\\pi + 1 = 0", r.Text)
            Assert.Equal(Some "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$", r.Tex)
        | other -> failwithf "expected the plain run, got %A" other

        withTex (fun () ->
            let ts = TexTypesetter(TextMeasure.approx)
            let euler = canvas |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$e^{i\\pi} + 1 = 0$" ]
            let _, typeset = sceneWith ts (Chart.size 640.0 360.0) euler

            match Scene.tryFindKey (Keys.mark (layer 1) 0) typeset with
            | Some n ->
                let paths = n |> Scene.fold (fun acc x -> match x with Path(_, None, Some _, NonZero) -> acc + 1 | Text _ -> acc - 1000 | _ -> acc) 0
                Assert.True(paths > 0, "no filled outline")
            | None -> failwith "no formula node")

    /// The two routes agree: a formula layer compiled plain and set by `Typeset.scene` (inside its
    /// panel's transform) has the ink the capability gives it, to 0.5 px.
    [<Fact>]
    let ``a formula set by the kept pass lands where the capability puts it`` () =
        withTex (fun () ->
            let fig = canvas |> Chart.addFormulaIn U.metre U.metre [ 0.4<m> ] [ -0.3<m> ] [ dEdt ]
            let extent = Chart.size 640.0 360.0
            let ts = TexTypesetter(TextMeasure.approx)
            let v, direct = sceneWith ts extent fig
            let _, plain = sceneWith TextMeasure.approx extent fig

            let passed =
                match Typeset.scene TexOptions.Default extent plain with
                | Typeset r -> r.Scene
                | TypesetUnavailable why -> failwith why

            let a = inkBox v (layer 1) direct
            let b = inkBox v (layer 1) passed
            let (a0, a1, a2, a3), (b0, b1, b2, b3) = a, b

            for d in [ a0 - b0; a1 - b1; a2 - b2; a3 - b3 ] do
                Assert.InRange(d, -0.5, 0.5))

    /// **Gate C2 (nothing moved).** Every golden figure, under its own theme and under
    /// `Theme.tikz` (so its titles carry TeX), compiled with a typesetter and then through
    /// `Typeset.scene`, is byte for byte what it is compiled with the plain measurer: the post-layout
    /// pass is kept, and the capability moves nothing it does not draw. *Break:* let the typesetter
    /// measure what it forwards (axis titles then move).
    [<Fact>]
    let ``every golden is unmoved through the kept pass (gate C2)`` () =
        withTex (fun () ->
            let ts = TexTypesetter(TextMeasure.approx)
            let cache = TexCache()

            let svgOf (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) =
                match Typeset.sceneCached cache TexOptions.Default extent (Chart.toSceneWith m extent fig) with
                | Typeset r -> SvgBackend.render extent r.Scene
                | TypesetUnavailable why -> failwith why

            let mutable compared = 0

            for name, extent, fig in GoldenScenes.figures do
                for themed, f in [ "own", fig; "tikz", Chart.withTheme Theme.tikz fig ] do
                    let a = svgOf TextMeasure.approx extent f
                    let b = svgOf ts extent f

                    if a <> b then
                        failwithf "%s under %s theme moved through the capability" name themed

                    compared <- compared + 1

            Assert.Equal(2 * GoldenScenes.figures.Length, compared)
            Assert.True(cache.EngineRuns > 0, "no title was typeset, so the gate compared nothing TeX"))

// ======================================================================================
// Parts and colour (phase C2)
// ======================================================================================

module Parts =

    let private font: FontSpec =
        { Family = "serif"
          Size = 10.0<pt>
          Weight = 400
          Italic = false }

    /// One pt in px, at the typesetter's resolution: tolerances are stated in pt.
    let private pxPerPt = float (Space.pxOfPt Space.screenDpi 1.0<pt>)

    let private typeset (source: string) : Formula =
        match (TexTypesetter(TextMeasure.approx) :> ITypesetter).Typeset font source with
        | ValueSome(Ok f) -> f
        | ValueSome(Error why) -> failwithf "%s would not typeset: %s" source why
        | ValueNone -> failwith "no typesetter"

    let private pointsOf (segs: FormulaSeg[]) =
        segs
        |> Array.collect (function
            | FormulaSeg.MoveTo p
            | FormulaSeg.LineTo p -> [| p |]
            | FormulaSeg.CubicTo(a, b, c) -> [| a; b; c |]
            | FormulaSeg.ClosePath -> [||])

    let private named (name: string) (f: Formula) =
        f.Pieces |> Array.filter (fun p -> Array.contains name p.Parts) |> Array.collect (fun p -> p.Segments)

    /// The largest distance, in pt, between corresponding points of two outlines after the first
    /// is moved by `(dx, dy)` px; infinite when they are not the same shape of path.
    let private residual (a: FormulaSeg[]) (b: FormulaSeg[]) (dx: float, dy: float) =
        let pa, pb = pointsOf a, pointsOf b

        if pa.Length <> pb.Length || a.Length <> b.Length then
            infinity
        else
            Array.map2 (fun (p: Vec2<px>) (q: Vec2<px>) -> max (abs (float p.X + dx - float q.X)) (abs (float p.Y + dy - float q.Y))) pa pb
            |> Array.fold max 0.0
            |> fun r -> r / pxPerPt

    /// **Gate C3 (parts).** Q2's `\mpart{lhs}{e^{i\pi}} + 1 = 0` has a part `lhs` whose outline is
    /// `e^{i\pi}` typeset alone, translated, to 1e-6 pt; and the compiled figure has a node keyed
    /// for it. *Break:* drop the tag on the way out (the part is then unnamed).
    [<Fact>]
    let ``a part is its body typeset alone, translated (gate C3)`` () =
        withTex (fun () ->
            let whole = typeset "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$"
            let alone = typeset "$e^{i\\pi}$"
            let lhs = named "lhs" whole
            let all = alone.Pieces |> Array.collect (fun p -> p.Segments)
            Assert.NotEmpty lhs
            let p0, q0 = (pointsOf lhs).[0], (pointsOf all).[0]
            let shift = float (q0.X - p0.X), float (q0.Y - p0.Y)
            Assert.InRange(residual lhs all shift, 0.0, 1e-6)

            let fig =
                Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
                |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$" ]
                |> Chart.withName "euler"

            let ts = TexTypesetter(TextMeasure.approx)
            let _, scene = sceneWith ts (Chart.size 640.0 360.0) fig

            let story =
                Storyboard.scene {
                    let! h = Storyboard.stage fig
                    do! Storyboard.indicate ((h.Layer "euler").Part "lhs")
                }

            let key = (Storyboard.outline story |> Array.find (fun e -> e.Verb = "indicate")).Keys.[0]
            Assert.Equal(Keys.part (Keys.mark (layer 1) 0) "lhs", key)
            Assert.True((Scene.tryFindKey key scene).IsSome, "no node for the part lhs"))

    /// Gate C3, colour: `{\color{red} y}` inside a part draws red, stays in the part, and nothing
    /// is counted as recoloured, through the capability and through `Typeset.scene`.
    [<Fact>]
    let ``a colour inside a part is honoured and stays in the part (gate C3)`` () =
        withTex (fun () ->
            let source = "$\\mpart{p}{x + {\\color{red} y}}$"
            let f = typeset source
            Assert.All(f.Pieces, fun p -> Assert.Equal<string[]>([| "p" |], p.Parts))
            Assert.Contains(f.Pieces, fun p -> p.Color = Some(Color.rgb 1.0 0.0 0.0))
            Assert.Contains(f.Pieces, fun p -> p.Color = None)

            let run =
                Text
                    { Text = "x + y"
                      Tex = Some source
                      At = { X = 0.5<nd>; Y = 0.5<nd> }
                      Font = font
                      Paint = Solid(Color.rgb 0.1 0.1 0.12)
                      Anchor = AnchorStart
                      Baseline = BaselineAlphabetic
                      Rotation = 0.0<rad> }

            match Typeset.scene TexOptions.Default (Chart.size 400.0 250.0) run with
            | Typeset r ->
                Assert.Equal(0, r.Recoloured)

                let reds =
                    r.Scene |> Scene.fold (fun acc n -> match n with Path(_, _, Some(Solid c), _) when c = Color.rgb 1.0 0.0 0.0 -> acc + 1 | _ -> acc) 0

                Assert.Equal(1, reds)
            | TypesetUnavailable why -> failwith why)

    /// C0's eighteen formulas, from the spike that chose raw groups over colour tags.
    let private c0 =
        [ "euler", "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$"
          "binop", "$a \\mpart{op}{+} b$"
          "rel", "$a \\mpart{rel}{=} b$"
          "frac", "$\\frac{\\mpart{num}{\\partial E}}{\\mpart{den}{\\partial t}}$"
          "fracwhole", "$\\mpart{f}{\\frac{a}{b}} + c$"
          "subsup", "$x_{\\mpart{sub}{i+1}}^{\\mpart{sup}{2}}$"
          "leftright", "$\\mpart{lr}{\\left( \\frac{a}{b} \\right)}^2$"
          "leftright-in", "$\\left( \\mpart{in}{\\frac{a}{b}} \\right)$"
          "sqrt", "$\\mpart{rt}{\\sqrt{x^2+y^2}}$"
          "sqrt-in", "$\\sqrt{\\mpart{rad}{x^2+y^2}}$"
          "sqrt-n", "$\\sqrt[\\mpart{n}{3}]{\\mpart{arg}{x}}$"
          "sum", "$\\mpart{s}{\\sum_{i=1}^{n}} \\mpart{t}{a_i}$"
          "sum-display", "$\\displaystyle \\mpart{s}{\\sum_{i=1}^{n}} a_i$"
          "leftright-script-in", "$\\mpart{lr}{\\left( \\frac{a}{b} \\right)^2}$"
          "int", "$\\mpart{i}{\\int_0^\\infty} \\mpart{g}{e^{-x^2}}\\,\\mathrm{d}x$"
          "overbrace", "$\\mpart{ob}{\\overbrace{a+b}^{n}}$"
          "text", "$\\mpart{T}{\\text{for all } x}$"
          "si", "$\\mpart{q}{\\SI{9.81}{\\metre\\per\\second\\squared}}$" ]

    /// **Gate C3 (tagging moves nothing).** Each of C0's formulas, tagged, has the box and places
    /// every element where the untagged formula does, to 1e-5 pt, and owns a piece for every part
    /// it names, except `leftright`, whose script follows the part and so attaches to it (2 pt):
    /// a script goes inside its part, as the guide says. *Break:* tag by `\textcolor` (a `+` then
    /// moves 4.4 pt).
    [<Fact>]
    let ``tagging moves no element of C0's formulas (gate C3)`` () =
        withTex (fun () ->
            let set = [ for name, source in c0 -> name, source, typeset source, typeset (Tex.withoutParts source) ]
            let segs (f: Formula) = f.Pieces |> Array.collect (fun p -> p.Segments)

            for name, _, tagged, plain in set do
                let r = residual (segs tagged) (segs plain) (0.0, 0.0)

                if name = "leftright" then
                    Assert.True(r > 1.0, sprintf "leftright moved %g pt; a script after a part was expected to move it" r)
                else
                    if r > 1e-5 then failwithf "%s: tagging moved an element %g pt" name r
                    Assert.Equal(float plain.Width, float tagged.Width, 9)

            for name, source, tagged, _ in set do
                match Tex.parts source with
                | Ok parts ->
                    for part, _ in parts do
                        if (named part tagged).Length = 0 then failwithf "%s: the part %s owns nothing" name part
                | Error why -> failwith why)

    /// A part's name outside the alphabet is refused before TeX sees it, and the formula is drawn
    /// as its plain text.
    [<Fact>]
    let ``a part name outside the alphabet is refused`` () =
        withTex (fun () ->
            match (TexTypesetter(TextMeasure.approx) :> ITypesetter).Typeset font "$\\mpart{it's}{x}$" with
            | ValueSome(Error why) -> Assert.Contains("cannot name a part", why)
            | other -> failwithf "expected a refusal, got %A" other)

        let refused =
            Storyboard.scene {
                let! h = Storyboard.stage (Chart.formulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$x$" ] |> Chart.withName "f")
                do! Storyboard.indicate ((h.Layer "f").Part "a b")
            }

        Assert.Throws<ArgumentException>(fun () -> Storyboard.outline refused |> ignore) |> ignore

    /// `Tex.withoutParts` writes each part as what it wraps, nested and with braces inside, and
    /// `Tex.parts` lists them outer first.
    [<Fact>]
    let ``parts are found and unwrapped with their braces`` () =
        let source = "$\\mpart{outer}{a + \\mpart{inner}{\\frac{b}{c}} + d}^2$"
        Assert.Equal("$a + \\frac{b}{c} + d^2$", Tex.withoutParts source)

        match Tex.parts source with
        | Ok parts -> Assert.Equal<string list>([ "outer"; "inner" ], parts |> List.map fst)
        | Error why -> failwith why

    /// A formula drawn by the TikZ backend is set by pdflatex, which keeps no parts: its source
    /// reaches the picture with each part written as what it wraps.
    [<Fact>]
    let ``the TikZ backend writes a formula without its parts`` () =
        let fig = Chart.formulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "$\\mpart{lhs}{e^{i\\pi}} + 1 = 0$" ]
        let tex = Chart.render TikzBackend.render (Chart.size 300.0 200.0) fig
        Assert.DoesNotContain("mpart", tex)
        Assert.Contains("$e^{i\\pi} + 1 = 0$", tex)

// ======================================================================================
// Writing and matching (phase C3)
// ======================================================================================

module Matching =

    open Marey.Storyboard

    let private surface = Chart.size 640.0 360.0
    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

    let private equation (source: string) =
        canvas |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ source ] |> Chart.withName "eq"

    let private before = equation "$\\mpart{lhs}{e^{i\\pi}} \\mpart{plus}{+ 1} = 0$"
    let private after = equation "$\\mpart{lhs}{e^{i\\pi}} = \\mpart{minus}{-1}$"
    let private row = Keys.mark (layer 1) 0

    /// Every filled subpath under a key, transforms applied, in surface px.
    let private subpathsUnder (v: PanelView) (key: Key) (scene: Node) : (float * float)[][] =
        let out = ResizeArray<(float * float)[]>()

        let rec walk (t: Affine<nd, nd>) (n: Node) =
            match n with
            | Path(segs, _, Some _, _) ->
                let subs =
                    segs
                    |> Array.fold
                        (fun (acc: PathSeg list list) seg ->
                            match seg, acc with
                            | MoveTo _, _ -> [ seg ] :: acc
                            | _, cur :: rest -> (seg :: cur) :: rest
                            | _, [] -> [ [ seg ] ])
                        []
                    |> List.rev
                    |> List.map (List.rev >> Array.ofList)

                for sub in subs do
                    out.Add(
                        sub
                        |> Array.collect (function
                            | MoveTo p
                            | LineTo p -> [| p |]
                            | CubicTo(a, b, c) -> [| a; b; c |]
                            | ClosePath -> [||])
                        |> Array.map (Affine.apply t >> toPx v)
                    )
            | Transform(t', c) -> walk (Affine.compose t' t) c
            | Group ns -> ns |> Array.iter (walk t)
            | Keyed(_, c)
            | Annotated(_, c)
            | Opacity(_, c)
            | Clip(_, c) -> walk t c
            | _ -> ()

        match Scene.tryFindKey key scene with
        | Some n -> walk Affine.identity n
        | None -> ()

        // Into glyphs, as the morph pairs them: a subpath whose box nests with the glyph before's
        // (a counter, either way round) joins it.
        let box (pts: (float * float)[]) =
            Array.min (Array.map fst pts), Array.min (Array.map snd pts), Array.max (Array.map fst pts), Array.max (Array.map snd pts)

        let glyphs = ResizeArray<(float * float)[]>()

        for sub in out do
            if glyphs.Count > 0 then
                let x0, y0, x1, y1 = box sub
                let a0, b0, a1, b1 = box glyphs.[glyphs.Count - 1]

                if (x0 >= a0 && y0 >= b0 && x1 <= a1 && y1 <= b1) || (a0 >= x0 && b0 >= y0 && a1 <= x1 && b1 <= y1) then
                    glyphs.[glyphs.Count - 1] <- Array.append glyphs.[glyphs.Count - 1] sub
                else
                    glyphs.Add sub
            else
                glyphs.Add sub

        glyphs.ToArray()

    let private morph =
        scene {
            let! h = draw before
            do! morphTo after (h.Layer "eq") |> over 1.0<s>
        }

    /// The three groups the morph draws a formula layer as: glyphs moving, leaving, arriving.
    let private groupsAt (frame: Node) =
        let rec strip (n: Node) =
            match n with
            | Annotated(_, c) -> strip c
            | other -> other

        match Scene.tryFindKey (layer 1) frame |> Option.map strip with
        | Some(Group [| Group moving; leaving; coming |]) -> moving, leaving, coming
        | other -> failwithf "the formula layer is not a morph: %A" other

    let private pathCount (n: Node) =
        n |> Scene.fold (fun acc x -> match x with Path _ -> acc + 1 | _ -> acc) 0

    /// **Gate C4 (matching).** Q2, `e^{iπ} + 1 = 0` into `e^{iπ} = −1`: the part `lhs` moves
    /// rigidly (every point's displacement the same to 1e-9 px, and `u` of the whole way, at every
    /// sampled `u`), the part `plus` and the `0` fade out, the part `minus` fades in, the `=` is
    /// paired by its shape and moves, and the last frame is the target drawn on its own.
    /// *Break:* pair glyphs by order (`+` then becomes `=`, and nothing fades).
    [<Fact>]
    let ``a shared part moves rigidly and the rest fades (gate C4)`` () =
        withTex (fun () ->
            let ts = TexTypesetter(TextMeasure.approx)
            let shot, frames = Storyboard.shoot 8 ts surface morph
            let v = (Chart.panelsIn ts shot before).[0]
            let src = Chart.toSceneIn ts shot before
            let dst = Chart.toSceneIn ts shot after

            let lhs0 = subpathsUnder v (Keys.part row "lhs") src
            let lhs1 = subpathsUnder v (Keys.part row "lhs") dst
            let plus = (subpathsUnder v (Keys.part row "plus") src).Length
            let minus = (subpathsUnder v (Keys.part row "minus") dst).Length
            let unnamed0 = (subpathsUnder v row src).Length - lhs0.Length - plus
            let unnamed1 = (subpathsUnder v row dst).Length - lhs1.Length - minus
            Assert.True(lhs0.Length > 0 && plus > 0 && minus > 0 && unnamed1 > 0)

            let shift =
                let (x0, y0), (x1, y1) = lhs0.[0].[0], lhs1.[0].[0]
                x1 - x0, y1 - y0

            for u in [ 0.125; 0.5; 0.875 ] do
                let moving, leaving, coming = groupsAt (frames.At(u * 1.0<s>))
                let moved = moving |> Array.take lhs0.Length |> Array.map (fun n -> subpathsUnder v (Key "") (Keyed(Key "", n)) |> Array.exactlyOne)

                for k in 0 .. lhs0.Length - 1 do
                    if lhs0.[k].Length <> moved.[k].Length then
                        failwithf "at u = %g, glyph %d of lhs became a glyph of another shape (%d points, not %d)" u k moved.[k].Length lhs0.[k].Length

                    Array.iter2
                        (fun (x0, y0) (x, y) ->
                            Assert.InRange(x - x0 - u * fst shift, -1e-9, 1e-9)
                            Assert.InRange(y - y0 - u * snd shift, -1e-9, 1e-9))
                        lhs0.[k]
                        moved.[k]

                Assert.Equal(lhs0.Length + unnamed1, moving.Length)
                Assert.Equal(plus + unnamed0 - unnamed1, pathCount leaving)
                Assert.Equal(minus, pathCount coming)

            let last = frames.At 1.0<s>
            Assert.Equal(Scene.tryFindKey (layer 1) dst, Scene.tryFindKey (layer 1) last))

    /// `write` strokes each glyph on in its own colour and then fills it: early on, outlines and
    /// no fill; at the end, the formula as drawn.
    [<Fact>]
    let ``write strokes a formula on, then fills it`` () =
        withTex (fun () ->
            let ts = TexTypesetter(TextMeasure.approx)

            let story =
                scene {
                    let! h = stage before
                    do! write (h.Layer "eq") |> over 1.0<s>
                }

            let shot, frames = Storyboard.shoot 8 ts surface story
            let early = frames.At 0.3<s>

            let strokes, fills =
                match Scene.tryFindKey (layer 1) early with
                | Some n ->
                    n
                    |> Scene.fold
                        (fun (s, f) x ->
                            match x with
                            | Path(_, Some _, None, _) -> s + 1, f
                            | Opacity(a, _) when a = 0.0 -> s, f + 1
                            | _ -> s, f)
                        (0, 0)
                | None -> 0, 0

            Assert.True(strokes > 0, "no glyph is being stroked")
            Assert.True(fills > 0, "a fill is already showing")
            Assert.Equal(Scene.tryFindKey (layer 1) (Chart.toSceneIn ts shot before), Scene.tryFindKey (layer 1) (frames.At 1.0<s>)))
