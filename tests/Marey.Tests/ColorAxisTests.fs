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

    /// A symlog bar over ±1000 is ticked at zero and the decades on both sides, and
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

// ---- Gate 2: the centre, and the values a norm cannot map ----------------------------------------

/// Every node `pick` accepts, in drawing order.
let rec private collect (pick: Node -> 'a option) (n: Node) : 'a list =
    let here = match pick n with Some a -> [ a ] | None -> []

    let below =
        match n with
        | Group children -> children |> Array.toList |> List.collect (collect pick)
        | Transform(_, c)
        | Clip(_, c)
        | Opacity(_, c)
        | Keyed(_, c)
        | Annotated(_, c) -> collect pick c
        | _ -> []

    here @ below

let private batchColours (node: Node) =
    collect (function Markers b -> (match b.Fill with Some(Solid c) -> Some c | _ -> None) | _ -> None) node

let private oklabDistance (a: Color) (b: Color) =
    let p, q = Color.toOklab a, Color.toOklab b
    sqrt ((p.L - q.L) ** 2.0 + (p.A - q.A) ** 2.0 + (p.B - q.B) ** 2.0)

/// The `unmapped` counts the layers report, in order.
let private unmappedCounts (node: Node) =
    collect
        (function
        | Annotated(sem, _) -> sem.Data |> Array.tryPick (fun (k, v) -> if k = "unmapped" then Some(int v) else None)
        | _ -> None)
        node

module Centre =

    let private ramp = Palette.diverging
    let private step = oklabDistance (Ramp.at ramp 0.5) (Ramp.at ramp (0.5 + 1.0 / float 256))

    /// Three points at −1, 0 and 3 K: one batch each, in bucket order.
    let private three (values: float<K>[]) =
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)

        Chart.scatterIn U.second U.kelvin t values
        |> Chart.colorByWithIn ramp U.kelvin values
        |> Chart.withColorCentre U.kelvin 0.0<K>

    /// Q1: a diverging ramp over −1 … 3 K puts its neutral colour on 0 K, to one quantiser step,
    /// and the bar stays linear: equal lengths are equal kelvin.
    [<Fact>]
    let ``a centred ramp puts its neutral colour on the centre`` () =
        let s = scene (three [| -1.0<K>; 0.0<K>; 3.0<K> |])
        let colours = batchColours s
        Assert.Equal(3, colours.Length)
        Assert.True(oklabDistance colours.[1] (Ramp.at ramp 0.5) <= 1.5 * step, sprintf "%A" colours.[1])
        Assert.Equal<string[]>([| "-1"; "0"; "1"; "2"; "3" |], barTicks s)

    /// The centre is applied once the domain is final, so in a shot whose later frame widens the
    /// domain the neutral is still on 0 K in the first frame.
    ///
    /// **Break:** apply the centre at the call, against the frame's own domain; the first frame's
    /// zero is then a quarter of the way up the ramp.
    [<Fact>]
    let ``the centre holds across a shot whose domain grows`` () =
        let first = three [| -1.0<K>; 0.0<K>; 1.0<K> |]
        let last = three [| -1.0<K>; 0.0<K>; 3.0<K> |]
        let m = TextMeasure.approx
        let shot = Chart.arrangeOver m extent [ first; last ]
        let colours = batchColours (Chart.toSceneIn m shot first)
        Assert.True(oklabDistance colours.[1] (Ramp.at ramp 0.5) <= 1.5 * step, sprintf "%A" colours.[1])

    /// A centre stated in another unit of the channel's dimension is converted.
    [<Fact>]
    let ``a centre in degrees Celsius is converted into kelvin`` () =
        let values = [| 263.15<K>; 273.15<K>; 303.15<K> |]
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.kelvin t values
            |> Chart.colorByWithIn ramp U.kelvin values
            |> Chart.withColorCentre U.degreeCelsius 0.0<degC>

        let colours = batchColours (scene fig)
        Assert.True(oklabDistance colours.[1] (Ramp.at ramp 0.5) <= 1.5 * step)

    /// A centre outside the domain is refused, with the domain named.
    [<Fact>]
    let ``a centre outside the domain is refused`` () =
        let fig = three [| 1.0<K>; 2.0<K>; 3.0<K> |]
        let e = Assert.ThrowsAny<exn>(fun () -> scene fig |> ignore)
        Assert.Contains("outside the colour domain 1 … 3 K", e.Message)

    /// `withColorSymmetric` widens the domain about 0 instead of moving the ramp.
    [<Fact>]
    let ``a symmetric colour scale widens its domain about zero`` () =
        let values = [| -1.0<K>; 0.0<K>; 3.0<K> |]
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.kelvin t values
            |> Chart.colorByWithIn ramp U.kelvin values
            |> Chart.withColorSymmetric

        let s = scene fig
        Assert.Equal<string[]>([| "-3"; "-2"; "-1"; "0"; "1"; "2"; "3" |], barTicks s)
        Assert.True(oklabDistance (batchColours s).[1] (Ramp.at ramp 0.5) <= 1.5 * step)

module Unmappable =

    /// K7: under a log norm, 0 and −1 K are not drawn and counted, whether the domain is derived
    /// (1 … 100) or stated.
    ///
    /// **Break:** test the value instead of its projection in the bucketer; 0 and −1 K are then
    /// drawn in the low end colour and nothing is counted.
    [<Fact>]
    let ``a value a log norm cannot place is not drawn and is counted`` () =
        let values = [| -1.0<K>; 0.0<K>; 1.0<K>; 10.0<K>; 100.0<K> |]
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)
        let derived = Chart.scatterIn U.second U.kelvin t values |> Chart.colorByIn U.kelvin values |> Chart.withColorLog
        Assert.Equal<int list>([ 2 ], unmappedCounts (scene derived))
        Assert.Equal(3, (batchColours (scene derived)).Length)

        let stated = derived |> Chart.withColorDomain U.kelvin 1.0<K> 1000.0<K>
        Assert.Equal<int list>([ 2 ], unmappedCounts (scene stated))

    /// A stated domain with an end the norm cannot place is refused at the call, naming the kind.
    [<Fact>]
    let ``a log colour domain from zero is refused`` () =
        let values = [| 1.0<K>; 10.0<K> |]
        let fig = Chart.scatterIn U.second U.kelvin [| 0.0<s>; 1.0<s> |] values |> Chart.colorByIn U.kelvin values |> Chart.withColorLog
        let e = Assert.Throws<System.ArgumentException>(fun () -> Chart.withColorDomain U.kelvin 0.0<K> 10.0<K> fig |> ignore)
        Assert.Contains("log", e.Message)

    /// K8: under `Drop`, the pixels beyond a stated domain are transparent, and under `Clamp`
    /// they take the end colour.
    [<Fact>]
    let ``dropped pixels are transparent`` () =
        let xs = Grid.linear 0.0<m> 1.0<m> 4
        let g = ScalarGrid.sample xs xs (fun x _ -> float x * 1.0<K>)
        let heat (outside: Outside) =
            Field.heatmap U.metre U.metre U.kelvin g
            |> Chart.withColorDomain U.kelvin 0.0<K> 0.5<K>
            |> Chart.withColorOutside outside

        let alphas (fig: Figure) =
            let r = collect (function Raster r -> Some r.Image | _ -> None) (scene fig) |> List.exactlyOne
            Array.init (r.Width * r.Height) (fun i -> r.Rgba.[i * 4 + 3])

        let clamped = alphas (heat Clamp)
        let dropped = alphas (heat Drop)
        Assert.True(clamped |> Array.forall (fun a -> a > 0uy))
        // Columns at 0.667 m and 1 m are beyond 0.5 K: half the pixels.
        Assert.Equal(dropped.Length / 2, dropped |> Array.filter (fun a -> a = 0uy) |> Array.length)

