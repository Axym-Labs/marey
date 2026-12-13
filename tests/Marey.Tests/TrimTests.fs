/// **Trimming a path along its length**: the cut is exact, and a trim that keeps everything keeps
/// the very array it was given.
///
/// The gate is stated against the path's own length rather than against 2πr: four cubics are a
/// circle to 2.7e-4 of its radius, and their length is 1.4e-4 longer than the circle's, so "half
/// of 2πr" is a statement about a different curve. What a trim promises is that the part kept is
/// the original curve, cut where the fraction of *its* length says.
///
/// The length the gate compares with is not `PathSeg.length`'s: it is a sum of chords over 40 000
/// steps a cubic, extrapolated, which shares no code with the quadrature it checks.
module Marey.Tests.TrimTests

open System
open Xunit
open Marey

let private at (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }

let private bez (p0: Vec2<nd>) (c1: Vec2<nd>) (c2: Vec2<nd>) (p3: Vec2<nd>) (t: float) =
    let s = 1.0 - t
    let f a b c d = s * s * s * a + 3.0 * s * s * t * b + 3.0 * s * t * t * c + t * t * t * d
    f (float p0.X) (float c1.X) (float c2.X) (float p3.X), f (float p0.Y) (float c1.Y) (float c2.Y) (float p3.Y)

/// The length by chords, independently of the library: Richardson over 20 000 and 40 000 steps.
let private chordLength (segs: PathSeg[]) =
    let chords n =
        let mutable cur = at 0.0 0.0
        let mutable start = cur
        let mutable acc = 0.0

        for s in segs do
            match s with
            | MoveTo p ->
                cur <- p
                start <- p
            | LineTo p ->
                acc <- acc + float (Vec2.norm (p - cur))
                cur <- p
            | CubicTo(c1, c2, p) ->
                let mutable px, py = float cur.X, float cur.Y

                for i in 1..n do
                    let x, y = bez cur c1 c2 p (float i / float n)
                    acc <- acc + sqrt ((x - px) * (x - px) + (y - py) * (y - py))
                    px <- x
                    py <- y

                cur <- p
            | ClosePath ->
                acc <- acc + float (Vec2.norm (start - cur))
                cur <- start

        acc

    let a = chords 20000
    let b = chords 40000
    b + (b - a) / 3.0

let private cubicsOf (segs: PathSeg[]) =
    let mutable cur = at 0.0 0.0

    [| for s in segs do
           match s with
           | MoveTo p -> cur <- p
           | CubicTo(c1, c2, p) ->
               yield cur, c1, c2, p
               cur <- p
           | LineTo p -> cur <- p
           | ClosePath -> () |]

/// The distance from a point to the nearest of some cubics: a scan, then a golden-section search.
let private distanceTo (cubics: (Vec2<nd> * Vec2<nd> * Vec2<nd> * Vec2<nd>)[]) (x: float, y: float) =
    cubics
    |> Array.map (fun (p0, c1, c2, p3) ->
        let d t =
            let bx, by = bez p0 c1 c2 p3 t
            (bx - x) * (bx - x) + (by - y) * (by - y)

        let best = [| 0..2000 |] |> Array.minBy (fun i -> d (float i / 2000.0))
        let mutable lo = max 0.0 (float best / 2000.0 - 1e-3)
        let mutable hi = min 1.0 (float best / 2000.0 + 1e-3)

        for _ in 1..200 do
            let m1 = lo + (hi - lo) * 0.381966011250105
            let m2 = lo + (hi - lo) * 0.618033988749895
            if d m1 < d m2 then hi <- m2 else lo <- m1

        sqrt (d (0.5 * (lo + hi))))
    |> Array.min

let private r = 0.2
let private circle = TrimRuns.circle 0.5 0.5 r

