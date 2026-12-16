// A block sliding down an incline: the free-body diagram drawn part by part, then the block let go,
// its position over time plotted beside it with a dot that keeps up.
//
//   dotnet fsi examples/incline.fsx
//
// The diagram is a canvas in metres: the slope is a polygon, the floor a ground mark, the angle an
// angle mark. The forces are vectors in newtons, drawn on the canvas at a stated scale (so many
// metres of page per newton), each with its label kept beside it by `Chart.nextTo`: the label is
// placed against the vector at layout, so it stays beside it in every frame, wherever the vector
// has moved to.
//
// The storyboard puts the whole figure on stage hidden (`stage`) and brings the parts on one by
// one (`reveal`, `growFrom`). Then the block slides: `moveBy` moves the block and its forces down
// the slope, eased by u², which is exactly the shape of constant acceleration from rest, and the
// dot on the plot follows the curve in short chords alongside.
//
// This script writes a six-frame filmstrip, prints the storyboard's outline, and checks three
// claims about the film.
#r "nuget: Marey.Plot"
#r "nuget: Marey.Backend.Svg"

open Marey
open Marey.UnitsOfMeasure
open Marey.Storyboard

// ---------------------------------------------------------------------------------------------
// The physics: a 2 kg block on a 30° slope with a friction coefficient of 0.3, let go from rest.
// ---------------------------------------------------------------------------------------------

let theta = System.Math.PI / 6.0
let mass = 2.0<kg>
let g = 9.81<m/s^2>
let mu = 0.3

let weight = mass * g
let normalForce = weight * cos theta
let friction = mu * normalForce
let accel = g * (sin theta - mu * cos theta)

// Along the slope from its foot: where the block starts and where it stops being filmed.
let s0, s1 = 1.9<m>, 0.5<m>
let slideTime = sqrt (2.0 * (s0 - s1) / accel)
let along (t: float<s>) = s0 - 0.5 * accel * t * t

// ---------------------------------------------------------------------------------------------
// The diagram.
// ---------------------------------------------------------------------------------------------

let slopeLength = 2.4<m>
let e = cos theta, sin theta // up the slope
let n = -(sin theta), cos theta // out of it
let at (s: float<m>) (h: float<m>) = s * fst e + h * fst n, s * snd e + h * snd n

let side = 0.3<m>

let blockAt (s: float<m>) =
    let corners = [ at (s - side / 2.0) 0.0<m>; at (s + side / 2.0) 0.0<m>; at (s + side / 2.0) side; at (s - side / 2.0) side ]
    List.map fst corners, List.map snd corners

// Forces are drawn from the block's centre, 3 cm of page per newton.
let perNewton = 0.03<m/N>
let centre = at s0 (side / 2.0)
let push (fx: float<N>, fy: float<N>) = fx * perNewton, fy * perNewton

let weightArrow = push (0.0<N>, -weight)
let normalArrow = push (normalForce * fst n, normalForce * snd n)
let frictionArrow = push (friction * fst e, friction * snd e)

let foot = 0.0<m>, 0.0<m>
let top = at slopeLength 0.0<m>

let diagram =
    Chart.canvas U.metre U.metre (-0.3<m>, 2.4<m>) (-0.4<m>, 1.9<m>)
    |> Chart.addPolygon U.metre U.metre [ 0.0<m>; fst top; fst top ] [ 0.0<m>; 0.0<m>; snd top ]
    |> Chart.withName "slope"
    |> Chart.addGround U.metre U.metre (-0.2<m>, 0.0<m>) (2.3<m>, 0.0<m>)
    |> Chart.withName "floor"
    |> Chart.addAngle U.metre U.metre foot (1.0<m>, 0.0<m>) top "θ"
    |> Chart.withName "angle"
    |> Chart.addPolygon U.metre U.metre (fst (blockAt s0)) (snd (blockAt s0))
    |> Chart.withName "block"
    |> Chart.addVector U.metre U.metre centre weightArrow
    |> Chart.withName "weight"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "mg" ]
    |> Chart.nextTo "weight" Side.Below 4.0<px>
    |> Chart.withName "weight label"
    |> Chart.withColor Color.black
    |> Chart.addVector U.metre U.metre centre normalArrow
    |> Chart.withName "normal"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "N" ]
    |> Chart.nextTo "normal" Side.Above 4.0<px>
    |> Chart.withName "normal label"
    |> Chart.withColor Color.black
    |> Chart.addVector U.metre U.metre centre frictionArrow
    |> Chart.withName "friction"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "μN" ]
    |> Chart.nextTo "friction" Side.Right 4.0<px>
    |> Chart.withName "friction label"
    |> Chart.withColor Color.black
    |> Chart.withTitle "A block on a 30° slope, μ = 0.3"
    // The names are for the storyboard and for placement, not for a key: the parts are labelled.
    |> Chart.withLegend LegendNone

// The position along the slope over the slide, and a dot for now.
let times = Array.init 61 (fun i -> slideTime * float i / 60.0)

let plot =
    Chart.lineIn U.second U.metre times (Array.map along times)
    |> Chart.withName "s(t)"
    |> Chart.addDot U.second U.metre (0.0<s>, s0) 5.0<px>
    |> Chart.withName "now"
    |> Chart.withXLabel "t"
    |> Chart.withYLabel "s"
    |> Chart.withTitle "Distance from the foot of the slope"
    |> Chart.withLegend LegendNone

let figure = diagram |> Chart.beside plot

