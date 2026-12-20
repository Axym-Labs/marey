module Marey.Tests.CameraTests

// M12d *Camera* (m12-plan.md §5): the frame camera (D300), beside the domain zoom.

open System
open Xunit
open Marey
open Marey.UnitsOfMeasure
open Marey.Storyboard

let private measurer = TextMeasure.approx
let private square = Chart.size 480.0 480.0
let private layer i = Keys.layer (Keys.panel 0 0) i

/// Every path in a subtree, with the affine that takes its points to the scene's nd.
let rec private pathsIn (t: Affine<nd, nd>) (n: Node) : (Affine<nd, nd> * PathSeg[] * Stroke option) list =
    match n with
    | Path(segs, st, _, _) -> [ t, segs, st ]
    | Group ns -> ns |> Array.toList |> List.collect (pathsIn t)
    | Transform(t', c) -> pathsIn (Affine.compose t' t) c
    | Clip(_, c)
    | Opacity(_, c)
    | Keyed(_, c)
    | Annotated(_, c) -> pathsIn t c
    | _ -> []

/// The paths under a key, through every transform above it, from the frame's root.
let private pathsUnder (key: Key) (frame: Node) =
    let rec find (t: Affine<nd, nd>) (n: Node) =
        match n with
        | Keyed(k, c) when k = key -> Some(pathsIn t c)
        | Keyed(_, c)
        | Clip(_, c)
        | Opacity(_, c)
        | Annotated(_, c) -> find t c
        | Transform(t', c) -> find (Affine.compose t' t) c
        | Group ns -> ns |> Array.tryPick (find t)
        | _ -> None

    (find Affine.identity frame).Value

/// The scene's nd to the surface's px, y down.
let private onScreen (extent: Extent<px>) (t: Affine<nd, nd>) (p: Vec2<nd>) =
    let q = Affine.apply t p
    float q.X * float extent.Width, (1.0 - float q.Y) * float extent.Height

// ======================================================================================
// Q4: a vector field, by the camera and by the domain zoom
// ======================================================================================

