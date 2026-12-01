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

// ---- B1: meshes and the uneven heatmap -----------------------------------------------------

/// The filled cells a scene draws outside its colorbar: each closed subpath of a path that is
/// outlined and filled, as its y extent in the panel's unit square.
let private cells (node: Node) =
    let rec walk (n: Node) : (float * float) list =
        match n with
        | Annotated(sem, _) when sem.Role = RoleOther "colorbar" -> []
        | Path(segs, Some _, Some _, _) ->
            let runs = ResizeArray<ResizeArray<Vec2<nd>>>()

            for seg in segs do
                match seg with
                | MoveTo p -> runs.Add(ResizeArray [ p ])
                | LineTo p when runs.Count > 0 -> runs.[runs.Count - 1].Add p
                | _ -> ()

            [ for r in runs ->
                  let ys = r |> Seq.map (fun p -> float p.Y)
                  Seq.min ys, Seq.max ys ]
        | Group ns -> ns |> Array.toList |> List.collect walk
        | Transform(_, c)
        | Clip(_, c)
        | Keyed(_, c)
        | Annotated(_, c)
        | Opacity(_, c) -> walk c
        | _ -> []

    walk node

module Meshes =

    // P2's CTD profile: uneven depths, thirty days.
    let private depths = [| 0.0; 1.0; 2.0; 5.0; 10.0; 20.0; 50.0; 100.0; 200.0; 500.0 |] |> Array.map (fun d -> d * 1.0<m>)
    let private days = Array.init 30 (fun i -> float i * 1.0<d>)

    let private thermocline (t: float<d>) (z: float<m>) =
        (4.0 + 14.0 / (1.0 + exp ((float z - 40.0 - 10.0 * sin (float t / 5.0)) / 8.0))) * 1.0<K> + 273.15<K>

    let private ctd = ScalarGrid.sample days depths thermocline

    /// The 50 m row is drawn between its edges, 35 and 75 m, to 0.1 px, and the depth axis ends
    /// at the deepest sample, 500 m; the same from `Chart.heatmap` over the flat profile.
    ///
    /// **Break:** resample the uneven grid evenly, as before; no row stands between 35 and 75 m.
    [<Fact>]
    let ``P2's 50 m row between its edges, the domain ending at 500 m`` () =
        let flat = [| for z in depths do for t in days -> t, z, thermocline t z |]

        for fig in
            [ Field.heatmap U.day U.metre U.kelvin ctd
              Chart.heatmapIn U.day U.metre U.kelvin (flat |> Array.map (fun (t, _, _) -> t)) (flat |> Array.map (fun (_, z, _) -> z)) (flat |> Array.map (fun (_, _, v) -> v)) ] do
            let v = (views fig).[0]
            Assert.Equal((0.0, 500.0), v.Y.Domain)
            let tol = 0.1 / float (v.Plot.Y1 - v.Plot.Y0)
            let lo, hi = float (v.Y.Project 35.0), float (v.Y.Project 75.0)
            let rows = cells (scene fig) |> List.filter (fun (y0, y1) -> abs (y0 - lo) < tol && abs (y1 - hi) < tol)
            Assert.Equal(days.Length, rows.Length)

    /// A 512 × 512 even lattice through `Chart.heatmap` is one raster, not 262 144 rectangles:
    /// its SVG is under 2 MB.
    [<Fact>]
    let ``a 512 square heatmap is one raster`` () =
        let n = 512
        let x = Array.init (n * n) (fun k -> float (k % n) * 1.0<m>)
        let y = Array.init (n * n) (fun k -> float (k / n) * 1.0<m>)
        let z = Array.init (n * n) (fun k -> sin (float (k % n) / 40.0) * cos (float (k / n) / 30.0) * 1.0<K>)
        let svg = Chart.heatmapIn U.metre U.metre U.kelvin x y z |> Chart.render SvgBackend.render extent
        Assert.True(svg.Length < 2_000_000, sprintf "%d bytes" svg.Length)
        Assert.Equal(1, nodes (scene (Chart.heatmapIn U.metre U.metre U.kelvin x y z)) |> List.filter (function Raster _ -> true | _ -> false) |> List.length)

    /// A mesh draws a cell between its stated edges for each value, and refuses counts that do
    /// not agree, naming all three.
    [<Fact>]
    let ``a mesh between stated edges`` () =
        let xe = [| 0.0<s>; 1.0<s>; 3.0<s> |]
        let ye = [| 0.0<m>; 10.0<m>; 15.0<m>; 40.0<m> |]
        let values = Array.init 6 (fun k -> float k * 1.0<K>)
        let fig = Chart.meshIn U.second U.metre U.kelvin xe ye values
        let v = (views fig).[0]
        let drawn = cells (scene fig)
        Assert.Equal(6, drawn.Length)
        Assert.Contains(drawn, fun (y0, y1) -> abs (y0 - float (v.Y.Project 15.0)) < 1e-9 && abs (y1 - float (v.Y.Project 40.0)) < 1e-9)
        let e = Assert.Throws<System.ArgumentException>(fun () -> Chart.meshIn U.second U.metre U.kelvin xe ye values.[1..] |> ignore)
        Assert.Contains("3 x edges and 4 y edges make 2 × 3 cells, but 5 values", e.Message)