// ---------------------------------------------------------------------------------------------
// The storyboard.
// ---------------------------------------------------------------------------------------------

let parts = [ "slope"; "floor"; "angle"; "block" ]
let forces = [ "weight"; "normal"; "friction" ]
let chords = 12

let story =
    scene {
        // Everything on stage and hidden: one layout for the whole film.
        let! fig = stage figure

        do! reveal (fig.Layer "slope") |> over 0.4<s>
        do! reveal (fig.Layer "floor") |> over 0.4<s>
        do! reveal (fig.Layer "angle") |> over 0.4<s>
        do! reveal (fig.Layer "block") |> over 0.4<s>

        // Each force grows from where it acts, and its label follows.
        do! growFrom (fig.Layer "weight") |> over 0.5<s>
        do! reveal (fig.Layer "weight label") |> over 0.2<s>
        do! growFrom (fig.Layer "normal") |> over 0.5<s>
        do! reveal (fig.Layer "normal label") |> over 0.2<s>
        do! growFrom (fig.Layer "friction") |> over 0.5<s>
        do! reveal (fig.Layer "friction label") |> over 0.2<s>

        do! reveal (fig.Layer "s(t)") |> over 0.4<s>
        do! reveal (fig.Layer "now") |> over 0.2<s>
        do! wait 0.4<s>

        // The slide. The block and its forces move by the whole distance at once, eased by u²
        // (constant acceleration from rest); the labels go with the forces because they are
        // placed against them. The dot follows the curve chord by chord.
        let dx, dy = at (s1 - s0) 0.0<m>
        let slide name = moveBy (float dx, float dy) (fig.Layer name) |> over slideTime |> ease (fun u -> u * u)

        let dot =
            List.init chords (fun i ->
                let t0, t1 = slideTime * float i / float chords, slideTime * float (i + 1) / float chords
                moveBy (float (t1 - t0), float (along t1 - along t0)) (fig.Layer "now") |> over (t1 - t0))
            |> List.fold (fun acc step -> scene { do! acc
                                                  do! step }) (scene { return () })

        do! parallel' (dot :: List.map slide ("block" :: forces))
        do! wait 0.6<s>
    }

// The outline: what a timeline would show, read without drawing anything.
for step in Storyboard.outline story do
    printfn "%5.2f s  %-8s for %.2f s" (float step.Start) step.Verb (float step.Duration)

printfn "the storyboard runs for %.2f s" (float (Storyboard.duration story))

let extent = Chart.size 960.0 400.0
let film = Film.ofStory 24 extent story

// ---------------------------------------------------------------------------------------------
// The claims.
// ---------------------------------------------------------------------------------------------

let stages = Storyboard.stages story
let ends = Storyboard.duration story

// At the end, the block has slid from s0 to s1 along the slope: its first corner is where
// `blockAt s1` puts it.
let layerNamed (name: string) (fig: Figure) =
    fig.Panels |> Array.collect (fun p -> p.Layers) |> Array.find (fun l -> l.Name = name)

// The data are read raw, in the axes' own numbers (metres, seconds), not projected.
let firstPoint (l: Layer) =
    let xs, ys = Erase.seriesValues l.Data
    xs.[0], ys.[0]
let atEnd = (stages.At ends).Figure.Value
let corner = firstPoint (layerNamed "block" atEnd)
let expected = fst (blockAt s1) |> List.head, snd (blockAt s1) |> List.head

printfn
    "the block ends %.1f mm from where constant acceleration puts it"
    (1000.0 * sqrt ((fst corner - float (fst expected)) ** 2.0 + (snd corner - float (snd expected)) ** 2.0))

// Halfway through the slide (in time) the block has covered a quarter of the distance, as u² says.
let slideStart = ends - 0.6<s> - slideTime
let mid = firstPoint (layerNamed "block" (stages.At(slideStart + slideTime / 2.0)).Figure.Value)
let startX, startY = List.head (fst (blockAt s0)), List.head (snd (blockAt s0))
let travelled (x: float, y: float) = sqrt ((x - float startX) ** 2.0 + (y - float startY) ** 2.0)
printfn "halfway in time, the block has covered %.3f of the distance" (travelled mid / float (s0 - s1))

// The dot ends on the curve at the slide's last instant.
let dot = firstPoint (layerNamed "now" atEnd)
printfn "the dot ends at t = %.3f s, s = %.3f m; the curve there is %.3f m" (fst dot) (snd dot) (float (along slideTime))

// ---------------------------------------------------------------------------------------------
// The filmstrip: three columns, two rows.
// ---------------------------------------------------------------------------------------------

let cell (row: int) (col: int) (node: Node) =
    let squeeze: Affine<nd, nd> = Affine.scale (1.0 / 3.0) 0.5

    let slideTo: Affine<nd, nd> =
        Affine.translate
            { X = float col / 3.0 * 1.0<nd>
              Y = (1.0 - float (row + 1) / 2.0) * 1.0<nd> }

    Transform(Affine.compose squeeze slideTo, node)

let instants = [| 1.0<s>; 2.2<s>; 3.9<s>; slideStart + 0.3<s>; slideStart + 0.7<s>; ends |]

let strip =
    Group
        [| Scene.rect None (Some(Solid Color.white)) Rect.unit
           yield! instants |> Array.mapi (fun i t -> cell (i / 3) (i % 3) (film.Frames.At t)) |]

let out = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "incline.svg")
System.IO.File.WriteAllText(out, SvgBackend.render (Chart.size 2880.0 800.0) strip)
printfn "wrote %s" out
