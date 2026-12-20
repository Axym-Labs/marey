module Marey.Tests.DiagramTests

// M12b *Diagrams* (m12-plan.md §3): the canvas, shapes and arrowheads (phase B1).

open System
open Xunit
open Marey
open Marey.UnitsOfMeasure

let private measurer = TextMeasure.approx

let private viewOf (extent: Extent<px>) (fig: Figure) =
    let shot = Chart.arrangeFor measurer extent fig
    (Chart.panelsIn measurer shot fig).[0], Chart.toSceneIn measurer shot fig

/// Panel-local nd (y up) to the surface's px (y down), through the plot rectangle.
let private toPx (v: PanelView) (p: Vec2<nd>) =
    let w, h = float (v.Plot.X1 - v.Plot.X0), float (v.Plot.Y1 - v.Plot.Y0)
    float v.Plot.X0 + float p.X * w, float v.Plot.Y1 - float p.Y * h

let private pointsOf (segs: PathSeg[]) =
    segs |> Array.collect (function MoveTo p | LineTo p -> [| p |] | CubicTo(a, b, c) -> [| a; b; c |] | ClosePath -> [||])

/// Every path under a key, in drawing order.
let private pathsUnder (key: Key) (n: Node) =
    match Scene.tryFindKey key n with
    | Some sub -> sub |> Scene.fold (fun acc x -> match x with Path(s, st, f, _) -> acc @ [ s, st, f ] | _ -> acc) []
    | None -> failwithf "no node keyed %A" key

let private layer i = Keys.layer (Keys.panel 0 0) i

// ======================================================================================
// The canvas
// ======================================================================================

module Canvas =

    let private stage =
        Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
        |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 1.0<m>

    /// A circle's on-screen extent along x and along y, from its four quadrant points (the ends
    /// of its four cubics), in px.
    let private diameters (v: PanelView) (scene: Node) =
        let segs, _, _ = pathsUnder (layer 1) scene |> List.head
        let ends = segs |> Array.choose (function CubicTo(_, _, p) -> Some(toPx v p) | _ -> None)
        let xs, ys = ends |> Array.map fst, ends |> Array.map snd
        Array.max xs - Array.min xs, Array.max ys - Array.min ys

    /// **Gate B1 (round and edge to edge).** A unit circle on a canvas of (−2, 2) × (−1.125, 1.125)
    /// at 640 × 360 is round on screen to 0.1 px, and the canvas's domain meets the extent's edges
    /// to 0.5 px. Also at 640 × 640, because at 640 × 360 the domain already has the extent's
    /// shape and a missing equal aspect would not show. *Break:* drop equal aspect from `canvas`
    /// (the circle is then an ellipse at 640 × 640, as Q1 drew it in `nd`).
    [<Fact>]
    let ``a unit circle is round, and the canvas meets the edges (gate B1)`` () =
        let square, squareScene = viewOf (Chart.size 640.0 640.0) stage
        let sx, sy = diameters square squareScene
        Assert.InRange(sx - sy, -0.1, 0.1)

        let extent = Chart.size 640.0 360.0
        let v, scene = viewOf extent stage
        let dx, dy = diameters v scene
        Assert.InRange(dx - dy, -0.1, 0.1)
        Assert.InRange(dx - 320.0, -0.1, 0.1)

        // The domain's corners are the surface's.
        let (x0, x1), (y0, y1) = v.X.Domain, v.Y.Domain
        let corner (x: float) (y: float) = toPx v { X = v.X.Project x; Y = v.Y.Project y }
        let ax, ay = corner x0 y1
        let bx, by = corner x1 y0
        Assert.InRange(ax, -0.5, 0.5)
        Assert.InRange(ay, -0.5, 0.5)
        Assert.InRange(bx - 640.0, -0.5, 0.5)
        Assert.InRange(by - 360.0, -0.5, 0.5)
        Assert.Equal((-2.0, 2.0), (x0, x1))
        Assert.Equal((-1.125, 1.125), (y0, y1))

    /// At an extent of another shape the stated domain widens about its centre to fill it, and
    /// the circle stays round: the stated domain is the least a canvas shows.
    [<Theory>]
    [<InlineData(640.0, 640.0)>]
    [<InlineData(300.0, 500.0)>]
    [<InlineData(1280.0, 360.0)>]
    let ``at any extent the canvas fills it, round, the stated domain inside`` (w: float, h: float) =
        let v, scene = viewOf (Chart.size w h) stage
        let dx, dy = diameters v scene
        Assert.InRange(dx - dy, -0.1, 0.1)
        Assert.Equal(0.0, float v.Plot.X0, 9)
        Assert.Equal(0.0, float v.Plot.Y0, 9)
        Assert.Equal(w, float v.Plot.X1, 9)
        Assert.Equal(h, float v.Plot.Y1, 9)
        let (x0, x1), (y0, y1) = v.X.Domain, v.Y.Domain
        Assert.True(x0 <= -2.0 + 1e-12 && x1 >= 2.0 - 1e-12 && y0 <= -1.125 + 1e-12 && y1 >= 1.125 - 1e-12)
        Assert.Equal(0.0, (x0 + x1) / 2.0, 12)
        Assert.Equal(0.0, (y0 + y1) / 2.0, 12)

    /// What is drawn on a canvas does not widen it: a circle reaching past the stated domain is
    /// cut by the edge, and the domain stays as stated.
    [<Fact>]
    let ``layers added to a canvas leave its domain alone`` () =
        let big = stage |> Chart.addCircle U.metre U.metre (1.5<m>, 0.0<m>) 2.0<m> |> Chart.addLineIn U.metre U.metre [ -5.0<m>; 5.0<m> ] [ 0.0<m>; 3.0<m> ]
        let v, _ = viewOf (Chart.size 640.0 360.0) big
        Assert.Equal((-2.0, 2.0), v.X.Domain)
        Assert.Equal((-1.125, 1.125), v.Y.Domain)
        Assert.True v.Canvas

    /// A unit that does not match the canvas's is refused, as on a plot, though it adds nothing
    /// to the domain.
    [<Fact>]
    let ``a shape in seconds on a canvas in metres is refused`` () =
        let wrong = stage |> Chart.addCircle U.second U.second (0.0<s>, 0.0<s>) 1.0<s>
        Assert.ThrowsAny<exn>(fun () -> viewOf (Chart.size 640.0 360.0) wrong |> ignore) |> ignore

    /// A canvas beside a plot keeps the figure's gutters: only a figure of canvases alone loses
    /// its padding and its head gap, so no figure without a canvas moves.
    [<Fact>]
    let ``a canvas beside a plot keeps the figure's padding`` () =
        let plot = Chart.lineIn U.second U.metre [ 0.0<s>; 1.0<s> ] [ 0.0<m>; 1.0<m> ]
        let both = stage |> Chart.beside plot
        let shot = Chart.arrangeFor measurer (Chart.size 800.0 360.0) both
        let views = Chart.panelsIn measurer shot both
        let canvas = views |> Array.find (fun v -> v.Canvas)
        Assert.True(float canvas.Plot.X0 >= float both.Theme.FigurePadding - 1e-9)
        Assert.True(float canvas.Plot.Y0 >= float both.Theme.FigurePadding - 1e-9)

    /// The canvas's own layer, which carries its domain, draws nothing.
    [<Fact>]
    let ``an empty canvas draws only the background`` () =
        let empty = Chart.canvas U.one U.one (-7.1, 7.1) (-4.0, 4.0)
        let _, scene = viewOf (Chart.size 640.0 360.0) empty
        let drawn = scene |> Scene.fold (fun n x -> match x with Path(s, _, _, _) when s.Length > 0 -> n + 1 | Text _ | Markers _ -> n + 1 | _ -> n) 0
        Assert.Equal(1, drawn)

    [<Fact>]
    let ``a canvas needs increasing ranges`` () =
        Assert.Throws<ArgumentException>(fun () -> Chart.canvas U.metre U.metre (2.0<m>, -2.0<m>) (0.0<m>, 1.0<m>) |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> Chart.canvas U.metre U.metre (0.0<m>, nan * 1.0<m>) (0.0<m>, 1.0<m>) |> ignore) |> ignore

// ======================================================================================
// Shapes
// ======================================================================================

