namespace Marey

open System

// ======================================================================================
// TRIANGULATIONS
//
// Scattered nodes joined into triangles, so values measured at probes reach every field mark a
// grid does: contours and bands by marching triangles, which is exact on the linear interpolant
// of each triangle, a flat or interpolated colouring, the edges themselves, and a grid sampled
// from the mesh.
//
// **Determinism is the risk** (D141: a figure is the same under .NET and Node). A regular grid of
// probes has every square cocircular, so two diagonals each are equally Delaunay, and which one
// is drawn must not depend on the platform. Two things make it not:
//
// - The coordinates are snapped to a lattice of 2³⁰ steps across the nodes' extent before any
//   test, rounding by `floor (x + 0.5)`; after that every coordinate is an integer a double holds
//   exactly, and plain IEEE `+ − ×` give the same bits on both platforms.
// - Each orientation and in-circle test is computed in doubles with Shewchuk's error bound;
//   when the result is inside the bound, its sign is computed again exactly, in `bigint`. A
//   cocircular quadruple is therefore exactly zero, not a sign the rounding chose.
//
// Bowyer–Watson then removes only triangles whose circle *strictly* holds the new node, so on
// a tie the triangles already there stay: the diagonal is the one the node order gives, which
// is the tie broken by node index.
// ======================================================================================

/// **Nodes joined into triangles.** `Triangles` lists three node indices per triangle,
/// counter-clockwise, `Triangles.[3 * t .. 3 * t + 2]`.
type TriMesh<[<Measure>] 'x, [<Measure>] 'y> =
    { Xs: float<'x>[]
      Ys: float<'y>[]
      Triangles: int[] }