[<Fact>]
let ``a trim to (0, 1) returns the array it was given`` () =
    Assert.True(Object.ReferenceEquals(PathSeg.trim (0.0, 1.0) circle, circle))
    Assert.True(Object.ReferenceEquals(PathSeg.trim (-0.5, 1.5) TrimRuns.mixed, TrimRuns.mixed))
    let g = Group [| Path(circle, None, None, NonZero); Text { Text = "t"; Tex = None; At = at 0.0 0.0; Font = { Family = "Helvetica"; Size = 10.0<pt>; Weight = 400; Italic = false }; Paint = Solid(Color.rgb 0.0 0.0 0.0); Anchor = AnchorStart; Baseline = BaselineAlphabetic; Rotation = 0.0<rad> } |]
    Assert.True(Object.ReferenceEquals(Scene.trim (0.0, 1.0) g, g))

/// The circle's length is the one its own cubics have; the four of them are longer than 2πr.
[<Fact>]
let ``the length is the curve's own`` () =
    let l = float (PathSeg.length circle)
    Assert.InRange(l - chordLength circle, -1e-12, 1e-12)
    Assert.InRange(l - 2.0 * Math.PI * r, 1.7e-4, 1.8e-4)

/// Gate: half of the circle's length is half its length to 1e-9, and every point of the part kept
/// is on the original curve to 1e-12. The second is what a trim that flattened would fail: its
/// points leave the curve by the flattening's tolerance.
[<Fact>]
let ``a trim is exact on cubics`` () =
    let l = float (PathSeg.length circle)
    let half = PathSeg.trim (0.0, 0.5) circle
    Assert.InRange(chordLength half - l / 2.0, -1e-9, 1e-9)

    for u0, u1 in [ 0.0, 0.5; 0.1, 0.63; 0.3, 0.31; 0.85, 1.0 ] do
        let part = PathSeg.trim (u0, u1) circle
        Assert.InRange(chordLength part - (u1 - u0) * l, -1e-9, 1e-9)

        let worst =
            cubicsOf part
            |> Array.collect (fun (p0, c1, c2, p3) -> Array.init 41 (fun i -> distanceTo (cubicsOf circle) (bez p0 c1 c2 p3 (float i / 40.0))))
            |> Array.max

        Assert.True(worst < 1e-12, sprintf "(%g, %g): a point of the part kept is %.3g from the circle" u0 u1 worst)

[<Fact>]
let ``a trim cuts lines where the fraction falls, and opens a subpath it cuts`` () =
    let square = [| MoveTo(at 0.0 0.0); LineTo(at 1.0 0.0); LineTo(at 1.0 1.0); LineTo(at 0.0 1.0); ClosePath |]
    Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.0); LineTo(at 1.0 0.0); LineTo(at 1.0 0.5) |], PathSeg.trim (0.0, 0.375) square)
    // The closing edge is drawn as a line as far as the cut, and no ClosePath follows.
    Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.5); LineTo(at 0.0 0.0) |], PathSeg.trim (0.875, 1.0) square)
    Assert.Equal<PathSeg[]>([||], PathSeg.trim (0.6, 0.6) square)
    Assert.Equal<PathSeg[]>([||], PathSeg.trim (0.7, 0.2) square)
    Assert.Throws<ArgumentException>(fun () -> PathSeg.trim (nan, 1.0) square |> ignore) |> ignore

[<Fact>]
let ``subpaths are kept in order, a whole one as it was written`` () =
    let two = Array.append circle [| MoveTo(at 0.0 0.0); LineTo(at 0.1 0.0) |]
    let l1 = float (PathSeg.length circle)
    let l = float (PathSeg.length two)
    // Up to the end of the circle exactly: the circle, ClosePath and all.
    let kept = PathSeg.trim (0.0, l1 / l) two
    Assert.Equal<PathSeg[]>(circle, kept.[.. circle.Length - 1])

/// A path begun with no `MoveTo`, and one begun again after a `ClosePath`, start where the pen is,
/// and a trim writes the `MoveTo` that was implied.
[<Fact>]
let ``an implied start is written out`` () =
    let implied = [| LineTo(at 1.0 0.0); ClosePath; LineTo(at 0.0 1.0) |]
    Assert.Equal(3.0, float (PathSeg.length implied), 12)
    Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.0); LineTo(at 0.5 0.0) |], PathSeg.trim (0.0, 0.5 / 3.0) implied)
    Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.0); LineTo(at 0.0 0.5) |], PathSeg.trim (2.0 / 3.0, 2.5 / 3.0) implied)