module Shapes =

    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
    let private extent = Chart.size 640.0 360.0

    /// A circle's cubics lie on the circle: every curve's midpoint within 2.7e-4 of the radius,
    /// the four-cubic approximation's own error.
    [<Fact>]
    let ``a circle's cubics lie on the circle`` () =
        let v, scene = viewOf extent (canvas |> Chart.addCircle U.metre U.metre (0.5<m>, -0.25<m>) 0.6<m>)
        let segs, _, _ = pathsUnder (layer 1) scene |> List.head
        let toData (p: Vec2<nd>) = v.X.Invert p.X, v.Y.Invert p.Y
        let mutable last = Unchecked.defaultof<Vec2<nd>>

        for s in segs do
            match s with
            | MoveTo p -> last <- p
            | CubicTo(a, b, c) ->
                let mid t =
                    let u = 1.0 - t
                    let x = u ** 3.0 * float last.X + 3.0 * u * u * t * float a.X + 3.0 * u * t * t * float b.X + t ** 3.0 * float c.X
                    let y = u ** 3.0 * float last.Y + 3.0 * u * u * t * float a.Y + 3.0 * u * t * t * float b.Y + t ** 3.0 * float c.Y
                    toData { X = x * 1.0<nd>; Y = y * 1.0<nd> }

                for t in [ 0.0; 0.25; 0.5; 0.75; 1.0 ] do
                    let x, y = mid t
                    let r = sqrt ((x - 0.5) ** 2.0 + (y + 0.25) ** 2.0)
                    Assert.InRange(r / 0.6 - 1.0, -2.8e-4, 2.8e-4)

                last <- c
            | _ -> ()

    /// An arc from 0 by a quarter turn ends on the y side of its centre: positive sweep turns
    /// from x towards y.
    [<Fact>]
    let ``an arc turns from x towards y, and is not filled`` () =
        let v, scene = viewOf extent (canvas |> Chart.addArc U.metre U.metre (0.0<m>, 0.0<m>) 1.0<m> 0.0<rad> (Math.PI / 2.0 * 1.0<rad>))
        let segs, stroke, fill = pathsUnder (layer 1) scene |> List.head
        let pts = pointsOf segs
        let toData (p: Vec2<nd>) = v.X.Invert p.X, v.Y.Invert p.Y
        let x0, y0 = toData pts.[0]
        let x1, y1 = toData pts.[pts.Length - 1]
        Assert.Equal(1.0, x0, 12)
        Assert.Equal(0.0, y0, 12)
        Assert.Equal(0.0, x1, 12)
        Assert.Equal(1.0, y1, 12)
        Assert.True stroke.IsSome
        Assert.True fill.IsNone

    /// A shape is outlined until a fill opacity is set; a dot is filled from the start, at its
    /// radius in px whatever the domain.
    [<Fact>]
    let ``shapes are outlined, a dot filled at its radius on the page`` () =
        let _, scene = viewOf extent (canvas |> Chart.addRect U.metre U.metre (0.0<m>, 0.0<m>) (1.0<m>, 0.5<m>))
        let _, _, fill = pathsUnder (layer 1) scene |> List.head
        Assert.True fill.IsNone

        let _, filled = viewOf extent (canvas |> Chart.addRect U.metre U.metre (0.0<m>, 0.0<m>) (1.0<m>, 0.5<m>) |> Chart.withStyle (Geom.withFillOpacity 0.3))
        let _, _, fill = pathsUnder (layer 1) filled |> List.head
        Assert.True fill.IsSome

        for d in [ 4.0; 0.4 ] do
            let small = Chart.canvas U.metre U.metre (-d * 1.0<m>, d * 1.0<m>) (-d * 0.5625<m>, d * 0.5625<m>) |> Chart.addDot U.metre U.metre (0.0<m>, 0.0<m>) 5.0<px>
            let v, scene = viewOf extent small
            let segs, _, fill = pathsUnder (layer 1) scene |> List.head
            let xs = segs |> Array.choose (function CubicTo(_, _, p) -> Some(fst (toPx v p)) | _ -> None)
            Assert.InRange(Array.max xs - Array.min xs - 10.0, -1e-9, 1e-9)
            Assert.True fill.IsSome

    /// Over an ordinary plot a shape stays in the domain, by its own points.
    [<Fact>]
    let ``a circle over a plot is in its domain`` () =
        let fig = Chart.lineIn U.metre U.metre [ 0.0<m>; 1.0<m> ] [ 0.0<m>; 1.0<m> ] |> Chart.addCircle U.metre U.metre (3.0<m>, 3.0<m>) 1.0<m>
        let v, _ = viewOf extent fig
        Assert.True(snd v.X.Domain >= 4.0 && snd v.Y.Domain >= 4.0)

    [<Fact>]
    let ``a polygon needs three vertices`` () =
        Assert.Throws<ArgumentException>(fun () -> Chart.polygon U.metre U.metre [ 0.0<m>; 1.0<m> ] [ 0.0<m>; 1.0<m> ] |> ignore) |> ignore

    /// The unit-optional spelling is the same figure.
    [<Fact>]
    let ``Chart.Circle added to Chart.Canvas is Chart.addCircle`` () =
        let typed = Chart.canvas U.one U.one (-2.0, 2.0) (-1.0, 1.0) |> Chart.addCircle U.one U.one (0.0, 0.0) 0.5
        let plain = Marey.Chart.Canvas(-2.0, 2.0, -1.0, 1.0) |> Marey.Chart.add (Marey.Chart.Circle(0.0, 0.0, 0.5))
        Assert.Equal(Chart.render SvgBackend.render extent typed, Chart.render SvgBackend.render extent plain)

// ======================================================================================
// Arrowheads
// ======================================================================================

module Heads =

    let private head: ArrowHead = { Shape = HeadTriangle; Length = 10.0<px>; Width = 8.0<px>; At = HeadAtEnd }

    let private arrowOn (d: float) =
        Chart.canvas U.metre U.metre (-d * 1.0<m>, d * 1.0<m>) (-d * 0.5625<m>, d * 0.5625<m>)
        |> Chart.addArrow U.metre U.metre (-0.5 * d * 1.0<m>, -0.2 * d * 1.0<m>) (0.4 * d * 1.0<m>, 0.3 * d * 1.0<m>)
        |> Chart.withHead (Some head)

    /// **Gate B2 (heads in px).** One arrow, 0.2 m by 0.12 m, on a canvas 4 m across and on one
    /// 0.4 m across: its head is 10 px long on both, though the arrow is ten times longer on the
    /// page on the second, and its tip is at the stated point to 0.01 px. *Break:* scale the head
    /// with the data (a fixed share of the arrow).
    [<Theory>]
    [<InlineData(2.0)>]
    [<InlineData(0.2)>]
    let ``an arrowhead is sized on the page, its tip on the point (gate B2)`` (d: float) =
        let fig =
            Chart.canvas U.metre U.metre (-d * 1.0<m>, d * 1.0<m>) (-d * 0.5625<m>, d * 0.5625<m>)
            |> Chart.addArrow U.metre U.metre (-0.1<m>, -0.05<m>) (0.1<m>, 0.07<m>)
            |> Chart.withHead (Some head)

        let v, scene = viewOf (Chart.size 640.0 360.0) fig
        let paths = pathsUnder (layer 1) scene
        let tri, _, fill = paths |> List.find (fun (_, st, f) -> st.IsNone && f.IsSome)
        Assert.True fill.IsSome
        let corners = tri |> Array.choose (function MoveTo p | LineTo p -> Some(toPx v p) | _ -> None)
        Assert.Equal(3, corners.Length)
        let (tx, ty), (ax, ay), (bx, by) = corners.[0], corners.[1], corners.[2]

        // The tip, where the data says.
        let ex, ey = toPx v { X = v.X.Project 0.1; Y = v.Y.Project 0.07 }
        Assert.InRange(tx - ex, -0.01, 0.01)
        Assert.InRange(ty - ey, -0.01, 0.01)

        // Ten px from the tip to the middle of the base, eight across it.
        let mx, my = (ax + bx) / 2.0, (ay + by) / 2.0
        Assert.InRange(sqrt ((tx - mx) ** 2.0 + (ty - my) ** 2.0) - 10.0, -1e-9, 1e-9)
        Assert.InRange(sqrt ((ax - bx) ** 2.0 + (ay - by) ** 2.0) - 8.0, -1e-9, 1e-9)

    /// The shaft stops halfway under a filled head, so a butt end cannot show past the tip.
    [<Fact>]
    let ``the shaft stops under the head`` () =
        let v, scene = viewOf (Chart.size 640.0 360.0) (arrowOn 2.0)
        let shaft, _, _ = pathsUnder (layer 1) scene |> List.find (fun (_, st, _) -> st.IsSome)
        let pts = shaft |> Array.choose (function MoveTo p | LineTo p -> Some(toPx v p) | _ -> None)
        let ex, ey = toPx v { X = v.X.Project 0.8; Y = v.Y.Project 0.6 }
        let lx, ly = pts.[pts.Length - 1]
        Assert.InRange(sqrt ((lx - ex) ** 2.0 + (ly - ey) ** 2.0) - 5.0, -1e-9, 1e-9)

    /// A vector is an arrow by a displacement, and a line takes a head at its last point.
    [<Fact>]
    let ``a vector ends at its point plus its displacement; a line takes a head`` () =
        let canvas = Chart.canvas U.newton U.newton (-10.0<N>, 10.0<N>) (-5.625<N>, 5.625<N>)
        let a = canvas |> Chart.addVector U.newton U.newton (1.0<N>, 1.0<N>) (3.0<N>, -2.0<N>)
        let b = canvas |> Chart.addArrow U.newton U.newton (1.0<N>, 1.0<N>) (4.0<N>, -1.0<N>)
        let extent = Chart.size 640.0 360.0
        Assert.Equal(Chart.render SvgBackend.render extent a, Chart.render SvgBackend.render extent b)

        let line = Chart.lineIn U.second U.metre [ 0.0<s>; 1.0<s>; 2.0<s> ] [ 0.0<m>; 1.0<m>; 0.5<m> ] |> Chart.withHead (Some head)
        let _, scene = viewOf extent line
        Assert.Equal(2, pathsUnder (layer 0) scene |> List.length)

    /// No head, nothing changes: a segment without one is the one path it always was.
    [<Fact>]
    let ``a segment without a head is one path`` () =
        let seg = Chart.segmentIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ 1.0<m> ] [ 1.0<m> ]
        let _, scene = viewOf (Chart.size 640.0 360.0) seg
        Assert.Equal(1, pathsUnder (layer 0) scene |> List.length)

    /// An open head is two strokes through the tip, and keeps the shaft whole.
    [<Fact>]
    let ``an open head is a chevron, the shaft to the tip`` () =
        let v, scene = viewOf (Chart.size 640.0 360.0) (arrowOn 2.0 |> Chart.withHead (Some { head with Shape = HeadOpen }))
        let paths = pathsUnder (layer 1) scene
        Assert.True(paths |> List.forall (fun (_, st, f) -> st.IsSome && f.IsNone))
        let chevron, _, _ = paths |> List.last
        let pts = chevron |> Array.choose (function MoveTo p | LineTo p -> Some(toPx v p) | _ -> None)
        let ex, ey = toPx v { X = v.X.Project 0.8; Y = v.Y.Project 0.6 }
        Assert.Equal(3, pts.Length)
        Assert.InRange(fst pts.[1] - ex, -0.01, 0.01)
        Assert.InRange(snd pts.[1] - ey, -0.01, 0.01)

    /// `Chart.add` restyles a layer for the next palette slot but keeps its head: the head is
    /// part of what an arrow is.
    [<Fact>]
    let ``Chart.add keeps an arrow's head`` () =
        let fig = Marey.Chart.Canvas(-2.0, 2.0, -1.0, 1.0) |> Marey.Chart.add (Marey.Chart.Arrow(0.0, 0.0, 1.0, 0.5))
        let _, scene = viewOf (Chart.size 640.0 360.0) fig
        Assert.Equal(2, pathsUnder (layer 1) scene |> List.length)