// ---- Gate 4: extend ---------------------------------------------------------------------------

module Extend =

    let private extendOf (node: Node) =
        colorbarSemantics node
        |> Option.bind (fun sem -> sem.Data |> Array.tryPick (fun (k, v) -> if k = "extend" then Some v else None))

    let private ranged (lo: float) (hi: float) =
        let values = Array.init 21 (fun i -> (lo + (hi - lo) * float i / 20.0) * 1.0<K>)
        let t = Array.init values.Length (fun i -> float i * 1.0<s>)
        Chart.scatterIn U.second U.kelvin t values |> Chart.colorByIn U.kelvin values |> Chart.withColorDomain U.kelvin 0.0<K> 1.0<K>

    /// A stated 0 … 1 K over data in −5 … 9 K draws both triangles; over 0.2 … 0.8 K, none.
    [<Fact>]
    let ``a stated domain that clips data draws triangles at the clipped ends`` () =
        Assert.Equal(Some "both", extendOf (scene (ranged -5.0 9.0)))
        Assert.Equal(Some "max", extendOf (scene (ranged 0.5 9.0)))
        Assert.Equal(None, extendOf (scene (ranged 0.2 0.8)))

    /// A derived domain clips nothing, so a figure that states none draws no triangle.
    [<Fact>]
    let ``a derived domain draws no triangle`` () =
        let values = [| -5.0<K>; 9.0<K> |]
        let fig = Chart.scatterIn U.second U.kelvin [| 0.0<s>; 1.0<s> |] values |> Chart.colorByIn U.kelvin values
        Assert.Equal(None, extendOf (scene fig))

    /// A stated extent wins over the data.
    [<Fact>]
    let ``a stated extent is drawn whatever the data`` () =
        Assert.Equal(Some "min", extendOf (scene (ranged 0.2 0.8 |> Chart.withColorExtend ColorExtend.Min)))
        Assert.Equal(None, extendOf (scene (ranged -5.0 9.0 |> Chart.withColorExtend ColorExtend.Neither)))

    /// A shot whose third frame alone passes the bound draws the triangle in every frame.
    ///
    /// **Break:** evaluate per frame; the first frame draws none.
    [<Fact>]
    let ``a triangle is drawn in every frame of a shot if any frame clips`` () =
        let frames = [ ranged 0.2 0.8; ranged 0.1 0.9; ranged 0.0 1.5 ]
        let m = TextMeasure.approx
        let shot = Chart.arrangeOver m extent frames

        for f in frames do
            Assert.Equal(Some "max", extendOf (Chart.toSceneIn m shot f))

    /// A dropped channel draws no triangle, since nothing on the page has the end colour, and
    /// counts what it dropped.
    [<Fact>]
    let ``a dropping channel draws no triangle and counts what it dropped`` () =
        let s = scene (ranged -5.0 9.0 |> Chart.withColorOutside Drop)
        Assert.Equal(None, extendOf s)
        // 21 points from −5 to 9 K in steps of 0.7 K: only 0.6 K is inside 0 … 1 K.
        Assert.Equal<int list>([ 20 ], unmappedCounts s)

// ---- Gate 3: bins -----------------------------------------------------------------------------