// ---- B2: hist2d ----------------------------------------------------------------------------

module Hist2d =

    let private rng = System.Random 2

    let private gauss () =
        let u1, u2 = 1.0 - rng.NextDouble(), rng.NextDouble()
        sqrt (-2.0 * log u1) * cos (2.0 * System.Math.PI * u2)

    // P2's 20 000 correlated points.
    let private hx = Array.init 20000 (fun _ -> gauss () * 1.0<V>)
    let private hy = hx |> Array.map (fun x -> (0.6 * float x + 0.8 * gauss ()) * 1.0<A>)

    /// The counts sum to the 20 000 points, the density integrates to 1 to 1e-12, and no
    /// rectangle is drawn for an empty bin.
    ///
    /// **Break:** give an empty bin a count of 0 rather than NaN; every bin is drawn.
    [<Fact>]
    let ``counts sum to the points, the density to one, empty bins blank`` () =
        let b = Stat.bin2dWith U.volt U.ampere (40, 40) hx hy
        let finite = b.Counts |> Array.filter (fun c -> not (System.Double.IsNaN c))
        Assert.Equal(20000.0, Array.sum finite)
        Assert.Equal(20000, b.N)
        let nx = b.XEdges.Length - 1

        let integral =
            b.Density
            |> Array.mapi (fun k d ->
                let i, j = k % nx, k / nx
                if System.Double.IsNaN(float d) then 0.0
                else float d * float (b.XEdges.[i + 1] - b.XEdges.[i]) * float (b.YEdges.[j + 1] - b.YEdges.[j]))
            |> Array.sum

        Assert.InRange(integral, 1.0 - 1e-12, 1.0 + 1e-12)
        Assert.True(finite.Length < b.Counts.Length, "some bins are empty")
        Assert.Equal(finite.Length, (cells (scene (Chart.ofBin2d b))).Length)

    /// `withDensity` recolours the last histogram by its density, in 1/(V·A), and its colorbar
    /// says so.
    [<Fact>]
    let ``withDensity reads the bins as a density`` () =
        let fig = Chart.hist2dWithIn U.volt U.ampere (30, 30) hx hy |> Chart.withDensity
        let texts = textsUnder (fun sem -> sem.Role = RoleOther "colorbar") (scene fig)
        Assert.Contains(texts, fun t -> t.Contains "V⁻¹" && t.Contains "A⁻¹")

    /// The last bin holds its upper edge; a point beyond the edges is dropped and counted.
    [<Fact>]
    let ``the last bin holds its upper edge`` () =
        let b = Stat.bin2dEdges U.metre U.metre [ 0.0<m>; 1.0<m>; 2.0<m> ] [ 0.0<m>; 1.0<m> ] [ 2.0<m>; 0.5<m>; 3.0<m> ] [ 1.0<m>; 0.5<m>; 0.5<m> ]
        Assert.Equal(1.0, b.Counts.[1])
        Assert.Equal(1.0, b.Counts.[0])
        Assert.Equal(1, b.Dropped)

// ---- B6: triangulations --------------------------------------------------------------------

