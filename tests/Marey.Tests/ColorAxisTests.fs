/// The colour axis: a continuous colour channel as a third axis of its panel, with a kind
/// (the norm), ticks, a format, a prefix and a look, drawn as the colorbar.
///
/// Each gate is stated with the break that makes it fail, and was made to fail by it once.
module Marey.Tests.ColorAxisTests

open Xunit
open Marey
open Marey.UnitsOfMeasure

let private extent: Extent<px> = { Width = 640.0<px>; Height = 400.0<px> }

let private scene (fig: Figure) = Chart.toScene extent fig

/// Every text run under the first node `pick` accepts, in drawing order.
let private textsUnder (pick: Semantics -> bool) (node: Node) : string[] =
    let rec texts (n: Node) : string list =
        match n with
        | Text run -> [ run.Text ]
        | Group children -> children |> Array.toList |> List.collect texts
        | Transform(_, c)
        | Clip(_, c)
        | Opacity(_, c)
        | Keyed(_, c)
        | Annotated(_, c) -> texts c
        | _ -> []

    let rec find (n: Node) : Node option =
        match n with
        | Annotated(sem, body) when pick sem -> Some body
        | Group children -> children |> Array.tryPick find
        | Transform(_, c)
        | Clip(_, c)
        | Opacity(_, c)
        | Keyed(_, c)
        | Annotated(_, c) -> find c
        | _ -> None

    match find node with
    | Some body -> texts body |> List.toArray
    | None -> [||]

let private isColorbar (sem: Semantics) = sem.Role = RoleOther "colorbar"

let private isAxisOn (side: string) (sem: Semantics) =
    sem.Role = RoleAxis && sem.Data |> Array.contains ("side", side)

let private colorbarSemantics (node: Node) =
    Scene.fold
        (fun acc n ->
            match n with
            | Annotated(sem, _) when isColorbar sem -> Some sem
            | _ -> acc)
        None
        node

/// The bar's tick labels: its texts without its title.
let private barTicks (node: Node) =
    match colorbarSemantics node with
    | None -> [||]
    | Some sem -> textsUnder isColorbar node |> Array.filter (fun t -> t <> sem.Label)

let private xs = Array.init 41 (fun i -> float i * 0.25<s>)

// ---- Gate 1: norms ---------------------------------------------------------------------------