/// The exact predicates and the triangulation, on snapped coordinates.
module internal Delaunay =

    /// ε for doubles: half the gap above 1.
    let private epsilon = 1.1102230246251565e-16

    let private orientBound = (3.0 + 16.0 * epsilon) * epsilon
    let private incircleBound = (10.0 + 96.0 * epsilon) * epsilon

    let private sign (b: bigint) = if b = 0I then 0 elif b > 0I then 1 else -1
    let private big (v: float) = bigint v

    /// The sign of `(a − c) × (b − c)`: positive when a, b, c turn counter-clockwise.
    let orient (ax: float) (ay: float) (bx: float) (by: float) (cx: float) (cy: float) : int =
        let l = (ax - cx) * (by - cy)
        let r = (ay - cy) * (bx - cx)
        let det = l - r
        let bound = orientBound * (abs l + abs r)

        if det > bound then 1
        elif -det > bound then -1
        else sign (big (ax - cx) * big (by - cy) - big (ay - cy) * big (bx - cx))

    /// The sign of the in-circle determinant: positive when d is strictly inside the circle
    /// through the counter-clockwise a, b, c.
    let incircle (ax: float) (ay: float) (bx: float) (by: float) (cx: float) (cy: float) (dx: float) (dy: float) : int =
        let adx, ady = ax - dx, ay - dy
        let bdx, bdy = bx - dx, by - dy
        let cdx, cdy = cx - dx, cy - dy
        let bdxcdy, cdxbdy = bdx * cdy, cdx * bdy
        let cdxady, adxcdy = cdx * ady, adx * cdy
        let adxbdy, bdxady = adx * bdy, bdx * ady
        let alift = adx * adx + ady * ady
        let blift = bdx * bdx + bdy * bdy
        let clift = cdx * cdx + cdy * cdy
        let det = alift * (bdxcdy - cdxbdy) + blift * (cdxady - adxcdy) + clift * (adxbdy - bdxady)

        let permanent =
            (abs bdxcdy + abs cdxbdy) * alift + (abs cdxady + abs adxcdy) * blift + (abs adxbdy + abs bdxady) * clift

        let bound = incircleBound * permanent

        if det > bound then
            1
        elif -det > bound then
            -1
        else
            let adx, ady, bdx, bdy, cdx, cdy = big adx, big ady, big bdx, big bdy, big cdx, big cdy
            let alift = adx * adx + ady * ady
            let blift = bdx * bdx + bdy * bdy
            let clift = cdx * cdx + cdy * cdy
            sign (alift * (bdx * cdy - cdx * bdy) + blift * (cdx * ady - adx * cdy) + clift * (adx * bdy - bdx * ady))

    /// Steps of the lattice across the nodes' larger extent.
    [<Literal>]
    let Lattice = 1073741824.0

    /// The nodes snapped onto the lattice, the same scale on both axes so the triangles are the
    /// data's. Non-finite nodes come back NaN.
    let snap (xs: float[]) (ys: float[]) : float[] * float[] =
        let finite (v: float) = not (Double.IsNaN v || Double.IsInfinity v)
        let ok = Array.init xs.Length (fun i -> finite xs.[i] && finite ys.[i])
        let pick (cs: float[]) = [| for i in 0 .. cs.Length - 1 do if ok.[i] then yield cs.[i] |]
        let fx, fy = pick xs, pick ys

        if fx.Length = 0 then
            Array.create xs.Length nan, Array.create ys.Length nan
        else
            let x0, y0 = Array.min fx, Array.min fy
            let span = max (Array.max fx - x0) (Array.max fy - y0)
            let scale = if span > 0.0 then Lattice / span else 1.0
            let s (c: float) (c0: float) = floor ((c - c0) * scale + 0.5)

            Array.init xs.Length (fun i -> if ok.[i] then s xs.[i] x0 else nan),
            Array.init ys.Length (fun i -> if ok.[i] then s ys.[i] y0 else nan)

    /// **Bowyer–Watson** over snapped coordinates, in node order: each node's cavity (the
    /// triangles whose circle strictly holds it, found from the triangle that contains it) is
    /// replaced by a fan from the node. A node on an earlier one's lattice point, or not
    /// finite, is skipped. The triangles that touch the three far corners are left out.
    let triangulate (sx: float[]) (sy: float[]) : int[] =
        let n = sx.Length
        // Three corners far outside the lattice, counter-clockwise: an enclosing triangle.
        let far = Lattice * 1048576.0
        let px = Array.append sx [| -far; far; Lattice / 2.0 |]
        let py = Array.append sy [| -far; -far; far |]

        // Triangle t: vertices v.[3t..3t+2] counter-clockwise, nb.[3t + i] the triangle across
        // the edge opposite vertex i (-1 outside), alive.[t].
        let v = ResizeArray<int>([ n; n + 1; n + 2 ])
        let nb = ResizeArray<int>([ -1; -1; -1 ])
        let alive = ResizeArray<bool>([ true ])
        let mutable last = 0

        let add (a: int) (b: int) (c: int) =
            v.Add a
            v.Add b
            v.Add c
            nb.Add -1
            nb.Add -1
            nb.Add -1
            alive.Add true
            alive.Count - 1

        // The triangle holding (x, y), by walking from the last one made toward it.
        let locate (x: float) (y: float) =
            let mutable t = last
            let mutable found = false

            while not found do
                let mutable moved = false
                let mutable i = 0

                while not moved && i < 3 do
                    let a = v.[3 * t + (i + 1) % 3]
                    let b = v.[3 * t + (i + 2) % 3]

                    if orient px.[a] py.[a] px.[b] py.[b] x y < 0 && nb.[3 * t + i] >= 0 then
                        t <- nb.[3 * t + i]
                        moved <- true
                    else
                        i <- i + 1

                if not moved then found <- true

            t

        let inside (t: int) (x: float) (y: float) =
            let a, b, c = v.[3 * t], v.[3 * t + 1], v.[3 * t + 2]
            incircle px.[a] py.[a] px.[b] py.[b] px.[c] py.[c] x y > 0

        for p in 0 .. n - 1 do
            let x, y = px.[p], py.[p]

            if not (Double.IsNaN x || Double.IsNaN y) then
                let t0 = locate x y
                let corners = [ v.[3 * t0]; v.[3 * t0 + 1]; v.[3 * t0 + 2] ]

                if not (corners |> List.exists (fun c -> px.[c] = x && py.[c] = y)) then
                    // The cavity, breadth first from the containing triangle.
                    let cavity = ResizeArray<int>([ t0 ])
                    let inCavity = Collections.Generic.HashSet<int>([ t0 ])
                    let mutable k = 0

                    while k < cavity.Count do
                        let t = cavity.[k]

                        for i in 0..2 do
                            let u = nb.[3 * t + i]

                            if u >= 0 && not (inCavity.Contains u) && inside u x y then
                                inCavity.Add u |> ignore
                                cavity.Add u

                        k <- k + 1

                    // Its boundary, each edge (a, b) as its cavity triangle runs it, with the
                    // triangle outside.
                    let boundary = ResizeArray<struct (int * int * int)>()

                    for t in cavity do
                        for i in 0..2 do
                            let u = nb.[3 * t + i]

                            if u < 0 || not (inCavity.Contains u) then
                                boundary.Add(struct (v.[3 * t + (i + 1) % 3], v.[3 * t + (i + 2) % 3], u))

                    for t in cavity do
                        alive.[t] <- false

                    // A fan from p: (a, b, p) per boundary edge, linked to the outside and to its
                    // two fan neighbours, found by the vertex they share.
                    let startingAt = Collections.Generic.Dictionary<int, int>()
                    let endingAt = Collections.Generic.Dictionary<int, int>()

                    let made =
                        [| for struct (a, b, outside) in boundary do
                               let t = add a b p
                               nb.[3 * t + 2] <- outside

                               if outside >= 0 then
                                   for i in 0..2 do
                                       let oa = v.[3 * outside + (i + 1) % 3]
                                       let ob = v.[3 * outside + (i + 2) % 3]
                                       if oa = b && ob = a then nb.[3 * outside + i] <- t

                               startingAt.[a] <- t
                               endingAt.[b] <- t
                               yield t, a, b |]

                    for t, a, b in made do
                        // Opposite a lies (b, p): the fan triangle starting at b.
                        nb.[3 * t] <- startingAt.[b]
                        // Opposite b lies (p, a): the fan triangle ending at a.
                        nb.[3 * t + 1] <- endingAt.[a]

                    last <- (let t, _, _ = made.[0] in t)

        [| for t in 0 .. alive.Count - 1 do
               if alive.[t] && v.[3 * t] < n && v.[3 * t + 1] < n && v.[3 * t + 2] < n then
                   yield v.[3 * t]
                   yield v.[3 * t + 1]
                   yield v.[3 * t + 2] |]

