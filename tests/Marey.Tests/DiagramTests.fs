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