module TwoCameras =

    let private gx = Array.init 21 (fun i -> -2.0<m> + 4.0<m> * float i / 20.0)

    let private field =
        VectorGrid.sample gx gx (fun x y -> struct (-y / 1.0<s> - 0.3 * x / 1.0<s>, x / 1.0<s> - 0.3 * y / 1.0<s>))

    let private q4 =
        Field.quiver U.metre U.metre U.metrePerSecond field
        |> Chart.withXDomain -2.0 2.0
        |> Chart.withYDomain -2.0 2.0
        |> Chart.withEqualAspect
        |> Chart.withAxesLook AxisHidden

    /// Each arrow's head on screen: the distance from its tip to the middle of its base, px.
    /// A quiver arrow is a shaft (two points) and a head (tip, two base corners, closed).
    let private heads (frame: Node) =
        pathsUnder (layer 0) frame
        |> List.collect (fun (t, segs, _) ->
            segs
            |> PathSeg.subpaths
            |> Array.toList
            |> List.choose (fun sub ->
                match sub with
                | [| MoveTo tip; LineTo a; LineTo b; ClosePath |] ->
                    let tx, ty = onScreen square t tip
                    let ax, ay = onScreen square t a
                    let bx, by = onScreen square t b
                    Some(sqrt ((tx - (ax + bx) / 2.0) ** 2.0 + (ty - (ay + by) / 2.0) ** 2.0))
                | _ -> None))

    let private strokeWidth (frame: Node) =
        pathsUnder (layer 0) frame |> List.choose (fun (_, _, st) -> st |> Option.map (fun s -> float s.Width)) |> List.max

    let private still =
        scene {
            let! _ = draw q4
            return ()
        }

    let private byCamera =
        scene {
            let! h = draw q4
            do! cameraTo (-1.0, 1.0) (-1.0, 1.0) h |> over 1.0<s>
        }

    let private byZoom =
        scene {
            let! h = draw q4

            do!
                parallel'
                    [ zoomToX (-1.0, 1.0) h |> over 1.0<s>
                      zoomToY (-1.0, 1.0) h |> over 1.0<s> ]
        }

    /// **Gate D1 (two cameras).** Zooming Q4 by 2 with `cameraTo` doubles the arrowheads' length
    /// and the stroke width on screen; zooming it by 2 with `zoomToX`/`zoomToY` leaves both at
    /// their px size (the heads at their cap). The camera's film is laid out by the same shot as
    /// the field standing still. *Break:* `cameraTo` as a domain zoom.
    [<Fact>]
    let ``the frame camera magnifies px sizes and the domain zoom does not (gate D1)`` () =
        let first (story: Story<unit>) = (snd (Storyboard.shoot 8 measurer square story)).At 0.0<s>
        let last (story: Story<unit>) = (snd (Storyboard.shoot 8 measurer square story)).At 1.0<s>

        let headsBefore = heads (first still) |> List.max
        let widthBefore = strokeWidth (first still)

        let camera = last byCamera
        Assert.InRange(List.max (heads camera) / headsBefore, 2.0 - 1e-9, 2.0 + 1e-9)
        Assert.InRange(strokeWidth camera / widthBefore, 2.0 - 1e-9, 2.0 + 1e-9)

        let zoom = last byZoom
        Assert.InRange(List.max (heads zoom) / headsBefore, 1.0 - 1e-9, 1.0 + 1e-9)
        Assert.InRange(strokeWidth zoom / widthBefore, 1.0 - 1e-9, 1.0 + 1e-9)

        // The camera's shot is the still field's.
        let shotOf story = fst (Storyboard.shoot 8 measurer square story)
        Assert.Equal(shotOf still, shotOf byCamera)

    /// Halfway, the camera is halfway: the rectangle in view runs straight from the frame to
    /// (−1, 1)², so at u = ½ it is (−1.5, 1.5)², a magnification of 4/3.
    [<Fact>]
    let ``halfway through a camera move the rectangle in view is halfway`` () =
        let frames = snd (Storyboard.shoot 8 measurer square byCamera)
        let ratio = strokeWidth (frames.At 0.5<s>) / strokeWidth (frames.At 0.0<s>)
        Assert.InRange(ratio, 4.0 / 3.0 - 1e-9, 4.0 / 3.0 + 1e-9)

// ======================================================================================
// Where the camera looks
// ======================================================================================