/// Building and reading triangulations.
[<RequireQualifiedAccess>]
module TriMesh =

    let inline private raw (cs: float<'u>[]) = cs |> Array.map float

    let private checkNodes (xs: float[]) (ys: float[]) =
        if xs.Length <> ys.Length then
            invalidArg "ys" (sprintf "Marey: a mesh's nodes need as many y as x coordinates, and %d x and %d y were given." xs.Length ys.Length)

    /// **The Delaunay triangulation of scattered nodes**: no node inside any triangle's circle,
    /// the same triangles under .NET and Node, a cocircular tie broken by node order. A node
    /// repeated (to a 2⁻³⁰ of the extent) or not finite takes part in no triangle. Fewer than
    /// three nodes not on a line give no triangles.
    let delaunay<[<Measure>] 'x, [<Measure>] 'y> (xs: seq<float<'x>>) (ys: seq<float<'y>>) : TriMesh<'x, 'y> =
        let xs = Array.ofSeq xs
        let ys = Array.ofSeq ys
        checkNodes (raw xs) (raw ys)
        let sx, sy = Delaunay.snap (raw xs) (raw ys)

        { Xs = xs
          Ys = ys
          Triangles = Delaunay.triangulate sx sy }

    /// A mesh a solver made: its nodes and its triangles as index triples, each turned
    /// counter-clockwise. An index past the nodes, or a triangle with two corners the same, is
    /// refused, naming it.
    let ofTriangles<[<Measure>] 'x, [<Measure>] 'y>
        (xs: seq<float<'x>>)
        (ys: seq<float<'y>>)
        (triangles: seq<int * int * int>)
        : TriMesh<'x, 'y> =
        let xs = Array.ofSeq xs
        let ys = Array.ofSeq ys
        checkNodes (raw xs) (raw ys)
        let n = xs.Length

        let tris =
            triangles
            |> Seq.mapi (fun t (a, b, c) ->
                if a < 0 || b < 0 || c < 0 || a >= n || b >= n || c >= n then
                    invalidArg "triangles" (sprintf "Marey: triangle %d names node %d, but there are %d nodes." t (List.max [ a; b; c ]) n)

                if a = b || b = c || a = c then
                    invalidArg "triangles" (sprintf "Marey: triangle %d has two corners at node %d." t (if a = b || a = c then a else b))

                let turn = (float xs.[b] - float xs.[a]) * (float ys.[c] - float ys.[a]) - (float ys.[b] - float ys.[a]) * (float xs.[c] - float xs.[a])
                if turn < 0.0 then [| a; c; b |] else [| a; b; c |])
            |> Array.concat

        { Xs = xs; Ys = ys; Triangles = tris }

    /// The number of triangles.
    let count (m: TriMesh<'x, 'y>) = m.Triangles.Length / 3

    /// **Without its long triangles**: those with an edge longer than `d` left out, as a
    /// concave layout of probes grows long thin ones across its gaps (matplotlib's `set_mask`).
    /// Both axes in one unit, so a length means one thing.
    let withoutLongerThan<[<Measure>] 'u> (d: float<'u>) (m: TriMesh<'u, 'u>) : TriMesh<'u, 'u> =
        let length (a: int) (b: int) = sqrt ((float m.Xs.[a] - float m.Xs.[b]) ** 2.0 + (float m.Ys.[a] - float m.Ys.[b]) ** 2.0)

        { m with
            Triangles =
                [| for t in 0 .. count m - 1 do
                       let a, b, c = m.Triangles.[3 * t], m.Triangles.[3 * t + 1], m.Triangles.[3 * t + 2]

                       if length a b <= float d && length b c <= float d && length c a <= float d then
                           yield a
                           yield b
                           yield c |] }

    /// Every edge once, its lower node first, in ascending order.
    let edges (m: TriMesh<'x, 'y>) : (int * int)[] =
        [| for t in 0 .. count m - 1 do
               let a, b, c = m.Triangles.[3 * t], m.Triangles.[3 * t + 1], m.Triangles.[3 * t + 2]
               yield min a b, max a b
               yield min b c, max b c
               yield min c a, max c a |]
        |> Array.distinct
        |> Array.sort

    /// **A grid sampled from the mesh**: at each node of `xs` by `ys`, the value linear across
    /// the triangle it falls in (`values` one per mesh node), NaN outside every triangle. So
    /// scattered probes reach every grid mark.
    let interpolate<[<Measure>] 'x, [<Measure>] 'y, [<Measure>] 'v>
        (xs: seq<float<'x>>)
        (ys: seq<float<'y>>)
        (values: seq<float<'v>>)
        (m: TriMesh<'x, 'y>)
        : ScalarGrid<'x, 'y, 'v> =
        let gx = Array.ofSeq xs
        let gy = Array.ofSeq ys
        let values = Array.ofSeq values

        if values.Length <> m.Xs.Length then
            invalidArg "values" (sprintf "Marey: a mesh of %d nodes takes %d values, and %d were given." m.Xs.Length m.Xs.Length values.Length)

        let grid = ScalarGrid.create gx gy (Array.create (gx.Length * gy.Length) (LanguagePrimitives.FloatWithMeasure<'v> nan))
        let out = grid.Values
        let rx, ry = raw gx, raw gy
        let nx = rx.Length

        for t in 0 .. count m - 1 do
            let a, b, c = m.Triangles.[3 * t], m.Triangles.[3 * t + 1], m.Triangles.[3 * t + 2]
            let ax, ay = float m.Xs.[a], float m.Ys.[a]
            let bx, by = float m.Xs.[b], float m.Ys.[b]
            let cx, cy = float m.Xs.[c], float m.Ys.[c]
            let area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)

            if area <> 0.0 then
                let x0, x1 = min ax (min bx cx), max ax (max bx cx)
                let y0, y1 = min ay (min by cy), max ay (max by cy)
                let slack = 1e-12 * abs area

                for j in 0 .. ry.Length - 1 do
                    if ry.[j] >= y0 && ry.[j] <= y1 then
                        for i in 0 .. nx - 1 do
                            if rx.[i] >= x0 && rx.[i] <= x1 then
                                let x, y = rx.[i], ry.[j]
                                let wa = ((bx - x) * (cy - y) - (by - y) * (cx - x))
                                let wb = ((cx - x) * (ay - y) - (cy - y) * (ax - x))
                                let wc = ((ax - x) * (by - y) - (ay - y) * (bx - x))

                                if wa * area >= -slack * abs area && wb * area >= -slack * abs area && wc * area >= -slack * abs area then
                                    out.[j * nx + i] <-
                                        LanguagePrimitives.FloatWithMeasure<'v>(
                                            (wa * float values.[a] + wb * float values.[b] + wc * float values.[c]) / area
                                        )

        grid

type TriMesh<[<Measure>] 'x, [<Measure>] 'y> with

    /// The Delaunay triangulation of scattered nodes, at measure 1: `TriMesh.delaunay` for C#.
    static member Delaunay(xs: seq<float>, ys: seq<float>) : TriMesh<1, 1> = TriMesh.delaunay xs ys