// ======================================================================================
// Marks (phase B2): brace, angle, dimension, number line, spring, ground
// ======================================================================================

module Marks =

    /// Every text run under a key.
    let private textsUnder (key: Key) (n: Node) =
        match Scene.tryFindKey key n with
        | Some sub -> sub |> Scene.fold (fun acc x -> match x with Text r -> acc @ [ r ] | _ -> acc) []
        | None -> failwithf "no node keyed %A" key

    let private extent = Chart.size 640.0 360.0

    let private millimetres =
        Chart.canvas U.metre U.metre (-0.001<m>, 0.008<m>) (-0.0025<m>, 0.0025<m>)

    /// **Gate B3 (dimension), its first half.** A dimension line between (0, 0) and (0.0042 m, 0)
    /// reads `4.2 mm`: the length in its unit, with the prefix the axis compiler chooses. Its
    /// heads' tips are the two points. *Break:* format without the prefix choice (it reads
    /// `0.0042 m`).
    [<Fact>]
    let ``a dimension reads its length with a prefix (gate B3)`` () =
        let fig = millimetres |> Chart.addDimension U.metre U.metre (0.0<m>, 0.0<m>) (0.0042<m>, 0.0<m>)
        let v, scene = viewOf extent fig
        let texts = textsUnder (layer 1) scene
        Assert.Equal<string list>([ "4.2 mm" ], texts |> List.map (fun r -> r.Text))

        // Heads at both ends, their tips on the points.
        let heads = pathsUnder (layer 1) scene |> List.filter (fun (_, st, f) -> st.IsNone && f.IsSome)
        Assert.Equal(1, heads.Length)
        let segs, _, _ = heads.Head
        let tips = segs |> Array.choose (function MoveTo p -> Some(toPx v p) | _ -> None)
        let a = toPx v { X = v.X.Project 0.0; Y = v.Y.Project 0.0 }
        let b = toPx v { X = v.X.Project 0.0042; Y = v.Y.Project 0.0 }
        Assert.Equal(2, tips.Length)
        for (ex, ey) in [ b; a ] do
            Assert.True(tips |> Array.exists (fun (x, y) -> abs (x - ex) < 0.01 && abs (y - ey) < 0.01), sprintf "no tip at %A in %A" (ex, ey) tips)

    /// A dimension writes what an axis would: a prefix chosen by the length, a unit's own
    /// symbol, a vertical one in y's unit, a slant in x's when the two share a dimension.
    [<Theory>]
    [<InlineData(0.0042, 0.0, "4.2 mm")>]
    [<InlineData(1500.0, 0.0, "1.5 km")>]
    [<InlineData(0.0, 0.25, "250 mm")>]
    [<InlineData(3.0, 4.0, "5 m")>]
    [<InlineData(2.0, 0.0, "2 m")>]
    let ``a dimension's text`` (dx: float, dy: float, expected: string) =
        let fig =
            Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-1.0<m>, 1.0<m>)
            |> Chart.addDimension U.metre U.metre (0.0<m>, 0.0<m>) (dx * 1.0<m>, dy * 1.0<m>)

        let _, scene = viewOf extent fig
        Assert.Equal<string list>([ expected ], textsUnder (layer 1) scene |> List.map (fun r -> r.Text))

    /// A slant across two dimensions has no length, and is refused by name.
    [<Fact>]
    let ``a dimension across two dimensions along a slant is refused`` () =
        let ex =
            Assert.Throws<ArgumentException>(fun () ->
                Chart.dimension U.second U.metre (0.0<s>, 0.0<m>) (1.0<s>, 1.0<m>) |> ignore)

        Assert.Contains("one dimension", ex.Message)

    /// **Gate B3, its second half.** A brace under a key spans exactly that layer's bounds, to
    /// 0.5 px: an arrow from (−1, 0.2) m to (1.5, 0.6) m is braced from x = −1 to 1.5, at y = 0.2.
    [<Fact>]
    let ``a brace under a key spans its bounds (gate B3)`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addArrow U.metre U.metre (-1.0<m>, 0.2<m>) (1.5<m>, 0.6<m>)
            |> Chart.withName "force"
            |> Chart.addBraceUnder "force" "F"

        let v, scene = viewOf extent fig
        let segs, _, _ = pathsUnder (layer 2) scene |> List.head
        let pts = pointsOf segs |> Array.map (toPx v)
        let ax, ay = toPx v { X = v.X.Project -1.0; Y = v.Y.Project 0.2 }
        let bx, by = toPx v { X = v.X.Project 1.5; Y = v.Y.Project 0.2 }
        let fx, fy = pts.[0]
        let lx, ly = pts.[pts.Length - 1]
        Assert.InRange(fx - ax, -0.5, 0.5)
        Assert.InRange(fy - ay, -0.5, 0.5)
        Assert.InRange(lx - bx, -0.5, 0.5)
        Assert.InRange(ly - by, -0.5, 0.5)

        // Its tip 8 px below the span's middle, and its label below that.
        let tip = pts |> Array.maxBy snd
        Assert.InRange(snd tip - ay - 8.0, -1e-9, 1e-9)
        let label = textsUnder (layer 2) scene |> List.exactlyOne
        Assert.Equal("F", label.Text)
        Assert.Equal(BaselineHanging, label.Baseline)

    /// A brace needs a key that names one layer, and says which names there are.
    [<Fact>]
    let ``a brace under a missing key names the layers there are`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.0<m>, 1.0<m>)
            |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 0.5<m>
            |> Chart.withName "wheel"

        let ex = Assert.Throws<ArgumentException>(fun () -> Chart.addBraceUnder "axle" "" fig |> ignore)
        Assert.Contains("wheel", ex.Message)

    /// An angle is an arc at the radius about the vertex, the shorter way round, or a square
    /// corner when it is right; its label sits past the arc's middle.
    [<Fact>]
    let ``an angle is an arc at its radius, a right angle a corner`` () =
        let canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
        let fig = canvas |> Chart.addAngle U.metre U.metre (0.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) (1.0<m>, 0.577<m>) "θ"
        let v, scene = viewOf extent fig
        let segs, _, _ = pathsUnder (layer 1) scene |> List.head
        let o = toPx v { X = v.X.Project 0.0; Y = v.Y.Project 0.0 }
        let ends = segs |> Array.choose (function MoveTo p | CubicTo(_, _, p) -> Some(toPx v p) | _ -> None)
        Assert.True(ends.Length >= 2)
        for (x, y) in ends do
            Assert.InRange(sqrt ((x - fst o) ** 2.0 + (y - snd o) ** 2.0) - 18.0, -1e-9, 1e-9)
        // Counter-clockwise from x: the arc rises (y down on the page).
        Assert.True(snd ends.[ends.Length - 1] < snd ends.[0])
        Assert.Equal("θ", (textsUnder (layer 1) scene |> List.exactlyOne).Text)

        let right = canvas |> Chart.addAngle U.metre U.metre (0.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) (0.0<m>, 1.0<m>) ""
        let _, rscene = viewOf extent right
        let rsegs, _, _ = pathsUnder (layer 1) rscene |> List.exactlyOne
        Assert.False(rsegs |> Array.exists (function CubicTo _ -> true | _ -> false))
        Assert.Equal(3, rsegs.Length)

    /// A number line is the axis compiler's: its tick labels and title are what an axis over
    /// the same range would write, prefix included.
    [<Fact>]
    let ``a number line ticks as an axis does`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addNumberLine U.metre U.metre (-1.5<m>, 0.0<m>) (1.5<m>, 0.0<m>) U.second (0.0<s>, 0.004<s>) "t"

        let _, scene = viewOf extent fig
        let spec = Axis.auto Unicode "t" (Scale.linear U.second (0.0<s>, 0.004<s>))
        let texts = textsUnder (layer 1) scene |> List.map (fun r -> r.Text)
        Assert.Equal<string list>((spec.Ticks |> Array.map (fun t -> t.Label) |> List.ofArray) @ [ spec.Title ], texts)
        Assert.Equal("t [ms]", spec.Title)

    /// A spring is a zigzag of two strokes a coil, its width across on the page, its ends the
    /// points.
    [<Fact>]
    let ``a spring zigzags between its ends`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addSpring U.metre U.metre (-1.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) 5

        let v, scene = viewOf extent fig
        let segs, _, _ = pathsUnder (layer 1) scene |> List.exactlyOne
        let pts = pointsOf segs |> Array.map (toPx v)
        Assert.Equal(2 * 5 + 4, pts.Length)
        let ys = pts |> Array.map snd
        Assert.InRange(Array.max ys - Array.min ys - 10.0, -1e-9, 1e-9)
        let a = toPx v { X = v.X.Project -1.0; Y = v.Y.Project 0.0 }
        Assert.InRange(fst pts.[0] - fst a, -1e-9, 1e-9)

    /// A ground is a line with hatching under a clip of a strip on its side.
    [<Fact>]
    let ``a ground is a line over a clipped hatch`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addGround U.metre U.metre (-1.0<m>, -0.5<m>) (1.0<m>, -0.5<m>)

        let v, scene = viewOf extent fig

        match Scene.tryFindKey (layer 1) scene with
        | Some sub ->
            let clips = sub |> Scene.fold (fun acc x -> match x with Clip(s, _) -> s :: acc | _ -> acc) []
            Assert.Equal(1, clips.Length)
            let ys = pointsOf clips.Head |> Array.map (toPx v >> snd)
            Assert.InRange(Array.max ys - Array.min ys - 8.0, -1e-9, 1e-9)
            // Below the line, on a ground drawn left to right.
            let line = toPx v { X = v.X.Project 0.0; Y = v.Y.Project -0.5 }
            Assert.InRange(Array.min ys - snd line, -1e-9, 1e-9)
        | None -> failwith "no ground"

    /// Sizes across are px: a deeper brace, a wider spring, an offset dimension with extension
    /// lines; a number line has none, and a layer that is not a mark is refused.
    [<Fact>]
    let ``withMarkSize sizes the last mark`` () =
        let canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
        let v, scene = viewOf extent (canvas |> Chart.addBrace U.metre U.metre (-1.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) "" |> Chart.withMarkSize 20.0<px>)
        let segs, _, _ = pathsUnder (layer 1) scene |> List.head
        let y0 = snd (toPx v { X = v.X.Project 0.0; Y = v.Y.Project 0.0 })
        Assert.InRange((pointsOf segs |> Array.map (toPx v >> snd) |> Array.max) - y0 - 20.0, -1e-9, 1e-9)

        let _, dscene = viewOf extent (canvas |> Chart.addDimension U.metre U.metre (-1.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) |> Chart.withMarkSize 12.0<px>)
        let shaft, _, _ = pathsUnder (layer 1) dscene |> List.find (fun (_, st, _) -> st.IsSome)
        Assert.Equal(3, shaft |> Array.filter (function MoveTo _ -> true | _ -> false) |> Array.length)

        Assert.Throws<ArgumentException>(fun () -> canvas |> Chart.withMarkSize 4.0<px> |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> canvas |> Chart.addBrace U.metre U.metre (0.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) "" |> Chart.withMarkSize -1.0<px> |> ignore) |> ignore

    /// The unit-optional spellings are the typed ones.
    [<Fact>]
    let ``Chart.Dimension added to Chart.Canvas is Chart.addDimension`` () =
        let typed =
            Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-1.0<m>, 1.0<m>)
            |> Chart.addDimension U.metre U.metre (0.0<m>, 0.0<m>) (0.5<m>, 0.0<m>)
            |> Chart.addSpring U.metre U.metre (0.0<m>, 0.5<m>) (0.5<m>, 0.5<m>) 4

        let erased =
            Marey.Chart.Canvas(-1.0, 1.0, -1.0, 1.0, U.metre, U.metre)
            |> Marey.Chart.add (Marey.Chart.Dimension(0.0, 0.0, 0.5, 0.0, U.metre, U.metre))
            |> Marey.Chart.add (Marey.Chart.Spring(0.0, 0.5, 0.5, 0.5, 4, U.metre, U.metre))

        Assert.Equal(Chart.render SvgBackend.render extent typed, Chart.render SvgBackend.render extent erased)

    /// A mark draws on: its strokes by arc length over the first four fifths, its text over the
    /// last, so halfway through five eighths of the brace is drawn.
    [<Fact>]
    let ``a mark draws on by arc length`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addBrace U.metre U.metre (-1.0<m>, 0.0<m>) (1.0<m>, 0.0<m>) "L"

        let reveal = Reveal.ofGeom 0.0 (fig.Panels.[0].Layers.[1].Geom)
        let _, scene = viewOf extent fig
        let sub = (Scene.tryFindKey (layer 1) scene).Value
        let half = reveal 0.5 sub
        let full = sub |> Scene.fold (fun acc x -> match x with Path(s, Some _, _, _) -> acc + float (PathSeg.length s) | _ -> acc) 0.0
        let drawn = half |> Scene.fold (fun acc x -> match x with Path(s, Some _, _, _) -> acc + float (PathSeg.length s) | _ -> acc) 0.0
        Assert.InRange(drawn / full - 0.625, -1e-6, 1e-6)

