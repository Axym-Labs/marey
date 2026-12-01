/// M11b, *Grids and marks*: stems, events and spans, images from arrays, meshes, hist2d and
/// triangulations. Each gate is made to fail once by the break its doc comment names.
module Marey.Tests.GridMarkTests

open Xunit
open Marey
open Marey.UnitsOfMeasure

let private extent: Extent<px> = { Width = 640.0<px>; Height = 400.0<px> }

let private scene (fig: Figure) = Chart.toScene extent fig

let private m = TextMeasure.approx

/// The figure's panels as drawn at `extent`.
let private views (fig: Figure) = Chart.panelsIn m (Chart.arrangeFor m extent fig) fig

/// Every node of a scene, depth first.
let rec private nodes (n: Node) : Node list =
    n
    :: (match n with
        | Group ns -> ns |> Array.toList |> List.collect nodes
        | Transform(_, c)
        | Clip(_, c)
        | Keyed(_, c)
        | Annotated(_, c)
        | Opacity(_, c) -> nodes c
        | _ -> [])

/// The texts under the nodes whose semantics `pick` accepts.
let private textsUnder (pick: Semantics -> bool) (node: Node) : string[] =
    let rec texts (n: Node) =
        match n with
        | Text t -> [ t.Text ]
        | Group ns -> ns |> Array.toList |> List.collect texts
        | Transform(_, c)
        | Clip(_, c)
        | Keyed(_, c)
        | Annotated(_, c)
        | Opacity(_, c) -> texts c
        | _ -> []

    nodes node
    |> List.collect (function
        | Annotated(sem, c) when pick sem -> texts c
        | _ -> [])
    |> List.toArray

let private points (segs: PathSeg[]) =
    segs
    |> Array.choose (function
        | MoveTo p
        | LineTo p -> Some p
        | _ -> None)

// ---- B4: stem ------------------------------------------------------------------------------

module Stem =

    // P4's impulse response.
    let private k = Array.init 25 (fun i -> float i * 1.0<s>)
    let private hk = k |> Array.map (fun t -> exp (-float t / 6.0) * cos (float t) * 1.0<V>)

    let private stemFig () = Chart.stemIn U.second U.volt k hk |> Chart.withName "h"

    /// The stems of a drawn stem layer: the path of one segment per point, the ground paths (one
    /// horizontal segment each) and the markers.
    let private parts (fig: Figure) =
        let all = nodes (scene fig)

        let paths =
            all
            |> List.choose (function
                | Path(segs, Some _, None, _) -> Some(points segs)
                | _ -> None)

        let stems = paths |> List.find (fun ps -> ps.Length = 2 * k.Length)
        // A horizontal segment at the stems' feet: not the axis's spine, which is one too.
        let foot = stems.[0].Y
        let grounds = paths |> List.filter (fun ps -> ps.Length = 2 && ps.[0].Y = foot && ps.[1].Y = foot)

        let markers =
            all
            |> List.pick (function
                | Markers m when m.Points.Length = k.Length -> Some m
                | _ -> None)

        stems, grounds, markers

    /// P4's stem is one layer with one legend entry; each stem runs from the baseline to its tip,
    /// where its marker is, and the baseline is drawn once.
    ///
    /// **Break:** draw the baseline per stem; the ground paths number 25.
    [<Fact>]
    let ``one stem layer, one entry, each stem from the baseline to its tip`` () =
        let fig = stemFig ()
        Assert.Equal(1, fig.Panels.[0].Layers.Length)
        Assert.Equal<string[]>([| "h" |], textsUnder (fun sem -> sem.Role = RoleLegend) (scene fig))

        let stems, grounds, markers = parts fig
        Assert.Equal(1, grounds.Length)
        let ground = grounds.[0].[0].Y

        for i in 0 .. k.Length - 1 do
            let foot, tip = stems.[2 * i], stems.[2 * i + 1]
            // In the panel's unit square; a pixel is 1/640 of it at most, so 1e-9 is far
            // inside the gate's 0.01 px.
            Assert.InRange(float (foot.Y - ground), -1e-9, 1e-9)
            Assert.InRange(float (foot.X - tip.X), -1e-9, 1e-9)
            Assert.InRange(float (tip.X - markers.Points.[i].X), -1e-9, 1e-9)
            Assert.InRange(float (tip.Y - markers.Points.[i].Y), -1e-9, 1e-9)

    /// A stated baseline is where the stems start, and the y domain reaches it.
    [<Fact>]
    let ``a stated baseline moves the stems' feet and widens the domain`` () =
        let fig = stemFig () |> Chart.withStemBaseline -2.0
        let _, grounds, _ = parts fig
        let view = (views fig).[0]
        Assert.True(fst view.Y.Domain <= -2.0)
        Assert.InRange(float grounds.[0].[0].Y, float (view.Y.Project -2.0) - 1e-9, float (view.Y.Project -2.0) + 1e-9)

    /// `withStemBaseline` on a layer that is not a stem is refused, naming the verb.
    [<Fact>]
    let ``a baseline on a layer that is not a stem is refused`` () =
        let e = Assert.Throws<System.ArgumentException>(fun () -> Chart.lineIn U.second U.volt k hk |> Chart.withStemBaseline 1.0 |> ignore)
        Assert.Contains("withStemBaseline", e.Message)
