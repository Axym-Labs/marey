(*  Band gaps for a page printed in grey: grouped bars, hatched and edged, beside a stacked budget.

    Run it:  dotnet fsi examples/bandgaps.fsx
    Writes:  bandgaps.svg and bandgaps.tex in the current directory.

    Three semiconductors' band gaps at room temperature and at 77 K, side by side in each
    material's band, with their uncertainties; the cold ones hatched and outlined, so the two
    groups stay apart without colour. Beside them, a recombination budget as stacked horizontal
    bars, each part labelled with its value. A group that lacked a material would leave its slot
    empty rather than shift the others. *)

#r "nuget: Marey.Plot"
#r "nuget: Marey.Backend.Svg"
#r "nuget: Marey.Backend.Tikz"

open Marey
open Marey.UnitsOfMeasure

let electronvolt = 1.602176634e-19<J>

let material = [| "Si"; "Si"; "Ge"; "Ge"; "GaAs"; "GaAs" |]
let temperature = [| "300 K"; "77 K"; "300 K"; "77 K"; "300 K"; "77 K" |]
let gap = [| 1.12; 1.17; 0.66; 0.74; 1.42; 1.51 |] |> Array.map (fun e -> e * electronvolt)
let gapError = gap |> Array.map (fun e -> e * 0.02)

let gaps =
    Chart.Category.barsByIn U.joule material temperature gap
    |> Chart.withHatch (Hatch.ofPattern HatchPattern.Diagonal)
    |> Chart.withEdge Palette.black 0.8<px>
    |> Chart.Category.addErrorbarsByIn U.joule material temperature gap gapError
    |> Chart.withLegend LegendTopLeft
    |> Chart.withPanelTitle "Band gaps"

// Where the energy of an injected carrier pair goes, per pair, in two devices.
let budget =
    Chart.Category.stackedByIn
        U.joule
        [| "LED"; "LED"; "LED"; "laser"; "laser"; "laser" |]
        [| "radiative"; "Auger"; "defects"; "radiative"; "Auger"; "defects" |]
        ([| 1.10; 0.20; 0.12; 1.30; 0.08; 0.04 |] |> Array.map (fun e -> e * electronvolt))
    |> Chart.horizontal
    |> Chart.withPanelTitle "Where a pair's energy goes"

let figure =
    gaps
    |> Chart.beside budget
    |> Chart.withTitle "Three semiconductors"

let here = System.IO.Directory.GetCurrentDirectory()
let size = Chart.size 760.0 360.0

figure |> Chart.toSvg SvgBackend.render (System.IO.Path.Combine(here, "bandgaps.svg")) size
figure |> Chart.toFile TikzBackend.render (System.IO.Path.Combine(here, "bandgaps.tex")) size
printfn "wrote bandgaps.svg and bandgaps.tex"