module Looking =

    let private canvas =
        Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-2.0<m>, 2.0<m>)
        |> Chart.addDot U.metre U.metre (1.0<m>, 1.0<m>) 4.0<px>
        |> Chart.withName "corner"
        |> Chart.addCircle U.metre U.metre (-1.0<m>, -0.5<m>) 0.25<m>
        |> Chart.withName "ring"

    // The canvas itself is layer 0; the dot is layer 1 and the ring layer 2.

    /// The centre of a layer's paths on screen, and their extent along x, px.
    let private boxOf (key: Key) (frame: Node) =
        let pts =
            pathsUnder key frame
            |> List.collect (fun (t, segs, _) ->
                segs
                |> Array.toList
                |> List.collect (function
                    | MoveTo p
                    | LineTo p -> [ onScreen square t p ]
                    | CubicTo(_, _, p) -> [ onScreen square t p ]
                    | ClosePath -> []))

        let xs, ys = pts |> List.map fst, pts |> List.map snd
        (List.min xs + List.max xs) / 2.0, (List.min ys + List.max ys) / 2.0, List.max xs - List.min xs

    /// `cameraTo` fills the plot with the rectangle it names: on a canvas alone the plot is the
    /// whole surface, so the dot at (1, 1) of a camera on (0, 1)² is at the top-right corner.
    [<Fact>]
    let ``cameraTo puts the rectangle it names over the plot`` () =
        let story =
            scene {
                let! h = draw canvas
                do! cameraTo (0.0, 1.0) (0.0, 1.0) h |> over 1.0<s>
            }

        let frame = (snd (Storyboard.shoot 4 measurer square story)).At 1.0<s>
        let x, y, _ = boxOf (layer 1) frame
        Assert.InRange(x - 480.0, -0.5, 0.5)
        Assert.InRange(y, -0.5, 0.5)

    /// `focus` puts a part's bounds, with a tenth of their size round them, over the plot:
    /// a circle of radius 0.25 m is then 480 / 1.2 px across, at the centre.
    [<Fact>]
    let ``focus fills the plot with a part and its margin`` () =
        let story =
            scene {
                let! h = draw canvas
                do! focus (h.Layer "ring") |> over 1.0<s>
            }

        let frame = (snd (Storyboard.shoot 4 measurer square story)).At 1.0<s>
        let x, y, across = boxOf (layer 2) frame
        Assert.InRange(x - 240.0, -0.01, 0.01)
        Assert.InRange(y - 240.0, -0.01, 0.01)
        Assert.InRange(across - 480.0 / 1.2, -0.01, 0.01)

    /// A camera focused on a part follows it, the bounds being read on every frame: the ring
    /// stays at the centre while it moves.
    [<Fact>]
    let ``a focused camera follows a part that moves`` () =
        let story =
            scene {
                let! h = draw canvas
                do! focus (h.Layer "ring") |> over 0.0<s>
                do! moveBy (1.5, 1.0) (h.Layer "ring") |> over 1.0<s>
            }

        let frames = snd (Storyboard.shoot 4 measurer square story)

        for t in [ 0.0<s>; 0.5<s>; 1.0<s> ] do
            let x, y, _ = boxOf (layer 2) (frames.At t)
            Assert.InRange(x - 240.0, -0.01, 0.01)
            Assert.InRange(y - 240.0, -0.01, 0.01)

    /// `cameraReset` takes the camera back, and the last frame is the frame with no camera,
    /// node for node, so a story that ends where it began draws its last frame as a still.
    [<Fact>]
    let ``after cameraReset the frame is the frame with no camera`` () =
        let story =
            scene {
                let! h = draw canvas
                do! focus (h.Layer "ring") |> over 0.5<s>
                do! cameraReset h |> over 0.5<s>
            }

        let frames = snd (Storyboard.shoot 4 measurer square story)
        let plain = Chart.toScene square canvas
        Assert.Equal(plain, frames.At 1.0<s>)
        Assert.NotEqual(plain, frames.At 0.5<s>)

    /// The verbs tell the outline their steps, and a draw keeps the camera where it stands.
    [<Fact>]
    let ``the camera verbs are in the outline, and a draw keeps the camera`` () =
        let story =
            scene {
                let! h = draw canvas
                do! cameraTo (0.0, 1.0) (0.0, 1.0) h |> over 0.5<s>
                let! _ = draw canvas
                do! focus (h.Layer "ring") |> over 0.5<s>
                do! cameraReset h |> over 0.5<s>
            }

        let verbs = Storyboard.outline story |> Array.map (fun s -> s.Verb)
        Assert.Equal<string[]>([| "draw"; "cameraTo"; "draw"; "focus"; "cameraReset" |], verbs)

        let kept =
            scene {
                let! h = draw canvas
                do! cameraTo (0.0, 1.0) (0.0, 1.0) h |> over 0.5<s>
                let! _ = draw canvas
                return ()
            }

        let frame = (snd (Storyboard.shoot 4 measurer square kept)).At 0.5<s>
        Assert.NotEqual(Chart.toScene square canvas, frame)

    [<Fact>]
    let ``a camera on a rectangle with no area, or not finite, is refused`` () =
        let story (x: float * float) (y: float * float) =
            scene {
                let! h = draw canvas
                do! cameraTo x y h |> over 0.5<s>
            }

        Assert.Throws<ArgumentException>(fun () -> story (0.0, 0.0) (0.0, 1.0) |> Storyboard.duration |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> story (0.0, nan) (0.0, 1.0) |> Storyboard.duration |> ignore) |> ignore
