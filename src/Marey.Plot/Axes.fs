namespace Marey

/// Which edge of the panel an axis lives on.
type AxisSide =
    | AxisBottom
    | AxisLeft
    | AxisTop
    | AxisRight

/// The outcome of tick-label collision avoidance.
///
/// `Rule` names the rung of the ladder that succeeded, so the decision is inspectable from the
/// outside rather than being a mystery in the output. Axis label collision avoidance is where
/// plotting libraries actually die; a library that thins your ticks
/// should at least be able to say why.
[<NoComparison>]
type internal TickPlan =
    { /// Indices into `AxisSpec.Ticks` that survive.
      Kept: int[]
      /// Counter-clockwise in `nd` (y-up). The backend converts to its own sense.
      Rotation: float<rad>
      Rule: string }

/// Everything the axis compiler needs, resolved. Nothing here is decided by the backend.
[<NoComparison>]
type internal AxisRender =
    { /// From `Marey.Units`' `Axis.auto` — title, prefix and rescaled tick labels, already
      /// correct. This layer does not re-derive any of it.
      Spec: AxisSpec
      Side: AxisSide
      Plan: TickPlan
      /// The plot area, in **figure** nd.
      Panel: Rect<nd>
      /// The figure surface: needed for every px offset in the theme.
      Extent: Extent<px>
      Theme: Theme
      ShowSpine: bool
      ShowTicks: bool
      ShowLabels: bool
      ShowTitle: bool
      /// Distance from the panel edge to the title anchor, in device px. Layout computes it
      /// from the measured tick labels; the axis compiler does not guess.
      TitleOffset: float<px>
      /// Which way the marks point, and whether they are repeated, unlabelled, on the
      /// opposite side of the frame.
      Direction: TickDirection
      Mirror: bool
      /// Whether `Spec.Minor` is drawn.
      ShowMinor: bool }

