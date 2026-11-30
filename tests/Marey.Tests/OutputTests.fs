/// Output options: a dense layer drawn as one image inside a vector figure, and EPS. Each gate
/// was made to fail once by the break its comment names before it was trusted.
module Marey.Tests.OutputTests

open System
open System.Text
open Xunit
open Marey
open Marey.UnitsOfMeasure

let private extent = Chart.size 640.0 400.0

/// P6: 10⁵ translucent points, which a PDF writes as 10⁵ paths (16.3 MB measured).
let private p6 =
    lazy
        (let rng = Random 11

         let gauss () =
             let u1 = 1.0 - rng.NextDouble()
             let u2 = rng.NextDouble()
             sqrt (-2.0 * log u1) * cos (2.0 * Math.PI * u2)

         let xs = Array.init 100000 (fun _ -> gauss () * 1.0<m>)
         let ys = Array.init 100000 (fun i -> (0.5 * float xs.[i] + gauss ()) * 1.0<m>)
         Chart.scatterIn U.metre U.metre xs ys |> Chart.withOpacity 0.2)

let private count (needle: string) (text: string) = text.Split(needle).Length - 1

let private pdfOf (fig: Figure) = Chart.toScene extent fig |> SkiaBackend.renderPdf extent

// ======================================================================================
// C1 — rasterised layers. Break: ignore the mark.
// ======================================================================================

module ``rasterised layers`` =

    [<Fact>]
    let ``P6 as a PDF is under 2 MB, its text still text`` () =
        SkiaTests.withSkia (fun () ->
            let pdf = pdfOf (p6.Force() |> Chart.withRasterized 300.0)
            Assert.True(pdf.Length < 2_000_000, sprintf "the PDF is %.1f MB" (float pdf.Length / 1e6))

            // The axes' text is set in an embedded font, as `pdffonts` lists it, and the layer is
            // one image: Skia writes its colour and, as a soft mask, its alpha.
            let text = Encoding.Latin1.GetString pdf
            Assert.Contains("/FontFile2", text)
            Assert.Equal(2, count "/Subtype /Image" text)
            Assert.Equal(1, count "/SMask" text))

    [<Fact>]
    let ``P6 through the pass as SVG is one image, and no markers`` () =
        SkiaTests.withSkia (fun () ->
            let svg =
                p6.Force()
                |> Chart.withRasterized 72.0
                |> Chart.render (fun e n -> SvgBackend.render e (SkiaBackend.rasterizeMarked e n)) extent

            Assert.Equal(1, count "<image" svg)
            Assert.Equal(0, count "<circle" svg)
            Assert.Equal(0, count "<use" svg))

    /// A scene with no mark comes back from the pass as the same value, so every figure that
    /// does not ask for it writes the bytes it wrote before.
    [<Fact>]
    let ``an unmarked figure is byte-identical through the pass`` () =
        SkiaTests.withSkia (fun () ->
            let fig = GoldenScenes.figure
            let scene = Chart.toScene GoldenScenes.figureSurface fig
            Assert.Same(scene, SkiaBackend.rasterizeMarked GoldenScenes.figureSurface scene)

            Assert.Equal(
                Chart.render SvgBackend.render GoldenScenes.figureSurface fig,
                Chart.render (fun e n -> SvgBackend.render e (SkiaBackend.rasterizeMarked e n)) GoldenScenes.figureSurface fig
            ))

    /// Marked, a layer is still drawn by every path without the pass: as vectors, under the mark.
    [<Fact>]
    let ``without the pass the marked layer is vectors`` () =
        let svg = Chart.render SvgBackend.render GoldenScenes.Rasterized.surface GoldenScenes.Rasterized.figure
        Assert.Equal(0, count "<image" svg)
        Assert.True(count "<circle" svg + count "<use" svg > 0)

    [<Fact>]
    let ``a resolution that is not positive is refused`` () =
        Assert.Throws<ArgumentException>(fun () -> p6.Force() |> Chart.withRasterized 0.0 |> ignore) |> ignore

// ======================================================================================
// C2 — EPS. Break: drop the probe.
// ======================================================================================

