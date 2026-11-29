namespace Marey

/// **The key a continuous colour channel gets, and why it is not a legend entry.**
///
/// A legend *enumerates*: `n` rows, each a name beside a swatch. A colorbar *maps*: a domain along
/// a strip, read by position. Quantisation makes that split unavoidable rather than stylistic — a
/// continuous colour channel is 256 quantised steps, and enumerating 256 rows is not a legend. So
/// this is a sibling of `Legend`, sharing the theme, the placement and `Layout`, and sharing with
/// it the fact that neither is an IR node.
///
/// ### Three things this module does not do, and each is a decision
///
/// **It never emits a gradient.** The obvious implementation is one rect with a
/// `LinearGradient` fill, and run through the TikZ backend's own capabilities that rect comes
/// out as a single flat `#23908c` block: `Gradients = false`, so `Degrade.forCaps` collapses
/// the ramp to its Oklab midpoint. Valid TeX, clean golden diff, no colorbar — a valid
/// document with no visible ink. The bar is strips, and the strips come from the same
/// `Channel.stepMidpoint` the marks do, so the bar and the data cannot disagree.
///
/// **It does not label itself.** Ticks, values, prefix and title are `Axes.compile`'s, against
/// the strip as its panel. A colour channel over `float<K>` prints `T [K]` with nothing
/// configured, which is the units' payoff arriving in a third place after the axis and the legend.
///
/// **It does not choose where it goes.** `Figure` gives it a `Track.Content` column and hands
/// it the rect. `Legend.fs` records that outside placement is hard because it
/// changes the panel's width and the tick plan has to be recomputed against it; that objection
/// does not transfer here, because a colorbar's width is its strip, its labels and its title —
/// none of which depends on the plot's width, since its axis runs vertically while the track it
/// adds is horizontal.
[<RequireQualifiedAccess>]
module internal Colorbar =

    /// What of the bar's axis is drawn: what the colour axis's look and minor ticks say.
    type Shown =
        { Ticks: bool
          Labels: bool
          Title: bool
          Minor: bool }

    /// Everything drawn, minor ticks aside: the bar with nothing configured.
    let shownAll =
        { Ticks = true
          Labels = true
          Title = true
          Minor = false }

    /// The axis side the bar's ticks hang on: right of an upright bar, under a lying one.
    let sideOf (below: bool) = if below then AxisBottom else AxisRight

    /// The strip, the gap, the tick labels and the title, across the bar: its width when it
    /// stands on the right, its height when it lies below. Measured with the axis compiler's own
    /// helpers, so a colorbar's labels are budgeted by the code that budgets an axis's. What is not
    /// drawn takes no room. The strip's thickness is the theme's `ColorbarWidth`.
    let measureSide (m: ITextMeasurer) (theme: Theme) (below: bool) (shown: Shown) (spec: AxisSpec) (plan: TickPlan) : float<px> =
        let side = sideOf below

        theme.ColorbarWidth
        + (if shown.Labels then theme.LabelGap + Axes.tickExtentWith TickOut m theme side spec plan
           elif shown.Ticks then theme.TickLength
           else 0.0<px>)
        + (if shown.Title then Axes.titleExtent m theme spec.Title else 0.0<px>)

    /// `measureSide` for a bar on the right.
    let measure (m: ITextMeasurer) (theme: Theme) (shown: Shown) (spec: AxisSpec) (plan: TickPlan) : float<px> =
        measureSide m theme false shown spec plan

    /// The quantity name a colour channel puts in front of its unit.
    ///
    /// The same dimension table an axis uses, minus its positional fallback: an unnamed kelvin
    /// channel is `T`, and an unnamed channel of no recognised dimension is nameless rather
    /// than being called `y`. A colorbar is not a y axis and must not claim to be one.
    let labelOf (label: string) (packed: PackedScale) =
        if not (System.String.IsNullOrEmpty label) then
            label
        else
            match Axes.defaultLabelFor AxisRight (Axes.angleOf packed) (Axes.dimOf packed) with
            | "y" -> ""
            | l -> l

    /// **What the strip is painted with**: a ramp, in as many strips as the bar has device
    /// pixels up to the quantiser's 256, or bins, one strip each between bar positions.
    [<NoComparison>]
    type Fill =
        | RampFill of Ramp
        /// `positions` are the n + 1 edges' places along the bar, in [0, 1]; `colors` the n bins'.
        | BinFill of positions: float[] * colors: Color[]

    /// The colour of the bar's low end and of its high end: what a value clamped there is drawn in.
    let private endColors (fill: Fill) =
        match fill with
        | RampFill ramp ->
            Ramp.at ramp (Channel.stepMidpoint Channel.ColorSteps 0),
            Ramp.at ramp (Channel.stepMidpoint Channel.ColorSteps (Channel.ColorSteps - 1))
        | BinFill(_, colors) -> colors.[0], colors.[colors.Length - 1]

    /// The place along the bar of a value of a binned channel: piecewise linear between the
    /// edges' places, so a tick between two edges sits between them in proportion.
    let private alongBins (edges: float[]) (positions: float[]) (v: float) : float =
        let last = edges.Length - 1

        if v <= edges.[0] then positions.[0]
        elif v >= edges.[last] then positions.[last]
        else
            let i = Channel.binOf edges v
            let f = (v - edges.[i]) / (edges.[i + 1] - edges.[i])
            positions.[i] + f * (positions.[i + 1] - positions.[i])

    /// The axis spec for a continuous colour channel, or `None` for any other channel: its
    /// ticks, minor ticks, format and prefix as the colour axis states them, and its title the
    /// colour axis's label, else the channel's, else the conventional name of its dimension.
    ///
    /// A binned channel is ticked at its edges unless ticks are stated, and its bins are spaced
    /// along the bar as `uniform` says: every bin the same length, with the ticks moved to match,
    /// or each in proportion to the scale.
    let specOf
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (tickCount: int)
        (label: string option)
        (uniform: bool)
        (ch: Channel)
        : (AxisSpec * Fill) option =
        match ch.Map with
        | ColorByValue(scale, ramp) ->
            let name = match label with Some l -> l | None -> labelOf ch.Label scale
            Some(Axes.specTicked ticks minor format pin style tickCount (Some name) AxisRight scale, RampFill ramp)
        | ColorByBins(scale, edges, colors) ->
            let name = match label with Some l -> l | None -> labelOf ch.Label scale
            let erased = Channel.erasedScale scale

            let ticks =
                match ticks with
                | TicksAuto -> TicksAt edges
                | stated -> stated

            let spec = Axes.specTicked ticks minor format pin style tickCount (Some name) AxisRight scale

            if not uniform then
                Some(spec, BinFill(edges |> Array.map (fun e -> float (erased.Project e)), colors))
            else
                let n = edges.Length - 1
                let positions = Array.init edges.Length (fun i -> float i / float n)
                let place (p: float<nd>) = alongBins edges positions (erased.Invert p) * 1.0<nd>

                Some(
                    { spec with
                        Ticks = spec.Ticks |> Array.map (fun t -> { t with Position = place t.Position })
                        Minor = spec.Minor |> Array.map place },
                    BinFill(positions, colors)
                )
        | _ -> None

    /// The tick plan for a bar of a given length. The bar's own axis, planned against its own
    /// length, exactly as a y axis is, or an x axis for a bar lying below.
    let planTicksSide (m: ITextMeasurer) (theme: Theme) (below: bool) (length: float<px>) (spec: AxisSpec) : TickPlan =
        Axes.planTicks m theme.TickFont theme.LabelGap length (sideOf below) spec.Ticks

    /// `planTicksSide` for a bar on the right.
    let planTicks (m: ITextMeasurer) (theme: Theme) (height: float<px>) (spec: AxisSpec) : TickPlan =
        planTicksSide m theme false height spec

    /// An end triangle's height over the strip's width: as tall as the strip is wide.
    [<Literal>]
    let TriangleFraction = 1.0

    /// **`min(256, ⌈height in px⌉)`**.
    ///
    /// The same argument as for the marks: do not encode below the resolution of the
    /// output. Two strips inside one device pixel cannot differ on screen or on paper, and a
    /// reader takes a *position* off a colorbar, not a colour identity.
    let steps (height: float<px>) : int =
        let px = int (ceil (height / 1.0<px>))
        max 1 (min Channel.ColorSteps px)

    /// Compile the bar into the cell `Figure` reserved for it.
    ///
    /// Upright (`below = false`), `cell` is in device px and spans the plot's rows; the strip
    /// takes `Theme.ColorbarWidth` of its left edge and the axis hangs off the strip's right.
    /// Lying (`below = true`), `cell` spans the plot's columns under the x title; the strip takes
    /// `Theme.ColorbarWidth` of its top and the axis hangs below it. `length` is the share of the
    /// cell's long side the bar takes, centred.
    let compileSide
        (m: ITextMeasurer)
        (theme: Theme)
        (extent: Extent<px>)
        (below: bool)
        (length: float)
        (cell: Rect<px>)
        (shown: Shown)
        (ends: bool * bool)
        (spec: AxisSpec)
        (plan: TickPlan)
        (fill: Fill)
        : Node =
        let length = max 0.0 (min 1.0 length)

        // The cell shortened along the bar to `length`, about its middle.
        let column: Rect<px> =
            if below then
                let w = Rect.width cell * length
                let x0 = (cell.X0 + cell.X1 - w) / 2.0
                { cell with X0 = x0; X1 = x0 + w }
            else
                let h = Rect.height cell * length
                let y0 = (cell.Y0 + cell.Y1 - h) / 2.0
                { cell with Y0 = y0; Y1 = y0 + h }

        let along = if below then Rect.width column else Rect.height column
        let across = if below then Rect.height column else Rect.width column

        if along <= 0.0<px> || across <= 0.0<px> then
            Scene.empty
        else
            let stripPx: Rect<px> =
                if below then
                    { X0 = column.X0
                      Y0 = column.Y0
                      X1 = column.X1
                      Y1 = column.Y0 + theme.ColorbarWidth }
                else
                    { X0 = column.X0
                      Y0 = column.Y0
                      X1 = column.X0 + theme.ColorbarWidth
                      Y1 = column.Y1 }

            let strip = Layout.ndRect extent stripPx
            let n = steps along

            // A piece of the strip from t0 to t1 of the way along it, low end first: bottom to
            // top when upright, left to right when lying.
            let piece (t0: float) (t1: float) : Rect<nd> =
                if below then
                    let span = strip.X1 - strip.X0
                    { strip with X0 = strip.X0 + span * t0; X1 = strip.X0 + span * t1 }
                else
                    let span = strip.Y1 - strip.Y0
                    { strip with Y0 = strip.Y0 + span * t0; Y1 = strip.Y0 + span * t1 }

            let rampBands (ramp: Ramp) =
                [| for i in 0 .. n - 1 do
                       let t0 = float i / float n
                       let t1 = float (i + 1) / float n

                       // A hairline of overlap. Adjacent strips that merely touch leave a
                       // seam in every renderer that antialiases edges, and the seam is the
                       // background showing through a bar that is meant to be continuous.
                       let bleed = if i = n - 1 then 0.0 else 0.35 / float n

                       yield Scene.rect None (Some(Solid(Ramp.at ramp (Channel.stepMidpoint n i)))) (piece t0 (t1 + bleed)) |]

            // One strip per bin, between its edges' places, with the same hairline of overlap.
            let binBands (positions: float[]) (colors: Color[]) =
                [| for i in 0 .. colors.Length - 1 do
                       let bleed = if i = colors.Length - 1 then 0.0 else 0.35 / float n
                       yield Scene.rect None (Some(Solid colors.[i])) (piece positions.[i] (positions.[i + 1] + bleed)) |]

            let bands =
                match fill with
                | RampFill ramp -> rampBands ramp
                | BinFill(positions, colors) -> binBands positions colors

            let frame =
                Scene.rect (Some(Stroke.solid theme.AxisColor theme.AxisWidth)) None strip

            // The triangles that say an end's colour is a floor or a ceiling: outside the strip,
            // so the strip keeps its length and its ticks their places, as long as the strip is
            // thick, and in the colour the marks beyond the domain are drawn in, the end bucket's.
            let low, high = ends
            let tip = theme.ColorbarWidth * TriangleFraction
            let lowColour, highColour = endColors fill

            let triangle (atHigh: bool) =
                let colour = if atHigh then highColour else lowColour

                let corners: Vec2<px>[] =
                    if below then
                        let baseX = if atHigh then stripPx.X1 else stripPx.X0
                        let apexX = if atHigh then stripPx.X1 + tip else stripPx.X0 - tip
                        [| { X = baseX; Y = stripPx.Y0 }; { X = baseX; Y = stripPx.Y1 }; { X = apexX; Y = (stripPx.Y0 + stripPx.Y1) / 2.0 } |]
                    else
                        let baseY = if atHigh then stripPx.Y0 else stripPx.Y1
                        let apexY = if atHigh then stripPx.Y0 - tip else stripPx.Y1 + tip
                        [| { X = stripPx.X0; Y = baseY }; { X = stripPx.X1; Y = baseY }; { X = (stripPx.X0 + stripPx.X1) / 2.0; Y = apexY } |]

                Scene.polygon
                    (Some(Stroke.solid theme.AxisColor theme.AxisWidth))
                    (Some(Solid colour))
                    (corners |> Array.map (Layout.ndPoint extent))

            let triangles =
                [| if low then triangle false
                   if high then triangle true |]

            let side = sideOf below

            let axis =
                Axes.compile
                    { Spec = spec
                      Side = side
                      Plan = plan
                      Panel = strip
                      Extent = extent
                      Theme = theme
                      // The strip's own frame is the spine; a second rule beside it is one
                      // line too many.
                      ShowSpine = false
                      ShowTicks = shown.Ticks
                      ShowLabels = shown.Labels
                      ShowTitle = shown.Title
                      TitleOffset =
                        (if shown.Labels then Axes.tickExtentWith TickOut m theme side spec plan
                         elif shown.Ticks then theme.TickLength
                         else 0.0<px>)
                        + theme.TitleGap
                      // A colorbar's ticks point out of the strip whatever the panels do: an inward
                      // tick would draw over the colours it labels.
                      Direction = TickOut
                      Mirror = false
                      ShowMinor = shown.Minor }

            Annotated(
                { Role = RoleOther "colorbar"
                  Label = spec.Title
                  Data =
                    [| "title", spec.Title
                       "unit", spec.UnitText
                       "steps", string n
                       // Only when there is one, so a bar without triangles is what it was.
                       if triangles.Length > 0 then
                           "extend",
                           (match low, high with
                            | true, true -> "both"
                            | true, false -> "min"
                            | _ -> "max")
                       if below then
                           "placement", "below" |] },
                Group
                    [| yield Group bands
                       if triangles.Length > 0 then
                           yield Group triangles
                       yield frame
                       yield axis |]
            )

    /// `compileSide` for an upright bar the whole height of its column.
    let compile
        (m: ITextMeasurer)
        (theme: Theme)
        (extent: Extent<px>)
        (column: Rect<px>)
        (shown: Shown)
        (ends: bool * bool)
        (spec: AxisSpec)
        (plan: TickPlan)
        (fill: Fill)
        : Node =
        compileSide m theme extent false 1.0 column shown ends spec plan fill