module Triangulations =

    // P3's 150 probes on a 0.2 × 0.1 m plate.
    let private rng = System.Random 3
    let private px = Array.init 150 (fun _ -> rng.NextDouble() * 0.2<m>)
    let private py = Array.init 150 (fun _ -> rng.NextDouble() * 0.1<m>)

    /// The nodes on the convex hull's boundary, corners and nodes on its edges alike: the
    /// strict hull by the monotone chain, then every node on one of its edges.
    let private hullCount (xs: float[]) (ys: float[]) =
        let pts = Array.zip xs ys |> Array.distinct |> Array.sort
        let cross (ox, oy) (ax, ay) (bx, by) = (ax - ox) * (by - oy) - (ay - oy) * (bx - ox)

        let half (ps: (float * float)[]) =
            let h = ResizeArray()

            for p in ps do
                while h.Count >= 2 && cross h.[h.Count - 2] h.[h.Count - 1] p <= 0.0 do
                    h.RemoveAt(h.Count - 1)

                h.Add p

            h.RemoveAt(h.Count - 1)
            h

        let corners = Seq.append (half pts) (half (Array.rev pts)) |> Array.ofSeq

        let onEdge (px, py) =
            corners
            |> Array.mapi (fun i a -> a, corners.[(i + 1) % corners.Length])
            |> Array.exists (fun ((ax, ay), (bx, by)) ->
                cross (ax, ay) (bx, by) (px, py) = 0.0
                && px >= min ax bx && px <= max ax bx && py >= min ay by && py <= max ay by)

        pts |> Array.filter onEdge |> Array.length

    /// No node strictly inside any triangle's circle, every triangle counter-clockwise, and as
    /// many triangles as a triangulation of the hull has (2n − h − 2), so none is missing at the
    /// hull: on P3's probes, a 20 × 20 grid (every square cocircular) and 10⁴ random nodes.
    [<Fact>]
    let ``a Delaunay triangulation, complete to the hull`` () =
        let rnd = System.Random 1
        let grid = [| for j in 0..19 do for i in 0..19 -> float i, float j |]

        for name, xs, ys, checkCircles in
            [ "probes", Array.map float px, Array.map float py, true
              "grid", Array.map fst grid, Array.map snd grid, true
              "random", Array.init 10000 (fun _ -> rnd.NextDouble()), Array.init 10000 (fun _ -> rnd.NextDouble()), false ] do
            let m = TriMesh.delaunay xs ys
            let t = m.Triangles
            Assert.Equal(2 * xs.Length - hullCount xs ys - 2, t.Length / 3)

            for k in 0 .. t.Length / 3 - 1 do
                let a, b, c = t.[3 * k], t.[3 * k + 1], t.[3 * k + 2]
                Assert.True((xs.[b] - xs.[a]) * (ys.[c] - ys.[a]) - (ys.[b] - ys.[a]) * (xs.[c] - xs.[a]) > 0.0, sprintf "%s: triangle %d turns clockwise" name k)

                if checkCircles then
                    let ax, ay, bx, by, cx, cy = xs.[a], ys.[a], xs.[b], ys.[b], xs.[c], ys.[c]
                    let d = 2.0 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by))
                    let ux = ((ax * ax + ay * ay) * (by - cy) + (bx * bx + by * by) * (cy - ay) + (cx * cx + cy * cy) * (ay - by)) / d
                    let uy = ((ax * ax + ay * ay) * (cx - bx) + (bx * bx + by * by) * (ax - cx) + (cx * cx + cy * cy) * (bx - ax)) / d
                    let r2 = (ax - ux) ** 2.0 + (ay - uy) ** 2.0

                    for p in 0 .. xs.Length - 1 do
                        Assert.False(p <> a && p <> b && p <> c && (xs.[p] - ux) ** 2.0 + (ys.[p] - uy) ** 2.0 < r2 * (1.0 - 1e-9), sprintf "%s: node %d inside triangle %d's circle" name p k)

    /// The 20 × 20 grid's triangle list, fixed: the Fable gate checks the same numbers under
    /// Node, so the diagonals of its cocircular squares do not depend on the platform.
    ///
    /// **Break:** remove the tie-break, a cavity taking triangles whose circle only passes
    /// through the node; the diagonals change and the checksum with them.
    [<Fact>]
    let ``a grid's triangles are fixed, ties broken by node order`` () =
        let xs = [| for _ in 0..19 do for i in 0..19 -> float i |]
        let ys = [| for j in 0..19 do for _ in 0..19 -> float j |]
        let t = (TriMesh.delaunay xs ys).Triangles
        Assert.Equal(722 * 3, t.Length)
        Assert.Equal(616762002L, t |> Array.mapi (fun i v -> int64 (i + 1) * int64 v) |> Array.sum)

    /// On a Delaunay mesh of P3's probes, contours of a field linear in x and y are straight:
    /// marching triangles is exact on the linear interpolant, so every vertex of a level's line
    /// lies on the level's line to 1e-9 of the panel.
    [<Fact>]
    let ``contours of a linear field are straight`` () =
        let mesh = TriMesh.delaunay px py
        let f (x: float<m>) (y: float<m>) = (3.0 * float x + 5.0 * float y) * 1.0<K>
        let values = Array.map2 f px py
        let levels = [ 0.2<K>; 0.4<K>; 0.6<K> ]
        let fig = Field.tricontoursAt levels U.metre U.metre mesh values
        let v = (views fig).[0]

        let lines =
            nodes (scene fig)
            |> List.choose (function
                | Path(segs, Some _, None, _) when segs.Length > 20 -> Some segs
                | _ -> None)

        Assert.NotEmpty lines

        for segs in lines do
            // In the panel's unit square, back to data by the scales, and onto the level.
            let pts = points segs
            let data = pts |> Array.map (fun p -> v.X.Invert p.X, v.Y.Invert p.Y)
            let value (x, y) = 3.0 * x + 5.0 * y

            for x, y in data do
                let level = levels |> List.map float |> List.minBy (fun l -> abs (value (x, y) - l))
                Assert.InRange(value (x, y), level - 1e-9, level + 1e-9)

    /// A grid sampled from the mesh is exact on a linear field inside the hull and NaN outside;
    /// a mask leaves out every triangle with a longer edge.
    [<Fact>]
    let ``interpolation, masking and stated triangles`` () =
        let mesh = TriMesh.delaunay px py
        let values = Array.map2 (fun (x: float<m>) (y: float<m>) -> (2.0 * float x - float y) * 1.0<K>) px py
        let g = TriMesh.interpolate (Grid.linear -0.05<m> 0.25<m> 31) (Grid.linear 0.0<m> 0.1<m> 11) values mesh
        let mutable inside = 0

        for j in 0 .. g.Ys.Length - 1 do
            for i in 0 .. g.Xs.Length - 1 do
                let v = float g.Values.[j * g.Xs.Length + i]

                if not (System.Double.IsNaN v) then
                    inside <- inside + 1
                    Assert.InRange(v, 2.0 * float g.Xs.[i] - float g.Ys.[j] - 1e-12, 2.0 * float g.Xs.[i] - float g.Ys.[j] + 1e-12)

        Assert.True(inside > 0)
        Assert.True(System.Double.IsNaN(float g.Values.[0]), "outside the hull")

        let masked = TriMesh.withoutLongerThan 0.02<m> mesh
        Assert.True(TriMesh.count masked < TriMesh.count mesh)

        for (a, b) in TriMesh.edges masked do
            Assert.True(sqrt (float ((px.[a] - px.[b]) * (px.[a] - px.[b]) + (py.[a] - py.[b]) * (py.[a] - py.[b]))) <= 0.02)

        let stated = TriMesh.ofTriangles [ 0.0; 1.0; 0.0 ] [ 0.0; 0.0; 1.0 ] [ 0, 2, 1 ]
        Assert.Equal<int[]>([| 0; 1; 2 |], stated.Triangles)
        let e = Assert.Throws<System.ArgumentException>(fun () -> TriMesh.ofTriangles [ 0.0; 1.0 ] [ 0.0; 0.0 ] [ 0, 1, 2 ] |> ignore)
        Assert.Contains("names node 2, but there are 2 nodes", e.Message)

    /// Bands, a flat and a smooth colouring, and the edges all draw; the bands' bar is one
    /// strip per band.
    [<Fact>]
    let ``the triangle marks draw`` () =
        let mesh = TriMesh.delaunay px py
        let values = Array.map2 (fun (x: float<m>) (y: float<m>) -> 300.0<K> + 40.0<K> * exp (-((float x - 0.05) ** 2.0 + (float y - 0.05) ** 2.0) / 0.001)) px py

        for fig in
            [ Field.tribands U.metre U.metre U.kelvin mesh values
              Field.tripcolor U.metre U.metre U.kelvin mesh values
              Field.triplot U.metre U.metre mesh ] do
            Assert.NotEmpty(cells (scene fig) @ (nodes (scene fig) |> List.choose (function Path(s, Some _, None, _) when s.Length > 100 -> Some(0.0, 0.0) | _ -> None)))

        let smooth = Field.tripcolorWith Palette.viridis true U.metre U.metre U.kelvin mesh values
        Assert.Equal(1, nodes (scene smooth) |> List.filter (function Raster _ -> true | _ -> false) |> List.length)
