(*  A probe map: thermocouples scattered over an L-shaped plate, joined into triangles.

    Run it:  dotnet fsi examples/probe-map.fsx
    Writes:  probe-map.svg in the current directory.

    Sixty probes read a plate heated at one spot. Nothing is gridded: the probes are joined by
    their Delaunay triangulation, and the temperature is linear across each triangle, so the bands
    show what the probes measured and nothing they did not. The plate is an L, and a triangulation
    of an L's probes is convex: long, thin triangles reach across the notch, over metal that is
    not there. `TriMesh.withoutLongerThan` leaves out every triangle with an edge longer than
    0.07 m, a little over twice the probes' spacing, and the notch is empty again; a probe whose
    every triangle was long is left out with them. *)

#r "nuget: Marey.Fields"
#r "nuget: Marey.Backend.Svg"

open Marey
open Marey.UnitsOfMeasure

// An L: the 0.3 × 0.2 m plate without its top-right 0.15 × 0.1 m corner.
let onPlate (x: float<m>) (y: float<m>) = not (x > 0.15<m> && y > 0.1<m>)

let rng = System.Random 11

let probes =
    Seq.initInfinite (fun _ -> rng.NextDouble() * 0.3<m>, rng.NextDouble() * 0.2<m>)
    |> Seq.filter (fun (x, y) -> onPlate x y)
    |> Seq.take 60
    |> Array.ofSeq

let px = probes |> Array.map fst
let py = probes |> Array.map snd

// A heater at (0.06, 0.06) m over a 293 K plate.
let temperature =
    Array.map2 (fun (x: float<m>) (y: float<m>) -> 293.0<K> + 35.0<K> * exp (-((float x - 0.06) ** 2.0 + (float y - 0.06) ** 2.0) / 0.004)) px py

let whole = TriMesh.delaunay px py
let mesh = TriMesh.withoutLongerThan 0.07<m> whole

let figure =
    Field.tribands U.metre U.metre U.kelvin mesh temperature
    |> Chart.withColorLabel "T"
    |> Chart.overlay (Field.triplot U.metre U.metre mesh)
    |> Chart.add (Chart.scatterIn U.metre U.metre px py)
    |> Chart.withColor Palette.black
    |> Chart.withEqualAspect
    |> Chart.withTitle "Sixty probes on an L-shaped plate"

let path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "probe-map.svg")
figure |> Chart.toSvg SvgBackend.render path (Chart.size 640.0 420.0)
printfn "wrote %s" path

// ---- The claims ----------------------------------------------------------------------------

// A triangle reaches into the notch when its centroid is off the plate.
let inNotch (m: TriMesh<m, m>) =
    [ for t in 0 .. TriMesh.count m - 1 do
          let a, b, c = m.Triangles.[3 * t], m.Triangles.[3 * t + 1], m.Triangles.[3 * t + 2]
          let cx = (m.Xs.[a] + m.Xs.[b] + m.Xs.[c]) / 3.0
          let cy = (m.Ys.[a] + m.Ys.[b] + m.Ys.[c]) / 3.0
          if not (onPlate cx cy) then yield t ]
    |> List.length

printfn "the whole triangulation reaches over the notch: %b (%d triangles)" (inNotch whole > 0) (inNotch whole)
printfn "masked, no triangle stands over the notch: %b" (inNotch mesh = 0)
let alone = [| 0 .. px.Length - 1 |] |> Array.filter (fun i -> not (Array.contains i mesh.Triangles)) |> Array.length
printfn "probes left without a triangle by the mask: %d of %d" alone px.Length
