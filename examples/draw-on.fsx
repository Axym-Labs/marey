// Drawing a figure on: a measured step response arriving in time, its model drawn over it, and the
// residuals growing below.
//
//   dotnet fsi examples/draw-on.fsx
//
// `drawOn` reveals each layer the way its kind of mark is drawn. A line is drawn in data order,
// as far along x as the reveal has gone, cut at the point interpolated there, so a time series
// grows in time and a steep stretch takes no longer than its share of the time axis. Measured
// points appear one by one in the order they were taken. Bars grow from their baseline, and
// `drawOnWith lag` starts each `lag` of a bar's time after the one before. The axes are not layers
// and are there from the start.
//
// This script writes a six-frame filmstrip and checks three claims about it.
#r "nuget: Marey.Plot"
#r "nuget: Marey.Backend.Svg"

open Marey
open Marey.UnitsOfMeasure
open Marey.Storyboard

// ---------------------------------------------------------------------------------------------
// The data: a second-order system's response to a unit step, sampled every 50 ms with a little
// noise, and the model it was fitted with.
// ---------------------------------------------------------------------------------------------

let damping = 0.35
let natural = 6.0 // rad/s

let model (t: float<s>) =
    let wd = natural * sqrt (1.0 - damping * damping)
    let decay = exp (-damping * natural * float t)
    1.0 - decay * (cos (wd * float t) + damping / sqrt (1.0 - damping * damping) * sin (wd * float t))

let sampled = Array.init 41 (fun i -> float i * 0.05<s>)
let fine = Array.init 201 (fun i -> float i * 0.01<s>)
let noise, _ = Rng.units sampled.Length (Rng.seeded 11UL)
let measured = Array.map2 (fun t u -> (model t + 0.06 * (u - 0.5)) * 1.0<m>) sampled noise
let residuals = Array.map2 (fun t (y: float<m>) -> y - model t * 1.0<m>) sampled measured

let response =
    Chart.lineIn U.second U.metre fine (fine |> Array.map (fun t -> model t * 1.0<m>))
    |> Chart.withName "model"
    |> Chart.addScatterIn U.second U.metre sampled measured
    |> Chart.withName "measured"
    |> Chart.withYLabel "x"
    |> Chart.withLegend LegendBottomRight
    |> Chart.withTitle "A step response, drawn on in time"

let residualPanel =
    Chart.barIn U.second U.metre sampled residuals
    |> Chart.withYLabel "residual"

let figure =
    response
    |> Chart.above residualPanel
    |> Chart.shareX
    |> Chart.withRowHeights [| 3.0; 1.0 |]

// ---------------------------------------------------------------------------------------------
// The storyboard: the axes at once, every layer drawn on together, a pause, and a fade.
// ---------------------------------------------------------------------------------------------

let story =
    scene {
        // No duration: a cut. The axes and titles are there from the first frame.
        let! fig = draw figure

        // The line in data order, the points one by one, the bars each starting a fifth of a
        // bar's time after the one before.
        do! drawOnWith 0.2 fig |> over 3.0<s>
        do! wait 1.0<s>

        // Faded out, and left hidden: the zero opacity it ends on stands to the end.
        do! fadeOut fig |> over 0.8<s>
    }

printfn "the storyboard runs for %g s" (float (Storyboard.duration story))

let extent = Chart.size 480.0 360.0
let film = Film.ofStory 16 extent story

// ---------------------------------------------------------------------------------------------
// The claims.
// ---------------------------------------------------------------------------------------------

// Halfway through the reveal, the model line ends half way along the time axis, at the model's
// own value there: data order, not arc length, which would put it further back, since the steep
// rise near the start is long on the page.
let layer = Keys.layer (Keys.panel 0 0) 0
let view = (Chart.panelsIn TextMeasure.approx film.Shot figure).[0]

let lastPoint (n: Node) =
    match Scene.tryFindKey layer n with
    | Some sub ->
        sub
        |> Scene.fold
            (fun acc x ->
                match x with
                | Path(segs, _, _, _) ->
                    match segs.[segs.Length - 1] with
                    | LineTo p
                    | MoveTo p -> Some p
                    | _ -> acc
                | _ -> acc)
            None
    | None -> None

match lastPoint (film.Frames.At 1.5<s>) with
| Some p ->
    let t, x = view.X.Invert p.X, view.Y.Invert p.Y
    printfn "halfway, the model is drawn to t = %.3f s, x = %.4f m; the model there is %.4f m" t x (model (t * 1.0<s>))
| None -> printfn "halfway, the model line is not drawn"

// A finished reveal leaves nothing behind: the frame after it is the figure drawn on its own.
let afterReveal = SvgBackend.render extent (film.Frames.At 3.5<s>)
printfn "after the reveal, the frame is the figure itself: %b" (afterReveal = Chart.render SvgBackend.render extent figure)

// One layout for the whole film: the panels hold still while the layers arrive.
let plotRects (n: Node) =
    n |> Scene.fold (fun acc x -> match x with Transform(a, _) -> a :: acc | _ -> acc) []

let fractions = [| 0.05; 0.2; 0.4; 0.6; 0.8; 0.95 |]
let frames = fractions |> Array.map (fun u -> film.Frames.At(u * film.Duration))
printfn "the panels hold still across all %d frames: %b" frames.Length ((frames |> Array.map plotRects |> Array.distinct).Length = 1)

// ---------------------------------------------------------------------------------------------
// The filmstrip: three columns, two rows.
// ---------------------------------------------------------------------------------------------

let cell (row: int) (col: int) (node: Node) =
    let squeeze: Affine<nd, nd> = Affine.scale (1.0 / 3.0) 0.5

    let slide: Affine<nd, nd> =
        Affine.translate
            { X = float col / 3.0 * 1.0<nd>
              Y = (1.0 - float (row + 1) / 2.0) * 1.0<nd> }

    Transform(Affine.compose squeeze slide, node)

let strip =
    Group
        [| Scene.rect None (Some(Solid Color.white)) Rect.unit
           yield! frames |> Array.mapi (fun i f -> cell (i / 3) (i % 3) f) |]

let out = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "draw-on.svg")
System.IO.File.WriteAllText(out, SvgBackend.render (Chart.size 1440.0 720.0) strip)
printfn "wrote %s" out
