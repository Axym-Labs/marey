/// Trims the .NET suite and Node both make, every coordinate printed exactly and compared with one
/// file, `golden/trim-runs.txt`.
///
/// A trim is additions, multiplications, divisions and square roots, which IEEE 754 rounds the
/// same way on every platform, so the two must agree to the bit and not to a tolerance. Each
/// coordinate is printed as an integer times a power of two, which says every bit and goes
/// through no platform's number formatting.
module Marey.Tests.TrimRuns

open Marey

/// `m*2^-k`, with `m` an integer, for a finite double. Doubling and halving are exact, so the
/// loop loses nothing.
let exact (x: float) : string =
    if x = 0.0 then
        "0"
    else
        let mutable m = abs x
        let mutable k = 0

        while m <> floor m do
            m <- m * 2.0
            k <- k + 1

        while m >= 9007199254740992.0 do
            m <- m * 0.5
            k <- k - 1

        (if x < 0.0 then "-" else "") + string (int64 m) + (if k = 0 then "" else sprintf "*2^%d" (-k))

let private point (p: Vec2<nd>) = exact (float p.X) + "," + exact (float p.Y)

let path (segs: PathSeg[]) : string =
    segs
    |> Array.map (function
        | MoveTo p -> "M " + point p
        | LineTo p -> "L " + point p
        | CubicTo(a, b, p) -> "C " + point a + " " + point b + " " + point p
        | ClosePath -> "Z")
    |> String.concat " "

let private at (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }

/// A circle as four cubics, the usual quarter-turn handle length.
let circle (cx: float) (cy: float) (r: float) : PathSeg[] =
    let k = 0.5522847498307936 * r

    [| MoveTo(at (cx + r) cy)
       CubicTo(at (cx + r) (cy + k), at (cx + k) (cy + r), at cx (cy + r))
       CubicTo(at (cx - k) (cy + r), at (cx - r) (cy + k), at (cx - r) cy)
       CubicTo(at (cx - r) (cy - k), at (cx - k) (cy - r), at cx (cy - r))
       CubicTo(at (cx + k) (cy - r), at (cx + r) (cy - k), at (cx + r) cy)
       ClosePath |]

/// Two subpaths, the second begun without a `MoveTo` after the first closes, a cubic with a cusp,
/// and a polyline: every rule the walk has.
let mixed: PathSeg[] =
    [| MoveTo(at 0.1 0.1)
       LineTo(at 0.4 0.1)
       CubicTo(at 0.6 0.5, at 0.2 0.5, at 0.45 0.12)
       ClosePath
       LineTo(at 0.1 0.6)
       CubicTo(at 0.3 0.9, at 0.5 0.3, at 0.9 0.7)
       MoveTo(at 0.2 0.2)
       LineTo(at 0.25 0.3)
       LineTo(at 0.31 0.2)
       LineTo(at 0.4 0.33) |]

let private cases: (string * PathSeg[]) list =
    [ "circle", circle 0.5 0.5 0.2
      "ellipse", circle 0.5 0.5 0.2 |> Array.map (function
                                                  | MoveTo p -> MoveTo { p with X = p.X * 0.6 }
                                                  | LineTo p -> LineTo { p with X = p.X * 0.6 }
                                                  | CubicTo(a, b, p) -> CubicTo({ a with X = a.X * 0.6 }, { b with X = b.X * 0.6 }, { p with X = p.X * 0.6 })
                                                  | ClosePath -> ClosePath)
      "mixed", mixed ]

let private ranges = [ 0.0, 0.5; 0.1, 0.63; 0.25, 0.75; 0.0, 0.01; 0.37, 1.0; 0.999, 1.0 ]

/// Every case's length, and its trims to each range.
let text () : string =
    [ for name, segs in cases do
          yield sprintf "%s length %s" name (exact (float (PathSeg.length segs)))

          for u0, u1 in ranges do
              yield sprintf "%s (%g, %g) %s" name u0 u1 (path (PathSeg.trim (u0, u1) segs)) ]
    |> List.map (fun l -> l + "\n")
    |> String.concat ""
