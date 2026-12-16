module Marey.Tests.InteractTests

// `Marey.Interact`: typed controls, the applicative block, and the pure step (D100,
// D101). Gates 1, 2, 3 and 12 of `m4.5-plan.md` §4.

open System
open System.IO
open System.Text
open Xunit
open Marey
open Marey.UnitsOfMeasure

let private fieldUnit = U.div U.volt U.metre

let private wave (f: float<1 / s>) (damped: bool) =
    let t = Array.init 50 (fun i -> float i * 0.02<s>)
    let decay = if damped then 1.0<1 / s> else 0.0<1 / s>
    let y = t |> Array.map (fun t -> exp (-decay * t) * sin (2.0 * Math.PI * f * t) * 1.0<m>)
    Chart.lineIn U.second U.metre t y

let private live () =
    interact {
        let! f = Control.slider U.hertz "f" 0.5<1 / s> 5.0<1 / s> 1.0<1 / s>
        and! damped = Control.checkbox "damped" false
        return wave f damped
    }

let private svgOf (fig: Figure) =
    fig |> Chart.render SvgBackend.render (Chart.size 320.0 200.0)

// ======================================================================================
// Gate 1 — one quantity formatter
// ======================================================================================

module ``one quantity formatter`` =

    /// A slider's label and the quiver key are written by the same function: the same quantity
    /// under the same prefix gives the same string (`2 kV·m⁻¹`, the key `FieldTests` pins).
    [<Fact>]
    let ``a slider's label is the quiver key's string`` () =
        let c = Control.sliderBy fieldUnit "E" 0.0<V / m> 5000.0<V / m> 100.0<V / m> 2000.0<V / m>
        Assert.Equal("2 kV·m⁻¹", c.Specs.[0].Show 2000.0)

    /// The prefix is the range's, chosen once, so the label does not change prefix mid-drag.
    [<Fact>]
    let ``a slider's prefix does not move with its value`` () =
        let c = Control.sliderBy fieldUnit "E" 0.0<V / m> 5000.0<V / m> 100.0<V / m> 2000.0<V / m>
        Assert.Equal("0.9 kV·m⁻¹", c.Specs.[0].Show 900.0)
        Assert.Equal("0 kV·m⁻¹", c.Specs.[0].Show 0.0)

    /// The step sets the places: a step of 0.1 shows one, a step of 5 shows none.
    [<Fact>]
    let ``a slider shows the places its step needs`` () =
        let fine = Control.sliderBy U.kelvin "T" 0.0<K> 10.0<K> 0.1<K> 2.5<K>
        let coarse = Control.sliderBy U.kelvin "T" 200.0<K> 400.0<K> 5.0<K> 300.0<K>
        Assert.Equal("2.5 K", fine.Specs.[0].Show 2.5)
        Assert.Equal("300 K", coarse.Specs.[0].Show 300.0)

// ======================================================================================
// Gate 2 — a control is typed, and the block is applicative
// ======================================================================================

module ``a control is typed`` =

    let private preamble () =
        let binDir = Path.GetDirectoryName(Uri(typeof<Marey.Figure>.Assembly.Location).LocalPath)
        let sb = StringBuilder()

        for name in [ "Marey.Core"; "Marey.Units"; "Marey.Anim"; "Marey.Plot"; "Marey.Interact" ] do
            sb.AppendLine(sprintf "#r @\"%s\"" (Path.Combine(binDir, name + ".dll"))) |> ignore

        sb.AppendLine("open Marey").AppendLine("open Marey.UnitsOfMeasure").ToString()

    let private compile (name: string) (body: string) =
        let tool = Tools.dotnet.Force()

        if not tool.IsAvailable then
            None
        else
            let path = Path.Combine(Path.GetTempPath(), sprintf "marey-interact-%s.fsx" name)
            File.WriteAllText(path, preamble () + "\n" + body + "\n", UTF8Encoding false)

            match Toolchain.run tool (sprintf "fsi --nologo \"%s\"" path) (Path.GetTempPath()) 600_000 with
            | ToolUnavailable _ -> None
            | ToolTimedOut why -> failwith why
            | ToolRan run -> Some(run.ExitCode, path, run.Out + "\n" + run.Error)

    let private view =
        "let view (t: float<K>) (on: bool) = Chart.lineIn U.kelvin U.metre [| t |] [| (if on then 1.0<m> else 0.0<m>) |]"

    /// The positive control. Without it a bad `#r` would make both negatives green.
    [<Fact>]
    let ``the reference block compiles`` () =
        let body =
            String.concat
                "\n"
                [ view
                  "let live ="
                  "    interact {"
                  "        let! t = Control.slider U.kelvin \"T\" 200.0<K> 400.0<K> 300.0<K>"
                  "        and! on = Control.checkbox \"on\" true"
                  "        return view t on"
                  "    }"
                  "printfn \"controls %d\" live.Controls.Length" ]

        match compile "ok" body with
        | None -> Console.WriteLine("SKIPPED: dotnet not found on PATH")
        | Some(code, path, output) -> Assert.True((code = 0), sprintf "the control did not compile: %s\n%s" path output)

    /// **Gate 2.** A slider over kelvin hands its view kelvin, and a view over seconds is a
    /// compile error, not a figure with the wrong axis.
    [<Fact>]
    let ``a kelvin slider cannot feed a view over seconds`` () =
        let body =
            String.concat
                "\n"
                [ "let view (t: float<s>) = Chart.lineIn U.second U.metre [| t |] [| 1.0<m> |]"
                  "let live ="
                  "    interact {"
                  "        let! t = Control.slider U.kelvin \"T\" 200.0<K> 400.0<K> 300.0<K>"
                  "        return view t"
                  "    }" ]

        match compile "kelvin-seconds" body with
        | None -> Console.WriteLine("SKIPPED: dotnet not found on PATH")
        | Some(code, path, output) ->
            Assert.True(code <> 0, sprintf "a kelvin slider fed a view over seconds: %s" path)
            Assert.Contains("error FS0001", output)

    /// The block is applicative: a second `let!` that could depend on the first has no `Bind`
    /// to compile against, so a widget's controls never depend on its state.
    [<Fact>]
    let ``a control cannot be chosen by another control's value`` () =
        let body =
            String.concat
                "\n"
                [ view
                  "let live ="
                  "    interact {"
                  "        let! on = Control.checkbox \"on\" true"
                  "        let! t = if on then Control.slider U.kelvin \"T\" 200.0<K> 400.0<K> 300.0<K> else Control.constant 0.0<K>"
                  "        return view t on"
                  "    }" ]

        match compile "dependent" body with
        | None -> Console.WriteLine("SKIPPED: dotnet not found on PATH")
        | Some(code, path, output) ->
            Assert.True(code <> 0, sprintf "a dependent let! compiled: %s" path)
            Assert.Contains("Bind", output)

// ======================================================================================
// Gate 3 — the step is pure
// ======================================================================================

module ``the step`` =

    let private script =
        [ Set(0, 2.0); Set(1, 1.0); Set(0, 3.7); Set(0, 3.7); Set(1, 0.0); Set(0, 0.5) ]

    let private replay (l: Live) =
        script |> List.scan (Live.step l) (Live.init l) |> List.map (fun s -> s, svgOf (Live.view l s))

    /// **Gate 3.** The same messages from the same state give the same states and byte-identical
    /// figures, twice in a row and on two threads at once.
    [<Fact>]
    let ``the same messages give the same figures`` () =
        let first = replay (live ())
        let second = replay (live ())
        let parallel' = [| live (); live () |] |> Array.Parallel.map replay

        Assert.Equal(first.Length, script.Length + 1)

        for run in [ second; parallel'.[0]; parallel'.[1] ] do
            List.iter2
                (fun (s1: LiveState, svg1: string) (s2: LiveState, svg2: string) ->
                    Assert.Equal<LiveState>(s1, s2)
                    Assert.Equal(svg1, svg2))
                first
                run

    /// Each state's figure is the view of its values: the step changes nothing else.
    [<Fact>]
    let ``a state's figure is the view of its values`` () =
        let l = live ()
        let s = script |> List.fold (Live.step l) (Live.init l)
        Assert.Equal<float[]>([| 0.5; 0.0 |], s.Values)
        Assert.Equal(svgOf (wave 0.5<1 / s> false), svgOf (Live.view l s))

    /// The step is total: an index that names no control and a NaN leave the state alone, a
    /// slider is clamped into its range, and a value equal to the current one is the same state.
    [<Fact>]
    let ``the step is total`` () =
        let l = live ()
        let s0 = Live.init l
        Assert.Same(s0, Live.step l s0 (Set(7, 1.0)))
        Assert.Same(s0, Live.step l s0 (Set(-1, 1.0)))
        Assert.Same(s0, Live.step l s0 (Set(0, nan)))
        Assert.Same(s0, Live.step l s0 (Set(0, 1.0)))
        Assert.Equal(5.0, (Live.step l s0 (Set(0, 99.0))).Values.[0])
        Assert.Equal(1.0, (Live.step l s0 (Set(1, 0.3))).Values.[1])

    /// The step never mutates the state it was given.
    [<Fact>]
    let ``the step copies`` () =
        let l = live ()
        let s0 = Live.init l
        let _ = Live.step l s0 (Set(0, 4.0))
        Assert.Equal<float[]>([| 1.0; 0.0 |], s0.Values)

    /// A select reads its option by index, rounded into range.
    [<Fact>]
    let ``a select reads its option`` () =
        let l =
            interact {
                let! f = Control.select "f" [ "slow", 0.5<1 / s>; "fast", 4.0<1 / s> ] 0
                return wave f false
            }

        let s = Live.step l (Live.init l) (Set(0, 1.4))
        Assert.Equal<float[]>([| 1.0 |], s.Values)
        Assert.Equal<string[]>([| "fast" |], Live.shown l s)
        Assert.Equal(svgOf (wave 4.0<1 / s> false), svgOf (Live.view l s))

    /// Controls keep the block's order, so a message's index names the control the reader moved.
    [<Fact>]
    let ``controls keep the block's order`` () =
        let l = live ()
        Assert.Equal<string[]>([| "f"; "damped" |], l.Controls |> Array.map (fun c -> c.Label))
        Assert.Equal<string[]>([| "1 Hz"; "off" |], Live.shown l (Live.init l))

    /// A slider refuses a range, step or start it cannot honour, by name.
    [<Fact>]
    let ``a slider refuses what it cannot draw`` () =
        Assert.Throws<ArgumentException>(fun () -> Control.slider U.kelvin "T" 400.0<K> 200.0<K> 300.0<K> |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> Control.slider U.kelvin "T" 200.0<K> 400.0<K> 500.0<K> |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> Control.sliderBy U.kelvin "T" 200.0<K> 400.0<K> 0.0<K> 300.0<K> |> ignore) |> ignore

