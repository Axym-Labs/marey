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

// ---- B5: events and spans ------------------------------------------------------------------

module EventsAndSpans =

    /// The vertical segments (events) or the closed boxes (spans) a scene draws in the plot, as
    /// their extremes in the panel's unit square.
    let private boxes (fig: Figure) =
        nodes (scene fig)
        |> List.collect (function
            | Path(segs, _, _, _) ->
                // One subpath per mark: a MoveTo starts each.
                let runs = ResizeArray<ResizeArray<Vec2<nd>>>()

                for seg in segs do
                    match seg with
                    | MoveTo p -> runs.Add(ResizeArray [ p ])
                    | LineTo p when runs.Count > 0 -> runs.[runs.Count - 1].Add p
                    | _ -> ()

                [ for r in runs ->
                      let xs = r |> Seq.map (fun p -> float p.X)
                      let ys = r |> Seq.map (fun p -> float p.Y)
                      Seq.min xs, Seq.max xs, Seq.min ys, Seq.max ys ]
            | _ -> [])

    let private near (a: float) (b: float) = abs (a - b) < 1e-9

    /// The marks drawn at instant `t`: a box whose x extent starts at t's projection.
    let private at (fig: Figure) (t: float) =
        let v = (views fig).[0]
        let x = float (v.X.Project t)
        boxes fig |> List.filter (fun (x0, _, _, _) -> near x0 x)

    /// The band a level occupies, in the panel's unit square: its centre ± `RowHeight / 2`.
    let private band (fig: Figure) (level: int) =
        let v = (views fig).[0]
        float (v.Y.Project(float level - 0.4)), float (v.Y.Project(float level + 0.4))

    /// P4's events and schedule name their rows from the data, with no ticks stated; each mark
    /// stands in the band of its row's key, a key named twice being one row.
    ///
    /// **Break:** place a row at its index in the list rather than its key's band; the second
    /// `a` row's event lands in a third band.
    [<Fact>]
    let ``events stand in their key's band, the rows named from the data`` () =
        let rows = [ "a", [ 1.0<s>; 2.0<s> ]; "b", [ 3.0<s> ]; "a", [ 4.0<s> ] ]
        let fig = Chart.Category.eventsIn U.second (rows |> List.map (fun (k, ts) -> k, Seq.ofList ts))
        Assert.Equal(TicksAuto, fig.Panels.[0].YAxis.Ticks)

        let texts = textsUnder (fun _ -> true) (scene fig)
        Assert.Contains("a", texts)
        Assert.Contains("b", texts)

        for t, level in [ 1.0, 0; 3.0, 1; 4.0, 0 ] do
            let lo, hi = band fig level

            match at fig t with
            | [ (_, _, y0, y1) ] -> Assert.True(near y0 lo && near y1 hi, sprintf "%g s: %g..%g against %g..%g" t y0 y1 lo hi)
            | other -> failwithf "%g s: %d marks" t other.Length

    /// A schedule over a time axis draws each interval from its start to its end instant, in its
    /// row's band.
    [<Fact>]
    let ``a schedule over a time axis spans its instants`` () =
        let t0 = System.DateTime(2026, 3, 29, 8, 0, 0, System.DateTimeKind.Utc)
        let inst (h: float) = (Time.ofDates [ t0.AddHours h ] |> Array.ofSeq).[0]

        let fig =
            Chart.Category.spansIn U.second [ "laser", [ inst 0.0, inst 2.0; inst 3.0, inst 4.5 ]; "camera", [ inst 1.0, inst 5.0 ] ]
            |> Chart.withXTime TimeZone.utc

        let v = (views fig).[0]

        for start, stop, level in [ 0.0, 2.0, 0; 3.0, 4.5, 0; 1.0, 5.0, 1 ] do
            let lo, hi = band fig level

            match at fig (float (inst start)) with
            | [ (_, x1, y0, y1) ] ->
                Assert.True(near x1 (float (v.X.Project(float (inst stop)))), sprintf "ends at %g" x1)
                Assert.True(near y0 lo && near y1 hi)
            | other -> failwithf "%g h: %d marks" start other.Length

    /// Both forms with their witnesses, and both refuse an empty list.
    [<Fact>]
    let ``the typed forms take their witnesses and refuse no rows`` () =
        let q = U.second.Of [ 1.0<s>; 2.0<s> ]
        Chart.Category.events [ "x", q ] |> ignore
        Chart.Category.spans [ "x", q, U.second.Of [ 1.5<s>; 3.0<s> ] ] |> ignore
        Assert.Throws<System.ArgumentException>(fun () -> Chart.Category.events ([]: (string * Q<s>) list) |> ignore) |> ignore