// ======================================================================================
// Placement (phase B3): nextTo, alignTo, arrange, at
// ======================================================================================

module Placement =

    /// A measurer no plain-text estimate agrees with: 12 px a character, 9 up and 3 down. A
    /// placement resolved against anything but the figure's own measurer is off by the
    /// difference.
    let private wide =
        { new ITextMeasurer with
            member _.Measure _ text =
                { Advance = 12.0<px> * float text.Length
                  Ascent = 9.0<px>
                  Descent = 3.0<px> } }

    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

    let private label (text: string) (fig: Figure) =
        fig |> Marey.Chart.add (Chart.textIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ text ])

    let private sceneWith (m: ITextMeasurer) (extent: Extent<px>) (fig: Figure) =
        let shot = Chart.arrangeFor m extent fig
        (Chart.panelsIn m shot fig).[0], Chart.toSceneIn m shot fig, shot

    /// A box on the surface, px, y down: (x0, y0, x1, y1).
    let private boxOf (pts: (float * float)[]) =
        let xs, ys = Array.map fst pts, Array.map snd pts
        Array.min xs, Array.min ys, Array.max xs, Array.max ys

    /// The surface box of the paths under a key, its geometry (an arrow's shaft and head).
    let private pathBox (v: PanelView) (key: Key) (scene: Node) =
        pathsUnder key scene |> List.collect (fun (s, _, _) -> pointsOf s |> Array.map (toPx v) |> List.ofArray) |> Array.ofList |> boxOf

    /// The surface box of the one text run under a key, after the translation it was placed by,
    /// measured by `m`.
    let private textBox (m: ITextMeasurer) (v: PanelView) (key: Key) (scene: Node) =
        let rec find (t: Affine<nd, nd>) (n: Node) =
            match n with
            | Text r -> Some(t, r)
            | Transform(t', c) -> find (Affine.compose t' t) c
            | Group ns -> ns |> Array.tryPick (find t)
            | Keyed(_, c) | Annotated(_, c) | Opacity(_, c) | Clip(_, c) -> find t c
            | _ -> None

        match Scene.tryFindKey key scene |> Option.bind (find Affine.identity) with
        | Some(t, r) ->
            let ax, ay = toPx v (Affine.apply t r.At)
            let b = TextMeasure.bounds m r.Font r.Anchor r.Baseline r.Rotation r.Text
            ax + float b.X0, ay + float b.Y0, ax + float b.X1, ay + float b.Y1
        | None -> failwithf "no text under %A" key

    let private arrowTo (x: float<m>) (y: float<m>) =
        canvas
        |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.5<m>) (x, y)
        |> Chart.withName "F"
        |> label "F = 9.81 N"
        |> Chart.nextTo "F" Side.Right 8.0<px>

    /// **Gate B4 (next to).** A label `nextTo` an arrow's tip, `Right`, 8 px, sits 8 px from the
    /// arrow's box to 0.1 px, centred on it, at 640 × 360 and at 1280 × 720, under a measurer
    /// whose widths no estimate shares. *Break:* resolve against the label's plain-text box (the
    /// approximate measurer's) before measurement.
    [<Theory>]
    [<InlineData(640.0, 360.0)>]
    [<InlineData(1280.0, 720.0)>]
    let ``a label next to an arrow sits its gap from it (gate B4)`` (w: float, h: float) =
        let v, scene, _ = sceneWith wide (Chart.size w h) (arrowTo 0.5<m> 0.3<m>)
        let _, ay0, ax1, ay1 = pathBox v (layer 1) scene
        let lx0, ly0, _, ly1 = textBox wide v (layer 2) scene
        Assert.InRange(lx0 - (ax1 + 8.0), -0.1, 0.1)
        Assert.InRange((ly0 + ly1) / 2.0 - (ay0 + ay1) / 2.0, -0.1, 0.1)

    /// Gate B4 in a film: one shot, the arrow's tip moving from frame to frame, and the label
    /// 8 px from it in each.
    [<Fact>]
    let ``a label follows a moving arrow through a film (gate B4)`` () =
        let extent = Chart.size 640.0 360.0
        let shot = Chart.arrangeFor wide extent (arrowTo 0.5<m> 0.3<m>)

        for x in [ -0.2<m>; 0.4<m>; 1.1<m> ] do
            let fig = arrowTo x (0.6<m> - x / 2.0)
            let v = (Chart.panelsIn wide shot fig).[0]
            let scene = Chart.toSceneIn wide shot fig
            let _, ay0, ax1, ay1 = pathBox v (layer 1) scene
            let lx0, ly0, _, ly1 = textBox wide v (layer 2) scene
            Assert.InRange(lx0 - (ax1 + 8.0), -0.1, 0.1)
            Assert.InRange((ly0 + ly1) / 2.0 - (ay0 + ay1) / 2.0, -0.1, 0.1)

    /// The other sides, and alignment: above puts the label's bottom 8 px over the box, centred
    /// along; alignTo's left edge puts the two left edges together.
    [<Fact>]
    let ``above, below, left and an aligned edge`` () =
        let extent = Chart.size 640.0 360.0
        let base' = canvas |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.5<m>) (0.5<m>, 0.3<m>) |> Chart.withName "F" |> label "F"

        let check (side: Side) (test: float * float * float * float -> float * float * float * float -> unit) =
            let v, scene, _ = sceneWith wide extent (base' |> Chart.nextTo "F" side 6.0<px>)
            test (pathBox v (layer 1) scene) (textBox wide v (layer 2) scene)

        check Side.Above (fun (ax0, ay0, ax1, _) (lx0, _, lx1, ly1) ->
            Assert.InRange(ay0 - 6.0 - ly1, -0.1, 0.1)
            Assert.InRange((lx0 + lx1) / 2.0 - (ax0 + ax1) / 2.0, -0.1, 0.1))

        check Side.Below (fun (_, _, _, ay1) (_, ly0, _, _) -> Assert.InRange(ly0 - (ay1 + 6.0), -0.1, 0.1))
        check Side.Left (fun (ax0, _, _, _) (_, _, lx1, _) -> Assert.InRange(ax0 - 6.0 - lx1, -0.1, 0.1))

        let v, scene, _ = sceneWith wide extent (base' |> Chart.alignTo "F" Edge.Left)
        let ax0, _, _, _ = pathBox v (layer 1) scene
        let lx0, _, _, _ = textBox wide v (layer 2) scene
        Assert.InRange(lx0 - ax0, -0.1, 0.1)

    /// `arrange` puts each named layer after the first beside the one before it; a placed
    /// layer is placed against where the layer it names was put.
    [<Fact>]
    let ``arrange puts layers in a row`` () =
        let fig =
            canvas
            |> label "a" |> Chart.withName "a"
            |> label "bb" |> Chart.withName "b"
            |> label "ccc" |> Chart.withName "c"
            |> Chart.arrange [ "a"; "b"; "c" ] Side.Right 10.0<px>

        let v, scene, _ = sceneWith wide (Chart.size 640.0 360.0) fig
        let _, _, a1, _ = textBox wide v (layer 1) scene
        let b0, _, b1, _ = textBox wide v (layer 2) scene
        let c0, _, _, _ = textBox wide v (layer 3) scene
        Assert.InRange(b0 - (a1 + 10.0), -0.1, 0.1)
        Assert.InRange(c0 - (b1 + 10.0), -0.1, 0.1)

    /// A place at a point centres the layer's box on it.
    [<Fact>]
    let ``a place at a point centres the layer on it`` () =
        let fig = canvas |> label "centred" |> Chart.withPlace (Some(Place.At(1.0, -0.5)))
        let v, scene, _ = sceneWith wide (Chart.size 640.0 360.0) fig
        let x0, y0, x1, y1 = textBox wide v (layer 1) scene
        let px, py = toPx v { X = v.X.Project 1.0; Y = v.Y.Project -0.5 }
        Assert.InRange((x0 + x1) / 2.0 - px, -0.1, 0.1)
        Assert.InRange((y0 + y1) / 2.0 - py, -0.1, 0.1)

    /// A cycle is refused, naming its layers in order; so is a self-reference and a name no
    /// layer has.
    [<Fact>]
    let ``a cycle of places is refused by name`` () =
        let fig =
            canvas
            |> label "a" |> Chart.withName "a" |> Chart.nextTo "c" Side.Right 4.0<px>
            |> label "b" |> Chart.withName "b" |> Chart.nextTo "a" Side.Right 4.0<px>
            |> label "c" |> Chart.withName "c" |> Chart.nextTo "b" Side.Right 4.0<px>

        let ex = Assert.Throws<ArgumentException>(fun () -> sceneWith wide (Chart.size 640.0 360.0) fig |> ignore)
        Assert.Contains("'a' → 'c' → 'b' → 'a'", ex.Message)

        let self = canvas |> label "a" |> Chart.withName "a" |> Chart.nextTo "a" Side.Right 4.0<px>
        let ex = Assert.Throws<ArgumentException>(fun () -> sceneWith wide (Chart.size 640.0 360.0) self |> ignore)
        Assert.Contains("'a' → 'a'", ex.Message)

        let missing = canvas |> label "a" |> Chart.withName "a" |> label "b" |> Chart.nextTo "z" Side.Right 4.0<px>
        let ex = Assert.Throws<ArgumentException>(fun () -> sceneWith wide (Chart.size 640.0 360.0) missing |> ignore)
        Assert.Contains("'z'", ex.Message)
        Assert.Contains("[a]", ex.Message)

    /// A placed layer does not widen a plot's domain: a label whose data is far off is moved
    /// beside the line, and the axes are the line's.
    [<Fact>]
    let ``a placed layer leaves a plot's domain alone`` () =
        let line = Chart.lineIn U.second U.metre [ 0.0<s>; 1.0<s> ] [ 0.0<m>; 1.0<m> ] |> Chart.withName "line"
        let far = line |> Marey.Chart.add (Chart.textIn U.second U.metre [ 50.0<s> ] [ 80.0<m> ] [ "far" ])
        let v0, _, _ = sceneWith wide (Chart.size 640.0 360.0) line
        let v1, _, _ = sceneWith wide (Chart.size 640.0 360.0) (far |> Chart.nextTo "line" Side.Above 4.0<px>)
        Assert.Equal(v0.X.Domain, v1.X.Domain)
        Assert.Equal(v0.Y.Domain, v1.Y.Domain)

    /// A figure that places nothing draws as before: no translation in any layer.
    [<Fact>]
    let ``nothing placed, nothing moved`` () =
        let fig = canvas |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.5<m>) (0.5<m>, 0.3<m>) |> label "F"
        let _, scene, _ = sceneWith wide (Chart.size 640.0 360.0) fig

        match Scene.tryFindKey (layer 2) scene with
        | Some(Transform _) -> failwith "an unplaced layer was translated"
        | _ -> ()

// A plane: a canvas with a grid and the axes through the origin.

module Plane =

    let private plane = Chart.plane U.metre U.metre (-3.0<m>, 3.0<m>) (-2.0<m>, 2.0<m>) 1.0<m> 1.0<m>

    let private named (name: string) (fig: Figure) =
        fig.Panels.[0].Layers |> Array.find (fun l -> l.Name = name)

    /// Each segment of a layer, as (x0, y0, x1, y1).
    let private segmentsOf (l: Layer) =
        let xs, ys = Erase.seriesValues l.Data

        match l.Geom with
        | GeomSegment(x1, y1) -> Array.init xs.Length (fun i -> xs.[i], ys.[i], float x1.[i], float y1.[i])
        | g -> failwithf "not a segment layer: %A" g

    /// A plane of (−3, 3) × (−2, 2) by 1 m has seven lines up and five across, each from edge to
    /// edge, and two axes through the origin. *Break:* drop the ends' tolerance in `multiples`
    /// (0.7 and ±0.3 are then lost to rounding at a step of 0.1).
    [<Fact>]
    let ``a plane has a grid at every step and the axes through the origin`` () =
        let grid = segmentsOf (named "grid" plane)
        let ups = grid |> Array.filter (fun (x0, _, x1, _) -> x0 = x1)
        let acrosses = grid |> Array.filter (fun (_, y0, _, y1) -> y0 = y1)
        Assert.Equal<float[]>([| -3.0 .. 3.0 |], ups |> Array.map (fun (x, _, _, _) -> x))
        Assert.Equal<float[]>([| -2.0 .. 2.0 |], acrosses |> Array.map (fun (_, y, _, _) -> y))
        Assert.All(ups, fun (_, y0, _, y1) -> Assert.Equal((-2.0, 2.0), (y0, y1)))
        Assert.All(acrosses, fun (x0, _, x1, _) -> Assert.Equal((-3.0, 3.0), (x0, x1)))
        let axes = segmentsOf (named "axes" plane)
        Assert.Equal<(float * float * float * float)[]>([| 0.0, -2.0, 0.0, 2.0; -3.0, 0.0, 3.0, 0.0 |], axes)
        let fine = Chart.plane U.metre U.metre (0.0<m>, 0.7<m>) (-0.3<m>, 0.3<m>) 0.1<m> 0.1<m>
        let fineGrid = segmentsOf (named "grid" fine)
        Assert.Equal(8 + 7, fineGrid.Length)

    /// The grid is the theme's, the axes its foreground and wider, and neither is in a legend
    /// nor widens the canvas.
    [<Fact>]
    let ``a plane's grid is faint, its axes dark, its domain the stated one`` () =
        let theme = plane.Theme
        Assert.Equal(theme.GridColor, (named "grid" plane).Style.Color)
        Assert.Equal(theme.Foreground, (named "axes" plane).Style.Color)
        Assert.True((named "axes" plane).Style.Width > (named "grid" plane).Style.Width)
        Assert.Equal(LegendNone, plane.Panels.[0].Legend)
        let v, _ = viewOf (Chart.size 600.0 400.0) plane
        Assert.Equal(-3.0, v.X.Invert 0.0<nd>, 9)
        Assert.Equal(3.0, v.X.Invert 1.0<nd>, 9)
        Assert.Equal(-2.0, v.Y.Invert 0.0<nd>, 9)
        Assert.Equal(2.0, v.Y.Invert 1.0<nd>, 9)

    /// A plane away from the origin draws no axes, and a step that is not positive is refused.
    [<Fact>]
    let ``a plane away from the origin has no axes, and a bad step is refused`` () =
        let away = Chart.plane U.metre U.metre (1.0<m>, 4.0<m>) (1.0<m>, 3.0<m>) 1.0<m> 1.0<m>
        Assert.DoesNotContain(away.Panels.[0].Layers, fun l -> l.Name = "axes")
        let half = Chart.plane U.metre U.metre (1.0<m>, 4.0<m>) (-1.0<m>, 3.0<m>) 1.0<m> 1.0<m>
        Assert.Equal<(float * float * float * float)[]>([| 1.0, 0.0, 4.0, 0.0 |], segmentsOf (named "axes" half))
        Assert.Throws<ArgumentException>(fun () -> Chart.plane U.metre U.metre (0.0<m>, 1.0<m>) (0.0<m>, 1.0<m>) 0.0<m> 1.0<m> |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> Chart.plane U.metre U.metre (0.0<m>, 1.0<m>) (0.0<m>, 1.0<m>) 1.0<m> -1.0<m> |> ignore) |> ignore

// ======================================================================================
// The storyboard over parts (phase B4): stage, reveal, hide, growFrom, indicate, moveBy
// ======================================================================================

module Parts =

    open Marey.Storyboard

    let private surface = Chart.size 640.0 360.0

    /// Q6's diagram as one figure of six named layers: a plane, two forces, a brace under one,
    /// a dimension and a dot.
    let private q6 =
        Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
        |> Chart.addGround U.metre U.metre (-1.8<m>, -0.8<m>) (1.8<m>, -0.8<m>) |> Chart.withName "plane"
        |> Chart.addVector U.metre U.metre (0.0<m>, -0.2<m>) (0.0<m>, -0.55<m>) |> Chart.withName "weight"
        |> Chart.addVector U.metre U.metre (0.0<m>, -0.2<m>) (0.9<m>, 0.0<m>) |> Chart.withName "push"
        |> Chart.addBraceUnder "push" "F"
        |> Chart.withName "brace"
        |> Chart.addDimension U.metre U.metre (-1.0<m>, 0.6<m>) (1.0<m>, 0.6<m>) |> Chart.withName "span"
        |> Chart.addDot U.metre U.metre (0.0<m>, -0.2<m>) 4.0<px> |> Chart.withName "body"

    let private names = [ "plane"; "weight"; "push"; "brace"; "span"; "body" ]

    let private castThenReveal =
        scene {
            let! fig = stage q6

            do! names |> List.fold (fun acc n -> scene { do! acc
                                                         do! reveal (fig.Layer n) |> over 0.25<s> }) (scene { return () })
        }

    /// Opacity directly over a keyed subtree: the edit a hidden layer carries.
    let private opacityAt (key: Key) (scene: Node) =
        match Scene.tryFindKey key scene with
        | Some(Opacity(a, _)) -> Some a
        | Some _ -> None
        | None -> failwithf "no layer %A in the frame" key

    /// **Gate B5 (cast, then reveal).** Q6 as one figure of six layers, revealed in turn: every
    /// frame's scene holds every layer's key, those not yet shown at opacity 0, and the frame at
    /// the end is byte-identical to the figure drawn alone. *Break:* stage each layer by `draw`
    /// (the stage then holds only the last).
    [<Fact>]
    let ``cast, then reveal: every key on every frame, the last frame the figure (gate B5)`` () =
        let film = Film.ofStory 32 surface castThenReveal
        Assert.Equal(1.5<s>, film.Duration)

        for i in 0..30 do
            let t = film.Duration * float i / 30.0
            let frame = film.Frames.At t

            names
            |> List.iteri (fun j _ ->
                let key = layer (j + 1)
                let shown = t >= 0.25<s> * float (j + 1)
                let begun = t > 0.25<s> * float j

                match opacityAt key frame with
                | Some 0.0 -> Assert.False(begun, sprintf "layer %d hidden at %g s" (j + 1) (float t))
                | Some a -> Assert.True(begun && not shown && a > 0.0 && a < 1.0, sprintf "layer %d at %g s: %g" (j + 1) (float t) a)
                | None -> Assert.True(shown || (begun && false), sprintf "layer %d shown at %g s" (j + 1) (float t)))

        let last = SvgBackend.render surface (film.Frames.At film.Duration)
        Assert.Equal(Chart.render SvgBackend.render surface q6, last)

    /// `hide` takes a part away again at once, or over a duration, until it is revealed.
    [<Fact>]
    let ``hide and reveal again`` () =
        let story =
            scene {
                let! fig = draw q6
                do! hide (fig.Layer "push")
                do! wait 0.5<s>
                do! reveal (fig.Layer "push") |> over 0.5<s>
            }

        let film = Film.ofStory 8 surface story
        Assert.Equal(Some 0.0, opacityAt (layer 3) (film.Frames.At 0.25<s>))
        Assert.Equal(Some 0.5, opacityAt (layer 3) (film.Frames.At 0.75<s>))
        Assert.Equal(None, opacityAt (layer 2) (film.Frames.At 0.25<s>))
        Assert.Equal(Chart.render SvgBackend.render surface q6, SvgBackend.render surface (film.Frames.At film.Duration))

    /// A layer handle names one layer by name, and refuses a name no layer has, listing those
    /// there are.
    [<Fact>]
    let ``a layer handle is found by name`` () =
        let story =
            scene {
                let! fig = stage q6
                do! reveal (fig.Layer "weight")
            }

        let frame = (Film.ofStory 4 surface story).Frames.At 0.0<s>
        Assert.Equal(None, opacityAt (layer 2) frame)
        Assert.Equal(Some 0.0, opacityAt (layer 3) frame)

        let bad = scene { let! fig = stage q6 in do! reveal (fig.Layer "normal") }
        let ex = Assert.Throws<ArgumentException>(fun () -> Storyboard.duration bad |> ignore)
        Assert.Contains("weight", ex.Message)

    /// An arrow grows from its tail: halfway, it is scaled by a half about its first point, and
    /// a finished growth leaves nothing behind.
    [<Fact>]
    let ``growFrom scales from the first point, and ends on the figure`` () =
        let story =
            scene {
                let! fig = stage q6
                do! growFrom (fig.Layer "push") |> over 1.0<s>
            }

        let film = Film.ofStory 8 surface story

        match Scene.tryFindKey (layer 3) (film.Frames.At 0.5<s>) with
        | Some(Transform(t, _)) ->
            Assert.Equal(0.5, float t.M11, 12)
            Assert.Equal(0.5, float t.M22, 12)
        | other -> failwithf "not grown: %A" other

        Assert.Equal(None, opacityAt (layer 3) (film.Frames.At 1.0<s>))
        Assert.Equal(Some 0.0, opacityAt (layer 2) (film.Frames.At 1.0<s>))

    /// Indicate scales a part up a fifth and back about its centre, and ends where it began.
    [<Fact>]
    let ``indicate pulses and returns`` () =
        let story =
            scene {
                let! fig = draw q6
                do! indicate (fig.Layer "body") |> over 1.0<s>
            }

        let film = Film.ofStory 8 surface story

        match Scene.tryFindKey (layer 6) (film.Frames.At 0.5<s>) with
        | Some(Transform(t, _)) -> Assert.Equal(1.2, float t.M11, 12)
        | other -> failwithf "not indicated: %A" other

        Assert.Equal(Chart.render SvgBackend.render surface q6, SvgBackend.render surface (film.Frames.At film.Duration))

    /// **D293's amendment, decided:** `moveBy` moves the figure on stage, so placement is
    /// resolved afresh on every frame, and a label `nextTo` the moved arrow goes with it.
    [<Fact>]
    let ``a label next to a moved part moves with it`` () =
        let fig =
            Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
            |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.5<m>) (0.0<m>, 0.0<m>)
            |> Chart.withName "F"
            |> Marey.Chart.add (Chart.textIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "F" ])
            |> Chart.nextTo "F" Side.Right 8.0<px>

        let story =
            scene {
                let! h = draw fig
                do! moveBy (1.0, 0.5) (h.Layer "F") |> over 1.0<s>
            }

        let shot, frames = Storyboard.shoot 8 TextMeasure.approx surface story
        let v = (Chart.panelsIn TextMeasure.approx shot fig).[0]

        let textX (scene: Node) =
            let rec find (dx: float<nd>) (n: Node) =
                match n with
                | Text r ->
                    // The box's left edge, as the layout measured it: the anchor plus the box's
                    // own offset from it.
                    let b = TextMeasure.bounds TextMeasure.approx r.Font r.Anchor r.Baseline r.Rotation r.Text
                    Some(r.At.X + dx + float b.X0 / float (v.Plot.X1 - v.Plot.X0) * 1.0<nd>)
                | Transform(t, c) -> find (dx + t.Dx) c
                | Group ns -> ns |> Array.tryPick (find dx)
                | Keyed(_, c) | Annotated(_, c) | Opacity(_, c) | Clip(_, c) -> find dx c
                | _ -> None

            (Scene.tryFindKey (layer 2) scene |> Option.bind (find 0.0<nd>)).Value

        let tipX (scene: Node) =
            pathsUnder (layer 1) scene |> List.collect (fun (s, _, _) -> pointsOf s |> Array.map (fun p -> fst (toPx v p)) |> List.ofArray) |> List.max

        for t in [ 0.0<s>; 0.5<s>; 1.0<s> ] do
            let frame = frames.At t
            let lx = fst (toPx v { X = textX frame; Y = 0.0<nd> })
            Assert.InRange(lx - (tipX frame + 8.0), -0.1, 0.1)

        // And the arrow is where it was moved to.
        let ex = fst (toPx v { X = v.X.Project 1.0; Y = 0.0<nd> })
        Assert.InRange(tipX (frames.At 1.0<s>) - ex, -0.5, 0.5)