module Norms =

    /// A log norm and a log y axis over the same 1 … 10⁴ have the same ticks: the colour axis is
    /// an axis of that kind, ticked by the code that ticks one.
    ///
    /// **Break:** `prepare` skips the colour kind, so the channel stays linear and the bar's ticks
    /// are a linear ladder.
    [<Fact>]
    let ``a log colour channel is ticked as a log y axis over the same domain`` () =
        let values = xs |> Array.map (fun x -> 10.0 ** (float x / 2.5) * 1.0<Pa>)

        let fig =
            Chart.scatterIn U.second U.pascal xs values
            |> Chart.withYLog
            |> Chart.colorByIn U.pascal values
            |> Chart.withColorLog

        let s = scene fig
        let bar = barTicks s
        let yTicks = textsUnder (isAxisOn "left") s |> Array.filter (fun t -> not (t.Contains "["))

        Assert.Equal<string[]>([| "10⁰"; "10¹"; "10²"; "10³"; "10⁴" |], bar)
        Assert.Equal<string[]>(yTicks, bar)

    /// A log norm over data that holds a zero and a negative takes its domain over the positive
    /// values, as a log axis does, rather than drawing a bar of NaN.
    [<Fact>]
    let ``a log norm over data holding zero starts at the smallest positive value`` () =
        let values = [| -1.0; 0.0; 1.0; 10.0; 100.0 |] |> Array.map (fun v -> v * 1.0<K>)
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)

        let fig = Chart.scatterIn U.second U.kelvin t values |> Chart.colorByIn U.kelvin values |> Chart.withColorLog
        Assert.Equal<string[]>([| "1"; "10"; "100" |], barTicks (scene fig))

    /// The norm is the panel's, so a channel added after it is drawn on it too.
    [<Fact>]
    let ``a colour channel added after the norm is drawn on it`` () =
        let values = xs |> Array.map (fun x -> 10.0 ** (float x / 2.5) * 1.0<Pa>)

        let fig =
            Chart.scatterIn U.second U.pascal xs values
            |> Chart.withColorLog
            |> Chart.colorByIn U.pascal values

        Assert.Equal<string[]>([| "10⁰"; "10¹"; "10²"; "10³"; "10⁴" |], barTicks (scene fig))

    /// A categorical colour scale is refused at the call: a channel of levels has a legend.
    [<Fact>]
    let ``a categorical colour scale is refused`` () =
        let fig = Chart.scatterIn U.second U.kelvin xs (xs |> Array.map (fun x -> float x * 1.0<K>))

        let e = Assert.Throws<System.ArgumentException>(fun () -> Chart.withColorScaleKind (ScaleKind.Ordinal [| "a" |]) fig |> ignore)
        Assert.Contains("categorical", e.Message)

    /// **D252.** A symlog bar over ±1000 is ticked at zero and the decades on both sides, and
    /// written as signed powers of ten with no prefix.
    ///
    /// **Break:** restore `Ticks.linear` as symlog's tick hint; the bar reads `-1000 -500 0 500 1000`.
    [<Fact>]
    let ``a symlog bar is ticked at zero and the decades on both sides`` () =
        let values = Array.init 41 (fun i -> float (i - 20) * 50.0<K>)
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.kelvin t values
            |> Chart.colorByIn U.kelvin values
            |> Chart.withColorSymlog 10.0 1.0

        Assert.Equal<string[]>([| "-10³"; "-10²"; "-10¹"; "-10⁰"; "0"; "10⁰"; "10¹"; "10²"; "10³" |], barTicks (scene fig))

    /// The same rule on a positional axis, which had linear ticks before: the symlog y axis.
    [<Fact>]
    let ``a symlog y axis is ticked at its decades`` () =
        let values = Array.init 41 (fun i -> float (i - 20) * 50.0<m>)
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)
        let fig = Chart.scatterIn U.second U.metre t values |> Chart.withYScaleKind (ScaleKind.Symlog(10.0, 1.0))
        let labels = textsUnder (isAxisOn "left") (scene fig) |> Array.filter (fun l -> not (l.Contains "["))

        Assert.Equal<string[]>([| "-10³"; "-10²"; "-10¹"; "-10⁰"; "0"; "10⁰"; "10¹"; "10²"; "10³" |], labels)

    /// The symlog locator alone: zero, the decades past the threshold, thinned evenly on both
    /// sides when there are many, and linear ticks for a domain inside the threshold.
    [<Fact>]
    let ``the symlog locator`` () =
        Assert.Equal<float[]>([| -100.0; -10.0; 0.0; 10.0; 100.0 |], Ticks.symlog 5 10.0 10.0 (-150.0, 150.0))
        Assert.Equal<float[]>(Ticks.linear 5 (-0.5, 0.5), Ticks.symlog 5 10.0 1.0 (-0.5, 0.5))
        let wide = Ticks.symlog 3 10.0 1.0 (-1e12, 1e12)
        Assert.True(wide.Length <= 7, sprintf "%A" wide)
        Assert.Equal(-(wide.[wide.Length - 1]), wide.[0])
        Assert.Contains(0.0, wide)

// ---- Gate 1: ticks, format, prefix, look -------------------------------------------------------