// ---- B3: images from arrays ----------------------------------------------------------------

module ImagesFromArrays =

    // A 3 × 2 array: a.[row, col] = 10 · row + col.
    let private a = Array2D.init 2 3 (fun r c -> float (10 * r + c) * 1.0<K>)

    /// With `Upper`, `a.[0, 0]` is the top-left pixel; with `Lower`, the bottom-left. Each
    /// pixel's centre is half a pixel inside the extent, so a heatmap covers the extent.
    ///
    /// **Break:** swap the origin; `a.[0, 0]` lands bottom-left under `Upper`.
    [<Fact>]
    let ``an array's origin and pixel centres`` () =
        let up = ScalarGrid.ofPixels PixelOrigin.Upper (0.0<m>, 3.0<m>) (0.0<m>, 2.0<m>) a
        let down = ScalarGrid.ofPixels PixelOrigin.Lower (0.0<m>, 3.0<m>) (0.0<m>, 2.0<m>) a
        Assert.Equal<float<m>[]>([| 0.5<m>; 1.5<m>; 2.5<m> |], up.Xs)
        Assert.Equal<float<m>[]>([| 0.5<m>; 1.5<m> |], up.Ys)
        // Values.[j * nx + i] is (Xs.[i], Ys.[j]); the top row is j = 1.
        Assert.Equal(0.0<K>, up.Values.[1 * 3 + 0])
        Assert.Equal(12.0<K>, up.Values.[0 * 3 + 2])
        Assert.Equal(0.0<K>, down.Values.[0 * 3 + 0])
        Assert.Equal(12.0<K>, down.Values.[1 * 3 + 2])

        // The heatmap's raster covers the extent exactly.
        let fig = Field.heatmap U.metre U.metre U.kelvin up
        let v = (views fig).[0]

        let bounds =
            nodes (scene fig)
            |> List.pick (function
                | Raster r -> Some r.Bounds
                | _ -> None)

        Assert.InRange(float bounds.X0, float (v.X.Project 0.0) - 1e-9, float (v.X.Project 0.0) + 1e-9)
        Assert.InRange(float bounds.X1, float (v.X.Project 3.0) - 1e-9, float (v.X.Project 3.0) + 1e-9)

    /// Rows of unequal length, or fewer than two of two, are refused, naming the counts.
    [<Fact>]
    let ``ragged or tiny rows are refused`` () =
        let e =
            Assert.Throws<System.ArgumentException>(fun () ->
                ScalarGrid.ofPixelRows PixelOrigin.Upper (0.0, 1.0) (0.0, 1.0) [ [ 1.0; 2.0 ]; [ 3.0 ] ] |> ignore)

        Assert.Contains("row 1 has 1 pixels", e.Message)
        Assert.Throws<System.ArgumentException>(fun () -> ScalarGrid.ofPixelRows PixelOrigin.Upper (0.0, 1.0) (0.0, 1.0) [ [ 1.0; 2.0 ] ] |> ignore) |> ignore

    /// RGB bytes become an opaque image, row 0 at the top; RGBA keeps its alpha.
    [<Fact>]
    let ``colour bytes become an image`` () =
        let rgb = Array3D.init 2 2 3 (fun r c ch -> byte (100 * r + 10 * c + ch))
        let img = Image.ofRgb rgb
        Assert.Equal(2, img.Width)
        Assert.Equal<byte[]>([| 110uy; 111uy; 112uy; 255uy |], img.Rgba.[12..15])
        let rgba = Array3D.init 1 2 4 (fun _ c ch -> byte (c * 4 + ch))
        Assert.Equal<byte[]>([| 4uy; 5uy; 6uy; 7uy |], (Image.ofRgb rgba).Rgba.[4..7])
        Assert.Throws<System.ArgumentException>(fun () -> Image.ofRgb (Array3D.zeroCreate 1 1 2) |> ignore) |> ignore