// ======================================================================================
// The outline (phase B4, D303)
// ======================================================================================

module Outline =

    open Marey.Storyboard
    open Microsoft.FSharp.Data.UnitSystems.SI.UnitSymbols

    // The guide's `resonanceStory` (§10), its data rebuilt here.
    let private f0 = 1000.0<Hz>
    let private response (q: float) (f: float<Hz>) = let r = f / f0 in 2.0e-6<m> / sqrt ((1.0 - r * r) ** 2.0 + (r / q) ** 2.0)
    let private drive = Array.init 41 (fun i -> 900.0<Hz> + 5.0<Hz> * float i)

    let private resonanceStory =
        scene {
            let! points = draw (Chart.scatterIn U.hertz U.metre drive (drive |> Array.map (response 10.0))) |> over 1.0<s>
            do! wait 0.4<s>

            do!
                parallel'
                    [ points |> morphTo (Chart.scatterIn U.hertz U.metre drive (drive |> Array.map (response 25.0))) |> over 1.2<s>
                      points |> zoomToX (960.0, 1040.0) |> over 1.2<s> ]

            do! highlight points.[10] |> over 0.6<s>
            do! wait 0.6<s>
        }

    /// **Gate B6 (outline).** The outline of the guide's `resonanceStory` lists `draw` at 0 s,
    /// `morphTo` and `zoomToX` at 1.4 s and `highlight` at 2.6 s, each with its keys, and the
    /// story ends at 3.8 s; sampling the stages agrees: nothing moves in the waits, and each
    /// step's window is where the stage changes. *Break:* report durations before `over` (the
    /// handle's default, 1.0 s, for the morph).
    [<Fact>]
    let ``the outline of the resonance story (gate B6)`` () =
        let steps = Storyboard.outline resonanceStory
        let near (a: float<s>) (b: float<s>) = abs (float (a - b)) < 1e-9

        let expected =
            [ "draw", Keys.figure, 0.0<s>, 1.0<s>
              "morphTo", Keys.figure, 1.4<s>, 1.2<s>
              "zoomToX", Keys.figure, 1.4<s>, 1.2<s>
              "highlight", Keys.mark (layer 0) 10, 2.6<s>, 0.6<s> ]

        Assert.Equal(expected.Length, steps.Length)

        for (verb, key, start, d), step in List.zip expected (List.ofArray steps) do
            Assert.Equal(verb, step.Verb)
            Assert.Equal<Key[]>([| key |], step.Keys)
            Assert.True(near start step.Start, sprintf "%s starts at %g" verb (float step.Start))
            Assert.True(near d step.Duration, sprintf "%s runs %g" verb (float step.Duration))

        Assert.True(near 3.8<s> (Storyboard.duration resonanceStory))

        // The stages agree: still through the waits, moving inside the steps' windows.
        let st = Storyboard.stages resonanceStory
        let domainAt (t: float<s>) = (st.At t).Figure.Value.Panels.[0].Layers.[0].Data |> Erase.seriesScales |> fst |> fun x -> x.Domain
        let dataAt (t: float<s>) = (st.At t).Figure.Value.Panels.[0].Layers.[0].Data |> Erase.projectXY
        Assert.Equal(domainAt 1.05<s>, domainAt 1.35<s>)
        Assert.NotEqual(domainAt 1.45<s>, domainAt 2.55<s>)
        Assert.NotEqual<Vec2<nd>[]>(dataAt 1.45<s>, dataAt 2.55<s>)
        Assert.Equal(domainAt 2.65<s>, domainAt 3.75<s>)
        Assert.Equal(0, (st.At 2.5<s>).Edits.Length)
        Assert.True((st.At 2.9<s>).Edits.Length > 0)

    /// Steps over parts are outlined with their layer's key, in the order they start.
    [<Fact>]
    let ``an outline of a cast names the parts`` () =
        let fig =
            Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-1.0<m>, 1.0<m>)
            |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 0.5<m> |> Chart.withName "c"
            |> Chart.addArrow U.metre U.metre (0.0<m>, 0.0<m>) (0.5<m>, 0.0<m>) |> Chart.withName "r"

        let story =
            scene {
                let! h = stage fig
                do! reveal (h.Layer "c") |> over 0.5<s>
                do! growFrom (h.Layer "r") |> over 0.3<s>
                do! moveBy (0.2, 0.0) (h.Layer "r") |> over 0.4<s>
            }

        let steps = Storyboard.outline story
        Assert.Equal<string[]>([| "stage"; "reveal"; "growFrom"; "moveBy" |], steps |> Array.map (fun s -> s.Verb))
        Assert.Equal<Key[]>([| Keys.figure; layer 1; layer 2; layer 2 |], steps |> Array.map (fun s -> s.Keys.[0]))
        Assert.Equal<float<s>[]>([| 0.0<s>; 0.0<s>; 0.5<s>; 0.8<s> |], steps |> Array.map (fun s -> s.Start))

