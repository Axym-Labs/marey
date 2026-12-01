/// Triangulations under JavaScript (M11b gate B6). A regular grid has every square cocircular,
/// so each has two Delaunay diagonals; the exact predicates and the node order decide which, and
/// the triangle list must be .NET's. The numbers are the ones `GridMarkTests` fixes.
module Marey.Fable.TriGate

open Marey

let check () : string list =
    let xs = [| for _ in 0..19 do for i in 0..19 -> float i |]
    let ys = [| for j in 0..19 do for _ in 0..19 -> float j |]
    let t = (TriMesh.delaunay xs ys).Triangles
    let checksum = t |> Array.mapi (fun i v -> int64 (i + 1) * int64 v) |> Array.sum

    [ if t.Length <> 722 * 3 then
          yield sprintf "a 20 × 20 grid gave %d triangles, not 722" (t.Length / 3)
      if checksum <> 616762002L then
          yield sprintf "a 20 × 20 grid's triangle checksum is %d, not 616762002" checksum ]