[<Fact>]
let ``Scene.trimBy cuts every line on its own, counted in drawing order`` () =
    let two = Path([| MoveTo(at 0.0 0.0); LineTo(at 1.0 0.0); MoveTo(at 0.0 1.0); LineTo(at 0.0 3.0) |], None, None, NonZero)

    match Scene.trimBy (fun i -> if i = 0 then (0.0, 0.5) else (0.5, 1.0)) two with
    | Path(segs, _, _, _) ->
        Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.0); LineTo(at 0.5 0.0); MoveTo(at 0.0 2.0); LineTo(at 0.0 3.0) |], segs)
    | other -> failwithf "%A" other

    // Scene.trim takes each path whole: half of its length is all of the first line and a third
    // of the second.
    match Scene.trim (0.0, 0.5) two with
    | Path(segs, _, _, _) -> Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.0); LineTo(at 1.0 0.0); MoveTo(at 0.0 1.0); LineTo(at 0.0 1.5) |], segs)
    | other -> failwithf "%A" other

[<Fact>]
let ``Scene.trimBy counts paths in drawing order and leaves clips alone`` () =
    let line y = Path([| MoveTo(at 0.0 y); LineTo(at 1.0 y) |], None, None, NonZero)
    let scene = Clip(circle, Group [| line 0.1; Keyed(Key "k", line 0.2) |])
    let seen = ResizeArray<int>()

    match Scene.trimBy (fun i -> seen.Add i; (0.0, 0.5 * float (i + 1))) scene with
    | Clip(c, Group [| Path(a, _, _, _); Keyed(_, b) |]) ->
        Assert.True(Object.ReferenceEquals(c, circle))
        Assert.Equal<PathSeg[]>([| MoveTo(at 0.0 0.1); LineTo(at 0.5 0.1) |], a)
        Assert.True(Object.ReferenceEquals(b, (match scene with Clip(_, Group [| _; Keyed(_, n) |]) -> n | _ -> failwith "")))
    | other -> failwithf "%A" other

    Assert.Equal<int list>([ 0; 1 ], List.ofSeq seen)

/// A timing is only a timing with the machine to itself, as in `UncertaintyTests`' cost gate: with
/// the suite in parallel beside it, loading a second copy of Marey into a load context of its own
/// (`RichDisplayTests`) slowed the best batch past the bound, to 5.2 ms, in three of four runs.
[<CollectionDefinition("Trim timing", DisableParallelization = true)>]
type TimingCollection() = class end

[<Collection("Trim timing")>]
module Timing =

    /// A long polyline trims in linear time. The plan's target is under 1 ms, measured at 0.23 ms on a
    /// laptop; a shared CI runner took 1.11 ms for the best of ten batches, so the bound here is 5 ms.
    /// What it has to catch is a trim that is no longer linear: quadratic in 10⁴ points is tens of
    /// milliseconds.
    [<Fact>]
    let ``a polyline of ten thousand points trims quickly`` () =
        let rnd = Random 7
        let poly = Array.init 10000 (fun i -> if i = 0 then MoveTo(at 0.0 0.5) else LineTo(at (float i / 10000.0) (rnd.NextDouble())))
        PathSeg.trim (0.1, 0.9) poly |> ignore
        // The best of ten batches, so that a suite running on every core beside it does not decide.
        let each =
            [ for _ in 1..10 do
                  let sw = Diagnostics.Stopwatch.StartNew()

                  for _ in 1..20 do
                      PathSeg.trim (0.13, 0.77) poly |> ignore

                  yield sw.Elapsed.TotalMilliseconds / 20.0 ]
            |> List.min

        Assert.True(each < 5.0, sprintf "%.3f ms a trim" each)

[<Fact>]
let ``print as golden/trim-runs.txt says`` () = Golden.check "trim-runs.txt" (TrimRuns.text ())
