/// The goldens of M12c *Equations*: a formula with coloured parts, a formula written, and one
/// formula matched into another.
///
/// **Set by a recorded typesetter, not by TeX.** A golden has to come out the same on every
/// machine, and a formula's outline comes from LaTeX and dvisvgm, which a machine may lack. So the
/// outlines are recorded once, in `golden/tex/formulas.txt`, and replayed by `Recorded.typesetter`;
/// where TeX is installed, a test checks the record against what TeX makes now, and
/// `MAREY_UPDATE_GOLDEN=1` writes it afresh. The baselines sit in `golden/tex/`, outside the table
/// the Fable build walks, because a figure compiled under Fable has no typesetter (its formulas are
/// plain text).
module Marey.Tests.EquationGoldenTests

open System
open System.Globalization
open System.IO
open Xunit
open Marey
open Marey.UnitsOfMeasure
open Marey.Storyboard
open Marey.Tests.Golden

/// The goldens' figures and stories.
module Scenes =

    let surface = Chart.size 640.0 360.0
    let private canvas = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

    let pythagoras = "$\\mpart{a}{{\\color{red} a^2}} + \\mpart{b}{{\\color{blue} b^2}} = \\mpart{c}{c^2}$"
    let before = "$\\mpart{lhs}{e^{i\\pi}} \\mpart{plus}{+ 1} = 0$"
    let after = "$\\mpart{lhs}{e^{i\\pi}} = \\mpart{minus}{-1}$"
    let rate = "$\\frac{\\partial E}{\\partial t}$"

    /// Every source the goldens set, which the record holds.
    let sources = [ pythagoras; before; after; rate ]

    /// A formula with two parts coloured, a third plain, and a label beside it; under it, a
    /// fraction with a label beside its ink.
    let parts: Figure =
        canvas
        |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.4<m> ] [ pythagoras ]
        |> Chart.withName "pythagoras"
        |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "a theorem" ]
        |> Chart.nextTo "pythagoras" Side.Below 10.0<px>
        |> Chart.addFormulaIn U.metre U.metre [ -0.5<m> ] [ -0.5<m> ] [ rate ]
        |> Chart.withName "rate"
        |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "a rate" ]
        |> Chart.nextTo "rate" Side.Right 8.0<px>

    let private equation (source: string) =
        Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-0.625<m>, 0.625<m>)
        |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ source ]
        |> Chart.withName "eq"

    /// Euler's identity staged hidden and written.
    let write: Story<unit> =
        scene {
            let! h = stage (equation before)
            do! Storyboard.write (h.Layer "eq") |> over 2.0<s>
        }

    /// `e^{iπ} + 1 = 0` matched into `e^{iπ} = −1`.
    let matching: Story<unit> =
        scene {
            let! h = draw (equation before)
            do! morphTo (equation after) (h.Layer "eq") |> over 2.0<s>
        }

/// Formula outlines recorded from TeX, and a typesetter that replays them.
module Recorded =

    let private file = lazy (Path.Combine(goldenDir.Force(), "tex", "formulas.txt"))

    /// The size outlines are recorded at; a replay at another size scales them.
    let private size = 10.0<pt>

    let private font: FontSpec =
        { Family = "serif"
          Size = size
          Weight = 400
          Italic = false }

    let private num (v: float) = v.ToString("R", CultureInfo.InvariantCulture)
    let private parse (s: string) = Double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)

    /// One formula as lines: its source, its box, then each piece's parts and colour and its
    /// segments, one a line.
    let private write (source: string) (f: Formula) : string list =
        let point (p: Vec2<px>) = num (float p.X) + " " + num (float p.Y)

        [ yield "formula " + source
          yield sprintf "box %s %s %s" (num (float f.Width)) (num (float f.Ascent)) (num (float f.Descent))

          for p in f.Pieces do
              let parts = if p.Parts.Length = 0 then "-" else String.Join(",", p.Parts)
              let colour = match p.Color with Some c -> sprintf "%s %s %s %s" (num c.R) (num c.G) (num c.B) (num c.A) | None -> "-"
              yield sprintf "piece %s %s" parts colour

              for s in p.Segments do
                  yield
                      match s with
                      | FormulaSeg.MoveTo a -> "M " + point a
                      | FormulaSeg.LineTo a -> "L " + point a
                      | FormulaSeg.CubicTo(a, b, c) -> "C " + point a + " " + point b + " " + point c
                      | FormulaSeg.ClosePath -> "Z"

          yield "end" ]

    let private read (lines: string[]) : Map<string, Formula> =
        let mutable out = Map.empty
        let mutable i = 0

        while i < lines.Length do
            if lines.[i].StartsWith "formula " then
                let source = lines.[i].Substring 8
                let box = lines.[i + 1].Split ' '
                i <- i + 2
                let pieces = ResizeArray<FormulaPiece>()

                while lines.[i] <> "end" do
                    let head = lines.[i].Split ' '
                    let parts = if head.[1] = "-" then [||] else head.[1].Split ','
                    let colour = if head.[2] = "-" then None else Some(Color.rgba (parse head.[2]) (parse head.[3]) (parse head.[4]) (parse head.[5]))
                    i <- i + 1
                    let segs = ResizeArray<FormulaSeg>()

                    while lines.[i] <> "end" && not (lines.[i].StartsWith "piece ") do
                        let w = lines.[i].Split ' '
                        let pt (k: int) : Vec2<px> = { X = parse w.[k] * 1.0<px>; Y = parse w.[k + 1] * 1.0<px> }

                        segs.Add(
                            match w.[0] with
                            | "M" -> FormulaSeg.MoveTo(pt 1)
                            | "L" -> FormulaSeg.LineTo(pt 1)
                            | "C" -> FormulaSeg.CubicTo(pt 1, pt 3, pt 5)
                            | _ -> FormulaSeg.ClosePath
                        )

                        i <- i + 1

                    pieces.Add { Parts = parts; Color = colour; Segments = segs.ToArray() }

                out <-
                    out.Add(
                        source,
                        { Width = parse box.[1] * 1.0<px>
                          Ascent = parse box.[2] * 1.0<px>
                          Descent = parse box.[3] * 1.0<px>
                          Pieces = pieces.ToArray() }
                    )

            i <- i + 1

        out

    /// Each source set by TeX now, at the recorded size.
    let live (source: string) : Result<Formula, string> =
        match (TexTypesetter(TextMeasure.approx) :> ITypesetter).Typeset font source with
        | ValueSome r -> r
        | ValueNone -> Error(Typeset.report ())

    /// The record, written afresh first when an update is asked for and TeX is here.
    let formulas =
        lazy
            (if updateRequested && (Typeset.toolchain ()).IsAvailable then
                 let lines =
                     [ for source in Scenes.sources do
                           match live source with
                           | Ok f -> yield! write source f
                           | Error why -> failwithf "%s would not typeset: %s" source why ]

                 Directory.CreateDirectory(Path.GetDirectoryName file.Value) |> ignore
                 File.WriteAllText(file.Value, String.Join("\n", lines) + "\n", Text.UTF8Encoding false)

             read (File.ReadAllLines file.Value))

    let private scaled (k: float) (f: Formula) : Formula =
        let p (v: Vec2<px>) : Vec2<px> = { X = v.X * k; Y = v.Y * k }

        { Width = f.Width * k
          Ascent = f.Ascent * k
          Descent = f.Descent * k
          Pieces =
            f.Pieces
            |> Array.map (fun pc ->
                { pc with
                    Segments =
                        pc.Segments
                        |> Array.map (function
                            | FormulaSeg.MoveTo a -> FormulaSeg.MoveTo(p a)
                            | FormulaSeg.LineTo a -> FormulaSeg.LineTo(p a)
                            | FormulaSeg.CubicTo(a, b, c) -> FormulaSeg.CubicTo(p a, p b, p c)
                            | FormulaSeg.ClosePath -> FormulaSeg.ClosePath) }) }

    /// A measurer (the approximate one) that typesets from the record, scaled to the size asked;
    /// a source the record lacks is refused, and counted.
    type Replay() =
        let mutable misses = 0

        member _.Misses = misses

        interface ITextMeasurer with
            member _.Measure f t = TextMeasure.approx.Measure f t

        interface ITypesetter with
            member _.Typeset (f: FontSpec) (source: string) =
                match formulas.Force().TryFind source with
                | Some formula -> ValueSome(Ok(scaled (float (f.Size / size)) formula))
                | None ->
                    misses <- misses + 1
                    ValueSome(Error "not in the record")