module Bins =

    let private edges = [| 0.0; 1.0; 2.0; 5.0; 10.0; 20.0; 50.0 |]
    let private colours = [| "#e41a1c"; "#377eb8"; "#4daf4a"; "#984ea3"; "#ff7f00"; "#a65628" |] |> Array.map Color.ofHex

    let private probe (v: float) =
        Chart.scatterIn U.metre U.metre [| 0.0<m> |] [| 0.0<m> |]
        |> Chart.colorByIn U.metre [| v * 1.0<m> |]
        |> Chart.withColorBinsColored U.metre (edges |> Array.map (fun e -> e * 1.0<m>)) colours

    /// K3's fourteen probes, each in its bin's colour exactly, 0.99 included.
    ///
    /// **Break:** bucket through the 256-step quantiser along the bar, as a stepped ramp does;
    /// 0.99 goes to the bin from 1 to 2.
    [<Fact>]
    let ``every probe is in its bin's colour`` () =
        let probes = [| 0.5; 0.95; 0.99; 1.01; 1.05; 1.95; 2.05; 4.9; 5.1; 9.95; 10.05; 19.9; 20.1; 49.0 |]
        let expected (v: float) = colours.[edges |> Array.findIndexBack (fun e -> e <= v) |> min 5]

        let wrong =
            probes |> Array.filter (fun v -> batchColours (scene (probe v)) <> [ expected v ])

        Assert.Empty(wrong)

    /// A value on an edge is in the bin above it, and one past either end in the end bin.
    [<Fact>]
    let ``an edge belongs to the bin above it`` () =
        Assert.Equal<Color list>([ colours.[1] ], batchColours (scene (probe 1.0)))
        Assert.Equal<Color list>([ colours.[0] ], batchColours (scene (probe -3.0)))
        Assert.Equal<Color list>([ colours.[5] ], batchColours (scene (probe 50.0)))
        Assert.Equal<Color list>([ colours.[5] ], batchColours (scene (probe 80.0)))
        Assert.Equal(0, Channel.binOf edges 0.0)
        Assert.Equal(1, Channel.binOf edges 1.0)
        Assert.Equal(2, Channel.binOf edges 4.999)
        Assert.Equal(5, Channel.binOf edges 20.0)

    /// The bar's strips: their places along it, low end first.
    let private strips (node: Node) =
        let rec find (n: Node) =
            match n with
            | Annotated(sem, body) when isColorbar sem -> Some body
            | Group cs -> cs |> Array.tryPick find
            | Transform(_, c)
            | Clip(_, c)
            | Opacity(_, c)
            | Keyed(_, c)
            | Annotated(_, c) -> find c
            | _ -> None

        match find node with
        | None -> []
        | Some body ->
            collect
                (function
                | Path(segs, None, Some(Solid c), _) ->
                    let ys = segs |> Array.choose (function MoveTo p | LineTo p -> Some(float p.Y) | _ -> None)
                    Some(Array.min ys, Array.max ys, c)
                | _ -> None)
                body

    /// Six bins on a uniform bar: six strips of one length, ticked at the seven edges.
    [<Fact>]
    let ``a binned bar is one strip per bin, equally spaced, ticked at the edges`` () =
        let values = Array.init 50 (fun i -> float i * 1.0<m>)
        let t = Array.init 50 (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.metre t values
            |> Chart.colorByIn U.metre values
            |> Chart.withColorBins U.metre (edges |> Array.map (fun e -> e * 1.0<m>))

        let s = scene fig
        let bars = strips s
        Assert.Equal(6, bars.Length)
        let lengths = bars |> List.map (fun (lo, hi, _) -> hi - lo)
        // The last strip has no overlap; the others a hairline of it.
        let nominal = lengths |> List.last
        Assert.True(lengths |> List.forall (fun l -> abs (l - nominal) < 0.01 * nominal), sprintf "%A" lengths)
        Assert.Equal<string[]>([| "0"; "1"; "2"; "5"; "10"; "20"; "50" |], barTicks s)

    /// Proportional spacing gives each bin its share of the scale.
    [<Fact>]
    let ``a proportional binned bar spaces the bins by the scale`` () =
        let values = Array.init 50 (fun i -> float i * 1.0<m>)
        let t = Array.init 50 (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.metre t values
            |> Chart.colorByIn U.metre values
            |> Chart.withColorBins U.metre (edges |> Array.map (fun e -> e * 1.0<m>))
            |> Chart.withColorbarProportional

        let bars = strips (scene fig)
        let lengths = bars |> List.map (fun (lo, hi, _) -> hi - lo) |> List.toArray
        // 30 m of 50 against 1 m of 50, the hairline aside.
        Assert.InRange(lengths.[5] / lengths.[0], 28.0, 31.0)

    /// Field bands are bins at their levels: the bar is one strip per band.
    [<Fact>]
    let ``field bands draw a bar of one strip per band`` () =
        let xs = Grid.linear 0.0<m> 1.0<m> 9
        let g = ScalarGrid.sample xs xs (fun x y -> float (x + y) * 1.0<K>)
        let levels = [| 0.0<K>; 0.5<K>; 1.0<K>; 1.5<K>; 2.0<K> |]
        let fig = Field.bandsWith Theme.initial.Sequential levels U.metre U.metre U.kelvin g
        Assert.Equal(4, (strips (scene fig)).Length)

    /// Edges that do not ascend, too few, or a colour count that does not match are refused.
    [<Fact>]
    let ``bad edges are refused`` () =
        let fig = probe 1.0
        Assert.Throws<System.ArgumentException>(fun () -> Chart.withColorBins U.metre [ 1.0<m> ] fig |> ignore) |> ignore
        Assert.Throws<System.ArgumentException>(fun () -> Chart.withColorBins U.metre [ 2.0<m>; 1.0<m> ] fig |> ignore) |> ignore

        Assert.Throws<System.ArgumentException>(fun () ->
            Chart.withColorBinsColored U.metre [ 0.0<m>; 1.0<m>; 2.0<m> ] [ Color.ofHex "#000000" ] fig |> ignore)
        |> ignore

// ---- Gate 5: one scale per panel, shared scales, the bar below -----------------------------------

module Sharing =

    let private colorbars (node: Node) =
        collect (function Annotated(sem, body) when isColorbar sem -> Some body | _ -> None) node

    /// The strip's frame of each bar, in device px: the closed, unfilled, stroked rectangle.
    let private frames (node: Node) : Rect<px> list =
        colorbars node
        |> List.collect (fun body ->
            collect
                (function
                | Path(segs, Some _, None, _) when segs |> Array.exists (function ClosePath -> true | _ -> false) ->
                    let pts = segs |> Array.choose (function MoveTo p | LineTo p -> Some p | _ -> None)
                    let xs = pts |> Array.map (fun p -> float p.X * float extent.Width)
                    let ys = pts |> Array.map (fun p -> (1.0 - float p.Y) * float extent.Height)

                    Some
                        { X0 = Array.min xs * 1.0<px>
                          Y0 = Array.min ys * 1.0<px>
                          X1 = Array.max xs * 1.0<px>
                          Y1 = Array.max ys * 1.0<px> }
                | _ -> None)
                body)

    let private plots (fig: Figure) =
        let m = TextMeasure.approx
        Chart.panelsIn m (Chart.arrangeFor m extent fig) fig |> Array.map (fun v -> v.Plot)

    let private heat (scale: float) =
        let xs = Grid.linear -1.0<m> 1.0<m> 11
        let g = ScalarGrid.sample xs xs (fun x y -> scale * (float x * float x - float y) * 1.0<K>)
        Field.heatmap U.metre U.metre U.kelvin g

    /// Q2: two panels beside each other, one colour scale: one bar, its strip from the plots'
    /// top to their bottom.
    ///
    /// **Breaks:** drop the group in `prepare` (two bars); place the bar from the estimate the
    /// grid sized its track with rather than from the plots (the span is off by the gutters).
    [<Fact>]
    let ``a shared colour scale draws one bar along the group's plots`` () =
        let fig = heat 1.0 |> Chart.beside (heat 3.0) |> Chart.shareAxes |> Chart.shareColor
        let s = scene fig
        Assert.Equal(1, (colorbars s).Length)
        let frame = frames s |> List.exactlyOne
        let ps = plots fig
        Assert.Equal(2, ps.Length)
        Assert.InRange(float (frame.Y0 - (ps |> Array.map (fun r -> r.Y0) |> Array.min)), -0.01, 0.01)
        Assert.InRange(float (frame.Y1 - (ps |> Array.map (fun r -> r.Y1) |> Array.max)), -0.01, 0.01)
        // And right of both plots.
        Assert.True(frame.X0 > (ps |> Array.map (fun r -> r.X1) |> Array.max))

    /// Without `shareColor`, each panel keeps its own bar.
    [<Fact>]
    let ``panels that do not share keep a bar each`` () =
        let fig = heat 1.0 |> Chart.beside (heat 3.0)
        Assert.Equal(2, (colorbars (scene fig)).Length)

    /// The shared scale is the union: the right panel's 3× field sets the bar's top.
    [<Fact>]
    let ``a shared colour scale spans the union of the panels' domains`` () =
        let shared = heat 1.0 |> Chart.beside (heat 3.0) |> Chart.shareColor
        let alone = heat 3.0
        Assert.Equal<string[]>(barTicks (scene alone), barTicks (scene shared))

    /// A stacked pair shares one bar the height of both plots.
    [<Fact>]
    let ``a stacked group's bar spans both plots`` () =
        let fig = heat 1.0 |> Chart.above (heat 2.0) |> Chart.shareColor
        let frame = frames (scene fig) |> List.exactlyOne
        let ps = plots fig
        Assert.InRange(float (frame.Y0 - (ps |> Array.map (fun r -> r.Y0) |> Array.min)), -0.01, 0.01)
        Assert.InRange(float (frame.Y1 - (ps |> Array.map (fun r -> r.Y1) |> Array.max)), -0.01, 0.01)

    /// Two dimensions in one share are refused at the call.
    [<Fact>]
    let ``a colour share of two dimensions is refused`` () =
        let xs = Grid.linear 0.0<m> 1.0<m> 4
        let pressure = Field.heatmap U.metre U.metre U.pascal (ScalarGrid.sample xs xs (fun x _ -> float x * 1.0<Pa>))
        let e = Assert.ThrowsAny<exn>(fun () -> heat 1.0 |> Chart.beside pressure |> Chart.shareColor |> ignore)
        Assert.Contains("K", e.Message)
        Assert.Contains("Pa", e.Message)

    /// Q1's bar lies below the plot, its strip as wide as the plot times its length.
    [<Fact>]
    let ``a bar below is as wide as the plot times its length`` () =
        let fig = heat 1.0 |> Chart.withColorbarBelow |> Chart.withColorbarLength 0.8
        let s = scene fig
        let frame = frames s |> List.exactlyOne
        let plot = (plots fig).[0]
        Assert.InRange(float ((frame.X1 - frame.X0) - 0.8 * (plot.X1 - plot.X0)), -0.01, 0.01)
        Assert.InRange(float ((frame.X0 + frame.X1) / 2.0 - (plot.X0 + plot.X1) / 2.0), -0.01, 0.01)
        Assert.True(frame.Y0 > plot.Y1)
        // The plot is wider than with a bar on the right, which takes a column.
        Assert.True((plot.X1 - plot.X0) > ((plots (heat 1.0)).[0] |> fun r -> r.X1 - r.X0))

    /// A shared bar below spans the group's plots left to right.
    [<Fact>]
    let ``a shared bar below spans the group's plots`` () =
        let fig = heat 1.0 |> Chart.withColorbarBelow |> Chart.beside (heat 2.0) |> Chart.shareColor
        let frame = frames (scene fig) |> List.exactlyOne
        let ps = plots fig
        Assert.InRange(float (frame.X0 - (ps |> Array.map (fun r -> r.X0) |> Array.min)), -0.01, 0.01)
        Assert.InRange(float (frame.X1 - (ps |> Array.map (fun r -> r.X1) |> Array.max)), -0.01, 0.01)

    /// Q3: bands and binned station markers on one panel are one scale and one bar.
    [<Fact>]
    let ``bands and binned markers on one panel draw one bar`` () =
        let xs = Grid.linear 0.0<m> 1.0<m> 9
        let g = ScalarGrid.sample xs xs (fun x y -> float (x + y) * 1.0<K>)
        let levels = [| 0.0<K>; 0.5<K>; 1.0<K>; 1.5<K>; 2.0<K> |]
        let stations = [| 0.2<K>; 0.7<K>; 1.9<K> |]

        let fig =
            Field.bandsWith Theme.initial.Sequential levels U.metre U.metre U.kelvin g
            |> Chart.addScatterIn U.metre U.metre [| 0.1<m>; 0.5<m>; 0.9<m> |] [| 0.1<m>; 0.5<m>; 0.9<m> |]
            |> Chart.colorByIn U.kelvin stations
            |> Chart.withColorBins U.kelvin levels

        let s = scene fig
        Assert.Equal(1, (colorbars s).Length)
        Assert.Equal<string[]>([| "0.0"; "0.5"; "1.0"; "1.5"; "2.0" |], barTicks s)

    /// A kelvin and a pascal channel on one panel are refused when it is drawn, both units and
    /// both layers named.
    [<Fact>]
    let ``two colour dimensions on one panel are refused`` () =
        let t = [| 0.0<s>; 1.0<s> |]

        let fig =
            Chart.scatterIn U.second U.metre t [| 0.0<m>; 1.0<m> |]
            |> Chart.colorByIn U.kelvin [| 1.0<K>; 2.0<K> |]
            |> Chart.addScatterIn U.second U.metre t [| 1.0<m>; 0.0<m> |]
            |> Chart.colorByIn U.pascal [| 1.0<Pa>; 2.0<Pa> |]

        let e = Assert.ThrowsAny<exn>(fun () -> scene fig |> ignore)
        Assert.Contains("layer 0", e.Message)
        Assert.Contains("layer 1", e.Message)
        Assert.Contains("Pa", e.Message)

    /// Two channels of one dimension on one panel are one scale over their union: a kelvin and a
    /// Celsius channel draw one bar in kelvin.
    [<Fact>]
    let ``two channels of one dimension on one panel are one scale`` () =
        let t = [| 0.0<s>; 1.0<s> |]

        let fig =
            Chart.scatterIn U.second U.metre t [| 0.0<m>; 1.0<m> |]
            |> Chart.colorByIn U.kelvin [| 273.15<K>; 283.15<K> |]
            |> Chart.addScatterIn U.second U.metre t [| 1.0<m>; 0.0<m> |]
            |> Chart.colorByIn U.degreeCelsius [| 10.0<degC>; 30.0<degC> |]

        let s = scene fig
        Assert.Equal(1, (colorbars s).Length)
        Assert.Equal("T [K]", (colorbarSemantics s).Value.Label)
        // The union runs to 30 °C, 303.15 K.
        Assert.Contains("300", barTicks s)

// ---- Gate 6: ramps ----------------------------------------------------------------------------

module Ramps =

    /// Every sequential ramp passes the jet test.
    ///
    /// **Break:** append a stop to inferno that turns back down; the validator fails it.
    [<Fact>]
    let ``every sequential ramp is monotone in lightness`` () =
        for r in Palette.sequential do
            Assert.True(Palette.isLightnessMonotone 0.005 r, r.Name)

        let broken = { Palette.inferno with Stops = Array.append (Palette.inferno.Stops |> Array.map (fun (p, c) -> p * 0.9, c)) [| 1.0, Color.ofHex "#202020" |] }
        Assert.False(Palette.isLightnessMonotone 0.005 broken)

    /// Both new diverging ramps are symmetric in lightness about the middle, to ΔL 0.015. They
    /// are quoted tables, not built: RdBu's ends differ by 0.014 in Oklab L and cool-warm's arms
    /// by up to 0.012, so a tighter bound would fail the published data rather than a defect.
    [<Fact>]
    let ``the new diverging ramps are symmetric in lightness`` () =
        for r in [ Palette.redBlue; Palette.coolWarm ] do
            for i in 0..32 do
                let t = float i / 64.0
                let a = (Color.toOklab (Ramp.at r t)).L
                let b = (Color.toOklab (Ramp.at r (1.0 - t))).L
                Assert.True(abs (a - b) <= 0.015, sprintf "%s at %g: %g against %g" r.Name t a b)

    /// The cyclic ramp comes back to where it starts, is symmetric in lightness, and is darkest
    /// at the middle; a sequential one is not cyclic.
    [<Fact>]
    let ``the cyclic ramp is cyclic`` () =
        Assert.True(Palette.isCyclic Palette.cyclic)
        Assert.False(Palette.isCyclic Palette.viridis)
        let l (t: float) = (Color.toOklab (Ramp.at Palette.cyclic t)).L

        for i in 0..32 do
            let t = float i / 64.0
            Assert.True(abs (l t - l (1.0 - t)) <= 0.005)

        Assert.True(l 0.5 < l 0.25 && l 0.25 < l 0.0)

// ---- Gate 7: edges, hollow marks, seven shapes --------------------------------------------------

module Marks =

    let private newShapes = [ MarkStar; MarkPentagon; MarkHexagon; MarkTriangleLeft; MarkTriangleRight; MarkVLine; MarkHLine ]

    let private allShapes =
        [ MarkCircle; MarkSquare; MarkDiamond; MarkTriangleUp; MarkTriangleDown; MarkCross; MarkPlus ] @ newShapes

    /// Each new outline's vertices reach the circle of radius `size / 2` and none passes it.
    [<Fact>]
    let ``the new outlines stand on the mark's circle`` () =
        for shape in newShapes do
            let pts = (MarkerOutline.points shape 20.0).Value
            let reach = pts |> Array.map (fun (x, y) -> sqrt (x * x + y * y)) |> Array.max
            // The bars' corners are past the circle by their half-thickness; their length is on it.
            let along = pts |> Array.map (fun (x, y) -> max (abs x) (abs y)) |> Array.max
            Assert.InRange(along, 10.0 - 1e-9, 10.0 + 1e-9)

            if shape <> MarkVLine && shape <> MarkHLine then
                Assert.InRange(reach, 10.0 - 1e-9, 10.0 + 1e-9)

    /// In Skia's raster, each new shape's ink fills the box its outline gives, to a pixel.
    [<Fact>]
    let ``each new shape is drawn the size of its outline`` () =
        let surface: Extent<px> = { Width = 200.0<px>; Height = 200.0<px> }

        for shape in newShapes do
            let node =
                Markers
                    { Points = [| { X = 0.5<nd>; Y = 0.5<nd> } |]
                      Shape = shape
                      Size = 120.0<px>
                      Fill = Some(Solid(Color.rgb 0.0 0.0 0.0))
                      Stroke = None }

            use bitmap = SkiaSharp.SKBitmap.Decode(SkiaBackend.renderPng surface node)
            use image = bitmap.Copy SkiaSharp.SKColorType.Rgba8888
            let rgba = image.Bytes
            let mutable x0, x1, y0, y1 = image.Width, -1, image.Height, -1

            for y in 0 .. image.Height - 1 do
                for x in 0 .. image.Width - 1 do
                    let k = (y * image.Width + x) * 4

                    // Any darkening of the page: a star's 36-degree points end in pixels less than
                    // half covered.
                    if rgba.[k] < 245uy then
                        x0 <- min x0 x
                        x1 <- max x1 x
                        y0 <- min y0 y
                        y1 <- max y1 y

            let pts = (MarkerOutline.points shape 120.0).Value
            let w = (pts |> Array.map fst |> Array.max) - (pts |> Array.map fst |> Array.min)
            let h = (pts |> Array.map snd |> Array.max) - (pts |> Array.map snd |> Array.min)
            Assert.True(abs (float (x1 - x0 + 1) - w) <= 2.5 && abs (float (y1 - y0 + 1) - h) <= 2.5, sprintf "%A: %d x %d against %.1f x %.1f" shape (x1 - x0 + 1) (y1 - y0 + 1) w h)

    /// All fourteen shapes survive the wire. A scene of the first seven is written as format
    /// version 1, byte for byte what it was; one with a new shape as version 2.
    ///
    /// **Break:** write `MarkStar` as byte 0; it comes back a circle.
    [<Fact>]
    let ``every shape survives the wire, and the version is the one the scene needs`` () =
        let batch (shape: MarkerShape) =
            Markers
                { Points = [| { X = 0.5<nd>; Y = 0.5<nd> } |]
                  Shape = shape
                  Size = 8.0<px>
                  Fill = Some(Solid(Color.rgb 0.2 0.3 0.4))
                  Stroke = None }

        for shape in allShapes do
            match Wire.decode (Wire.encode (batch shape)) with
            | Ok n -> Assert.True((n = batch shape), sprintf "%A did not survive" shape)
            | Error e -> failwith e

        let version (bytes: byte[]) = int bytes.[4] ||| (int bytes.[5] <<< 8)
        Assert.Equal(1, version (Wire.encode (batch MarkPlus)))
        Assert.Equal(2, version (Wire.encode (Group [| batch MarkPlus; batch MarkHexagon |])))

    /// Q4: white bars with a black edge are visible, and so is their legend swatch.
    ///
    /// **Break:** stroke the edge in the bar's colour; the bars are white on white again.
    [<Fact>]
    let ``an edge outlines bars and their swatch`` () =
        let black = Color.rgb 0.0 0.0 0.0

        let fig =
            Chart.Category.barIn U.metre [| "a"; "b"; "c" |] [| 1.0<m>; 2.0<m>; 3.0<m> |]
            |> Chart.withStyle (fun st -> { st with Color = Color.rgb 1.0 1.0 1.0 })
            |> Chart.withName "measured"
            |> Chart.withEdge black 1.0<px>

        let blackOutlines =
            collect
                (function
                | Path(_, Some st, Some _, _) when st.Paint = Solid black -> Some()
                | _ -> None)
                (scene fig)

        // The bars, and the legend's swatch.
        Assert.True(blackOutlines.Length >= 2, sprintf "%d outlined fills" blackOutlines.Length)

    /// A hollow scatter has no fill and an outline in its colour; its swatch likewise.
    [<Fact>]
    let ``a hollow scatter is outlines only`` () =
        let fig =
            Chart.scatterIn U.second U.metre [| 0.0<s>; 1.0<s> |] [| 0.0<m>; 1.0<m> |]
            |> Chart.withName "open"
            |> Chart.withMarker MarkPentagon
            |> Chart.withHollow

        let batches = collect (function Markers b -> Some b | _ -> None) (scene fig)
        Assert.True(batches.Length >= 2)
        Assert.True(batches |> List.forall (fun b -> b.Fill.IsNone && b.Stroke.IsSome))
        Assert.True(batches |> List.forall (fun b -> b.Shape = MarkPentagon))

// ---- Gate 8: grouped, stacked and horizontal bars; bar labels -------------------------------------

module Bars =

    /// Every filled closed path in the scene with its fill colour: the bars, the swatches.
    let private rects (node: Node) =
        collect
            (function
            // Outlined: the bars, not the legend's swatches.
            | Path(segs, Some _, Some(Solid c), _) when segs |> Array.exists (function ClosePath -> true | _ -> false) ->
                let pts = segs |> Array.choose (function MoveTo p | LineTo p -> Some p | _ -> None)
                let n = pts.Length / 4

                Some(
                    c,
                    [| for k in 0 .. n - 1 do
                           let q = pts.[4 * k .. 4 * k + 3]
                           let xs = q |> Array.map (fun p -> float p.X)
                           let ys = q |> Array.map (fun p -> float p.Y)
                           yield (Array.min xs + Array.max xs) / 2.0, Array.min ys, Array.max ys |]
                )
            | _ -> None)
            node

    let private view (fig: Figure) =
        let m = TextMeasure.approx
        (Chart.panelsIn m (Chart.arrangeFor m extent fig) fig).[0]

    let private keys = [| "Si"; "Si"; "Ge"; "Ge"; "GaAs"; "GaAs" |]
    let private groups = [| "300 K"; "77 K"; "300 K"; "77 K"; "300 K"; "77 K" |]
    let private gaps = [| 1.12; 1.17; 0.66; 0.74; 1.42; 1.51 |] |> Array.map (fun v -> v * 1.0<J>)

    /// The x centres of the bars a colour draws, sorted.
    let private centres (colour: Color) (node: Node) =
        rects node |> List.filter (fun (c, _) -> c = colour) |> List.collect (fun (_, bars) -> [ for (x, _, _) in bars -> x ]) |> List.sort

    /// Q4: grouped bars side by side, and a missing (key, group) leaves its slot empty: the other
    /// bars stand where they stood in the full figure.
    ///
    /// **Break:** compute the slot from the groups present at the key; Ge's 300 K bar moves to
    /// the band's middle.
    [<Fact>]
    let ``a missing group leaves its slot empty`` () =
        let full = Chart.Category.barsByIn U.joule keys groups gaps
        let gapped = Chart.Category.barsByIn U.joule (Array.removeAt 3 keys) (Array.removeAt 3 groups) (Array.removeAt 3 gaps)
        let s, s' = scene full, scene gapped
        // The groups' colours, in the order their layers were drawn.
        let colours = rects s |> List.map fst |> List.distinct
        Assert.Equal(2, colours.Length)
        let warm, cold = colours.[0], colours.[1]
        Assert.Equal<float list>(centres warm s, centres warm s')
        Assert.Equal(3, (centres cold s).Length)
        Assert.Equal(2, (centres cold s').Length)
        // The two groups are side by side, not on top of each other.
        Assert.True(List.forall2 (fun a b -> b > a) (centres warm s) (centres cold s))

    /// A stack reaches the y domain's top, and negative parts go down from zero.
    ///
    /// **Break:** take the y domain from the parts rather than the sums; the top is clipped.
    [<Fact>]
    let ``a stack is inside the y domain, negative parts below zero`` () =
        let values = [| 3.0; 4.0; -2.0; 1.0; 2.0; -1.0 |] |> Array.map (fun v -> v * 1.0<J>)
        let fig = Chart.Category.stackedByIn U.joule keys [| "a"; "b"; "c"; "a"; "b"; "c" |] values
        let v = view fig
        let lo, hi = v.Y.Domain
        Assert.True(hi >= 7.0, sprintf "top %g" hi)
        Assert.True(lo <= -2.0, sprintf "bottom %g" lo)

    /// Stacked bars list their groups top-down in the legend.
    [<Fact>]
    let ``a stack's legend reads top-down`` () =
        let fig = Chart.Category.stackedByIn U.joule [| "x"; "x"; "x" |] [| "bottom"; "middle"; "top" |] [| 1.0<J>; 1.0<J>; 1.0<J> |]
        let labels = textsUnder (fun sem -> sem.Role = RoleLegend) (scene fig)
        Assert.Equal<string[]>([| "top"; "middle"; "bottom" |], labels)

    /// Q5: a horizontal bar panel titles its value axis by its quantity, and draws it along the
    /// bottom.
    [<Fact>]
    let ``a horizontal panel titles its value axis by its quantity`` () =
        let fig = Chart.Category.barIn U.second [| "a"; "bb" |] [| 1.0<s>; 2.0<s> |] |> Chart.horizontal
        let bottom = textsUnder (isAxisOn "bottom") (scene fig)
        Assert.Contains("t [s]", bottom)

    /// Bar labels in the text colour, above a rising bar and below a falling one.
    [<Fact>]
    let ``bar labels are written in the text colour`` () =
        let fig =
            Chart.Category.barIn U.joule [| "a"; "b" |] [| 2.5<J>; -1.0<J> |]
            |> Chart.addBarLabels (FormatFixed 1)

        let runs = collect (function Text r -> Some r | _ -> None) (scene fig)
        let labels = runs |> List.filter (fun r -> r.Text = "2.5" || r.Text = "-1.0")
        Assert.Equal(2, labels.Length)
        Assert.True(labels |> List.forall (fun r -> r.Paint = Solid Theme.initial.Foreground))
        let up = labels |> List.find (fun r -> r.Text = "2.5")
        let down = labels |> List.find (fun r -> r.Text = "-1.0")
        Assert.Equal(BaselineAlphabetic, up.Baseline)
        Assert.Equal(BaselineHanging, down.Baseline)

    /// Grouped error bars stand on their bars' slots.
    [<Fact>]
    let ``grouped error bars stand on their bars`` () =
        let errors = gaps |> Array.map (fun g -> g * 0.05)

        let fig =
            Chart.Category.barsByIn U.joule keys groups gaps
            |> Chart.Category.addErrorbarsByIn U.joule keys groups gaps errors

        let s = scene fig
        let warm = rects s |> List.map fst |> List.head

        let errorXs =
            collect
                (function
                | Path(segs, Some st, None, _) when st.Paint = Solid Theme.initial.Foreground ->
                    Some(segs |> Array.choose (function MoveTo p -> Some(float p.X) | _ -> None))
                | _ -> None)
                s
            |> Array.concat

        for x in centres warm s do
            Assert.True(errorXs |> Array.exists (fun e -> abs (e - x) < 1e-6), sprintf "no error bar at %g among %A" x errorXs)

    let private layerOf (fig: Figure) = fig.Panels.[fig.Panels.Length - 1].Layers

    /// Q4: an edge on every group of grouped bars, and none on the error bars added after.
    [<Fact>]
    let ``onLayers reaches every group and not a layer added later`` () =
        let fig =
            Chart.Category.barsByIn U.joule keys groups gaps
            |> Chart.onLayers (Chart.withEdge Palette.black 0.8<px>)
            |> Chart.Category.addErrorbarsByIn U.joule keys groups gaps (gaps |> Array.map (fun g -> g * 0.05))

        let layers = layerOf fig
        Assert.Equal<string[]>([| "300 K"; "77 K" |], layers.[.. 1] |> Array.map (fun l -> l.Name))
        Assert.True(layers.[.. 1] |> Array.forall (fun l -> l.Style.Edge = Some Palette.black))
        Assert.True(layers.[2..] |> Array.forall (fun l -> l.Style.Edge = None))

    /// Q4: bar labels on the first group stand just after it, and write that group's values.
    [<Fact>]
    let ``onLayer labels a group that is not the last`` () =
        let fig =
            Chart.Category.barsByIn U.joule keys groups gaps
            |> Chart.onLayer "300 K" (Chart.addBarLabels (FormatFixed 2))

        let layers = layerOf fig
        Assert.Equal(4, layers.Length)
        Assert.Equal("300 K", layers.[0].Name)
        Assert.Equal("77 K", layers.[3].Name)

        let labels = collect (function Text r -> Some r.Text | _ -> None) (scene fig)

        for v in [| "1.12"; "0.66"; "1.42" |] do
            Assert.Contains(v, labels)

        for v in [| "1.17"; "0.74"; "1.51" |] do
            Assert.DoesNotContain(v, labels)

    /// A verb on one group leaves the others as they were.
    [<Fact>]
    let ``onLayer leaves the other groups alone`` () =
        let plain = Chart.Category.barsByIn U.joule keys groups gaps
        let fig = plain |> Chart.onLayer "300 K" Chart.withHollow
        let layers = layerOf fig
        Assert.True(layers.[0].Style.Hollow)
        Assert.Equal((layerOf plain).[1], layers.[1])

    /// Labels on every part of a stack, each part's own height.
    [<Fact>]
    let ``onLayers labels every part of a stack`` () =
        let fig =
            Chart.Category.stackedByIn U.joule [| "x"; "x"; "x" |] [| "a"; "b"; "c" |] [| 1.0<J>; 2.0<J>; 4.0<J> |]
            |> Chart.onLayers (Chart.addBarLabels (FormatFixed 1))

        let labels = collect (function Text r -> Some r.Text | _ -> None) (scene fig)

        for v in [| "1.0"; "2.0"; "4.0" |] do
            Assert.Contains(v, labels)

        Assert.Equal(9, (layerOf fig).Length)

    /// Labels on every group leave each group's name its own, so a group is still found by it.
    [<Fact>]
    let ``a group is found by name after every group is labelled`` () =
        let fig =
            Chart.Category.barsByIn U.joule keys groups gaps
            |> Chart.onLayers (Chart.addBarLabels FormatAuto)
            |> Chart.onLayer "77 K" Chart.withHollow

        let named = layerOf fig |> Array.filter (fun l -> l.Name <> "")
        Assert.Equal<string[]>([| "300 K"; "77 K" |], named |> Array.map (fun l -> l.Name))
        Assert.True(named.[1].Style.Hollow)

    /// A name that is no layer's is refused, naming the ones there are.
    [<Fact>]
    let ``onLayer refuses an unknown name and lists the names`` () =
        let fig = Chart.Category.barsByIn U.joule keys groups gaps
        let e = Assert.Throws<System.ArgumentException>(fun () -> Chart.onLayer "4 K" Chart.withHollow fig |> ignore)
        Assert.Contains("'4 K'", e.Message)
        Assert.Contains("'300 K', '77 K'", e.Message)

    /// A verb that adds a panel is not one for a layer.
    [<Fact>]
    let ``onLayer refuses a verb that adds a panel`` () =
        let fig = Chart.Category.barsByIn U.joule keys groups gaps
        let other = Chart.Category.barIn U.joule [| "a" |] [| 1.0<J> |]
        Assert.Throws<System.ArgumentException>(fun () -> Chart.onLayer "77 K" (Chart.beside other) fig |> ignore) |> ignore

// ---- Gate 9: hatching -------------------------------------------------------------------------

module Hatching =

    let private white = Color.rgb 1.0 1.0 1.0
    let private black = Color.rgb 0.0 0.0 0.0
    let private diagonal = { Hatch.ofPattern HatchPattern.Diagonal with Color = Some black }

    let private bars () =
        Chart.Category.barIn U.joule [| "a"; "b"; "c" |] [| 1.0<J>; 2.0<J>; 3.0<J> |]
        |> Chart.withStyle (fun st -> { st with Color = white })
        |> Chart.withName "hatched"
        |> Chart.withHatch diagonal

    let private clips (node: Node) = collect (function Clip(segs, body) -> Some(segs, body) | _ -> None) node

    /// The bars are hatched under a clip of their outline, and so is their legend swatch.
    [<Fact>]
    let ``hatched bars and their swatch are clipped lines`` () =
        let s = scene (bars ())
        let hatched = clips s |> List.filter (fun (_, body) -> collect (function Path(_, Some st, None, _) when st.Paint = Solid black -> Some() | _ -> None) body |> List.isEmpty |> not)
        // The bars' and the swatch's.
        Assert.True(hatched.Length >= 2, sprintf "%d hatched clips" hatched.Length)
        let svg = SvgBackend.render extent s
        Assert.Contains("clip-path", svg)
        let tex = TikzBackend.render extent s
        Assert.Contains("\\clip", tex)

    /// In Skia's raster no hatch ink lands outside the bars: a dark pixel is inside a bar's box or
    /// on its edge.
    [<Fact>]
    let ``the hatch stays inside the bars`` () =
        let fig = bars () |> Chart.withLegend LegendNone |> Chart.withAxesLook AxisHidden
        let m = TextMeasure.approx
        let view = (Chart.panelsIn m (Chart.arrangeFor m extent fig) fig).[0]
        let png = SkiaBackend.renderPng extent (Chart.toScene extent fig)
        use bitmap = SkiaSharp.SKBitmap.Decode png
        use image = bitmap.Copy SkiaSharp.SKColorType.Rgba8888
        let rgba = image.Bytes
        // The bars' boxes in px, from their x positions 0, 1, 2 and heights.
        let boxOf (i: int) (h: float) =
            let half = 0.35
            let x0 = view.Plot.X0 + (view.Plot.X1 - view.Plot.X0) * float (view.X.Project(float i - half))
            let x1 = view.Plot.X0 + (view.Plot.X1 - view.Plot.X0) * float (view.X.Project(float i + half))
            let y0 = view.Plot.Y1 - (view.Plot.Y1 - view.Plot.Y0) * float (view.Y.Project h)
            let y1 = view.Plot.Y1 - (view.Plot.Y1 - view.Plot.Y0) * float (view.Y.Project 0.0)
            float x0 - 2.0, float x1 + 2.0, float y0 - 2.0, float y1 + 2.0

        let boxes = [ boxOf 0 1.0; boxOf 1 2.0; boxOf 2 3.0 ]
        let mutable outside = 0
        let mutable inside = 0

        for y in 0 .. image.Height - 1 do
            for x in 0 .. image.Width - 1 do
                let k = (y * image.Width + x) * 4

                if rgba.[k] < 100uy then
                    let fx, fy = float x + 0.5, float y + 0.5
                    if boxes |> List.exists (fun (x0, x1, y0, y1) -> fx >= x0 && fx <= x1 && fy >= y0 && fy <= y1) then inside <- inside + 1 else outside <- outside + 1

        Assert.True(inside > 100, sprintf "%d dark pixels in the bars" inside)
        Assert.Equal(0, outside)

    /// A stack's two hatched parts draw one hatch: their lines are on one family of lines, so they
    /// meet across the seam.
    ///
    /// **Break:** anchor the hatch to each mark's box; the upper part's lines are offset.
    [<Fact>]
    let ``a hatched stack's parts share their lines`` () =
        let fig =
            Chart.Category.stackedByIn U.joule [| "x"; "x" |] [| "low"; "high" |] [| 1.3<J>; 1.7<J> |]
            |> Chart.withHatch diagonal
            |> Chart.withStyle (fun st -> { st with Hatch = Some diagonal })

        // Hatch every layer: the stack is two.
        let fig =
            { fig with
                Panels = fig.Panels |> Array.map (fun p -> { p with Layers = p.Layers |> Array.map (fun l -> { l with Style = { l.Style with Hatch = Some diagonal } }) }) }

        let m = TextMeasure.approx
        let fig = fig |> Chart.withLegend LegendNone
        let view = (Chart.panelsIn m (Chart.arrangeFor m extent fig) fig).[0]
        let w = float (view.Plot.X1 - view.Plot.X0)
        let h = float (view.Plot.Y1 - view.Plot.Y0)
        let step = 6.0 * sqrt 2.0

        let innermost = clips (scene fig) |> List.filter (fun (_, body) -> (clips body).IsEmpty)

        let phases =
            innermost
            |> List.map (fun (_, body) ->
                collect
                    (function
                    | Path(segs, Some st, None, _) when st.Paint = Solid black ->
                        Some(segs |> Array.choose (function MoveTo p -> Some((float p.X * w + (1.0 - float p.Y) * h) / step) | _ -> None))
                    | _ -> None)
                    body
                |> Array.concat)
            |> List.filter (fun cs -> cs.Length > 0)
            |> List.map (fun cs -> cs |> Array.map (fun c -> c - round c) |> Array.average)

        Assert.Equal(2, phases.Length)
        Assert.True(abs (phases.[0] - phases.[1]) < 1e-6, sprintf "%A" phases)

    /// `hatchByKey` gives each level its own pattern, and the legend an entry per level.
    [<Fact>]
    let ``hatch by key gives each level its pattern`` () =
        let fig =
            Chart.Category.barIn U.joule [| "a"; "b"; "c" |] [| 1.0<J>; 2.0<J>; 3.0<J> |]
            |> Chart.hatchByKey [| "a"; "b"; "c" |]

        let s = scene fig
        Assert.True((clips s).Length >= 3)
        let legend = textsUnder (fun sem -> sem.Role = RoleLegend) s
        Assert.Equal<string[]>([| "a"; "b"; "c" |], legend)

    /// `hollowByKey` leaves every other level open, and beside `colorByKey` on the same keys the
    /// legend has one entry per level, not one per channel.
    ///
    /// **Break:** restyle `HollowByLevel` as `Hollow = true` for every level; level a is open.
    [<Fact>]
    let ``hollow by key opens every other level, one legend entry each`` () =
        let keys = [| "a"; "a"; "a"; "b"; "b"; "c"; "c"; "c"; "c" |]
        let x = Array.init keys.Length (fun i -> float i * 1.0<s>)

        let fig =
            Chart.scatterIn U.second U.second x x
            |> Chart.colorByKey keys
            |> Chart.hollowByKey keys

        let s = scene fig

        let rec markers (n: Node) : MarkerBatch list =
            match n with
            | Markers m -> [ m ]
            | Group ns -> ns |> Array.toList |> List.collect markers
            | Transform(_, c)
            | Clip(_, c)
            | Keyed(_, c)
            | Annotated(_, c)
            | Opacity(_, c) -> markers c
            | _ -> []

        let filledWith (n: int) =
            markers s |> List.filter (fun m -> m.Points.Length = n) |> List.map (fun m -> m.Fill.IsSome)

        Assert.Equal<bool list>([ true ], filledWith 3)
        Assert.Equal<bool list>([ false ], filledWith 2)
        Assert.Equal<bool list>([ true ], filledWith 4)
        Assert.Equal<string[]>([| "a"; "b"; "c" |], textsUnder (fun sem -> sem.Role = RoleLegend) s)

// ---- Gate 10: contour labels ------------------------------------------------------------------

module ContourLabels =

    let private xs = Grid.linear -1.0<m> 1.0<m> 61
    let private g = ScalarGrid.sample xs xs (fun x y -> 0.03 * exp (-(float x * float x + float y * float y) / 0.4) * 1.0<m>)

    let private labelled () =
        Field.contoursAt [ 0.005<m>; 0.01<m>; 0.02<m>; 0.025<m> ] U.metre U.metre g |> Field.withContourLabels U.metre

    /// The label runs and the contour paths, both in the plot's px (y down).
    let private parts (fig: Figure) =
        let m = TextMeasure.approx
        let view = (Chart.panelsIn m (Chart.arrangeFor m extent fig) fig).[0]
        let s = scene fig
        // A field's marks are in its panel's own space, the plot rectangle.
        let w, h = float (view.Plot.X1 - view.Plot.X0), float (view.Plot.Y1 - view.Plot.Y0)
        let toPx (p: Vec2<nd>) = float view.Plot.X0 + float p.X * w, float view.Plot.Y0 + (1.0 - float p.Y) * h
        let runs = collect (function Text r when r.Text.EndsWith " mm" -> Some r | _ -> None) s

        // The contours, in the foreground; not the gridlines, which run under everything.
        let lines =
            collect
                (function
                | Path(segs, Some st, None, _) when st.Paint = Solid Theme.initial.Foreground ->
                    // One polyline per `MoveTo`: a cut line is several.
                    let runs = ResizeArray<ResizeArray<float * float>>()

                    for seg in segs do
                        match seg with
                        | MoveTo p ->
                            runs.Add(ResizeArray())
                            runs.[runs.Count - 1].Add(toPx p)
                        | LineTo p -> runs.[runs.Count - 1].Add(toPx p)
                        | _ -> ()

                    Some(runs |> Seq.map (fun r -> r.ToArray()) |> Seq.toList)
                | _ -> None)
                s
            |> List.concat

        view, runs, lines, toPx

    /// Q3: the levels are written in millimetres, one label per closed line.
    [<Fact>]
    let ``contour labels are written in the levels' unit and prefix`` () =
        let _, runs, _, _ = parts (labelled ())
        let texts = runs |> List.map (fun r -> r.Text) |> List.sort
        Assert.Equal<string list>([ "10 mm"; "20 mm"; "25 mm"; "5 mm" ], texts)

    /// No two labels closer than a label's width, and no contour drawn inside a label's box.
    ///
    /// **Break:** skip the cut; the lines run through the labels.
    [<Fact>]
    let ``no line is drawn through a label`` () =
        let _, runs, lines, toPx = parts (labelled ())
        let m = TextMeasure.approx

        let boxes =
            runs
            |> List.map (fun r ->
                let cx, cy = toPx r.At
                let metrics = m.Measure r.Font r.Text
                let a = float r.Rotation
                // Along the text and across it, y down.
                cx, cy, cos a, -(sin a), float metrics.Advance / 2.0, float (metrics.Ascent + metrics.Descent) / 2.0)

        for (ax, ay, _, _, ha, _) in boxes do
            for (bx, by, _, _, hb, _) in boxes do
                if (ax, ay) <> (bx, by) then
                    Assert.True(sqrt ((ax - bx) ** 2.0 + (ay - by) ** 2.0) >= ha + hb, "two labels overlap")

        let inside (x: float) (y: float) =
            boxes
            |> List.exists (fun (cx, cy, ux, uy, hl, hh) ->
                let dx, dy = x - cx, y - cy
                abs (dx * ux + dy * uy) < hl - 0.5 && abs (-dx * uy + dy * ux) < hh - 0.5)

        // Every line, sampled every half pixel.
        for line in lines do
            for k in 0 .. line.Length - 2 do
                let (x0, y0), (x1, y1) = line.[k], line.[k + 1]
                let n = max 1 (int (sqrt ((x1 - x0) ** 2.0 + (y1 - y0) ** 2.0) * 2.0))

                for j in 0..n do
                    let t = float j / float n
                    let x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
                    Assert.False(inside x y, sprintf "a line runs through a label at %.2f, %.2f" x y)

    /// Every label stands inside the plot, upright.
    [<Fact>]
    let ``labels stand inside the plot, upright`` () =
        let view, runs, _, toPx = parts (labelled ())

        for r in runs do
            let x, y = toPx r.At
            Assert.True(x > float view.Plot.X0 && x < float view.Plot.X1 && y > float view.Plot.Y0 && y < float view.Plot.Y1)
            Assert.True(abs (float r.Rotation) <= System.Math.PI / 2.0 + 1e-9)

    /// A stated format writes the numbers its way, in the same unit.
    [<Fact>]
    let ``a label format writes the numbers its way`` () =
        let _, runs, _, _ = parts (labelled () |> Field.withContourLabelFormat (FormatFixed 1))
        Assert.Contains("5.0 mm", runs |> List.map (fun r -> r.Text))

    /// A field mark compares structurally, as in 1.0, a labelled one by the texts it writes.
    [<Fact>]
    let ``a labelled contour mark keeps FieldMark comparable`` () =
        let labels texts unit =
            { Texts = texts; Unit = U.erase unit; Format = FormatAuto }

        let a = FieldContoursLabelled([| 1.0 |], labels [| "1 mm" |] U.metre)
        let b = FieldContoursLabelled([| 1.0 |], labels [| "1 mm" |] U.metre)
        let c = FieldContoursLabelled([| 1.0 |], labels [| "2 mm" |] U.metre)
        Assert.Equal(a, b)
        Assert.Equal(0, compare a b)
        Assert.True(compare a c < 0)
        Assert.Equal(4, Set.ofList [ a; b; c; FieldContours [| 1.0 |]; FieldDirections ] |> Set.count)