/// **An axis is compiled into `Path` and `Text`. There is no `Axis` node and there never
/// will be.**
///
/// Everything this module emits bottoms out in the nine cases of `Node`: the spine and the tick
/// marks are `Path`, the labels and the title are `Text`, gridlines are one `Path` routed
/// through `Coord.Grid` so that polar curves them without this module knowing polar exists,
/// and the whole thing is wrapped in `Annotated` with `RoleAxis` or `RoleDecoration`.
///
/// The titles and the tick labels are **not computed here.** They come from `Marey.Units`'
/// `Axis.auto`, which already owns prefix selection, rescaling and the `t [s]` convention. This
/// module's contribution is where the glyphs go.
[<RequireQualifiedAccess>]
module internal Axes =

    let private tag (x: float) : float<nd> = x * 1.0<nd>

    // ---- The conventional symbol for a physical quantity --------------------------------

    /// The quantity name an axis gets when the caller does not supply one.
    ///
    /// The payoff: `x (fun r -> r.Time)` where `Time : float(s)` gives a linear scale over
    /// seconds with the axis labelled `t [s]`, **with no configuration**. In the
    /// grammar the `t` comes from the accessor. `Chart.line (ts, xs)` has no accessor and no
    /// field name — but it does have the `Dim`, and physics has a settled convention for what
    /// each dimension is called. A time axis is `t`. A length axis is `x`. Reading the
    /// conventional symbol out of the dimension vector is the only route by which
    /// `Chart.line (ts, positions)` can print `t [s]` and `x [m]` with nothing configured, and
    /// it is exactly as unit-derived as the bracketed part.
    ///
    /// Anything not in the table falls back to the axis's own name, `x` or `y`, which is what a
    /// plot of an unnamed compound quantity should say.
    ///
    /// `angle` is the witness's power of angle (`U.angleExponentOf`), which `Dim` cannot
    /// see. An angle is `θ`, an angular velocity `ω`, an angular acceleration `α`; any other
    /// quantity carrying an angle falls back to the axis's name rather than borrowing the name of
    /// the angle-free quantity with the same dimension — which is how `rad/s` was titled `f`.
    let defaultLabelFor (side: AxisSide) (angle: int) (d: Dim) =
        let positional =
            match side with
            | AxisBottom
            | AxisTop -> "x"
            | AxisLeft
            | AxisRight -> "y"

        if angle <> 0 then
            match angle, d.L, d.M, d.T, d.I, d.Th, d.N, d.J with
            | 1, 0, 0, 0, 0, 0, 0, 0 -> "θ"
            | 1, 0, 0, -1, 0, 0, 0, 0 -> "ω"
            | 1, 0, 0, -2, 0, 0, 0, 0 -> "α"
            | 2, 0, 0, 0, 0, 0, 0, 0 -> "Ω"
            | _ -> positional
        else

        match d.L, d.M, d.T, d.I, d.Th, d.N, d.J with
        | 0, 0, 0, 0, 0, 0, 0 -> positional
        | 0, 0, 1, 0, 0, 0, 0 -> "t"
        | 1, 0, 0, 0, 0, 0, 0 -> "x"
        | 0, 1, 0, 0, 0, 0, 0 -> "m"
        | 0, 0, 0, 1, 0, 0, 0 -> "I"
        | 0, 0, 0, 0, 1, 0, 0 -> "T"
        | 0, 0, 0, 0, 0, 1, 0 -> "n"
        | 0, 0, 0, 0, 0, 0, 1 -> "Iv"
        | 0, 0, -1, 0, 0, 0, 0 -> "f"
        | 1, 0, -1, 0, 0, 0, 0 -> "v"
        | 1, 0, -2, 0, 0, 0, 0 -> "a"
        | 2, 0, 0, 0, 0, 0, 0 -> "A"
        | 3, 0, 0, 0, 0, 0, 0 -> "V"
        | -3, 1, 0, 0, 0, 0, 0 -> "ρ"
        | 1, 1, -1, 0, 0, 0, 0 -> "p"
        | 1, 1, -2, 0, 0, 0, 0 -> "F"
        | -1, 1, -2, 0, 0, 0, 0 -> "p"
        | 2, 1, -2, 0, 0, 0, 0 -> "E"
        | 2, 1, -3, 0, 0, 0, 0 -> "P"
        | 0, 0, 1, 1, 0, 0, 0 -> "q"
        | 2, 1, -3, -1, 0, 0, 0 -> "V"
        | 2, 1, -3, -2, 0, 0, 0 -> "R"
        | 2, 1, -2, -2, 0, 0, 0 -> "L"
        | -2, -1, 4, 2, 0, 0, 0 -> "C"
        | _ -> positional

    /// The name a quantity gets from its dimension alone, for a witness that carries no angle.
    let defaultLabel (side: AxisSide) (d: Dim) = defaultLabelFor side 0 d

    /// The power of angle behind a packed scale.
    let angleOf (packed: PackedScale) =
        packed.Accept
            { new IScaleConsumer<int> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) = U.angleExponentOf s.Unit.Symbol s.Unit.Factors }

    /// The `Dim` behind a packed scale, recovered through the rank-2 encoding.
    let dimOf (packed: PackedScale) =
        packed.Accept
            { new IScaleConsumer<Dim> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) = s.Unit.Dim }

    /// Build the axis spec, with the quantity name defaulted from the dimension when the caller
    /// did not name it. The unit half is entirely `Marey.Units`' work.
    /// The prefix may be decided elsewhere. The only caller that passes anything but
    /// `None` is the one laying out a whole animation against a union domain; see
    /// `Axis.ofScalePinnedWith` for why an animation needs it.
    /// `specOfPinned` with the ticks stated, in the axis's own numbers.
    /// `specTicked` with a time axis's title context read from `context`: a shot's union.
    let specTickedIn
        (context: (float * float) option)
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (tickCount: int)
        (label: string option)
        (side: AxisSide)
        (packed: PackedScale)
        : AxisSpec =
        let name =
            match label with
            | Some l -> l
            | None -> defaultLabelFor side (angleOf packed) (dimOf packed)

        Axis.ofPackedTickedIn context ticks minor format pin style UnitRegistry.si tickCount name packed

    let specTicked
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (tickCount: int)
        (label: string option)
        (side: AxisSide)
        (packed: PackedScale)
        : AxisSpec =
        let name =
            match label with
            | Some l -> l
            | None -> defaultLabelFor side (angleOf packed) (dimOf packed)

        Axis.ofPackedTicked ticks minor format pin style UnitRegistry.si tickCount name packed

    let specOfPinned
        (pin: Prefix option)
        (style: UnitStyle)
        (tickCount: int)
        (label: string option)
        (side: AxisSide)
        (packed: PackedScale)
        : AxisSpec =
        specTicked TicksAuto MinorAuto FormatAuto pin style tickCount label side packed

    let specOf (style: UnitStyle) (tickCount: int) (label: string option) (side: AxisSide) (packed: PackedScale) : AxisSpec =
        specOfPinned None style tickCount label side packed

    // ---- Tick-label collision avoidance -------------------------------------------------

    let private isHorizontal (side: AxisSide) =
        match side with
        | AxisBottom
        | AxisTop -> true
        | AxisLeft
        | AxisRight -> false

    /// The angle a rotated tick label gets. −45° in the reader's sense; +45° counter-clockwise
    /// in `nd`, which is y-up.
    let private slant = System.Math.PI / 4.0 * 1.0<rad>

    /// A label turned to read bottom to top, the steepest a horizontal axis's label is turned.
    let private steep = System.Math.PI / 2.0 * 1.0<rad>

    /// Footprint of a label *along the axis*, at a given rotation.
    let private footprint (m: ITextMeasurer) (font: FontSpec) (horizontal: bool) (rot: float<rad>) (text: string) =
        let b = TextMeasure.bounds m font AnchorMiddle BaselineMiddle rot text

        if horizontal then Rect.width b else Rect.height b

    /// **The collision rule.**
    ///
    /// Labels are measured, laid on the axis at their real positions, and checked pairwise for
    /// overlap with a minimum gap between them. When they collide, a fixed ladder is walked and
    /// the first rung that fits wins:
    ///
    /// 1. every label, upright;
    /// 2. **every second** label, upright — cheap, keeps horizontal type, and is what a reader
    ///    expects from a sparser axis;
    /// 3. every label, **rotated 45°** (horizontal axes only — rotating a left-axis label makes
    ///    it *taller*, which is the wrong direction);
    /// 4. every second, third, … up to every sixth, rotated (horizontal) or upright (vertical);
    /// 5. first and last only.
    ///
    /// Thinning is preferred over rotation at stride 2 and rotation is preferred over thinning
    /// beyond that, because dropping more than half the labels loses more information than
    /// tilting them costs. The rung that fired is recorded in `TickPlan.Rule`.
    ///
    /// Ticks are never *moved* and never relabelled: `Marey.Units` already guaranteed the
    /// labels are injective, and a thinned axis is still a correct axis.
    ///
    /// With `thin` false no rung drops a label, for an axis whose labels are names rather than
    /// numbers. A skipped number can be read back off its neighbours; a skipped band name or a
    /// named tick cannot, so such an axis is turned instead:
    ///
    /// 1. every label, upright;
    /// 2. every label, rotated 45° (horizontal axes);
    /// 3. every label, rotated 90° (horizontal axes);
    /// 4. every label as the last rung left it, crowded, and the rule says so.
    ///
    /// Turning is chosen over wrapping and shrinking. A name such as `tcn_dwt9_256_241` has no
    /// break a reader would expect, and is often looked up verbatim; a smaller font on one axis
    /// breaks the figure's single type size, which a paper's figure is held to. A turned label
    /// keeps both, and the gutter grows to hold it. The last rung draws an overlap rather than
    /// failing, because a live window passes through sizes too small for its labels on the way
    /// to a size that fits, and `TickPlan.Rule` still names it.
    let planTicksWith
        (thin: bool)
        (m: ITextMeasurer)
        (font: FontSpec)
        (minGap: float<px>)
        (lengthPx: float<px>)
        (side: AxisSide)
        (ticks: TickLabel[])
        : TickPlan =
        let horizontal = isHorizontal side
        let n = ticks.Length

        if n = 0 then
            { Kept = [||]
              Rotation = 0.0<rad>
              Rule = "empty" }
        elif n = 1 then
            { Kept = [| 0 |]
              Rotation = 0.0<rad>
              Rule = "single" }
        else
            let centre (i: int) =
                let p = float ticks.[i].Position
                (if horizontal then p else 1.0 - p) * lengthPx

            let fits (stride: int) (rot: float<rad>) =
                let sizes = ticks |> Array.map (fun t -> footprint m font horizontal rot t.Label)

                let kept =
                    [| let mutable i = 0

                       while i < n do
                           yield i
                           i <- i + stride |]

                let mutable ok = true

                for k in 1 .. kept.Length - 1 do
                    let a = kept.[k - 1]
                    let b = kept.[k]
                    let need = (sizes.[a] + sizes.[b]) / 2.0 + minGap

                    if abs (centre b - centre a) < need then
                        ok <- false

                if ok then Some kept else None

            let plan (kept: int[]) (rot: float<rad>) (rule: string) =
                { Kept = kept
                  Rotation = rot
                  Rule = rule }

            let ladder =
                seq {
                    yield 1, 0.0<rad>, "all"

                    if not thin then
                        if horizontal then
                            yield 1, slant, "rotated-45"
                            yield 1, steep, "rotated-90"
                    else
                        yield 2, 0.0<rad>, "every-2nd"

                        if horizontal then
                            yield 1, slant, "rotated-45"

                            for k in 2..6 do
                                yield k, slant, sprintf "rotated-45-every-%dth" k
                        else
                            for k in 3..6 do
                                yield k, 0.0<rad>, sprintf "every-%dth" k
                }

            let hit =
                ladder
                |> Seq.tryPick (fun (stride, rot, rule) -> fits stride rot |> Option.map (fun kept -> plan kept rot rule))

            match hit with
            | Some p -> p
            | None when not thin -> plan (Array.init n id) (if horizontal then steep else 0.0<rad>) "all-crowded"
            | None ->
                // Nothing fits. Two labels is the minimum that still communicates a scale, and
                // the endpoints are the two that carry the most.
                plan [| 0; n - 1 |] (if horizontal then slant else 0.0<rad>) "ends-only"

    /// The collision rule for a numeric axis, which may thin.
    let planTicks m font minGap lengthPx side ticks = planTicksWith true m font minGap lengthPx side ticks

    /// The kept ticks, in order.
    let keptTicks (spec: AxisSpec) (plan: TickPlan) =
        plan.Kept
        |> Array.filter (fun i -> i >= 0 && i < spec.Ticks.Length)
        |> Array.map (fun i -> spec.Ticks.[i])

    // ---- Measurement, for the layout pass -----------------------------------------------

    /// How much room the tick labels need *across* the axis: their height on a horizontal axis,
    /// their width on a vertical one. Includes the tick mark and the label gap.
    /// The room a side's ticks and their labels take outside the plot area. An inward tick takes
    /// none: its length is inside the plot.
    let tickExtentWith (direction: TickDirection) (m: ITextMeasurer) (theme: Theme) (side: AxisSide) (spec: AxisSpec) (plan: TickPlan) : float<px> =
        let kept = keptTicks spec plan

        if kept.Length = 0 then
            0.0<px>
        else
            let horizontal = isHorizontal side

            let across =
                kept
                |> Array.map (fun t ->
                    let b = TextMeasure.bounds m theme.TickFont AnchorMiddle BaselineMiddle plan.Rotation t.Label
                    if horizontal then Rect.height b else Rect.width b)
                |> Array.max

            (match direction with
             | TickIn -> 0.0<px>
             | TickOut
             | TickInOut -> theme.TickLength)
            + theme.LabelGap
            + across

    let tickExtent (m: ITextMeasurer) (theme: Theme) (side: AxisSide) (spec: AxisSpec) (plan: TickPlan) : float<px> =
        tickExtentWith theme.TickDirection m theme side spec plan

    /// How far a tick label sticks out past the *end* of the axis, on each side. A centred label
    /// at position 0 hangs half its width off the left edge of the panel, and if layout does not
    /// reserve that the figure clips it. This is half of keeping labels inside bounds.
    let labelOverhang (m: ITextMeasurer) (theme: Theme) (side: AxisSide) (spec: AxisSpec) (plan: TickPlan) : float<px> =
        let kept = keptTicks spec plan

        if kept.Length = 0 then
            0.0<px>
        else
            let horizontal = isHorizontal side

            kept
            |> Array.map (fun t ->
                let b = TextMeasure.bounds m theme.TickFont AnchorMiddle BaselineMiddle plan.Rotation t.Label
                (if horizontal then Rect.width b else Rect.height b) / 2.0)
            |> Array.max

    /// Room for the axis title across the gutter.
    let titleExtent (m: ITextMeasurer) (theme: Theme) (title: string) : float<px> =
        if System.String.IsNullOrEmpty title then
            0.0<px>
        else
            let b =
                TextMeasure.bounds m theme.AxisTitleFont AnchorMiddle BaselineMiddle 0.0<rad> title

            theme.TitleGap + Rect.height b

    // ---- Compilation to the IR -----------------------------------------------------------

    let private alongX (panel: Rect<nd>) (p: float<nd>) =
        panel.X0 + (p / 1.0<nd>) * (panel.X1 - panel.X0)

    let private alongY (panel: Rect<nd>) (p: float<nd>) =
        panel.Y0 + (p / 1.0<nd>) * (panel.Y1 - panel.Y0)

    let private inPanel (p: float<nd>) =
        let v = float p
        v >= -1e-9 && v <= 1.0 + 1e-9

    /// The axis's title, standing `TitleOffset` out from the middle of its side.
    let private titleOf (a: AxisRender) : Node =
        let t = a.Theme
        let panel = a.Panel
        let textPaint = Solid t.Foreground

        let offset (d: float<px>) : Vec2<nd> =
            match a.Side with
            | AxisBottom -> { X = 0.0<nd>; Y = -(Layout.ndY a.Extent d) }
            | AxisTop -> { X = 0.0<nd>; Y = Layout.ndY a.Extent d }
            | AxisLeft -> { X = -(Layout.ndX a.Extent d); Y = 0.0<nd> }
            | AxisRight -> { X = Layout.ndX a.Extent d; Y = 0.0<nd> }

        if not a.ShowTitle || System.String.IsNullOrEmpty a.Spec.Title then
            Scene.empty
        else
            let mid = tag 0.5
            let d = offset a.TitleOffset

            let at, rotation, baseline =
                match a.Side with
                | AxisBottom -> { X = alongX panel mid; Y = panel.Y0 } + d, 0.0<rad>, BaselineHanging
                | AxisTop -> { X = alongX panel mid; Y = panel.Y1 } + d, 0.0<rad>, BaselineAlphabetic
                // +90 degrees counter-clockwise in nd reads bottom-to-top, and the glyph
                // body then extends away from the panel.
                | AxisLeft ->
                    { X = panel.X0; Y = alongY panel mid } + d, System.Math.PI / 2.0 * 1.0<rad>, BaselineAlphabetic
                | AxisRight ->
                    { X = panel.X1; Y = alongY panel mid } + d, -System.Math.PI / 2.0 * 1.0<rad>, BaselineAlphabetic

            Text
                { Text = a.Spec.Title
                  // The axis title is where the units story reaches a TeX backend: when the
                  // axis was compiled in the Latex or Siunitx style, `AxisSpec` carries the
                  // TeX spelling of the same title alongside the Unicode one.
                  Tex = a.Spec.TitleTex
                  At = at
                  Font = t.AxisTitleFont
                  Paint = textPaint
                  Anchor = AnchorMiddle
                  Baseline = baseline
                  Rotation = rotation }

    /// Compile one axis into `Path` and `Text`.
    ///
    /// Every offset in the theme is in device px and is converted here, once, through
    /// `Layout.ndX`/`ndY` — which is anisotropic, so a 3.5 px tick on a 900x400 figure is a
    /// different `nd` length depending on which edge it hangs off. Getting that wrong is how
    /// tick marks end up visibly longer on one axis than the other.
    let compile (a: AxisRender) : Node =
        let t = a.Theme
        let e = a.Extent
        let panel = a.Panel
        let kept = keptTicks a.Spec a.Plan |> Array.filter (fun k -> inPanel k.Position)

        let axisStroke = Stroke.solid t.AxisColor t.AxisWidth

        let tickStroke =
            { Stroke.solid t.AxisColor t.TickWidth with
                Cap = Butt }

        let textPaint = Solid t.Foreground

        // Outward: away from the plot area, in nd, for any side.
        let outwardOf (side: AxisSide) =
            match side with
            | AxisBottom -> 0.0<nd>, -1.0<nd>
            | AxisTop -> 0.0<nd>, 1.0<nd>
            | AxisLeft -> -1.0<nd>, 0.0<nd>
            | AxisRight -> 1.0<nd>, 0.0<nd>

        let offsetAt (side: AxisSide) (d: float<px>) : Vec2<nd> =
            let outX, outY = outwardOf side

            { X = (outX / 1.0<nd>) * Layout.ndX e d
              Y = (outY / 1.0<nd>) * Layout.ndY e d }

        let anchorAt (side: AxisSide) (p: float<nd>) : Vec2<nd> =
            match side with
            | AxisBottom -> { X = alongX panel p; Y = panel.Y0 }
            | AxisTop -> { X = alongX panel p; Y = panel.Y1 }
            | AxisLeft -> { X = panel.X0; Y = alongY panel p }
            | AxisRight -> { X = panel.X1; Y = alongY panel p }

        let offset (d: float<px>) = offsetAt a.Side d
        let anchorPoint (p: float<nd>) = anchorAt a.Side p

        // ---- the spine ----------------------------------------------------------------
        let spine =
            if not a.ShowSpine then
                Scene.empty
            else
                let p0, p1 =
                    match a.Side with
                    | AxisBottom -> { X = panel.X0; Y = panel.Y0 }, { X = panel.X1; Y = panel.Y0 }
                    | AxisTop -> { X = panel.X0; Y = panel.Y1 }, { X = panel.X1; Y = panel.Y1 }
                    | AxisLeft -> { X = panel.X0; Y = panel.Y0 }, { X = panel.X0; Y = panel.Y1 }
                    | AxisRight -> { X = panel.X1; Y = panel.Y0 }, { X = panel.X1; Y = panel.Y1 }

                Path([| MoveTo p0; LineTo p1 |], Some axisStroke, None, NonZero)

        // ---- tick marks: one Path, many subpaths --------------------------------------
        //
        // A mark runs from `inward` lengths inside the spine to `outward` lengths outside
        // it, and a mirrored side repeats the marks on the opposite edge of the frame. Minor
        // marks are more subpaths of the same path, shorter.
        let outward, inward =
            match a.Direction with
            | TickOut -> 1.0, 0.0
            | TickIn -> 0.0, 1.0
            | TickInOut -> 1.0, 1.0

        let opposite =
            match a.Side with
            | AxisBottom -> AxisTop
            | AxisTop -> AxisBottom
            | AxisLeft -> AxisRight
            | AxisRight -> AxisLeft

        let markSegs (side: AxisSide) (length: float<px>) (positions: float<nd>[]) =
            let d = offsetAt side length

            [| for pos in positions do
                   let p = anchorAt side pos
                   yield MoveTo { X = p.X - d.X * inward; Y = p.Y - d.Y * inward }
                   yield LineTo { X = p.X + d.X * outward; Y = p.Y + d.Y * outward } |]

        let marks =
            let majors = kept |> Array.map (fun k -> k.Position)
            let minors = if a.ShowMinor then a.Spec.Minor |> Array.filter inPanel else [||]

            let segs =
                if not a.ShowTicks then
                    [||]
                else
                    Array.concat
                        [ markSegs a.Side t.TickLength majors
                          markSegs a.Side t.MinorTickLength minors
                          (if a.Mirror then markSegs opposite t.TickLength majors else [||])
                          (if a.Mirror then markSegs opposite t.MinorTickLength minors else [||]) ]

            if segs.Length = 0 then
                Scene.empty
            else
                Path(segs, Some tickStroke, None, NonZero)

        // ---- tick labels ---------------------------------------------------------------
        let labels =
            if not a.ShowLabels || kept.Length = 0 then
                Scene.empty
            else
                let d = offset (t.TickLength * outward + t.LabelGap)
                let rotated = a.Plan.Rotation <> 0.0<rad>

                let anchor, baseline =
                    match a.Side with
                    | AxisBottom -> (if rotated then AnchorEnd else AnchorMiddle), (if rotated then BaselineMiddle else BaselineHanging)
                    | AxisTop -> (if rotated then AnchorStart else AnchorMiddle), (if rotated then BaselineMiddle else BaselineAlphabetic)
                    | AxisLeft -> AnchorEnd, BaselineMiddle
                    | AxisRight -> AnchorStart, BaselineMiddle

                Group
                    [| for k in kept do
                           yield
                               Text
                                   { Text = k.Label
                                     // Digits, a decimal point and a minus sign typeset
                                     // identically in TeX and in plain text. A power of ten on
                                     // a wide log axis does not, and when the axis was compiled
                                     // in a TeX style its TeX form arrives with the tick.
                                     Tex = k.LabelTex
                                     At = anchorPoint k.Position + d
                                     Font = t.TickFont
                                     Paint = textPaint
                                     Anchor = anchor
                                     Baseline = baseline
                                     Rotation = a.Plan.Rotation } |]

        let title = titleOf a

        let sideName =
            match a.Side with
            | AxisBottom -> "bottom"
            | AxisTop -> "top"
            | AxisLeft -> "left"
            | AxisRight -> "right"

        Annotated(
            { Role = RoleAxis
              Label = a.Spec.Title
              Data =
                [| "side", sideName
                   "unit", a.Spec.UnitText
                   "prefix", a.Spec.Prefix.Name
                   "ticks", string kept.Length
                   "tick-rule", a.Plan.Rule |] },
            Scene.prune (Group [| spine; marks; labels; title |])
        )

    // ---- Axes drawn through the coord ---------------------------------------------------

    /// **An axis drawn through its coord** rather than along the plot's edge: along the line of
    /// the coord's unit square where the other coordinate is `at`, as a polar plot's angle is
    /// drawn round its rim and its radius along a ray. Asked of the coord's map alone, so a coord
    /// that names such a line gets axes along it without this module knowing what it is.
    ///
    /// Each tick stands where the coord puts it, and its mark and label stand out along the
    /// line's normal, on the side away from the middle of the unit square. All of it is in the
    /// plot's own px, y up, from its lower left corner, at `size`.
    [<NoComparison>]
    type private Through =
        { /// A point of the line, in px.
          At: float -> float * float
          /// The unit normal there, away from the middle of the unit square.
          Normal: float -> float * float
          /// The line comes back to where it starts, as a full circle's rim does.
          Closed: bool }

    let private through (coord: Coord) (axis: int) (at: float) (size: Extent<px>) : Through =
        let w, h = float size.Width, float size.Height

        let square (t: float) (o: float) : Vec2<nd> =
            if axis = 0 then { X = t * 1.0<nd>; Y = o * 1.0<nd> } else { X = o * 1.0<nd>; Y = t * 1.0<nd> }

        let px (v: Vec2<nd>) = float v.X * w, float v.Y * h
        let point (t: float) = px (coord.ToPanel(square t at))

        let tangent (t: float) =
            let step = 1e-4
            let (x0, y0), (x1, y1) = point (max 0.0 (t - step)), point (min 1.0 (t + step))
            let dx, dy = x1 - x0, y1 - y0
            let n = sqrt (dx * dx + dy * dy)
            if n < 1e-12 then None else Some(dx / n, dy / n)

        // Which way a quarter turn of the tangent faces out, settled at the middle of the line
        // against a point a little way into the unit square from it.
        let sense, middle =
            let tx, ty = defaultArg (tangent 0.5) (1.0, 0.0)
            let mx, my = point 0.5
            let ix, iy = px (coord.ToPanel(square 0.5 (if at <= 0.5 then at + 0.05 else at - 0.05)))
            let s = if ty * (ix - mx) - tx * (iy - my) > 0.0 then -1.0 else 1.0
            s, (s * ty, -s * tx)

        let normal (t: float) =
            match tangent t with
            | Some(tx, ty) -> sense * ty, -sense * tx
            | None -> middle

        let (x0, y0), (x1, y1) = point 0.0, point 1.0

        { At = point
          Normal = normal
          Closed = sqrt ((x1 - x0) ** 2.0 + (y1 - y0) ** 2.0) < 0.5 }

    /// The anchor that keeps a label on the outward side of its point.
    let private placeFor (nx: float, ny: float) =
        (if nx > 0.38 then AnchorStart elif nx < -0.38 then AnchorEnd else AnchorMiddle),
        (if ny > 0.38 then BaselineAlphabetic elif ny < -0.38 then BaselineHanging else BaselineMiddle)

    /// How far out from its tick a label stands.
    let private labelDistance (t: Theme) =
        (match t.TickDirection with
         | TickIn -> 0.0<px>
         | TickOut
         | TickInOut -> t.TickLength)
        + t.LabelGap

    /// Each tick's label as it stands: the tick, its anchor point in the plot's px, y up, and the
    /// anchor and baseline that keep it outside.
    let private placed (t: Theme) (line: Through) (ticks: TickLabel[]) =
        let d = float (labelDistance t)

        ticks
        |> Array.map (fun k ->
            let x, y = line.At(float k.Position)
            let nx, ny = line.Normal(float k.Position)
            let anchor, baseline = placeFor (nx, ny)
            k, (x + nx * d, y + ny * d), anchor, baseline)

    /// A label's box in the plot's px, y down from its upper left corner, as `TextMeasure` gives.
    let private boxOf (m: ITextMeasurer) (t: Theme) (size: Extent<px>) (k: TickLabel, (x: float, y: float), anchor, baseline) : Rect<px> =
        let b = TextMeasure.bounds m t.TickFont anchor baseline 0.0<rad> k.Label
        let x, y = x * 1.0<px>, (float size.Height - y) * 1.0<px>

        { X0 = x + b.X0
          X1 = x + b.X1
          Y0 = y + b.Y0
          Y1 = y + b.Y1 }

    /// **The collision rule for an axis drawn through its coord.** Labels are kept upright, and
    /// thinned to every second, third, … up to every sixth until no two neighbours' boxes come
    /// within `minGap`, the last and the first being neighbours on a line that closes; past that,
    /// the two ends. The end of a closed line is the start again, and is not ticked twice.
    let planThrough (m: ITextMeasurer) (theme: Theme) (minGap: float<px>) (coord: Coord) (axis: int) (at: float) (size: Extent<px>) (ticks: TickLabel[]) : TickPlan =
        let line = through coord axis at size

        let inside =
            ticks |> Array.indexed |> Array.filter (fun (_, k) -> inPanel k.Position) |> Array.map fst

        let starts = inside |> Array.exists (fun i -> abs (float ticks.[i].Position) < 1e-9)

        let candidates =
            if line.Closed && starts then
                inside |> Array.filter (fun i -> abs (float ticks.[i].Position - 1.0) >= 1e-9)
            else
                inside

        let boxes = placed theme line ticks |> Array.map (boxOf m theme size)

        let apart (a: int) (b: int) =
            let p, q = boxes.[a], boxes.[b]

            p.X1 + minGap <= q.X0 || q.X1 + minGap <= p.X0 || p.Y1 + minGap <= q.Y0 || q.Y1 + minGap <= p.Y0

        let fits (kept: int[]) =
            let pairs = [ for k in 1 .. kept.Length - 1 -> kept.[k - 1], kept.[k] ]
            let pairs = if line.Closed && kept.Length > 2 then (kept.[kept.Length - 1], kept.[0]) :: pairs else pairs
            pairs |> List.forall (fun (a, b) -> apart a b)

        let plan kept rule =
            { Kept = kept
              Rotation = 0.0<rad>
              Rule = rule }

        if candidates.Length < 2 then
            plan candidates (if candidates.Length = 0 then "empty" else "single")
        else
            seq { 1..6 }
            |> Seq.tryPick (fun stride ->
                let kept = candidates |> Array.indexed |> Array.filter (fun (j, _) -> j % stride = 0) |> Array.map snd

                if fits kept then
                    Some(plan kept (if stride = 1 then "through-coord" else sprintf "through-coord-every-%d" stride))
                else
                    None)
            |> Option.defaultValue (plan [| candidates.[0]; candidates.[candidates.Length - 1] |] "through-coord-ends-only")

    /// How far an axis drawn through its coord stands past each edge of a plot of `size`, in px,
    /// as left, right, top and bottom: zero where it does not.
    /// Whether `coord` turns through less than a whole turn, so that its rim does not close: a
    /// wedge, whose axis titles stand by their own axes (`titleThrough`) and not in the gutters.
    let isWedge (coord: Coord) =
        [ 0; 1 ]
        |> List.exists (fun axis ->
            match Coord.roleOf coord axis, Coord.axisAt coord axis with
            | AxisRole.Angle _, Some at -> not (through coord axis at { Width = 1000.0<px>; Height = 1000.0<px> }).Closed
            | _ -> false)

    /// **Where a wedge's axis title stands**: out along its line's normal at the line's middle,
    /// past the tick labels (when they are drawn), upright and anchored away from the line as the
    /// labels are, so the radius's title is read beside the radius's numbers and the angle's
    /// outside the rim. The point in the plot's px, y up, with its anchor and baseline.
    let titleThrough (m: ITextMeasurer) (theme: Theme) (coord: Coord) (axis: int) (at: float) (size: Extent<px>) (spec: AxisSpec) (plan: TickPlan) (labels: bool) =
        let line = through coord axis at size
        let x, y = line.At 0.5
        let nx, ny = line.Normal 0.5
        let anchor, baseline = placeFor (nx, ny)

        let reach =
            if not labels then
                0.0
            else
                placed theme line (keptTicks spec plan |> Array.filter (fun k -> inPanel k.Position))
                |> Array.map (fun (k, _, a, b) ->
                    let r = TextMeasure.bounds m theme.TickFont a b 0.0<rad> k.Label
                    float (r.X1 - r.X0) * abs nx + float (r.Y1 - r.Y0) * abs ny)
                |> Array.fold max 0.0

        let d = float (labelDistance theme) + reach + float theme.TitleGap
        (x + nx * d, y + ny * d), anchor, baseline

    /// What of an axis drawn through its coord stands past each side of the plot, in px: its tick
    /// labels when `labels`, and a wedge's title (`titleThrough`) when `title`.
    let overhangThrough (m: ITextMeasurer) (theme: Theme) (coord: Coord) (axis: int) (at: float) (size: Extent<px>) (spec: AxisSpec) (plan: TickPlan) (labels: bool) (title: bool) : Rect<px> =
        let line = through coord axis at size
        let w, h = size.Width, size.Height

        let titleBox =
            if not title || System.String.IsNullOrEmpty spec.Title then
                [||]
            else
                let (x, y), anchor, baseline = titleThrough m theme coord axis at size spec plan labels
                let b = TextMeasure.bounds m theme.AxisTitleFont anchor baseline 0.0<rad> spec.Title
                let x, y = x * 1.0<px>, (float h - y) * 1.0<px>
                [| { X0 = x + b.X0; X1 = x + b.X1; Y0 = y + b.Y0; Y1 = y + b.Y1 } |]

        (if labels then placed theme line (keptTicks spec plan) |> Array.map (boxOf m theme size) else [||])
        |> Array.append titleBox
        |> Array.fold
            (fun (acc: Rect<px>) b ->
                { X0 = max acc.X0 (-b.X0)
                  X1 = max acc.X1 (b.X1 - w)
                  Y0 = max acc.Y0 (-b.Y0)
                  Y1 = max acc.Y1 (b.Y1 - h) })
            { X0 = 0.0<px>; X1 = 0.0<px>; Y0 = 0.0<px>; Y1 = 0.0<px> }

    /// Compile an axis drawn through its coord, along the line where its other coordinate is
    /// `at`: the line itself as its spine, a mark and a label at each tick out along the line's
    /// normal, and the title at `title` (a wedge's, from `titleThrough`) or else where `a.Side`
    /// puts it, `TitleOffset` out from the plot.
    let compileThrough (coord: Coord) (axis: int) (at: float) (title: ((float * float) * TextAnchor * TextBaseline) option) (a: AxisRender) : Node =
        let t = a.Theme
        let e = a.Extent
        let panel = a.Panel

        let size: Extent<px> =
            { Width = Layout.pxX e (panel.X1 - panel.X0)
              Height = Layout.pxY e (panel.Y1 - panel.Y0) }

        let line = through coord axis at size
        let kept = keptTicks a.Spec a.Plan |> Array.filter (fun k -> inPanel k.Position)

        // The plot's px, y up, into figure nd.
        let nd (x: float, y: float) : Vec2<nd> =
            { X = panel.X0 + Layout.ndX e (x * 1.0<px>)
              Y = panel.Y0 + Layout.ndY e (y * 1.0<px>) }

        let spine =
            if not a.ShowSpine then
                Scene.empty
            else
                let pts = Array.init 65 (fun i -> line.At(float i / 64.0))
                let (x0, y0), (x1, y1) = pts.[0], pts.[64]
                let length = sqrt ((x1 - x0) ** 2.0 + (y1 - y0) ** 2.0)

                // A straight line, as a polar plot's ray is, is two points.
                let straight =
                    length > 0.0
                    && pts |> Array.forall (fun (x, y) -> abs ((x - x0) * (y1 - y0) - (y - y0) * (x1 - x0)) / length < 1e-6)

                let pts = if straight then [| pts.[0]; pts.[64] |] else pts

                Path(
                    [| yield MoveTo(nd pts.[0])
                       for i in 1 .. pts.Length - 1 do
                           yield LineTo(nd pts.[i])
                       if line.Closed then
                           yield ClosePath |],
                    Some(Stroke.solid t.AxisColor t.AxisWidth),
                    None,
                    NonZero
                )

        let marks =
            if not a.ShowTicks || kept.Length = 0 then
                Scene.empty
            else
                let outward, inward =
                    match a.Direction with
                    | TickOut -> 1.0, 0.0
                    | TickIn -> 0.0, 1.0
                    | TickInOut -> 1.0, 1.0

                let l = float t.TickLength

                Path(
                    [| for k in kept do
                           let x, y = line.At(float k.Position)
                           let nx, ny = line.Normal(float k.Position)
                           yield MoveTo(nd (x - nx * l * inward, y - ny * l * inward))
                           yield LineTo(nd (x + nx * l * outward, y + ny * l * outward)) |],
                    Some { Stroke.solid t.AxisColor t.TickWidth with Cap = Butt },
                    None,
                    NonZero
                )

        let labels =
            if not a.ShowLabels || kept.Length = 0 then
                Scene.empty
            else
                Group
                    [| for k, p, anchor, baseline in placed t line kept ->
                           Text
                               { Text = k.Label
                                 Tex = k.LabelTex
                                 At = nd p
                                 Font = t.TickFont
                                 Paint = Solid t.Foreground
                                 Anchor = anchor
                                 Baseline = baseline
                                 Rotation = 0.0<rad> } |]

        Annotated(
            { Role = RoleAxis
              Label = a.Spec.Title
              Data =
                [| "through", (if axis = 0 then "x" else "y")
                   "unit", a.Spec.UnitText
                   "prefix", a.Spec.Prefix.Name
                   "ticks", string kept.Length
                   "tick-rule", a.Plan.Rule |] },
            // A wedge's title stands by its own line; any other, where its side puts it.
            let heading =
                match title with
                | Some(p, anchor, baseline) when a.ShowTitle && not (System.String.IsNullOrEmpty a.Spec.Title) ->
                    Text
                        { Text = a.Spec.Title
                          Tex = a.Spec.TitleTex
                          At = nd p
                          Font = t.AxisTitleFont
                          Paint = Solid t.Foreground
                          Anchor = anchor
                          Baseline = baseline
                          Rotation = 0.0<rad> }
                | Some _ -> Scene.empty
                | None -> titleOf a

            Scene.prune (Group [| spine; marks; labels; heading |])
        )

    // ---- Gridlines, panel frame, panel background -----------------------------------------

    /// The affine that maps panel-local nd (the space `Coord` works in) into figure nd.
    let panelTransform (panel: Rect<nd>) : Affine<nd, nd> = Affine.fromRects Rect.unit panel

    /// Gridlines, **through `Coord.Grid`**.
    ///
    /// "Cartesian is the identity `Coord`. Polar warps and gives circular gridlines … and
    /// nothing else in the system needs to know polar exists." That property is what this
    /// function is protecting: it asks the coord for the paths and never draws a straight line
    /// itself, so a polar panel's gridlines are arcs without a line of polar-aware code here.
    ///
    /// All of them are one `Path` node with many subpaths, not one node per line.
    let gridlines (theme: Theme) (coord: Coord) (panel: Rect<nd>) (xs: float<nd>[]) (ys: float<nd>[]) : Node =
        if xs.Length = 0 && ys.Length = 0 then
            Scene.empty
        else
            let paths = coord.Grid { X = xs; Y = ys; Samples = 64 }

            if paths.Length = 0 then
                Scene.empty
            else
                let stroke =
                    { Stroke.solid theme.GridColor theme.GridWidth with
                        Dash = theme.GridDash }

                let segs = Array.concat paths

                Annotated(
                    { Role = RoleDecoration
                      Label = "gridlines"
                      Data = [| "lines", string paths.Length |] },
                    Transform(panelTransform panel, Path(segs, Some stroke, None, NonZero))
                )

    /// The panel's own boundary shape, from the coord — a rectangle under cartesian, a circle
    /// under polar. Used for the background fill, the frame, and the `Clip` node.
    let panelShape (coord: Coord) : PathSeg[] = coord.Clip

    let panelBackground (theme: Theme) (coord: Coord) (panel: Rect<nd>) : Node =
        if theme.PanelBackground = theme.Background then
            Scene.empty
        else
            Annotated(
                { Role = RoleDecoration
                  Label = "panel"
                  Data = [||] },
                Transform(panelTransform panel, Path(panelShape coord, None, Some(Solid theme.PanelBackground), NonZero))
            )

    let panelFrame (theme: Theme) (coord: Coord) (panel: Rect<nd>) : Node =
        if not theme.PanelFrame then
            Scene.empty
        else
            Annotated(
                { Role = RoleDecoration
                  Label = "panel frame"
                  Data = [||] },
                Transform(panelTransform panel, Path(panelShape coord, Some(Stroke.solid theme.AxisColor theme.AxisWidth), None, NonZero))
            )