module Snapshots =

    let private svgAndTex (name: string) (extent: Extent<px>) (node: Node) =
        check ("tex/" + name + ".svg") (SvgBackend.render extent node)
        check ("tex/" + name + ".tex") (TikzBackend.render extent node)

    let private sheet (r: Recorded.Replay) (story: Story<unit>) =
        GoldenScenes.Films.sheet r story

    [<Fact>]
    let ``a formula with coloured parts`` () =
        let r = Recorded.Replay()
        svgAndTex "figure-tex-parts" Scenes.surface (Chart.toSceneWith r Scenes.surface Scenes.parts)
        Assert.Equal(0, r.Misses)

    [<Fact>]
    let ``a formula written`` () =
        let r = Recorded.Replay()
        svgAndTex "film-write" GoldenScenes.Films.surface (sheet r Scenes.write)
        Assert.Equal(0, r.Misses)

    [<Fact>]
    let ``a formula matched into another`` () =
        let r = Recorded.Replay()
        svgAndTex "film-tex-matching" GoldenScenes.Films.surface (sheet r Scenes.matching)
        Assert.Equal(0, r.Misses)

    /// The record is what TeX makes now, to 1e-6 px, wherever TeX is installed.
    [<Fact>]
    let ``the record is what TeX makes`` () =
        if (Typeset.toolchain ()).IsAvailable then
            let held = Recorded.formulas.Force()

            for source in Scenes.sources do
                match Recorded.live source, held.TryFind source with
                | Ok f, Some r ->
                    Assert.Equal(float r.Width, float f.Width, 6)
                    Assert.Equal(r.Pieces.Length, f.Pieces.Length)

                    for a, b in Array.zip r.Pieces f.Pieces do
                        Assert.Equal<string[]>(a.Parts, b.Parts)
                        Assert.Equal(a.Color, b.Color)
                        Assert.Equal(a.Segments.Length, b.Segments.Length)

                        for x, y in Array.zip a.Segments b.Segments do
                            match x, y with
                            | FormulaSeg.MoveTo p, FormulaSeg.MoveTo q
                            | FormulaSeg.LineTo p, FormulaSeg.LineTo q
                            | FormulaSeg.CubicTo(_, _, p), FormulaSeg.CubicTo(_, _, q) ->
                                Assert.InRange(float (p.X - q.X), -1e-6, 1e-6)
                                Assert.InRange(float (p.Y - q.Y), -1e-6, 1e-6)
                            | FormulaSeg.ClosePath, FormulaSeg.ClosePath -> ()
                            | _ -> failwithf "%s: the record's segments are not TeX's" source
                | Error why, _ -> failwithf "%s would not typeset: %s" source why
                | _, None -> failwithf "%s is not in the record; run with MAREY_UPDATE_GOLDEN=1" source
        else
            Console.WriteLine("SKIPPED: " + Typeset.report ())