module ``the wire`` =

    [<Fact>]
    let ``set reads an index and a value`` () =
        Assert.Equal(Some(Set(1, 2.5)), LiveMsg.parse "set" "[1,2.5]")
        Assert.Equal(Some(Set(0, -3.0)), LiveMsg.parse "set" " [ 0 , -3 ] ")

    [<Fact>]
    let ``zoom, pan and reset read their numbers`` () =
        Assert.Equal(Some(Zoom { X0 = 1.0<px>; Y0 = 2.0<px>; X1 = 3.5<px>; Y1 = 4.0<px> }), LiveMsg.parse "zoom" "[1,2,3.5,4]")
        Assert.Equal(Some(Pan({ X = 10.0<px>; Y = 20.0<px> }, { X = -3.0<px>; Y = 0.5<px> })), LiveMsg.parse "pan" "[10,20,-3,0.5]")
        Assert.Equal(Some Reset, LiveMsg.parse "reset" "[]")
        Assert.Equal(Some Reset, LiveMsg.parse "reset" null)

    [<Fact>]
    let ``hover and leave read and write back`` () =
        Assert.Equal(Some(Hover { X = 12.5<px>; Y = 40.0<px> }), LiveMsg.parse "hover" "[12.5,40]")
        Assert.Equal(Some(Some 0.25<s>, Leave), LiveMsg.parseStamped "leave" "[250]")
        Assert.Equal(("hover", [| 12.5; 40.0 |]), LiveMsg.toWire (Hover { X = 12.5<px>; Y = 40.0<px> }))
        Assert.Equal(("leave", [||]), LiveMsg.toWire Leave)

    [<Fact>]
    let ``anything else is ignored rather than fatal`` () =
        for t, p in [ "set", "2.5"; "set", "[1]"; "set", "[a,1]"; "set", null; "zoom", "[1,2]"; "pan", "[1,2,3]"; "zoom", "[1,2,x,4]"; "set", "{\"i\":1}" ] do
            Assert.Equal(None, LiveMsg.parse t p)

// ======================================================================================
// Gate 7 — zoom selects what was dragged
// ======================================================================================

module ``zoom and pan`` =

    let private still (fig: Figure) : Live = interact { return fig }

    let private first (l: Live) (s: LiveState) = (Live.panels l s).[0]

    /// The px a data point is drawn at, through the panel's own forward scales: the y flip once,
    /// here, and the step's inverse has to undo it.
    let private pxOf (v: PanelView) (x: float, y: float) : Vec2<px> =
        { X = v.Plot.X0 + float (v.X.Project x) * (v.Plot.X1 - v.Plot.X0)
          Y = v.Plot.Y1 - float (v.Y.Project y) * (v.Plot.Y1 - v.Plot.Y0) }

    /// Drag from the top-left of a data box to its bottom-right.
    let private drag (l: Live) (s: LiveState) ((xa, xb), (ya, yb)) =
        let v = first l s
        let a = pxOf v (xa, yb)
        let b = pxOf v (xb, ya)
        Live.step l s (Zoom { X0 = a.X; Y0 = a.Y; X1 = b.X; Y1 = b.Y })

    let private near (expected: float * float) (actual: float * float) =
        let (lo, hi), (lo', hi') = expected, actual
        let tol = 1e-9 * abs (hi - lo)
        Assert.True(abs (lo - lo') <= tol && abs (hi - hi') <= tol, sprintf "expected %A, got %A" expected actual)

    /// A box at stated fractions of a domain, in the scale's own spacing: linear on a linear
    /// axis, by factors on a log one.
    let private within (s: IScaleErased) (f0: float) (f1: float) =
        s.Invert(f0 * 1.0<nd>), s.Invert(f1 * 1.0<nd>)

    /// **Gate 7.** After a drag, the panel's domains are the dragged rectangle read back through
    /// its scales. The y box sits low in the plot, so a lost flip zooms onto the wrong band.
    let private gate (l: Live) =
        let s0 = Live.init l
        let v = first l s0
        let target = within v.X 0.2 0.45, within v.Y 0.1 0.3
        let s1 = drag l s0 target
        let v1 = first l s1
        near (fst target) v1.X.Domain
        near (snd target) v1.Y.Domain

    [<Fact>]
    let ``a drag zooms a linear panel onto what it covered`` () = gate (still (wave 1.0<1 / s> false))

    [<Fact>]
    let ``a drag zooms a log axis onto what it covered`` () =
        let t = Array.init 60 (fun i -> 10.0 ** (float i / 15.0 - 3.0) * 1.0<s>)
        let x = t |> Array.map (fun t -> sqrt (float t) * 1.0<m>)
        let l = still (Chart.lineIn U.second U.metre t x |> Chart.withXLog)
        Assert.Equal(ScaleKind.Log 10.0, (first l (Live.init l)).X.Kind)
        gate l

    [<Fact>]
    let ``a drag zooms a phase space onto what it covered`` () =
        let flow: Flow<rad, rad / s, s> = fun th om -> struct (om, -9.81<1 / s^2> * sin (float th) * 1.0<rad>)
        let grid = Field.sampleFlow (Grid.linear -6.5<rad> 6.5<rad> 41) (Grid.linear -9.0<rad / s> 9.0<rad / s> 31) flow
        gate (still (Field.directions U.radian (U.div U.radian U.second) grid))

    /// A drag that starts outside every plot area, and a click, leave the state alone.
    [<Fact>]
    let ``a click or a drag off the plot changes nothing`` () =
        let l = still (wave 1.0<1 / s> false)
        let s0 = Live.init l
        let v = first l s0
        Assert.Same(s0, Live.step l s0 (Zoom { X0 = 1.0<px>; Y0 = 1.0<px>; X1 = v.Plot.X1; Y1 = v.Plot.Y1 }))
        let c = { X = (v.Plot.X0 + v.Plot.X1) / 2.0; Y = (v.Plot.Y0 + v.Plot.Y1) / 2.0 }
        Assert.Same(s0, Live.step l s0 (Zoom { X0 = c.X; Y0 = c.Y; X1 = c.X + 2.0<px>; Y1 = c.Y + 3.0<px> }))

    /// A drag along the axis that wanders less than `MinDrag` across it zooms that axis alone.
    [<Fact>]
    let ``a flat drag zooms one axis`` () =
        let l = still (wave 1.0<1 / s> false)
        let s0 = Live.init l
        let v = first l s0
        let y = (v.Plot.Y0 + v.Plot.Y1) / 2.0
        let s1 = Live.step l s0 (Zoom { X0 = v.Plot.X0 + 40.0<px>; Y0 = y; X1 = v.Plot.X0 + 120.0<px>; Y1 = y + 3.0<px> })
        Assert.Equal<ZoomAxis[]>([| ZoomAxis.X |], s1.Zoom |> Array.map (fun z -> z.Axis))
        Assert.Equal(v.Y.Domain, (first l s1).Y.Domain)

    /// D73 under a zoom: the prefix is the zoomed domain's. Two drags take a metre axis down to
    /// millimetres, and the title follows rather than labelling `0.001 m`.
    [<Fact>]
    let ``a zoom takes the prefix of what it shows`` () =
        let l = still (wave 1.0<1 / s> false)
        let s0 = Live.init l
        Assert.DoesNotContain("[mm]", Html.widgetFigure l s0)
        let v0 = first l s0
        let s1 = drag l s0 (within v0.X 0.1 0.9, (0.0, 0.1))
        let v1 = first l s1
        let s2 = drag l s1 (within v1.X 0.1 0.9, (0.002, 0.006))
        near (0.002, 0.006) (first l s2).Y.Domain
        Assert.Contains("[mm]", Html.widgetFigure l s2)

    /// The case the overflow rule cannot see. Kilometres zoomed to a few hundred metres label
    /// `0.2 0.4 0.6` under the old prefix, which is no wider than `200 400 600` and so fits the
    /// old gutters. A still figure of that domain says metres, and so does the zoom, because a
    /// zoom re-arranges rather than waiting for a label to overflow.
    [<Fact>]
    let ``a zoom that fits still takes its own prefix`` () =
        let t = Array.init 20 (fun i -> float i * 0.05<s>)
        let l = still (Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> t * 2000.0<m/s>)))
        let s0 = Live.init l
        Assert.Contains("[km]", Html.widgetFigure l s0)
        let v0 = first l s0
        let s1 = drag l s0 (within v0.X 0.1 0.9, (150.0, 850.0))
        Assert.True(Chart.fitsIn TextMeasure.approx s0.Shot (Live.view l s1), "the zoomed figure fits the old arrangement")
        Assert.Contains("[m]", Html.widgetFigure l s1)
        Assert.DoesNotContain("[km]", Html.widgetFigure l s1)

    /// A pan on a log axis slides by a factor: the ratio of the ends is kept, and panning back
    /// returns the domain it started from.
    [<Fact>]
    let ``a pan slides a log axis by a factor, and back`` () =
        let t = Array.init 60 (fun i -> 10.0 ** (float i / 15.0 - 3.0) * 1.0<s>)
        let l = still (Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> float t * 1.0<m>)) |> Chart.withXLog)
        let s0 = Live.init l
        let v0 = first l s0
        let c = { X = (v0.Plot.X0 + v0.Plot.X1) / 2.0; Y = (v0.Plot.Y0 + v0.Plot.Y1) / 2.0 }
        let s1 = Live.step l s0 (Pan(c, { X = 50.0<px>; Y = 0.0<px> }))
        let lo0, hi0 = v0.X.Domain
        let lo1, hi1 = (first l s1).X.Domain
        Assert.True(lo1 < lo0, "dragging right shows what was left of the panel")
        Assert.True(abs (hi1 / lo1 - hi0 / lo0) <= 1e-9 * (hi0 / lo0), sprintf "ratio %g, was %g" (hi1 / lo1) (hi0 / lo0))
        let s2 = Live.step l s1 (Pan(c, { X = -50.0<px>; Y = 0.0<px> }))
        near v0.X.Domain (first l s2).X.Domain

    /// A canvas is a diagram: neither a drag nor a pan moves it (D290, as amended), so the
    /// state comes back unchanged, the very value.
    [<Fact>]
    let ``a canvas neither zooms nor pans`` () =
        let l =
            still (
                Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)
                |> Chart.addCircle U.metre U.metre (0.0<m>, 0.0<m>) 1.0<m>
            )

        let s0 = Live.init l
        let v0 = first l s0
        Assert.True v0.Canvas
        let c = { X = (v0.Plot.X0 + v0.Plot.X1) / 2.0; Y = (v0.Plot.Y0 + v0.Plot.Y1) / 2.0 }
        Assert.Same(s0, Live.step l s0 (Pan(c, { X = 50.0<px>; Y = 10.0<px> })))
        Assert.Same(s0, drag l s0 ((-1.0, 1.0), (-0.5, 0.5)))

    /// A double click puts back the state before the zoom, arrangement and all.
    [<Fact>]
    let ``a reset returns to the view's own domains`` () =
        let l = live ()
        let s0 = Live.init l
        let v = first l s0
        let zoomed = drag l s0 (within v.X 0.2 0.6, within v.Y 0.2 0.6)
        Assert.NotEqual<LiveState>(s0, zoomed)
        Assert.Equal<LiveState>(s0, Live.step l zoomed Reset)
        Assert.Same(s0, Live.step l s0 Reset)

    /// A zoom outlives the controls: a slider moved while zoomed draws the new view in the old box.
    [<Fact>]
    let ``a zoom survives a control`` () =
        let l = live ()
        let s0 = Live.init l
        let v = first l s0
        let box = within v.X 0.2 0.6, within v.Y 0.2 0.6
        let s1 = Live.step l (drag l s0 box) (Set(0, 3.0))
        near (fst box) (first l s1).X.Domain
        near (snd box) (first l s1).Y.Domain

    /// Panels whose axis the view drew identically zoom together, a facet stays a facet, and a
    /// panel over a different domain is left alone.
    [<Fact>]
    let ``panels that agree on an axis zoom together`` () =
        let longer =
            let t = Array.init 50 (fun i -> float i * 0.04<s>)
            Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> float t * 1.0<m>))

        let fig = wave 1.0<1 / s> false |> Chart.beside (wave 2.0<1 / s> false) |> Chart.beside longer
        let l = still fig
        let s0 = Live.init l
        let views = Live.panels l s0
        Assert.Equal(3, views.Length)
        Assert.Equal(views.[0].X.Domain, views.[1].X.Domain)
        let v = views.[0]
        let y = (v.Plot.Y0 + v.Plot.Y1) / 2.0
        let x0, x1 = v.Plot.X0 + 30.0<px>, v.Plot.X0 + 90.0<px>
        let s1 = Live.step l s0 (Zoom { X0 = x0; Y0 = y; X1 = x1; Y1 = y })
        let after = Live.panels l s1
        Assert.NotEqual(views.[0].X.Domain, after.[0].X.Domain)
        Assert.Equal(after.[0].X.Domain, after.[1].X.Domain)
        Assert.Equal(views.[2].X.Domain, after.[2].X.Domain)
        Assert.Equal(views.[1].Y.Domain, after.[1].Y.Domain)

    /// Zooms and pans replay like any other message: same states, same figures, on two threads.
    [<Fact>]
    let ``zooms and pans replay`` () =
        let run (l: Live) =
            let s0 = Live.init l
            let v = first l s0
            let c = { X = (v.Plot.X0 + v.Plot.X1) / 2.0; Y = (v.Plot.Y0 + v.Plot.Y1) / 2.0 }

            [ Zoom { X0 = c.X - 60.0<px>; Y0 = c.Y - 40.0<px>; X1 = c.X + 30.0<px>; Y1 = c.Y + 50.0<px> }
              Set(0, 3.0)
              Pan(c, { X = 12.0<px>; Y = -7.0<px> })
              Set(1, 1.0)
              Reset ]
            |> List.scan (Live.step l) s0
            |> List.map (fun s -> s, Html.widgetFigure l s)

        let runs = [| live (); live (); live () |] |> Array.Parallel.map run

        for other in runs.[1..] do
            List.iter2 (fun (a: LiveState, x: string) (b: LiveState, y: string) -> Assert.Equal<LiveState>(a, b); Assert.Equal(x, y)) runs.[0] other