// ======================================================================================
// Morphing shapes (phase B4, D296, D297)
// ======================================================================================

module ShapeMorph =

    open Marey.Storyboard
    open Microsoft.FSharp.Data.UnitSystems.SI.UnitSymbols

    let private square =
        Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-2.0<m>, 2.0<m>)
        |> Chart.addRect U.metre U.metre (-1.0<m>, -1.0<m>) (1.0<m>, 1.0<m>)
        |> Chart.withColor (Color.rgb 0.8 0.15 0.15)

    let private circle =
        Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-2.0<m>, 2.0<m>)
        |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 1.0<m>
        |> Chart.withColor (Color.rgb 0.15 0.15 0.8)

    let private story =
        scene {
            let! h = draw square |> over 0.0<s>
            do! h |> morphTo circle |> over 1.0<s>
        }

    let private layerAt (t: float<s>) = ((Storyboard.stages story).At t).Figure.Value.Panels.[0].Layers.[1]

    let private firstPoint (l: Layer) =
        match l.Geom with
        | GeomShape(ShapePath segs) ->
            segs |> Array.pick (function MoveTo p -> Some p | _ -> None)
        | g -> failwithf "expected a path, got %A" g

    /// **A square into a circle, without the twist** (D296). The square starts at a corner and
    /// the circle at three o'clock; aligned, the circle's ring starts at its point nearest the
    /// corner's direction, so halfway the start sits on the diagonal. *Break:* `AlignStarts =
    /// false` pairs the corner (−1, −1) with three o'clock and the square's way round with the
    /// circle's opposite one: halfway the start is at (0, −0.5), 90°, and the outline has
    /// shrunk to half the circle (the next test fails too).
    [<Fact>]
    let ``a square morphs into a circle along the diagonal`` () =
        let p = firstPoint (layerAt 0.5<s>)
        let angle = atan2 (float p.Y) (float p.X) * 180.0 / System.Math.PI |> abs
        Assert.True(abs (angle % 90.0 - 45.0) < 0.5, sprintf "the start is at %g°" angle)

    /// Halfway the outline sits between the two: every sampled point's distance from the centre
    /// lies between the circle's radius and the square's half-diagonal.
    [<Fact>]
    let ``halfway the outline lies between the two`` () =
        match (layerAt 0.5<s>).Geom with
        | GeomShape(ShapePath segs) ->
            let rs =
                segs
                |> Array.choose (function MoveTo p | LineTo p -> Some(sqrt (float p.X ** 2.0 + float p.Y ** 2.0)) | _ -> None)

            Assert.True(rs.Length >= 64)
            Assert.All(rs, fun r -> Assert.InRange(r, 0.999, sqrt 2.0 + 1e-9))
        | g -> failwithf "expected a path, got %A" g

    /// The style goes with the outline (D297): the colour is between the two halfway, and at
    /// the end the layer is the target's own shape and colour.
    [<Fact>]
    let ``the colour goes with it and the end is the target`` () =
        let mid = (layerAt 0.5<s>).Style.Color
        let src, dst = square.Panels.[0].Layers.[1], circle.Panels.[0].Layers.[1]
        Assert.Equal(Color.mix 0.5 src.Style.Color dst.Style.Color, mid)
        let last = layerAt 1.0<s>
        Assert.Equal(dst.Geom, last.Geom)
        Assert.Equal(dst.Style.Color, last.Style.Color)

    /// Two dots move and resize together; a dot has no outline in data, so it is not a path.
    [<Fact>]
    let ``a dot moves and grows into another`` () =
        let dot (x: float<m>) (r: float<px>) = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-2.0<m>, 2.0<m>) |> Chart.addDot U.metre U.metre (x, 0.0<m>) r
        let s = scene { let! h = draw (dot 0.0<m> 4.0<px>) |> over 0.0<s> in do! h |> morphTo (dot 1.0<m> 8.0<px>) |> over 1.0<s> }
        let l = ((Storyboard.stages s).At 0.5<s>).Figure.Value.Panels.[0].Layers.[1]

        match l.Geom with
        | GeomShape(ShapeDot(x, y, r)) ->
            Assert.Equal(0.5, float x, 9)
            Assert.Equal(0.0, float y, 9)
            Assert.Equal(6.0<px>, r)
        | g -> failwithf "expected a dot, got %A" g

    /// **A moved dot keeps the axis where it was.** A lone point's domain is only the padding it
    /// was given; moved, it is given afresh, or the axis would read the old padding as a domain to
    /// keep (`examples/incline.fsx`: a dot moved to t = 0.3 s held the time axis open to −1 s).
    [<Fact>]
    let ``a moved dot does not widen its axis`` () =
        let fig =
            Chart.lineIn U.second U.metre [ 0.0<s>; 1.0<s> ] [ 0.0<m>; 1.0<m> ]
            |> Chart.addDot U.second U.metre (0.0<s>, 0.0<m>) 5.0<px>
            |> Chart.withName "now"

        let story =
            scene {
                let! h = draw fig
                do! moveBy (0.3, 0.3) (h.Layer "now") |> over 1.0<s>
            }

        let shot = Chart.arrangeFor TextMeasure.approx (Chart.size 400.0 300.0) fig
        let x0 (f: Figure) = (Chart.panelsIn TextMeasure.approx shot f).[0].X.Invert 0.0<nd>
        let before = x0 fig
        let after = x0 ((Storyboard.stages story).At 1.0<s>).Figure.Value
        Assert.Equal(before, after, 9)

    /// **A canvas draws no legend** unless asked: its layers are named to be placed and told
    /// about, not keyed. `withLegend` still puts one on.
    [<Fact>]
    let ``a canvas has no legend unless asked`` () =
        let fig =
            Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-1.0<m>, 1.0<m>)
            |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 0.5<m>
            |> Chart.withName "c"

        Assert.Equal(LegendNone, fig.Panels.[0].Legend)
        Assert.Equal(LegendTopRight, (fig |> Chart.withLegend LegendTopRight).Panels.[0].Legend)
