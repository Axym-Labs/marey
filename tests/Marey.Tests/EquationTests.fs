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
