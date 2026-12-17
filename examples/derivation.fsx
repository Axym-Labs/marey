// An RC circuit's charging law derived in three steps, beside the charging curve.
//
//   dotnet fsi examples/derivation.fsx
//
// The equation is a formula on a canvas (`Chart.formulaIn`), its terms named as parts with
// `\mpart{name}{…}`: the source voltage, the resistor's voltage, the capacitor's. Each step of the
// derivation is the same figure with the next equation, and `morphTo` turns one into the next:
// a part keeps its name from step to step and moves to where the next equation puts it, a part
// that goes away fades out, a new one fades in. Beside it, the capacitor's voltage over time is
// drawn on, and the time constant RC is marked on the plot by a dimension line.
//
// The figure is compiled with `TexTypesetter`, a measurer that sets formulas with LaTeX and
// dvisvgm. Without them on the machine every formula is drawn as its plain text, the morphs move
// that text as data, and the script says so.
//
// This script prints the storyboard's outline, checks two claims, and writes a five-frame strip.
#r "nuget: Marey.Plot"
#r "nuget: Marey.Backend.Svg"
#r "nuget: Marey.Tools.Tex"

open Marey
open Marey.UnitsOfMeasure
open Marey.Storyboard

// ---------------------------------------------------------------------------------------------
// The circuit: 5 V across 10 kΩ and 100 µF in series, the switch closed at t = 0.
// ---------------------------------------------------------------------------------------------

let v0 = 5.0<V>
let r = 10.0e3<ohm>
let c = 100.0e-6<F>
let tau: float<s> = r * c

let charge (t: float<s>) : float<V> = v0 * (1.0 - exp (-t / tau))

let ts = Array.init 101 (fun i -> float i * 0.05<s>)

// ---------------------------------------------------------------------------------------------
// The derivation. The parts are named alike across steps so that each moves into place.
// ---------------------------------------------------------------------------------------------

let steps =
    [ // Kirchhoff's voltage law around the loop.
      "$\\mpart{src}{V_0} = \\mpart{res}{R\\,i} + \\mpart{cap}{V_C}$"
      // The current is the capacitor's charge changing.
      "$\\mpart{src}{V_0} = \\mpart{res}{RC\\,\\frac{\\mathrm{d}V_C}{\\mathrm{d}t}} + \\mpart{cap}{V_C}$"
      // Its solution from rest.
      "$\\mpart{cap}{V_C} = \\mpart{src}{V_0}\\left(1 - e^{-t/RC}\\right)$" ]

let figureAt (step: int) =
    let derivation =
        Chart.canvas U.metre U.metre (-1.6<m>, 1.6<m>) (-0.9<m>, 0.9<m>)
        |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ steps.[step] ]
        |> Chart.withName "law"
        |> Chart.withColor Color.black
        |> Chart.withStyle (fun st -> Geom.withFont { st.Font with Size = 16.0<pt> } st)

    let curve =
        Chart.lineIn U.second U.volt ts (Array.map charge ts)
        |> Chart.withName "V_C"
        |> Chart.addDimension U.second U.volt (0.0<s>, 5.4<V>) (tau, 5.4<V>)
        |> Chart.withName "RC"
        |> Chart.withXLabel "t"
        |> Chart.withYLabel "V_C"
        |> Chart.withLegend LegendNone

    derivation |> Chart.beside curve

let story =
    scene {
        let! fig = stage (figureAt 0)
        do! write (fig.Layer "law") |> over 1.6<s>
        do! drawOn (fig.Layer "V_C") |> over 1.2<s>
        do! reveal (fig.Layer "RC") |> over 0.4<s>
        do! wait 0.4<s>
        do! morphTo (figureAt 1) (fig.Layer "law") |> over 1.2<s>
        do! wait 0.4<s>
        do! morphTo (figureAt 2) (fig.Layer "law") |> over 1.2<s>
        do! wait 0.6<s>
    }

for step in Storyboard.outline story do
    printfn "%5.2f s  %-8s for %.2f s" (float step.Start) step.Verb (float step.Duration)

// ---------------------------------------------------------------------------------------------
// The claims.
// ---------------------------------------------------------------------------------------------

// The curve at the time constant is 1 − 1/e of the way to V0.
printfn "at t = RC = %.2f s the capacitor is at %.1f %% of V0" (float tau) (100.0 * charge tau / v0)

// What each morph carries over: the parts both equations name.
let partsOf (source: string) =
    match Tex.parts source with
    | Ok parts -> parts |> List.map fst |> Set.ofList
    | Error why -> failwith why

for i in 0 .. steps.Length - 2 do
    let kept = Set.intersect (partsOf steps.[i]) (partsOf steps.[i + 1])
    printfn "step %d to %d moves %s into place" (i + 1) (i + 2) (String.concat ", " kept)

// ---------------------------------------------------------------------------------------------
// The strip, typeset where LaTeX and dvisvgm are installed.
// ---------------------------------------------------------------------------------------------

let typesetter = TexTypesetter(TextMeasure.approx)

if not typesetter.IsAvailable then
    printfn "%s" (Typeset.report ())

let extent = Chart.size 960.0 360.0
let film = Film.ofStoryWith 24 typesetter extent story
let total = Storyboard.duration story
let instants = [| 0.8<s>; 3.6<s>; 4.6<s>; 6.2<s>; total |]

let strip =
    Group
        [| Scene.rect None (Some(Solid Color.white)) Rect.unit
           yield!
               instants
               |> Array.mapi (fun i t ->
                   let squeeze: Affine<nd, nd> = Affine.scale 1.0 (1.0 / float instants.Length)
                   let place: Affine<nd, nd> = Affine.translate { X = 0.0<nd>; Y = (1.0 - float (i + 1) / float instants.Length) * 1.0<nd> }
                   Transform(Affine.compose squeeze place, film.Frames.At t)) |]

let out = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "derivation.svg")
System.IO.File.WriteAllText(out, SvgBackend.render (Chart.size 960.0 1800.0) strip)
printfn "wrote %s (%d formula engine runs)" out typesetter.Cache.EngineRuns