module Ticking =

    let private phase = Array.init 41 (fun i -> (float i / 40.0 * 2.0 - 1.0) * System.Math.PI * 1.0<rad>)

    let private phaseFigure () =
        Chart.scatterIn U.second U.radian xs phase |> Chart.colorByIn U.radian phase

    /// P5's `cb.set_ticks([-π, 0, π], ['-π', '0', 'π'])`, ported with named ticks.
    [<Fact>]
    let ``named colour ticks label the bar with their own names`` () =
        let fig =
            phaseFigure ()
            |> Chart.withColorTicksNamed U.radian [ -System.Math.PI * 1.0<rad>, "-π"; 0.0<rad>, "0"; System.Math.PI * 1.0<rad>, "π" ]

        Assert.Equal<string[]>([| "-π"; "0"; "π" |], barTicks (scene fig))

    /// Ticks stated in another unit of the channel's dimension are converted; in another
    /// dimension they are refused at the call, both units named.
    [<Fact>]
    let ``colour ticks in another dimension are refused at the call`` () =
        let e =
            Assert.Throws<System.ArgumentException>(fun () ->
                phaseFigure () |> Chart.withColorTicksAt U.metre [ 1.0<m> ] |> ignore)

        Assert.Contains("m", e.Message)
        Assert.Contains("rad", e.Message)

    [<Fact>]
    let ``colour ticks in another unit of the dimension are converted`` () =
        let values = Array.init 41 (fun i -> (273.15 + float i) * 1.0<K>)

        let fig =
            Chart.scatterIn U.second U.kelvin xs values
            |> Chart.colorByIn U.kelvin values
            |> Chart.withColorTicksAt U.degreeCelsius [ 10.0<degC>; 20.0<degC> ]

        // 10 °C and 20 °C, in the channel's kelvin, to the decimals their gap needs.
        Assert.Equal<string[]>([| "283"; "293" |], barTicks (scene fig))

    [<Fact>]
    let ``the colour tick format and prefix are the bar's`` () =
        let values = Array.init 41 (fun i -> float i * 100.0<Pa>)

        let fixedFig =
            Chart.scatterIn U.second U.pascal xs values
            |> Chart.colorByIn U.pascal values
            |> Chart.withColorTicksAt U.pascal [ 0.0<Pa>; 2000.0<Pa>; 4000.0<Pa> ]
            |> Chart.withColorTickFormat (FormatFixed 1)

        Assert.Equal<string[]>([| "0.0"; "2.0"; "4.0" |], barTicks (scene fixedFig))

        let plain = fixedFig |> Chart.withColorPrefix Prefix.none
        Assert.Equal<string[]>([| "0.0"; "2000.0"; "4000.0" |], barTicks (scene plain))
        Assert.Equal("p [Pa]", (colorbarSemantics (scene plain)).Value.Label)

    /// `withColorLabel` names the colour axis; the unit half is still the witness's.
    [<Fact>]
    let ``the colour label is the colour axis's`` () =
        let fig = phaseFigure () |> Chart.withColorLabel "φ"
        Assert.Equal("φ [rad]", (colorbarSemantics (scene fig)).Value.Label)

    /// `AxisHidden` draws no bar and takes no column, and the marks keep their colours;
    /// `AxisUnlabelled` keeps the ticks and drops the numbers and the title.
    [<Fact>]
    let ``the colour look hides the bar or its labels`` () =
        let hidden = scene (phaseFigure () |> Chart.withColorLook AxisHidden)
        Assert.True((colorbarSemantics hidden).IsNone)

        let unlabelled = scene (phaseFigure () |> Chart.withColorLook AxisUnlabelled)
        Assert.True((colorbarSemantics unlabelled).IsSome)
        Assert.Empty(textsUnder isColorbar unlabelled)

    /// The plot is wider without the bar: a hidden colour axis takes no column.
    [<Fact>]
    let ``a hidden colour axis gives its column back to the plot`` () =
        let plotWidth (fig: Figure) =
            let m = TextMeasure.approx
            (Chart.panelsIn m (Chart.arrangeFor m extent fig) fig).[0].Plot |> fun r -> r.X1 - r.X0

        Assert.True(plotWidth (phaseFigure () |> Chart.withColorLook AxisHidden) > plotWidth (phaseFigure ()) + 20.0<px>)