// ======================================================================================
// A box zoom on a polar panel shows the sector that bounds the box
// ======================================================================================

module ``polar zoom`` =

    let private still (fig: Figure) : Live = interact { return fig }

    let private first (l: Live) (s: LiveState) = (Live.panels l s).[0]

    let private turn = 2.0 * Math.PI

    /// A curve all the way round and in to near the pole, so every sector has data in it. Its
    /// radius starts at the pole, as a polar panel's does.
    let private rose () =
        let th = Array.init 721 (fun i -> float i / 720.0 * turn)
        Chart.lineIn U.radian U.metre (th |> Array.map (fun t -> t * 1.0<rad>)) (th |> Array.map (fun t -> (0.1 + cos t * cos t) * 1.0<m>))
        |> Chart.withCoord Coord.polar

    /// The px of a point in the plot's unit square, given as its offset from the pole at the
    /// square's centre.
    let private pxAt (v: PanelView) (ox: float, oy: float) : Vec2<px> =
        { X = v.Plot.X0 + (0.5 + ox) * (v.Plot.X1 - v.Plot.X0)
          Y = v.Plot.Y1 - (0.5 + oy) * (v.Plot.Y1 - v.Plot.Y0) }

    /// Drag over the box `ox0..ox1` by `oy0..oy1`, in offsets from the pole, top-left to
    /// bottom-right on the screen.
    let private dragBox (l: Live) (s: LiveState) ((ox0, ox1), (oy0, oy1)) =
        let v = first l s
        let a = pxAt v (ox0, oy1)
        let b = pxAt v (ox1, oy0)
        Live.step l s (Zoom { X0 = a.X; Y0 = a.Y; X1 = b.X; Y1 = b.Y })

    /// The angle of an offset, in [0, 2π): where `Coord.polar` starts and runs round.
    let private angleOf (ox: float, oy: float) =
        let a = atan2 oy ox
        if a < 0.0 then a + turn else a

    /// The distance of an offset from the pole, as a fraction of the full radius.
    let private radiusOf (ox: float, oy: float) = 2.0 * sqrt (ox * ox + oy * oy)

    let private near (expected: float * float) (actual: float * float) =
        let (lo, hi), (lo', hi') = expected, actual
        let tol = 1e-9 * abs (hi - lo)
        Assert.True(abs (lo - lo') <= tol && abs (hi - hi') <= tol, sprintf "expected %A, got %A" expected actual)

    /// Under `Coord.polar` the x domain is the turn and y runs out from the pole: the data at an
    /// angle and at a radius, read from the scales alone so that no inverse of the coord is
    /// trusted here.
    let private xAt (v: PanelView) (angle: float) = v.X.Invert(angle / turn * 1.0<nd>)
    let private yAt (v: PanelView) (radius: float) = v.Y.Invert(radius * 1.0<nd>)

    /// A box off the pole in the first quadrant: its angles run from its lower-right corner
    /// to its upper-left, and its radii from its lower-left corner to its upper-right.
    [<Fact>]
    let ``a box off the pole zooms to the sector it spans`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let v0 = first l s0
        let s1 = dragBox l s0 ((0.1, 0.3), (0.05, 0.25))
        let v1 = first l s1
        near (xAt v0 (angleOf (0.3, 0.05)), xAt v0 (angleOf (0.1, 0.25))) v1.X.Domain
        near (yAt v0 (radiusOf (0.1, 0.05)), yAt v0 (radiusOf (0.3, 0.25))) v1.Y.Domain

    /// A box over the pole holds every angle, and its radii run from the pole out to its
    /// farthest corner.
    [<Fact>]
    let ``a box over the pole zooms to the whole turn out to its farthest corner`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let v0 = first l s0
        let s1 = dragBox l s0 ((-0.1, 0.2), (-0.15, 0.1))
        let v1 = first l s1
        near v0.X.Domain v1.X.Domain
        near (yAt v0 0.0, yAt v0 (radiusOf (0.2, -0.15))) v1.Y.Domain

    /// A box across θ = 0 is one sector, from below the axis round through it, and not the
    /// whole turn between its corners' readings. Its nearest point to the pole is the middle
    /// of its left edge, not a corner.
    [<Fact>]
    let ``a box across the start of the turn zooms to the sector through it`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let v0 = first l s0
        let s1 = dragBox l s0 ((0.15, 0.35), (-0.1, 0.1))
        let v1 = first l s1
        near (xAt v0 (angleOf (0.15, -0.1)), xAt v0 (turn + angleOf (0.15, 0.1))) v1.X.Domain
        near (yAt v0 (radiusOf (0.15, 0.0)), yAt v0 (radiusOf (0.35, 0.1))) v1.Y.Domain

    /// Whether a point is inside a closed polyline path, by the crossings of a ray from it.
    let private inside (path: PathSeg[]) (p: Vec2<nd>) =
        let pts =
            path
            |> Array.choose (function
                | MoveTo q
                | LineTo q -> Some q
                | _ -> None)

        let mutable crossings = 0

        for i in 0 .. pts.Length - 1 do
            let a = pts.[i]
            let b = pts.[(i + 1) % pts.Length]

            if (a.Y > p.Y) <> (b.Y > p.Y) then
                let x = a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)
                if x > p.X then crossings <- crossings + 1

        crossings % 2 = 1

    /// Where a panel draws a data point, in its unit square.
    let private drawnAt (v: PanelView) (x: float, y: float) =
        v.Coord.ToPanel { X = v.X.Project x; Y = v.Y.Project y }

    /// The rose's data points.
    let private points =
        Array.init 721 (fun i ->
            let t = float i / 720.0 * turn
            t, 0.1 + cos t * cos t)

    /// The points of `inBox` (in `v0`'s unit square) are drawn inside `v1`'s clip and on its
    /// plot, and they move by one scale and one shift, so angles are still true angles. The
    /// data points it covered.
    let private drawnAlike (v0: PanelView) (v1: PanelView) (inBox: Vec2<nd> -> bool) =
        let clip = v1.Coord.Clip

        let moved =
            points
            |> Array.choose (fun d ->
                let p0 = drawnAt v0 d

                if inBox p0 then
                    let p1 = drawnAt v1 d
                    Assert.True(inside clip p1, sprintf "%A was in the box and is drawn outside the zoom, at %A" d p1)
                    Assert.True(p1.X >= 0.0<nd> && p1.X <= 1.0<nd> && p1.Y >= 0.0<nd> && p1.Y <= 1.0<nd>, sprintf "%A is drawn off the plot, at %A" d p1)
                    Some(d, p0, p1)
                else
                    None)

        Assert.True(moved.Length >= 3, sprintf "only %d points in the box" moved.Length)

        // One scale and one shift: every step between two points is the old step times k. Read
        // off the point farthest from the first, since a closed curve's last point is its first.
        let (_, a0, a1) = moved.[0]
        let (_, b0, b1) = moved |> Array.maxBy (fun (_, p0, _) -> float (Vec2.norm (p0 - a0)))
        let k = float (Vec2.norm (b1 - a1)) / float (Vec2.norm (b0 - a0))
        Assert.True(k > 1.0, sprintf "the zoom magnifies, by %g" k)

        for _, p0, p1 in moved do
            let d0, d1 = p0 - a0, p1 - a1
            Assert.True(abs (float d1.X - k * float d0.X) < 1e-9 && abs (float d1.Y - k * float d0.Y) < 1e-9, sprintf "%A moved to %A, not by k = %g" p0 p1 k)

        moved |> Array.map (fun (d, _, _) -> d)

    /// **What was selected is what is drawn.** Every data point inside the dragged box is drawn
    /// inside the zoomed panel, at its old place scaled and shifted; every one outside the sector
    /// bounding the box is clipped away.
    let private showsTheBox ((ox0, ox1), (oy0, oy1)) =
        let l = still (rose ())
        let s0 = Live.init l
        let v0 = first l s0
        let s1 = dragBox l s0 ((ox0, ox1), (oy0, oy1))
        let v1 = first l s1

        let offset (p: Vec2<nd>) = float p.X - 0.5, float p.Y - 0.5

        let shown =
            drawnAlike v0 v1 (fun p ->
                let ox, oy = offset p
                ox > ox0 && ox < ox1 && oy > oy0 && oy < oy1)

        // The sector bounding the box, a hair wider than the box's own extremes.
        let corners = [ ox0, oy0; ox1, oy0; ox1, oy1; ox0, oy1 ]
        let holdsPole = ox0 <= 0.0 && ox1 >= 0.0 && oy0 <= 0.0 && oy1 >= 0.0
        let rLo = radiusOf (max ox0 (min ox1 0.0), max oy0 (min oy1 0.0))
        let rHi = corners |> List.map radiusOf |> List.max
        let mid = atan2 ((oy0 + oy1) / 2.0) ((ox0 + ox1) / 2.0)
        let wrap a = a - turn * Math.Round(a / turn)
        let half = if holdsPole then Math.PI else corners |> List.map (fun c -> abs (wrap (atan2 (snd c) (fst c) - mid))) |> List.max

        for d in points do
            let ox, oy = offset (drawnAt v0 d)
            let r = radiusOf (ox, oy)

            if abs (wrap (atan2 oy ox - mid)) > half + 1e-3 || r < rLo - 1e-3 || r > rHi + 1e-3 then
                let p1 = drawnAt v1 d
                Assert.False(inside v1.Coord.Clip p1, sprintf "%A was outside the sector and is drawn, at %A" d p1)

        shown

    [<Fact>]
    let ``the zoom draws what was in the box and nothing outside its sector`` () = showsTheBox ((0.1, 0.3), (0.05, 0.25)) |> ignore

    /// Both ends of the curve are in a box across the start of the turn, and both are drawn.
    [<Fact>]
    let ``a zoom across the start of the turn draws both sides of it`` () =
        let shown = showsTheBox ((0.25, 0.49), (-0.25, 0.25))
        Assert.Contains(shown, fun (t, _) -> t < 1.0)
        Assert.Contains(shown, fun (t, _) -> t > turn - 1.0)

    [<Fact>]
    let ``a zoom over the pole draws what was in the box`` () = showsTheBox ((-0.1, 0.2), (-0.15, 0.1)) |> ignore

    /// A second box inside the first zooms further into the same geometry: what was in it in the
    /// first zoom's view is drawn in the second's, scaled and shifted.
    [<Fact>]
    let ``a zoom inside a zoom stays true`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let s1 = dragBox l s0 ((0.1, 0.3), (0.05, 0.25))
        let v1 = first l s1
        let s2 = dragBox l s1 ((-0.2, 0.1), (-0.15, 0.15))
        let v2 = first l s2
        Assert.True(snd v2.X.Domain - fst v2.X.Domain < snd v1.X.Domain - fst v1.X.Domain)

        drawnAlike v1 v2 (fun p ->
            let ox, oy = float p.X - 0.5, float p.Y - 0.5
            ox > -0.2 && ox < 0.1 && oy > -0.15 && oy < 0.15)
        |> ignore

    /// A double click puts the polar view back: the state before the zoom, and the coord the
    /// view drew with.
    [<Fact>]
    let ``a reset returns a polar panel to its own view`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let s1 = dragBox l s0 ((0.1, 0.3), (0.05, 0.25))
        Assert.NotEqual<LiveState>(s0, s1)
        let s2 = Live.step l s1 Reset
        Assert.Equal<LiveState>(s0, s2)
        Assert.Same(Coord.polar, (first l s2).Coord)

    /// A pan on a zoomed polar panel keeps the zoomed view and turns the data through it.
    [<Fact>]
    let ``a pan keeps a polar zoom's view`` () =
        let l = still (rose ())
        let s0 = Live.init l
        let s1 = dragBox l s0 ((0.1, 0.3), (0.05, 0.25))
        let v1 = first l s1
        let c = { X = (v1.Plot.X0 + v1.Plot.X1) / 2.0; Y = (v1.Plot.Y0 + v1.Plot.Y1) / 2.0 }
        let s2 = Live.step l s1 (Pan(c, { X = 10.0<px>; Y = 0.0<px> }))
        let v2 = first l s2
        Assert.NotEqual(v1.X.Domain, v2.X.Domain)
        Assert.Equal<PathSeg[]>(v1.Coord.Clip, v2.Coord.Clip)

    /// Under `flipped polar` x is the radius and y the angle, and the zoom follows them.
    [<Fact>]
    let ``a box on a flipped polar panel zooms to the sector it spans`` () =
        let th = Array.init 721 (fun i -> float i / 720.0 * turn)

        let fig =
            Chart.lineIn U.metre U.radian (th |> Array.map (fun t -> (1.0 + cos t * cos t) * 1.0<m>)) (th |> Array.map (fun t -> t * 1.0<rad>))
            |> Chart.withCoord (Coord.flipped Coord.polar)
        let l = still fig
        let s0 = Live.init l
        let v0 = first l s0
        let s1 = dragBox l s0 ((0.1, 0.3), (0.05, 0.25))
        let v1 = first l s1
        near (v0.X.Invert(radiusOf (0.1, 0.05) * 1.0<nd>), v0.X.Invert(radiusOf (0.3, 0.25) * 1.0<nd>)) v1.X.Domain
        near (v0.Y.Invert(angleOf (0.3, 0.05) / turn * 1.0<nd>), v0.Y.Invert(angleOf (0.1, 0.25) / turn * 1.0<nd>)) v1.Y.Domain

    /// Zooms and pans on a polar panel replay: the same log gives equal states and figures.
    [<Fact>]
    let ``polar zooms replay`` () =
        let run () =
            let l = still (rose ())
            let s0 = Live.init l
            let s1 = dragBox l s0 ((0.15, 0.35), (-0.1, 0.1))
            let v1 = first l s1
            let c = { X = (v1.Plot.X0 + v1.Plot.X1) / 2.0; Y = (v1.Plot.Y0 + v1.Plot.Y1) / 2.0 }
            let s2 = Live.step l s1 (Pan(c, { X = 12.0<px>; Y = -7.0<px> }))
            [ s0; s1; s2; Live.step l s2 Reset ] |> List.map (fun s -> s, Html.widgetFigure l s)

        let a, b = run (), run ()
        List.iter2 (fun (s: LiveState, x: string) (t: LiveState, y: string) -> Assert.Equal<LiveState>(s, t); Assert.Equal(x, y)) a b

    let private labelsOf (spec: AxisSpec) = spec.Ticks |> Array.map (fun t -> t.Label)

    /// The number in a readout line, `θ = 0.52 rad` read as 0.52.
    let private numberIn (line: string) =
        let m = System.Text.RegularExpressions.Regex.Match(line.Replace('\u2212', '-'), @"=\s*(-?[0-9.]+)")
        Assert.True(m.Success, line)
        Double.Parse(m.Groups.[1].Value, Globalization.CultureInfo.InvariantCulture)

    /// A box across θ = 0 wide enough for ticks every eighth of a turn: its ticks are the turn's
    /// own angles, the seam read as the turn's start, as the coord draws them.
    [<Fact>]
    let ``a zoom across the start of the turn reads its ticks in the turn`` () =
        let l = still (rose ())
        let s1 = dragBox l (Live.init l) ((0.05, 0.4), (-0.3, 0.3))
        let v1 = first l s1
        Assert.True(snd v1.X.Domain > turn, sprintf "the zoom runs past the seam: %A" v1.X.Domain)
        Assert.Equal<string[]>([| "7π/4"; "0"; "π/4" |], labelsOf v1.XAxis)

        // At the seam's tick sits the start of the turn.
        let seam = v1.XAxis.Ticks |> Array.find (fun t -> t.Label = "0")
        Assert.True(abs (seam.Value - turn) < 1e-9, sprintf "%A" seam.Value)

    /// A turn that starts at -π wraps there: a box across its seam reads `3π/4`, `-π`, `-3π/4`.
    [<Fact>]
    let ``a turn from minus pi wraps at its own seam`` () =
        let th = Array.init 721 (fun i -> -Math.PI + float i / 720.0 * turn)

        let fig =
            Chart.lineIn U.radian U.metre (th |> Array.map (fun t -> t * 1.0<rad>)) (th |> Array.map (fun t -> (0.1 + cos t * cos t) * 1.0<m>))
            |> Chart.withXDomain (-Math.PI) Math.PI
            |> Chart.withCoord Coord.polar

        let l = still fig
        let v1 = first l (dragBox l (Live.init l) ((0.05, 0.4), (-0.3, 0.3)))
        Assert.Equal<string[]>([| "3π/4"; "-π"; "-3π/4" |], labelsOf v1.XAxis)

    /// A zoom narrower than a quarter turn keeps the 1-2-5 ladder, and its labels too are read
    /// in the turn: none past 2π.
    [<Fact>]
    let ``a narrow zoom across the start of the turn reads no angle past it`` () =
        let l = still (rose ())
        let v1 = first l (dragBox l (Live.init l) ((0.15, 0.35), (-0.1, 0.1)))
        let values = v1.XAxis.Ticks |> Array.map (fun t -> numberIn ("= " + t.Label))
        Assert.True(values.Length >= 3, sprintf "%A" (labelsOf v1.XAxis))
        Assert.True(values |> Array.forall (fun a -> a >= 0.0 && a < turn), sprintf "%A" (labelsOf v1.XAxis))
        Assert.Contains("0.0", labelsOf v1.XAxis)

    /// The pointer reads what the ticks say: above θ = 0 a small angle, below it the end of the
    /// turn, and never past it.
    [<Fact>]
    let ``a zoom across the start of the turn reads the pointer in the turn`` () =
        let l = still (rose ())
        let s1 = dragBox l (Live.init l) ((0.05, 0.4), (-0.3, 0.3))
        let v1 = first l s1
        let x = (v1.Plot.X0 + v1.Plot.X1) / 2.0
        let y = (v1.Plot.Y0 + v1.Plot.Y1) / 2.0
        let h = v1.Plot.Y1 - v1.Plot.Y0
        let angleAt (p: Vec2<px>) = numberIn (PanelView.read p v1).Value.[0]
        let above = angleAt { X = x; Y = y - 0.2 * h }
        let below = angleAt { X = x; Y = y + 0.2 * h }
        Assert.True(above > 0.0 && above < 1.5, sprintf "above the seam: %g" above)
        Assert.True(below > 4.5 && below < turn, sprintf "below the seam: %g" below)

    /// The lower half of a polar plot reads as the second half of the turn, not as angles
    /// before it.
    [<Fact>]
    let ``polar reads the lower half as the end of the turn`` () =
        let u = Coord.polar.FromPanel { X = 0.5<nd>; Y = 0.25<nd> }
        Assert.True(abs (float u.Value.X - 0.75) < 1e-12, sprintf "%A" u)

// ======================================================================================
// Gate 14 — the readout reads what is under the pointer
// ======================================================================================

module ``the readout`` =

    open System.Globalization

    let private still (fig: Figure) : Live = interact { return fig }

    let private first (l: Live) (s: LiveState) = (Live.panels l s).[0]

    let private pxOf (v: PanelView) (x: float, y: float) : Vec2<px> =
        { X = v.Plot.X0 + float (v.X.Project x) * (v.Plot.X1 - v.Plot.X0)
          Y = v.Plot.Y1 - float (v.Y.Project y) * (v.Plot.Y1 - v.Plot.Y0) }

    let private linesAt (l: Live) (s: LiveState) (p: Vec2<px>) =
        match Live.readout l (Live.step l s (Hover p)) with
        | Some r -> r.Lines
        | None -> failwithf "nothing read at %A" p

    /// A reading's number: fixed point, or a power of ten as a wide log axis writes its ticks,
    /// `1.1×10⁻¹⁸` or `10⁸`.
    let private numberOf (text: string) =
        let digits = "⁰¹²³⁴⁵⁶⁷⁸⁹"

        match text.Split '×' with
        | _ when not (text |> Seq.exists (fun c -> c = '⁻' || digits.IndexOf c >= 0)) ->
            Double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)
        | parts ->
            let mantissa = if parts.Length = 2 then Double.Parse(parts.[0], CultureInfo.InvariantCulture) else 1.0
            let power = parts.[parts.Length - 1]
            Assert.StartsWith("10", power)
            let exponent = power.Substring 2
            let sign = if exponent.StartsWith "⁻" then -1.0 else 1.0

            let e =
                exponent.TrimStart '⁻'
                |> Seq.fold (fun n c -> (Assert.True(digits.IndexOf c >= 0, text); n * 10 + digits.IndexOf c)) 0

            mantissa * 10.0 ** (sign * float e)

    /// A line read back as a value in the axis's own unit: it must say the axis's name, end in
    /// the unit text the axis's ticks are written in, and its number is scaled by the axis's
    /// prefix. A line in any other unit fails here rather than reading wrong by a thousand.
    let private valueOf (spec: AxisSpec) (line: string) =
        let head = spec.Label + " = "
        let tail = if spec.UnitText = "" then "" else " " + spec.UnitText
        Assert.StartsWith(head, line)
        Assert.EndsWith(tail, line)
        let number = line.Substring(head.Length, line.Length - head.Length - tail.Length)
        numberOf number * Prefix.factor spec.Prefix

    /// Each line, read back through its axis's prefix, lies among the values one px either side
    /// of `p`.
    let private readsWithinAPixel (v: PanelView) (p: Vec2<px>) (lines: string[]) =
        Assert.Equal(2, lines.Length)

        let around =
            [ for dx in [ -1.0; 1.0 ] do
                  for dy in [ -1.0; 1.0 ] -> PanelView.toData { X = p.X + dx * 1.0<px>; Y = p.Y + dy * 1.0<px> } v ]
            |> List.choose id

        let inside (pick: float * float -> float) (value: float) =
            let vs = around |> List.map pick
            value >= List.min vs && value <= List.max vs

        let x, y = (PanelView.toData p v).Value
        let rx, ry = valueOf v.XAxis lines.[0], valueOf v.YAxis lines.[1]
        Assert.True(inside fst rx, sprintf "x read %g at %g (%s)" rx x lines.[0])
        Assert.True(inside snd ry, sprintf "y read %g at %g (%s)" ry y lines.[1])

    /// **Gate 14.** Hovering where a datum is drawn reads that datum: each line lies among the
    /// values one px either side of the pointer. The datum sits low in the plot, so a lost y flip
    /// reads the wrong end of the axis.
    let private gate (l: Live) =
        let s0 = Live.init l
        let v = first l s0
        let p = pxOf v (v.X.Invert 0.3<nd>, v.Y.Invert 0.2<nd>)
        readsWithinAPixel v p (linesAt l s0 p)

    [<Fact>]
    let ``a pointer reads the datum under it on a linear panel`` () = gate (still (wave 1.0<1 / s> false))

    [<Fact>]
    let ``a pointer reads the datum under it on a log axis`` () =
        let t = Array.init 60 (fun i -> 10.0 ** (float i / 15.0 - 3.0) * 1.0<s>)
        let x = t |> Array.map (fun t -> sqrt (float t) * 1.0<m>)
        gate (still (Chart.lineIn U.second U.metre t x |> Chart.withXLog))

    [<Fact>]
    let ``a pointer reads the datum under it in a phase space`` () =
        let flow: Flow<rad, rad / s, s> = fun th om -> struct (om, -9.81<1 / s^2> * sin (float th) * 1.0<rad>)
        let grid = Field.sampleFlow (Grid.linear -6.5<rad> 6.5<rad> 41) (Grid.linear -9.0<rad / s> 9.0<rad / s> 31) flow
        gate (still (Field.directions U.radian (U.div U.radian U.second) grid))

    /// The reading is in the unit the axis title names, prefix and all: a millimetre axis reads
    /// millimetres. Pinned as text, so the places are pinned too: 0.98 s over the plot's width is
    /// a few ms a px, and the reading shows milliseconds' worth and no more.
    [<Fact>]
    let ``a reading is written as the axis is`` () =
        let t = Array.init 50 (fun i -> float i * 0.02<s>)
        let l = still (Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> t * 0.005<m / s>)))
        let s0 = Live.init l
        let v = first l s0
        Assert.Equal("mm", v.YAxis.UnitText)
        Assert.Contains("[mm]", Html.widgetFigure l s0)
        let lines = linesAt l s0 (pxOf v (0.5, 0.0025))
        Assert.Equal<string[]>([| "t = 0.500 s"; "x = 2.50 mm" |], lines)

    /// The places are what one px resolves, so a narrow log axis, written in fixed point, reads
    /// more of them at its bottom than at its top, and a count over millions is rounded to the
    /// pixel's decade rather than written to the unit.
    [<Fact>]
    let ``a reading has the places a pixel resolves`` () =
        let places (line: string) =
            let number = line.Split(' ').[2]
            match number.IndexOf '.' with
            | -1 -> 0
            | i -> number.Length - i - 1

        let t = Array.init 60 (fun i -> 10.0 ** (float i / 20.0 - 1.5) * 1.0<s>)
        let l = still (Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> float t * 1.0<m>)) |> Chart.withXLog)
        let s0 = Live.init l
        let v = first l s0
        Assert.False(Ticks.isWideLog v.X.Domain)
        let at (f: float) = (linesAt l s0 (pxOf v (v.X.Invert(f * 1.0<nd>), v.Y.Invert 0.5<nd>))).[0]
        Assert.True(places (at 0.05) > places (at 0.95), sprintf "%s against %s" (at 0.05) (at 0.95))

        let n = Array.init 20 (fun i -> float i * 1.0<s>)
        let counts = still (Chart.lineIn U.second U.one n (n |> Array.map (fun t -> float t * 400000.0)))
        let sc = Live.init counts
        let vc = first counts sc
        let y = (linesAt counts sc (pxOf vc (10.0, 4123456.0))).[1]
        Assert.EndsWith("0000", y)

    /// A wide log axis is read as its ticks are written: in powers of ten, in the unit with no
    /// prefix, the mantissa to the places a pixel resolves. Under ticks of `10⁻¹⁸ … 10⁸` J the
    /// readout wrote fixed point: fifteen zeros at the bottom, `0.000010 J` between and
    /// `100000000 J` at the top. The page's host passes the lines on as they are.
    [<Fact>]
    let ``a wide log axis reads in powers of ten, at its ends and between`` () =
        let t = Array.init 27 (fun i -> float i * 1.0<s>)
        let e = Array.init 27 (fun i -> 10.0 ** float (i - 18) * 1.0<J>)
        let l = still (Chart.lineIn U.second U.joule t e |> Chart.withYLog)
        let s0 = Live.init l
        let v = first l s0
        Assert.Equal("J", v.YAxis.UnitText)
        Assert.Equal("10⁻¹⁸", v.YAxis.Ticks.[0].Label)

        for f in [ 0.0; 0.5; 1.0 ] do
            let p = { X = (v.Plot.X0 + v.Plot.X1) / 2.0; Y = v.Plot.Y1 - f * (v.Plot.Y1 - v.Plot.Y0) }
            let s = Live.step l s0 (Hover p)
            let lines = (Live.readout l s).Value.Lines
            Assert.Matches(@"^E = (\d(\.\d+)?×)?10⁻?[⁰¹²³⁴⁵⁶⁷⁸⁹]+ J$", lines.[1])
            readsWithinAPixel v p lines
            Assert.Equal<string[]>(lines, (Html.liveReadoutForHost (box l, box s)).[5..])

    /// A categorical axis reads the level whose band the pointer is in.
    [<Fact>]
    let ``a categorical axis reads its level`` () =
        let keys = [| "control"; "treated"; "placebo"; "washout" |]
        let l = still (Chart.Category.barIn U.metre keys [| 12.4<m>; 19.1<m>; 7.8<m>; 15.0<m> |])
        let s0 = Live.init l
        let v = first l s0
        let lines = linesAt l s0 (pxOf v (2.1, 5.0))
        Assert.Equal("placebo", lines.[0])

    /// **A hover redraws nothing.** It moves the pointer, the state draws alike, and the host's
    /// answer is `same`: the figure the view has is the figure, and nothing is rendered to say so.
    [<Fact>]
    let ``a hover redraws nothing`` () =
        let l = live ()
        let s0 = Live.init l
        let v = first l s0
        let s1 = Live.step l s0 (Hover(pxOf v (0.4, 0.0)))
        Assert.NotSame(s0, s1)
        Assert.True(Live.drawsAlike s0 s1)
        Assert.Equal(Html.widgetFigure l s0, Html.widgetFigure l s1)
        Assert.Equal<string[]>(Array.append [| "same" |] (Live.shown l s1), Html.liveAnswerForHost (box l, box s0, box s1))
        Assert.Same(s1, Live.step l s1 (Hover(pxOf v (0.4, 0.0))))
        Assert.False(Live.drawsAlike s1 (Live.step l s1 (Set(0, 3.0))))

    /// Off every plot, after the pointer leaves, and after a resize, nothing is read; the corner
    /// is the top-left unless the legend is there.
    [<Fact>]
    let ``the readout comes and goes, clear of the legend`` () =
        let l = live ()
        let s0 = Live.init l
        let v = first l s0
        let inside = pxOf v (0.4, 0.0)
        Assert.True((Live.readout l s0).IsNone)
        Assert.True((Live.readout l (Live.step l s0 (Hover { X = 1.0<px>; Y = 1.0<px> }))).IsNone)
        let s1 = Live.step l s0 (Hover inside)
        Assert.False((Live.readout l s1).Value.Right)
        Assert.Equal(v.Plot, (Live.readout l s1).Value.Plot)
        Assert.True((Live.readout l (Live.step l s1 Leave)).IsNone)
        Assert.True((Live.readout l (Live.step l s1 (Resize(800.0, 500.0)))).IsNone)
        Assert.Same(s0, Live.step l s0 Leave)

        let left = still (wave 1.0<1 / s> false |> Chart.withLegend LegendTopLeft)
        let sl = Live.step left (Live.init left) (Hover inside)
        Assert.True((Live.readout left sl).Value.Right)

    /// A4 (1.0) — a `LegendBest` that resolved to the top left is kept clear of too, as the drawing
    /// pass resolved it. A rising line crowds the top right and leaves the top left emptiest.
    [<Fact>]
    let ``the readout keeps clear of a best legend that went top left`` () =
        let t = Array.init 40 (fun i -> float i * 0.1<s>)
        let rising = Chart.lineIn U.second U.metre t (t |> Array.map (fun t -> t * 1.0<m / s>)) |> Chart.withName "rising"
        let l = still (rising |> Chart.withLegend LegendBest)
        let s0 = Live.init l
        let layout = s0.Shot.Panels |> Array.find (fun (k, _) -> k = "panel-0-0") |> snd
        Assert.Equal(LegendTopLeft, PanelLayout.legendPlacement LegendBest layout)
        let v = first l s0
        let s1 = Live.step l s0 (Hover(pxOf v (3.0, 0.5)))
        Assert.True((Live.readout l s1).Value.Right)

    /// The pointer stays where it is while a slider moves the figure under it, and the reading
    /// is of the new figure.
    [<Fact>]
    let ``a still pointer reads the moved figure`` () =
        let l =
            interact {
                let! k = Control.slider U.one "k" 1.0 10.0 1.0
                return Chart.lineIn U.second U.metre [| 0.0<s>; 1.0<s> |] [| 0.0<m>; k * 1.0<m> |]
            }

        let s0 = Live.init l
        let p = pxOf (first l s0) (0.5, 0.5)
        let before = (Live.readout l (Live.step l s0 (Hover p))).Value.Lines.[1]
        let after = (Live.readout l (Live.step l (Live.step l s0 (Hover p)) (Set(0, 8.0)))).Value.Lines.[1]
        Assert.NotEqual<string>(before, after)

    /// The host's half: the plot rectangle exact, the corner, and the lines; nothing at all off
    /// the plot. The view's script places it and posts the pointer under one key.
    [<Fact>]
    let ``the host lays the readout out, and the view asks for it`` () =
        let l = live ()
        let s0 = Live.init l
        let v = first l s0
        let s1 = Live.step l s0 (Hover(pxOf v (0.4, 0.0)))
        let parts = Html.liveReadoutForHost (box l, box s1)
        Assert.Equal(7, parts.Length)
        Assert.Equal(float v.Plot.X0, Double.Parse(parts.[0], CultureInfo.InvariantCulture))
        Assert.Equal(float v.Plot.Y1, Double.Parse(parts.[3], CultureInfo.InvariantCulture))
        Assert.Equal("left", parts.[4])
        Assert.Equal<string[]>((Live.readout l s1).Value.Lines, parts.[5..])
        Assert.Empty(Html.liveReadoutForHost (box l, box s0))
        Assert.Empty(Html.liveReadoutForHost (box 42, box s1))

        let doc = Html.widget l s1 true
        Assert.Contains("id=\"readout\"", doc)
        Assert.Contains("send('hover', 'hover', [p.x, p.y], e.timeStamp)", doc)
        Assert.Contains("send('hover', 'leave', [], e.timeStamp)", doc)

    /// The pointer is not an act: a log that opens with the reader looking at the figure starts
    /// its time at the first thing they did to it, and a recorder does not note it.
    [<Fact>]
    let ``a pointer is not recorded, and is not the first act`` () =
        let l = live ()
        let hover = Hover { X = 200.0<px>; Y = 150.0<px> }

        let r =
            Live.record l (Recording.ofEvents [| 0.0<s>, Resize(800.0, 500.0); 3.0<s>, hover; 20.0<s>, Set(0, 2.0); 21.0<s>, Leave |])

        Assert.Equal<float<s>[]>([| 0.0<s>; 0.0<s>; 0.0<s>; 1.0<s> |], r.Events |> Array.map fst)

        let rec_ = Live.recorder l
        let session = rec_.Begin()
        rec_.Note(session, Some 1.0<s>, hover)
        rec_.Note(session, Some 2.0<s>, Set(0, 2.0))
        rec_.Note(session, Some 3.0<s>, Leave)
        Assert.Equal<(float<s> * LiveMsg)[]>([| 0.0<s>, Set(0, 2.0) |], (Recorder.stop rec_).Events)

// ======================================================================================
// Gate 12 — `Marey.Anim` stays put
// ======================================================================================

module ``anim stays put`` =

    /// **Gate 12.** D80 promised that `sample` could be added without `Anim` moving. Interaction
    /// lives beside animation, not inside it: `Marey.Anim` references nothing that interacts.
    [<Fact>]
    let ``Marey.Anim does not reference Marey.Interact`` () =
        let fsproj = File.ReadAllText(Path.Combine(Golden.repoRoot.Force(), "src", "Marey.Anim", "Marey.Anim.fsproj"))
        Assert.DoesNotContain("Marey.Interact", fsproj)
        Assert.DoesNotContain("Marey.Interact", typeof<Anim<float>>.Assembly.GetReferencedAssemblies() |> Array.map (fun a -> a.Name) |> String.concat ";")

// ======================================================================================
// Gate 4 — the document is well-formed, and formats nothing
// ======================================================================================

module ``the widget document`` =

    open System.Xml.Linq

    let private at (msgs: LiveMsg list) =
        let l = live ()
        l, msgs |> List.fold (Live.step l) (Live.init l)

    /// **Gate 4.** Both forms parse as XML, the oracle every fragment `Marey.Html` writes is held to.
    [<Fact>]
    let ``both forms parse`` () =
        let l, s = at []

        for isLive in [ true; false ] do
            XDocument.Parse(Html.widget l s isLive) |> ignore

    /// No number is formatted in the browser: every label arrives written by the kernel.
    [<Fact>]
    let ``the script formats no number`` () =
        let l, s = at []
        let doc = Html.widget l s true

        for formatter in [ "toFixed"; "toPrecision"; "toLocaleString"; "Intl."; "toExponential" ] do
            Assert.DoesNotContain(formatter, doc)

    /// The static form disables every control, says so, and touches the channel only behind
    /// the check that it exists.
    [<Fact>]
    let ``the static form is disabled and guarded`` () =
        let l, s = at []
        let doc = Html.widget l s false
        let disabled = doc.Split([| "disabled=\"disabled\"" |], StringSplitOptions.None).Length - 1
        Assert.Equal(l.Controls.Length, disabled)
        Assert.Contains("Static", doc)
        Assert.Contains("if (!ch) { disable(null); return; }", doc)
        Assert.True(doc.IndexOf "if (!ch)" < doc.IndexOf "ch.post", "the guard precedes the first use")

    /// The controls are written from the state, so a snapshot's slider is where its figure says.
    /// The phase 0 spike drew a 3.7 Hz figure under a slider at 1 Hz.
    [<Fact>]
    let ``the controls are written from the state`` () =
        let l, s = at [ Set(0, 3.7); Set(1, 1.0) ]
        let doc = Html.widget l s false
        Assert.Contains("value=\"3.7\"", doc)
        Assert.Contains("<output id=\"v0\">3.7 Hz</output>", doc)
        Assert.Contains("checked=\"checked\"", doc)
        Assert.Contains(Html.widgetFigure l s, doc)

    /// A label is text, not markup.
    [<Fact>]
    let ``a label is escaped`` () =
        let l =
            interact {
                let! on = Control.checkbox "<b>&amp" true
                return wave 1.0<1 / s> on
            }

        let doc = Html.widget l (Live.init l) true
        Assert.DoesNotContain("<b>&amp", doc)
        XDocument.Parse doc |> ignore

    /// The view announces a size at the state's aspect, so the kernel lays out for the frame
    /// it is drawn in, kept short enough for the window to show it under its controls; a
    /// resize re-arranges, and a nonsense size is ignored.
    [<Fact>]
    let ``a size re-arranges, and a nonsense one is ignored`` () =
        let l, s = at []
        let wide = Live.step l s (Resize(960.0, 600.0))
        Assert.Equal(960.0, float wide.Shot.Outer.Extent.Width)
        Assert.Same(s, Live.step l s (Resize(nan, 400.0)))
        Assert.Same(s, Live.step l s (Resize(-5.0, 400.0)))
        let doc = Html.widget l s true
        Assert.Contains("var h = Math.round(w * 0.625);", doc)
        Assert.Contains("w = Math.round(h / 0.625);", doc)

// ======================================================================================
// Gate 5 — a widget does not breathe
// ======================================================================================

module ``a widget does not breathe`` =

    /// A line whose peak gains a digit across the slider (`ShotTests`' fixture, as a control).
    let private ramp (top: float) =
        let xs = Array.init 24 (fun i -> float i / 23.0 * 10.0<s>)
        Chart.lineIn U.second U.metre xs (xs |> Array.map (fun t -> t / 10.0<s> * top * 1.0<m>))

    let private digits =
        interact {
            let! top = Control.sliderBy U.one "top" 9.0 110.0 1.0 9.0
            return ramp top
        }

    /// Its peak is at the slider's middle, so the extremes cannot see it: the union over them
    /// is too narrow for the middle state, and only the overflow path can save it.
    let private hump =
        interact {
            let! u = Control.sliderBy U.one "u" 0.0 1.0 0.01 0.0
            return ramp (9.0 + 4000.0 * u * (1.0 - u))
        }

    let private transforms (node: Node) =
        node |> Scene.fold (fun acc n -> match n with Transform(a, _) -> a :: acc | _ -> acc) []

    let private sceneAt (l: Live) (s: LiveState) (v: float) =
        let s' = Live.step l s (Set(0, v))
        s', Live.scene l s'

    /// The positive control: laid out per state, the fixture moves the panel.
    [<Fact>]
    let ``laid out per state, the fixture moves the panel`` () =
        let perState = [ 9.0; 60.0; 110.0 ] |> List.map (fun top -> transforms (Chart.toScene Live.DefaultSize (ramp top)))
        Assert.True((List.distinct perState).Length > 1, "the fixture must move the panel, or the gate is vacuous")

    /// **Gate 5.** Inside the widget the plot rectangle is the same at every state the slider
    /// can reach, and nothing re-arranged to make it so.
    [<Fact>]
    let ``the plot rectangle is the same at every state`` () =
        let s0 = Live.init digits

        let rects =
            [ 9.0; 10.0; 50.0; 99.0; 100.0; 110.0 ]
            |> List.map (fun v -> let s, n = sceneAt digits s0 v in s.Grown.Length, transforms n)

        Assert.All(rects, fun (grown, _) -> Assert.Equal(0, grown))
        Assert.Single(rects |> List.map snd |> List.distinct) |> ignore

    /// D106's second half. A state the extremes did not foresee does not fit, is not drawn
    /// clipped, and is counted; the grown arrangement then holds it and the extremes alike.
    [<Fact>]
    let ``a state that overflows is counted, and grows the arrangement`` () =
        let s0 = Live.init hump
        Assert.False(Chart.fitsIn TextMeasure.approx s0.Shot (Live.view hump (Live.step hump s0 (Set(0, 0.5)) |> fun s -> { s0 with Values = s.Values })))

        let grown = Live.step hump s0 (Set(0, 0.5))
        Assert.Equal(1, grown.Grown.Length)
        Assert.NotEqual<Affine<nd, nd> list>(transforms (Live.scene hump s0), transforms (Live.scene hump grown))

        for v in [ 0.0; 0.25; 0.5; 1.0 ] do
            let s = Live.step hump grown (Set(0, v))
            Assert.Equal(1, s.Grown.Length)
            Assert.True(Chart.fitsIn TextMeasure.approx s.Shot (Live.view hump s), sprintf "u = %g fits the grown arrangement" v)

// ======================================================================================
// Gate 10 — live equals replayed
// ======================================================================================

module ``live equals replayed`` =

    /// A drag across the middle of the first panel, as the view would send it: two corners in px.
    let private dragPx (l: Live) =
        let v = (Live.panels l (Live.init l)).[0]
        let at (fx: float) (fy: float) = v.Plot.X0 + fx * (v.Plot.X1 - v.Plot.X0), v.Plot.Y0 + fy * (v.Plot.Y1 - v.Plot.Y0)
        let (x0, y0), (x1, y1) = at 0.25 0.2, at 0.7 0.8
        sprintf "[%.17g,%.17g,%.17g,%.17g" (float x0) (float y0) (float x1) (float y1)

    /// A session as the kernel received it: wire types and payloads, each stamped by the page's
    /// clock in ms, which starts wherever the page did. The values are ones a lossy number
    /// format would change: e, and a time that is not a short decimal.
    let private wire (l: Live) =
        [ "size", "[640,400,1523.25]"
          "set", "[0,2.718281828459045,1610.0000000000002]"
          "set", "[0,3.3,1650.5]"
          "set", "[1,1,1800.125]"
          "zoom", dragPx l + ",2400]"
          "pan", "[300,200,-12.5,4,2700.75]"
          "reset", "[3100]"
          "set", "[0,0.75,3333.3333333333335]" ]

    let private log (l: Live) =
        wire l
        |> List.map (fun (t, p) ->
            match LiveMsg.parseStamped t p with
            | Some(Some at, msg) -> at, msg
            | other -> failwithf "%s %s read as %A" t p other)
        |> Array.ofList
        |> Recording.ofEvents

    let private frames (l: Live) (recording: Recording<LiveState>) =
        Live.film l recording |> Frames.render FramePass.Serial SvgBackend.render 30.0

    /// **Gate 10.** A log written to JSON, read back and replayed gives a film whose every frame
    /// is byte-identical to the original's. The film moves — several distinct frames — so the
    /// gate cannot hold by both sides being one still.
    [<Fact>]
    let ``a replayed log films the same frames`` () =
        let l = live ()
        let original = log l

        let replayed =
            match LiveLog.ofJson (LiveLog.toJson original) with
            | Ok r -> r
            | Error e -> failwith e

        let a = frames l (Live.record l original)
        let b = frames (live ()) (Live.record (live ()) replayed)

        Assert.Equal(a.Length, b.Length)
        Assert.True(a.Length > 40, sprintf "%d frames" a.Length)
        Assert.True((Array.distinct a).Length >= 5, sprintf "%d distinct frames" (Array.distinct a).Length)

        Array.iteri2 (fun i (x: string) (y: string) -> Assert.True((x = y), sprintf "frame %d differs" i)) a b

    /// The log comes back bit for bit: every time and every number, the awkward ones included.
    [<Fact>]
    let ``a log round-trips exactly`` () =
        let l = live ()
        let original = log l

        let back =
            match LiveLog.ofJson (LiveLog.toJson original) with
            | Ok r -> r
            | Error e -> failwith e

        Assert.Equal<(float<s> * LiveMsg)[]>(original.Events, back.Events)

        let odd = Recording.ofEvents [| 0.0<s>, Set(0, nan); 0.1<s> + 0.2<s>, Resize(infinity, -infinity); 1e-300<s>, Set(1, 5e-324) |]

        match LiveLog.ofJson (LiveLog.toJson odd) with
        | Ok r -> Assert.Equal(LiveLog.toJson odd, LiveLog.toJson r)
        | Error e -> failwith e

    /// The times are the view's: the trailing number is the event's `timeStamp` in ms, read in
    /// seconds, rebased to the first message; `parse` drops it, and a message without one still
    /// reads.
    [<Fact>]
    let ``the times are the view's`` () =
        Assert.Equal(Some(Some 1.5<s>, Set(1, 2.5)), LiveMsg.parseStamped "set" "[1,2.5,1500]")
        Assert.Equal(Some(None, Set(1, 2.5)), LiveMsg.parseStamped "set" "[1,2.5]")
        Assert.Equal(Some(Some 2.0<s>, Reset), LiveMsg.parseStamped "reset" "[2000]")
        Assert.Equal(Some(Set(1, 2.5)), LiveMsg.parse "set" "[1,2.5,1500]")
        Assert.Equal(None, LiveMsg.parse "set" "[1,2.5,1500,7]")

        let times = (log (live ())).Events |> Array.map fst
        Assert.Equal(0.0<s>, times.[0])
        Assert.Equal(3.3333333333333335 - 1.52325, float times.[times.Length - 1], 12)

    /// A view says its size when it mounts, long before the reader touches it. Time starts at
    /// the first thing the reader did, so a film does not open on the wait; the size still
    /// applies from the start.
    [<Fact>]
    let ``time starts at the reader's first act`` () =
        let l = live ()
        let r = Live.record l (Recording.ofEvents [| 0.0<s>, Resize(800.0, 500.0); 46.0<s>, Set(0, 2.0); 47.5<s>, Set(0, 3.0) |])
        Assert.Equal<float<s>[]>([| 0.0<s>; 0.0<s>; 1.5<s> |], r.Events |> Array.map fst)
        Assert.Equal(800.0<px>, (snd r.Events.[0]).Size.Width)

        let sizes = Live.record l (Recording.ofEvents [| 3.0<s>, Resize(800.0, 500.0); 9.0<s>, Resize(700.0, 440.0) |])
        Assert.Equal(6.0<s>, Recording.duration sizes)

    /// The order is the truth: a time that runs backwards, or is not a number, holds the one
    /// before it rather than reordering the values.
    [<Fact>]
    let ``a clock that runs backwards holds`` () =
        let r = Recording.ofEvents [| 10.0<s>, "a"; 12.0<s>, "b"; 11.0<s>, "c"; nan * 1.0<s>, "d"; 13.0<s>, "e" |]
        Assert.Equal<(float<s> * string)[]>([| 0.0<s>, "a"; 2.0<s>, "b"; 2.0<s>, "c"; 2.0<s>, "d"; 3.0<s>, "e" |], r.Events)

    /// Sample and hold: between two values the earlier one, at a value's time that value, at a
    /// shared time the later, and the last value at the end and past it.
    [<Fact>]
    let ``sample holds`` () =
        let a = Recording.sample (Recording.ofEvents [| 0.0<s>, 1; 1.0<s>, 2; 1.0<s>, 3; 2.5<s>, 4 |])
        Assert.Equal(2.5<s>, a.Duration)
        Assert.Equal(1, a.At 0.0<s>)
        Assert.Equal(1, a.At 0.999<s>)
        Assert.Equal(3, a.At 1.0<s>)
        Assert.Equal(3, a.At 2.4<s>)
        Assert.Equal(4, a.At 2.5<s>)
        Assert.Equal(4, a.At 99.0<s>)
        Assert.Throws<ArgumentException>(fun () -> Recording.sample { Events = [||] } |> ignore) |> ignore

    /// A session with no messages records its first state, so it can always be sampled: a
    /// still, of zero length.
    [<Fact>]
    let ``no messages is the first state`` () =
        let l = live ()
        let r = Live.record l { Events = [||] }
        Assert.Equal(1, r.Events.Length)
        Assert.Equal<LiveState>(Live.init l, snd r.Events.[0])
        Assert.Equal(0.0<s>, (Live.film l r).Duration)

    /// The film is laid out over every state the recording reached, so none overflows it.
    [<Fact>]
    let ``every recorded state fits the film`` () =
        let l = live ()
        let r = Live.record l (log l)
        let film = Live.film l r

        for _, st in r.Events do
            Assert.True(Chart.fitsIn TextMeasure.approx film.Shot (Live.view l st))

    /// A log that cannot be read is refused, saying why; an event it cannot read is named by
    /// index rather than skipped, because a replay with a step missing is another session.
    [<Fact>]
    let ``a bad log is refused by name`` () =
        let err (json: string) =
            match LiveLog.ofJson json with
            | Ok _ -> failwithf "read %s" json
            | Error e -> e

        Assert.Equal("not JSON", err "{\"format\":")
        Assert.Contains("not a Marey live log", err "[1,2,3]")
        Assert.Contains("version 2", err "{\"format\":\"marey.live-log\",\"version\":2,\"events\":[]}")
        Assert.Contains("event 1", err "{\"format\":\"marey.live-log\",\"version\":1,\"events\":[[0,\"set\",[0,1]],[1,\"set\",[0]]]}")

    /// The view stamps what it posts, by the page's clock, and reads no other.
    [<Fact>]
    let ``the view stamps every message`` () =
        let l = live ()
        let doc = Html.widget l (Live.init l) true
        Assert.Contains("ch.post(m.type, m.payload.concat([m.t]))", doc)
        Assert.Contains("performance.now()", doc)
        Assert.DoesNotContain("Date.now", doc)
        Assert.DoesNotContain("new Date", doc)

module ``a recorder`` =

    let private step (r: Recorder) (state: obj) (msgType: string) (payload: string) =
        Html.liveStepForHost (box r, state, msgType, payload)

    /// A recorder is its `Live` to the host: the same states, the same answers, and the same
    /// object back when nothing changed, which is how a host knows to answer `same`.
    [<Fact>]
    let ``a recorder answers as its live figure does`` () =
        let l = live ()
        let r = Live.recorder l
        let wire = [ "set", "[0,2,10]"; "set", "[0,2,20]"; "set", "[1,1,30]"; "reset", "[40]" ]

        let mutable sl = Html.liveInitForHost (box l)
        let mutable sr = Html.liveInitForHost (box r)
        Assert.Equal(Html.liveDocumentForHost (box l, sl, true), Html.liveDocumentForHost (box r, sr, true))

        for t, p in wire do
            let nl = Html.liveStepForHost (box l, sl, t, p)
            let nr = step r sr t p
            Assert.Equal<string[]>(Html.liveAnswerForHost (box l, sl, nl), Html.liveAnswerForHost (box r, sr, nr))
            Assert.Equal(obj.ReferenceEquals(sl, nl), obj.ReferenceEquals(sr, nr))
            Assert.Equal<string[]>(Html.liveReplyForHost (box l, nl), Html.liveReplyForHost (box r, nr))
            sl <- nl
            sr <- nr

        Assert.True(Html.canRenderForHost (box r))
        Assert.Equal(Html.renderForHost (640.0, 400.0, box l), Html.renderForHost (640.0, 400.0, box r))

    /// Each display records afresh, and a message from an earlier display of the same handle is
    /// stepped but not noted: two cells showing one handle do not interleave into one log.
    [<Fact>]
    let ``a second display starts again`` () =
        let r = Live.recorder (live ())
        let first = Html.liveInitForHost (box r)
        let first' = step r first "set" "[0,2,100]"
        let second = Html.liveInitForHost (box r)
        let first'' = step r first' "set" "[0,3,200]"
        let _ = step r second "set" "[0,4,300]"

        Assert.Equal<float[]>([| 3.0; 0.0 |], (first'' :?> RecorderState).State.Values)
        Assert.Equal<(float<s> * LiveMsg)[]>([| 0.0<s>, Set(0, 4.0) |], (Recorder.stop r).Events)

/// M5.5 phase 7, gate 9 — a time control arranges once. A live figure is laid out over
/// its controls' extremes; a time control's are samples along its range, so a view whose widest
/// state lies *inside* the range is arranged for it before it is played, where the two ends alone
/// would re-arrange mid-playback.
///
/// What samples cannot do, measured and pinned below: a view on automatic axes of a coordinate
/// that passes through zero changes its axis's prefix at every decade on the way (m, mm, µm, …),
/// and at the crossing itself `cos (π/2)` is 6·10⁻¹⁷ m, which an automatic axis labels in
/// attometres. No finite sample holds every decade. Such a view states its axes.
module ``a time control arranges once`` =

    /// A dimensionless pulse from 1 to 1000 and back: its widest tick labels are at `t = 5 s`,
    /// which neither end sees, and a dimensionless axis takes no prefix to absorb them.
    let private pulse (t: float<s>) =
        Chart.barIn U.one U.one [| 0.0 |] [| 1.0 + 999.0 * sin (Math.PI * t / 10.0<s>) |]

    let private play (l: Live) (frames: int) =
        [ 1..frames ] |> List.fold (fun st k -> Live.step l st (Set(0, 10.0 * float k / float frames))) (Live.init l)

    [<Fact>]
    let ``played across its range, a view peaking inside it ends with Grown empty`` () =
        let l = interact {
                    let! t = Control.time "t" 0.0<s> 10.0<s>
                    return pulse t
                }

        Assert.Equal(60, (Live.extremes l).Length)

        // At 60 frames a second, and at a rate that shares no frame with the samples.
        for frames in [ 600; 997 ] do
            let last = play l frames
            Assert.Equal(10.0, last.Values.[0])
            Assert.Empty(last.Grown)

    /// The control the gate exists against: the same view on a slider, arranged over its two
    /// ends, grows as it plays. If this stopped growing, the gate above would measure nothing.
    [<Fact>]
    let ``on a slider over the same range it grows`` () =
        let l = interact {
                    let! t = Control.slider U.second "t" 0.0<s> 10.0<s> 0.0<s>
                    return pulse t
                }

        Assert.NotEmpty((play l 600).Grown)

    /// The limit, pinned so that a change to it is seen: a bob on a circle, on automatic axes,
    /// re-arranges at its quarter turns however densely the range is sampled, and with its axes
    /// stated never does.
    [<Fact>]
    let ``a coordinate through zero on automatic axes still grows; stated axes do not`` () =
        let bob (stated: bool) (t: float<s>) =
            let a = 2.0 * Math.PI * t / 3.0<s>
            let fig = Chart.scatterIn U.metre U.metre [| cos a * 1.0<m> |] [| sin a * 1.0<m> |]
            if stated then fig |> Chart.withXDomain -1.2 1.2 |> Chart.withYDomain -1.2 1.2 else fig

        let live stated = interact {
                              let! t = Control.timeWith 600 true "t" 0.0<s> 10.0<s>
                              return bob stated t
                          }

        let grown = (play (live false) 600).Grown |> Array.map (fun v -> Math.Round(v.[0], 3))
        Assert.Equal<float[]>([| 0.75; 1.5; 2.25; 3.0 |], grown)
        Assert.Empty((play (live true) 600).Grown)

    /// Past `MaxExtremes` the others fall back to one at a time and the time control keeps every
    /// sample.
    [<Fact>]
    let ``past the cap the time control keeps its samples`` () =
        let l = interact {
                    let! t = Control.time "t" 0.0<s> 10.0<s>
                    and! big = Control.checkbox "big" false
                    return pulse (if big then t * 2.0 else t)
                }

        let ex = Live.extremes l
        let times = ex |> Array.filter (fun v -> v.[1] = 0.0) |> Array.map (fun v -> v.[0]) |> Array.distinct
        Assert.Equal(60, times.Length)
        Assert.Contains(ex, fun v -> v.[1] = 1.0)

    [<Fact>]
    let ``a time control normalises, shows seconds, and refuses a bad range`` () =
        let c = Control.time "t" 0.0<s> 10.0<s>
        let spec = c.Specs.[0]
        Assert.Equal(Some 10.0, ControlSpec.normalise spec 12.0)
        Assert.Equal(Some 0.0, ControlSpec.normalise spec -1.0)
        Assert.Equal("4.2 s", spec.Show 4.2)
        Assert.Equal(4.2<s>, c.Read [| 4.2 |])
        Assert.Throws<ArgumentException>(fun () -> Control.time "t" 1.0<s> 1.0<s> |> ignore) |> ignore
        Assert.Throws<ArgumentException>(fun () -> Control.timeWith 1 true "t" 0.0<s> 1.0<s> |> ignore) |> ignore
        let plain = Marey.Control.Time("t", 0.0, 5.0)
        Assert.Equal(3.0, plain.Read [| 3.0 |])

    /// The notebook widget draws a time control as a range input and a play button, from the
    /// state, and the page is still well-formed XML.
    [<Fact>]
    let ``the widget draws a range and a play button`` () =
        let l = interact {
                    let! t = Control.time "t" 0.0<s> 10.0<s>
                    return pulse t
                }

        let st = Live.step l (Live.init l) (Set(0, 2.5))
        let page = Html.widget l st true
        Assert.Contains("type=\"range\" data-i=\"0\" min=\"0\" max=\"10\" step=\"0.01\" value=\"2.5\"", page)
        Assert.Contains("data-play=\"0\" data-loop=\"1\"", page)
        Assert.Contains("requestAnimationFrame(tick)", page)
        Xml.Linq.XDocument.Parse(page.Substring(page.IndexOf("<html"))) |> ignore
        Assert.Contains("data-play=\"0\" data-loop=\"1\" title=\"Play\" disabled=\"disabled\"", Html.widget l st false)