module ``EPS`` =

    /// P4's schedule, `broken_barh` drawn by hand: three instruments' intervals over eight hours.
    let private schedule =
        let sched = [| 0.0, 2.0, 0; 3.0, 1.5, 0; 1.0, 4.0, 1; 6.0, 1.0, 1; 0.5, 0.5, 2; 2.0, 5.0, 2 |]

        let s: Series<h, 1> =
            { Name = "schedule"
              X = sched |> Array.map (fun (a, _, _) -> a * 1.0<h>)
              Y = sched |> Array.map (fun (_, _, r) -> float r * 1.0<1>)
              XScale = Scale.linear U.hour (0.0<h>, 8.0<h>)
              YScale = Scale.linear U.one (-0.5, 2.5) }

        Chart.ofSeries
            (Geom.rect
                s
                (sched |> Array.map (fun (a, _, _) -> a * 1.0<h>))
                (sched |> Array.map (fun (_, _, r) -> (float r - 0.4) * 1.0<1>))
                (sched |> Array.map (fun (a, w, _) -> (a + w) * 1.0<h>))
                (sched |> Array.map (fun (_, _, r) -> (float r + 0.4) * 1.0<1>)))
            s
        |> Chart.withYTicksNamed U.one [ 0.0<1>, "laser"; 1.0<1>, "camera"; 2.0<1>, "shutter" ]
        |> Chart.withOpacity 0.6
        |> Chart.withTitle "The instruments' schedule"

    let private converter = lazy (Eps.converters Toolchain.onPath |> List.tryFind (fun t -> t.IsAvailable))

    [<Fact>]
    let ``P4's schedule as EPS is the figure's page, with its fonts`` () =
        SkiaTests.withSkia (fun () ->
            match converter.Force() with
            | None -> Console.WriteLine("SKIPPED: neither gs nor pdftops is on PATH")
            | Some tool ->
                let eps = Encoding.Latin1.GetString(Chart.toScene extent schedule |> SkiaBackend.renderEps extent)
                Assert.StartsWith("%!PS-Adobe-3.0 EPSF-3.0", eps)

                // 640 × 400 px at 96 px per inch is 480 × 300 pt.
                let box = Text.RegularExpressions.Regex.Match(eps, @"%%BoundingBox: (-?\d+) (-?\d+) (-?\d+) (-?\d+)")
                Assert.True(box.Success, "no %%BoundingBox")
                let v (i: int) = int box.Groups.[i].Value
                Assert.Equal((0, 0, 480, 300), (v 1, v 2, v 3, v 4))

                // The text's font is in the file, as a font program rather than as outlines.
                Assert.Matches(@"/FontName|%%BeginResource: font|%%BeginFont", eps)
                Console.WriteLine(sprintf "EPS by %s: %d bytes" tool.Name eps.Length))

    /// The converter CI has, alone: `pdftops`, with Ghostscript hidden.
    [<Fact>]
    let ``through pdftops alone, the same page`` () =
        SkiaTests.withSkia (fun () ->
            let tool = Tools.pdftops.Force()

            if not tool.IsAvailable then
                Console.WriteLine("SKIPPED: " + Toolchain.missing "the EPS gate did not run" tool)
            else
                let find (name: string) = if name = "pdftops" then tool.Path else None
                let pdf = Chart.toScene extent schedule |> SkiaBackend.renderPdf extent
                let eps = Encoding.Latin1.GetString(Eps.ofPdfWith find pdf)
                Assert.StartsWith("%!PS-Adobe-3.0 EPSF-3.0", eps)
                let box = Text.RegularExpressions.Regex.Match(eps, @"%%BoundingBox: (-?\d+) (-?\d+) (-?\d+) (-?\d+)")
                let v (i: int) = int box.Groups.[i].Value
                Assert.Equal((0, 0, 480, 300), (v 1, v 2, v 3, v 4))
                Assert.Matches(@"/FontName|%%BeginResource: font|%%BeginFont", eps))

    [<Fact>]
    let ``with an empty PATH the error names gs and pdftops`` () =
        let e = Assert.ThrowsAny<exn>(fun () -> Eps.ofPdfWith (fun _ -> None) [| 0uy |] |> ignore)
        Assert.Contains("gs not found on PATH", e.Message)
        Assert.Contains("pdftops not found on PATH", e.Message)
        Assert.Contains("Ghostscript", e.Message)
        Assert.Contains("poppler", e.Message)
