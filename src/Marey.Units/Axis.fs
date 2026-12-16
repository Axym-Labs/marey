namespace Marey

/// A fully resolved axis: everything a backend needs to draw one, and nothing it has to
/// decide for itself.
///
/// `x (fun r -> r.Time)` where `Time : float<s>` gives a linear scale over seconds with the axis
/// labelled `t [s]`, with no configuration. That is the user-visible payoff of typed units.
type AxisSpec =
    { /// The finished title: `t [s]`, `x [nm]`, `y [10⁹]`, or bare `x` when the quantity is
      /// dimensionless and needs no power of ten.
      ///
      /// **Always plain text**, never markup. When the requested `UnitStyle` is `Latex` or
      /// `Siunitx` this holds the `Unicode` rendering and the requested one goes to `TitleTex`.
      /// See the note on `TitleTex` for why.
      Title: string
      /// The quantity name alone, as supplied by the caller.
      Label: string
      /// The unit alone, prefix or power of ten included, in plain text. Empty when
      /// dimensionless and written without a power.
      UnitText: string
      /// The finished title as TeX source, when the requested style was a TeX one.
      ///
      /// **Why the two TeX styles behave differently from the two plain ones.** `Unicode` and
      /// `Ascii` are *text*: `m·s⁻²` and `m.s^-2` are strings a viewer can display, so they
      /// belong in `Title` and there is nothing to put here. `Latex` and `Siunitx` are *markup*:
      /// `\qty{}{\metre\per\second\squared}` is meaningless to an SVG renderer, which would draw
      /// the backslashes literally. So for those two styles the plain `Unicode` rendering goes to
      /// `Title` — every backend can draw it — and the markup comes here, where a typesetting
      /// backend will find it via `TextRun.Tex`.
      ///
      /// The caller's `Label` is TeX-escaped when composing this, since it is arbitrary text
      /// sitting next to already-escaped unit markup. It is deliberately *not* wrapped in `$…$`:
      /// a single-symbol name like `t` would read better as math italic, but a multi-word name
      /// like `Time since launch` would lose its spaces in math mode, and guessing which is
      /// which from the string is not a judgement this layer can make correctly. The unit is
      /// what goes into math: the `Latex` style's markup is math-mode, so it is set between `$…$`.
      TitleTex: string option
      /// The unit alone as TeX source, on the same rule as `TitleTex`. `None` for the plain
      /// styles. Exposed separately from `TitleTex` because a colorbar or a legend may need the
      /// unit without the quantity name.
      UnitTextTex: string option
      /// The prefix the data range selected. `Prefix.none` when no rescaling happened.
      ///
      /// It is what the data's numbers were divided by, in the unit they are in. For a unit whose
      /// symbol already carries a prefix that is not the prefix in the title: `kilo` on numbers
      /// in `keV` is written `MeV`.
      Prefix: Prefix
      /// The power of ten the tick numbers are written over, beside the unit in the title: 9 for
      /// `y [10⁹]`, whose tick `2` is 2×10⁹. 0 when there is none.
      Power: int
      /// Tick values, positions and labels. **`Value` is the rescaled number that `Label`
      /// prints**, before any power of ten is taken out — 1.0 for a tick at 1 nm, not 1e-9 — so
      /// that `Value` and `Label` can never disagree. `Position` is untouched normalized panel
      /// space: rescaling is a relabelling, it never moves a tick.
      Ticks: TickLabel[]
      /// The minor ticks' positions, in normalized panel space, none on a major tick.
      Minor: float<nd>[] }

/// Where an axis's ticks go: chosen, or stated.
///
/// Values are in the axis's own numbers, the ones its data is written in (a nanometre axis over
/// metres takes `50e-9`, not `50`). They are stated in the data's unit and never in the prefix the
/// axis happens to pick, so a step cannot be right on one figure and a thousand times wrong on
/// the next. The prefix and the unit in the title are still chosen as for any axis.
///
/// **An open union**: a minor release may add a case, for a new way to place ticks, so a `match`
/// over it keeps a wildcard case.
type TickSpec =
    /// The 1-2-5 ladder at the tick target: the default.
    | TicksAuto
    /// Every multiple of `step` inside the domain — matplotlib's `MultipleLocator`.
    | TicksEvery of step: float
    /// These values, labelled as chosen ticks would be.
    | TicksAt of values: float[]
    /// These values, each with the label given — `X`, `Γ`, `X` under a wave-vector axis. The
    /// title keeps its unit; the collision ladder may tilt them and never drops one.
    | TicksNamed of ticks: (float * string)[]
    /// On a time axis, every `count` calendar units counted from the start of the next unit up,
    /// in the axis's zone: `TicksCalendar (6, CalendarUnit.Hour)` at 00:00, 06:00, 12:00 and 18:00
    /// of every day, `TicksCalendar (1, CalendarUnit.Month)` on every 1st. A day is a calendar
    /// day, 23 or 25 hours long across a change to or from summer time, where `TicksEvery 86400`
    /// would land an hour off.
    | TicksCalendar of count: int * unit: CalendarUnit

/// Where an axis's minor ticks go. They carry no labels and never take part in the
/// collision ladder.
///
/// **An open union**: a minor release may add a case, for a new way to place minor ticks, so a
/// `match` over it keeps a wildcard case.
type MinorSpec =
    /// Each major interval in 5 when the major step's mantissa is 1 or 5, in 4 otherwise
    /// (matplotlib's `AutoMinorLocator`), and 2 … 9 in each decade of a log axis. None between
    /// stated or named ticks, which have no interval to divide. Drawn where the theme says so.
    | MinorAuto
    | MinorOff
    /// Every multiple of `step`, in the axis's own numbers.
    | MinorEvery of step: float
    /// Each major interval in `count`.
    | MinorCount of count: int
    /// On a time axis, every `count` calendar units, placed as `TicksCalendar` places majors.
    | MinorCalendar of count: int * unit: CalendarUnit

/// A tick label written by the caller's own function, kept out of structural equality so
/// that a figure carrying one is still a value. It compares by reference, and it does not survive
/// a figure written to bytes, which is why the formats beside it are data.
[<Sealed>]
type TickFormatter(format: float -> string) =
    member _.Format(value: float) = format value
    override _.ToString() = "custom"

/// How tick numbers are written, after the prefix has rescaled them.
///
/// **An open union**: a minor release may add a case, for a new way to write ticks, so a `match`
/// over it keeps a wildcard case.
[<NoComparison>]
type TickFormat =
    /// The decimals the step needs: the default. A linear axis that no prefix brings near 1, a
    /// dimensionless one say, is written as `FormatScientific` once its ticks reach 10⁶ or fall
    /// to 10⁻⁵, unless a prefix is pinned: `Prefix.none` keeps its numbers whole.
    | FormatAuto
    /// This many decimals.
    | FormatFixed of decimals: int
    /// Times a hundred, with a percent sign: a fraction written as a percentage.
    | FormatPercent
    /// A common power of ten taken into the title beside the unit, `x [10⁻³ m]`, and the ticks
    /// written as small numbers — matplotlib's offset text. The power replaces the prefix, so it
    /// is refused on an axis whose prefix is pinned to one.
    | FormatScientific
    /// The caller's function, of the number the label would show (after the prefix).
    | FormatCustom of TickFormatter
    /// On a time axis, a stated pattern of the instant in the axis's zone: `yyyy`, `MMM` (`Mar`,
    /// in English whatever the culture), `MM`, `dd`, `HH`, `mm`, `ss` and `fff`, with every other
    /// character other than a letter written as it is. Any other letter raises, naming it.
    | FormatDate of pattern: string

/// Building tick formats.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module TickFormat =

    /// A format from a function of the number the label would show.
    let custom (format: float -> string) = FormatCustom(TickFormatter format)

/// The axis compiler. Turns a `Scale<'u>` into an `AxisSpec` with no configuration.
///
/// ### Why the input is `Scale<'u>` and not `IScaleErased`
///
/// `IScaleErased` is the right input for everything *below* the erasure boundary, and it is
/// deliberately the wrong input here, for two independent reasons.
///
/// 1. **It has already formatted the labels.** `Erase.scale` computes tick text with a decimal
///    count derived from the *unrescaled* step, so ticks at 1e-9 m come out as
///    `"0.000000001"` where a reader wants `1, 2, 3, 4, 5`. Prefix selection has to happen before
///    formatting, so the axis compiler has to own the formatting, so it needs the raw
///    `TickHint`.
/// 2. **It has already formatted the tick labels for the wrong scale.** Prefix selection has to
///    happen before formatting, and `IScaleErased` hands over finished label strings, so the
///    erased path has to recompute them from `TickLabel.Value` regardless.
///
/// A second objection used to live here and no longer applies: `IScaleErased` once exposed
/// `Symbol` and `Dim` but not `ToSI`/`OffsetSI`, so it could not tell electronvolts from joules
/// (same `Dim`, 1.6e-19 apart) or °C from K (same `Dim`, affine), and an erased eV axis was
/// labelled `kJ`. Both fields are on `IScaleErased` now — a reloaded figure has only that, so
/// the information would otherwise be *destroyed* at save time rather than merely hidden — and
/// `ofErasedWith` now routes its prefix and symbol decisions through the same
/// `Prefix.selectForErased`/`UnitDisplay.unitTextErased` the measured path uses.
///
/// `ofPacked` is the third door and the correct one whenever the packed value still exists:
/// the rank-2 encoding hands the measure back, so the full `Scale<'u>` path applies.
[<RequireQualifiedAccess>]
module Axis =

    /// The default tick target.
    ///
    /// Five, not six or ten. It is a *target*, not a count — `Ticks.linear` walks the 1-2-5
    /// ladder and returns whatever falls out — but the choice is load-bearing for the worked
    /// example: over 1e-9 … 5e-9 a target of 5 picks a step of 1 nm and yields exactly
    /// `1, 2, 3, 4, 5`, while a target of 6 picks 0.5 nm and yields `1.0, 1.5, … 5.0`. Both are
    /// legitimate axes; only one is the one the design asks for, and a sparser axis is the
    /// better publication default anyway.
    [<Literal>]
    let DefaultTickCount = 5

    /// `x` + `nm` becomes `x [nm]`; `x` + nothing stays `x`. The bracket convention is the
    /// usual one, and dropping it for dimensionless quantities is what keeps a probability axis
    /// from being labelled `p [1]`.
    let title (label: string) (unitText: string) =
        if System.String.IsNullOrEmpty unitText then label
        elif System.String.IsNullOrEmpty label then "[" + unitText + "]"
        else label + " [" + unitText + "]"

    /// The plain-text style to pair with a requested style.
    ///
    /// `Latex` and `Siunitx` are markup, so their plain counterpart is `Unicode` — the richest
    /// rendering every backend can actually draw. `Unicode` and `Ascii` are already text and are
    /// their own counterpart. See `AxisSpec.TitleTex`.
    let private plainCounterpart (style: UnitStyle) =
        match style with
        | Latex
        | Siunitx -> Unicode
        | plain -> plain

    /// True when the style produces TeX markup rather than displayable text.
    let private isTexStyle (style: UnitStyle) =
        match style with
        | Latex
        | Siunitx -> true
        | Unicode
        | Ascii -> false

    /// A unit's TeX for a title, which is text: the `Latex` style's is math-mode markup
    /// (`\mathrm{m}\,\mathrm{s}^{-2}`), so it goes between `$…$`, or `pdflatex` stops at
    /// `\mathrm`. Siunitx's `\qty{}{…}` is at home in text, and an empty unit stays empty.
    let private texForText (style: UnitStyle) (tex: string) =
        match style with
        | Latex when tex <> "" -> "$" + tex + "$"
        | _ -> tex

    /// The prefix an axis takes when nothing pins one: chosen from the domain, except on
    /// a wide log axis, which takes none.
    ///
    /// A prefix names one decade in three, and a wide log axis has many more. Chosen from the top
    /// of the domain it turned a joule axis over 10⁻¹⁸ … 10⁸ into megajoules, and moved every
    /// label twenty-four decades away from the number in the data. Powers of ten need no prefix:
    /// `10⁻¹⁸` reads in joules as well as anything would. A narrow log axis takes its prefix as
    /// a linear one does, which leaves its ticks in [10⁻³, 10³) (`Ticks.WideLogDecades`).
    let private prefixFor (kind: ScaleKind) (select: float * float -> Prefix) (domain: float * float) =
        match kind with
        | ScaleKind.Log _ when Ticks.isWideLog domain -> Prefix.none
        // Its ticks are decades of the base on both sides of zero, and a prefix chosen from
        // the outermost would write the inner ones as fractions of it.
        | ScaleKind.Symlog _ -> Prefix.none
        | ScaleKind.Asinh w when Ticks.isWideAsinh w domain -> Prefix.none
        // An instant has no prefix (a gigasecond since 1970 is not a reading of a date), and a
        // probability is written as itself.
        | ScaleKind.Time _
        | ScaleKind.Logit -> Prefix.none
        | _ -> select domain

    let private intText (n: int) =
        n.ToString(System.Globalization.CultureInfo.InvariantCulture)

    /// A label whose powers of ten are each in `$…$`, set as one formula: `$1-10^{-4}$`.
    let private texMath (label: string) =
        "$" + label.Replace("$", "") + "$"

    /// A log tick as a power of ten in `style`. `Unicode` is `Ticks.formatPower`'s `2×10⁻⁸`;
    /// `Ascii` spells it `2x10^-8`, the caret `UnitDisplay` uses for `m.s^-2`; both TeX styles
    /// set it in math, `$2\times10^{-8}$`, which needs no package.
    let private powerText (style: UnitStyle) (x: float) =
        match style, Ticks.powerOfTen x with
        | Unicode, _ -> Ticks.formatPower x
        | _, (0, _) -> "0"
        | Ascii, (m, e) -> (if m = 1 then "" else intText m + "x") + "10^" + intText e
        | (Latex | Siunitx), (m, e) -> "$" + (if m = 1 then "" else intText m + "\\times") + "10^{" + intText e + "}$"

    /// The ticks' labels, plain and TeX, *after* prefix rescaling, so that they are injective
    /// in the numbers the axis actually prints.
    ///
    /// A log axis's ticks are not on a uniform grid, so each takes its own decimals, or the axis
    /// is written in powers of ten — the rule is `Ticks.logInPowers`, applied here to the
    /// rescaled values. A linear axis takes the decimals its step needs. A categorical axis
    /// prints level names, read out of the kind through `Scale.levelLabel` — the same function
    /// `Erase.scale` uses, so the measured, packed and erased paths cannot label a category
    /// three different ways. It is not rescaled, so the value handed here is the level index:
    /// `Prefix.selectFor` refuses to rescale a dimensionless axis and an ordinal scale is
    /// dimensionless by construction.
    ///
    /// Only a power of ten has a TeX form. Digits and a decimal point typeset identically in TeX
    /// and in plain text.
    let private tickLabels
        (style: UnitStyle)
        (kind: ScaleKind)
        (domain: float * float)
        (step: float)
        (values: float[])
        : (string * string option)[] =
        match kind with
        | ScaleKind.Ordinal levels -> values |> Array.map (fun v -> Scale.levelLabel levels v, None)
        | ScaleKind.Log _ when Ticks.logInPowers domain values ->
            values
            |> Array.map (fun v ->
                powerText (plainCounterpart style) v, (if isTexStyle style then Some(powerText style v) else None))
        | ScaleKind.Log _ -> values |> Array.map (fun v -> Ticks.formatOwn v, None)
        | ScaleKind.Symlog _ when Ticks.symlogInPowers values ->
            let signed (st: UnitStyle) (v: float) =
                if v >= 0.0 then powerText st v
                else
                    let minus = match st with Unicode -> (Ticks.format 0 -1.0).TrimEnd('1') | _ -> "-"
                    match st with
                    | Latex | Siunitx -> "$-" + (powerText st (-v)).TrimStart('$')
                    | _ -> minus + powerText st (-v)

            values
            |> Array.map (fun v -> signed (plainCounterpart style) v, (if isTexStyle style then Some(signed style v) else None))
        | ScaleKind.Symlog _ -> values |> Array.map (fun v -> Ticks.formatOwn v, None)
        | ScaleKind.Logit when Ticks.logitInDecades values ->
            let label (s: UnitStyle) =
                Ticks.logitLabelWith (powerText s) (match s with Unicode -> "−" | _ -> "-")

            values
            |> Array.map (fun v ->
                let plain = label (plainCounterpart style) v
                let tex = if isTexStyle style && plain.Contains "10" then Some(texMath (label style v)) else None
                plain, tex)
        | ScaleKind.Asinh _ when Ticks.asinhInDecades values ->
            let inPowers = Ticks.asinhInPowers values

            values
            |> Array.map (fun v ->
                Ticks.asinhLabelWith (powerText (plainCounterpart style)) inPowers v,
                (if isTexStyle style && inPowers && v <> 0.0 then Some(texMath (Ticks.asinhLabelWith (powerText style) inPowers v)) else None))
        | _ ->
            let decimals = Ticks.decimalsFor step
            values |> Array.map (fun v -> Ticks.format decimals v, None)

    /// The most ticks a stated step may produce. A step given in the wrong prefix — 50 for 50 nm
    /// on a metre axis — would otherwise draw a solid bar of a hundred million of them.
    [<Literal>]
    let internal MaxStatedTicks = 50

    /// The stated values inside the domain, in order, and the step their labels need.
    let private statedTicks (ticks: TickSpec) (domain: float * float) (axisUnit: string) : float[] * float option =
        let lo, hi = min (fst domain) (snd domain), max (fst domain) (snd domain)
        let slack = 1e-9 * (hi - lo)
        let within (v: float) = v >= lo - slack && v <= hi + slack

        // The smallest gap between stated values sets the decimals their labels need.
        let minGap (sorted: float[]) =
            let gaps = sorted |> Array.pairwise |> Array.map (fun (a, b) -> b - a) |> Array.filter (fun g -> g > 0.0)
            if gaps.Length = 0 then None else Some(Array.min gaps)

        match ticks with
        | TicksAuto -> [||], None
        | TicksEvery step ->
            if not (step > 0.0) || System.Double.IsInfinity step then
                invalidArg "step" (sprintf "Marey: a tick step must be a positive finite number, and %g is not." step)

            let first = ceil (lo / step - 1e-9)
            let last = floor (hi / step + 1e-9)
            let count = int (last - first) + 1

            if count > MaxStatedTicks then
                failwithf
                    "Marey: a tick every %g on an axis over %g … %g%s would be %d ticks, more than %d. The step is in the axis's own numbers, the unit its data is in, not the prefix it is labelled in."
                    step
                    lo
                    hi
                    (if System.String.IsNullOrEmpty axisUnit then "" else " " + axisUnit)
                    count
                    MaxStatedTicks

            Array.init (max 0 count) (fun k -> (first + float k) * step), Some step
        | TicksAt values ->
            let kept = values |> Array.filter within |> Array.sort
            kept, minGap kept
        | TicksNamed named ->
            let kept = named |> Array.map fst |> Array.filter within |> Array.sort
            kept, minGap kept
        | TicksCalendar(n, u) ->
            failwithf
                "Marey: ticks every %d %A are calendar ticks, which only a time axis has. Make the axis one with Chart.withXTime or Chart.withYTime, or state a step in its own numbers."
                n
                u

    /// `ofScalePinnedWith` with the ticks stated. `TicksAuto` is that function exactly.
    /// The most minor ticks an axis draws. Past it a minor step is so fine against the domain that
    /// the ticks are a grey bar, and none are drawn.
    [<Literal>]
    let private MaxMinorTicks = 500

    /// The minor values inside the domain, none on a major one. `majors` are the major
    /// values and `step` the major step, when the majors are a regular step apart.
    let private minorValues (minor: MinorSpec) (kind: ScaleKind) (domain: float * float) (majors: float[]) (step: float option) : float[] =
        let lo, hi = min (fst domain) (snd domain), max (fst domain) (snd domain)
        let span = hi - lo
        let slack = 1e-9 * span

        let notMajor (v: float) (sub: float) =
            majors |> Array.forall (fun m -> abs (v - m) > 1e-6 * sub)

        let multiples (sub: float) =
            if not (sub > 0.0) || System.Double.IsInfinity sub then
                [||]
            else
                let first = ceil (lo / sub - 1e-9)
                let last = floor (hi / sub + 1e-9)
                let count = int (last - first) + 1

                if count <= 0 || count > MaxMinorTicks then
                    [||]
                else
                    Array.init count (fun k -> (first + float k) * sub) |> Array.filter (fun v -> notMajor v sub)

        // Matplotlib's rule: an interval whose step reads 1 or 5 is cut in five, any other in four.
        let divisions (major: float) =
            let mantissa = major / 10.0 ** floor (log10 major)
            let near (x: float) = abs (mantissa - x) < 1e-6
            if near 1.0 || near 5.0 || near 10.0 then 5 else 4

        // The minor ticks of a decade axis: 2 … 9 in each decade, on both sides of zero for
        // asinh, and toward 0 and toward 1 for logit, where the decades toward 1 are 1 − 10⁻ᵏ.
        let decadeSides () =
            match kind with
            | ScaleKind.Logit ->
                let low = Ticks.decadeMinors lo (min hi 0.1) |> Array.filter (fun v -> v < 0.1)
                let high = Ticks.decadeMinors (1.0 - hi) (min (1.0 - lo) 0.1) |> Array.filter (fun v -> v < 0.1) |> Array.map (fun v -> 1.0 - v)
                let middle = [| 0.2; 0.3; 0.4; 0.6; 0.7; 0.8 |] |> Array.filter (fun v -> v > lo && v < hi)
                Array.concat [ low; middle; high ] |> Array.sort |> Array.filter (fun v -> notMajor v (min v (1.0 - v)))
            | ScaleKind.Asinh _ ->
                let k0 = majors |> Array.filter (fun v -> v > 0.0) |> Array.fold min System.Double.PositiveInfinity
                let pos = Ticks.decadeMinors k0 hi
                let neg = Ticks.decadeMinors k0 (-lo) |> Array.map (fun v -> -v)
                Array.append (Array.rev neg) pos |> Array.filter (fun v -> notMajor v (abs v))
            | _ -> [||]

        match minor, kind, step with
        | MinorOff, _, _
        | _, ScaleKind.Ordinal _, _ -> [||]
        | MinorCalendar(n, u), _, _ ->
            failwithf
                "Marey: minor ticks every %d %A are calendar ticks, which only a time axis has. Make the axis one with Chart.withXTime or Chart.withYTime."
                n
                u
        | MinorEvery sub, _, _ -> multiples sub
        | (MinorAuto | MinorCount _), (ScaleKind.Logit | ScaleKind.Asinh _), _ when
            (match kind with
             | ScaleKind.Logit -> Ticks.logitInDecades majors
             | _ -> Ticks.asinhInDecades majors)
            ->
            decadeSides ()
        | (MinorAuto | MinorCount _), ScaleKind.Log b, _ when b = 10.0 && lo > 0.0 ->
            // 2 … 9 in each decade, up to twelve decades.
            let d0 = floor (log10 lo)
            let d1 = ceil (log10 hi)

            if d1 - d0 > 12.0 then
                [||]
            else
                [| for d in d0..d1 do
                       for m in 2.0..9.0 do
                           let v = m * 10.0 ** d
                           if v >= lo - slack && v <= hi + slack && notMajor v v then
                               yield v |]
        | _, ScaleKind.Log _, _ -> [||]
        // Its majors are decades, not a step, so a minor step between them means nothing.
        | (MinorAuto | MinorCount _), ScaleKind.Symlog _, _ -> [||]
        | MinorAuto, _, Some major -> multiples (major / float (divisions major))
        | MinorCount n, _, Some major when n > 1 -> multiples (major / float n)
        | _ -> [||]

    /// **A time axis's spec**: calendar ticks in the zone's wall clock, written concisely, the
    /// zone in the title's bracket and what every instant has in common after the label:
    /// `t, Mar 2026 [Europe/Berlin]` over 27 … 31. No prefix and no power of ten.
    ///
    /// `context` is the domain the title's context is read from, when it is not the axis's own:
    /// a shot's union, so that a pan across midnight keeps one title.
    let private ofTimeTicked<[<Measure>] 'u>
        (context: (float * float) option)
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (style: UnitStyle)
        (tickCount: int)
        (label: string)
        (zone: TimeZone)
        (scale: Scale<'u>)
        : AxisSpec =
        let lo, hi = scale.Domain
        let domain = float lo, float hi

        let stated (values: float[]) =
            let sorted = Array.sort values
            let gaps = sorted |> Array.pairwise |> Array.map (fun (a, b) -> b - a) |> Array.filter (fun g -> g > 0.0)
            if gaps.Length = 0 then Calendar.Days else Calendar.levelOfSeconds (Array.min gaps)

        let step, values, level =
            match ticks with
            | TicksAuto ->
                let step = Calendar.choose tickCount (snd domain - fst domain)
                Some step, Calendar.ticks zone step domain, Calendar.levelOf step
            | TicksCalendar(n, u) ->
                if n < 1 then
                    invalidArg "ticks" (sprintf "Marey: calendar ticks every %d %A: the count must be at least 1." n u)

                let step = Calendar.Every(n, u)

                match Calendar.ticksUpTo MaxStatedTicks zone step domain with
                | Some values -> Some step, values, Calendar.levelOf step
                | None ->
                    failwithf
                        "Marey: a tick every %d %A on the axis '%s' would be more than %d ticks. State a coarser step."
                        n
                        u
                        label
                        MaxStatedTicks
            | stated' ->
                let values, gap = statedTicks stated' domain "s"

                let level =
                    match stated', gap with
                    | TicksEvery s, _ -> Calendar.levelOfSeconds s
                    | _ -> stated values

                None, values, level

        let civil (v: float) = Calendar.civilAt zone v

        let labels =
            let written =
                match format with
                | FormatDate pattern -> values |> Array.map (fun v -> Calendar.pattern pattern (civil v))
                | FormatCustom f -> values |> Array.map f.Format
                | _ -> values |> Array.map (fun v -> Calendar.concise level (civil v))

            match ticks with
            | TicksNamed named ->
                values
                |> Array.mapi (fun i v ->
                    match named |> Array.tryFind (fun (value, _) -> value = v) with
                    | Some(_, name) -> name
                    | None -> written.[i])
            | _ -> written

        let majors = values

        let minorValues =
            let between (sub: Calendar.Step) =
                match Calendar.ticksUpTo MaxMinorTicks zone sub domain with
                | Some vs -> vs |> Array.filter (fun v -> not (Array.contains v majors))
                | None -> [||]

            match minor with
            | MinorOff -> [||]
            | MinorAuto ->
                match step |> Option.bind Calendar.minorOf with
                | Some sub -> between sub
                | None -> [||]
            | MinorCalendar(n, u) when n >= 1 -> between (Calendar.Every(n, u))
            | MinorCalendar _ -> [||]
            | MinorEvery sub ->
                if not (sub > 0.0) || System.Double.IsInfinity sub then
                    [||]
                else
                    let a, b = min (fst domain) (snd domain), max (fst domain) (snd domain)
                    let first = ceil (a / sub - 1e-9)
                    let last = floor (b / sub + 1e-9)
                    let count = int (last - first) + 1

                    if count <= 0 || count > MaxMinorTicks then [||]
                    else Array.init count (fun k -> (first + float k) * sub) |> Array.filter (fun v -> not (Array.contains v majors))
            | MinorCount n when n > 1 ->
                // Each interval between majors cut evenly in seconds: a month is not a multiple
                // of anything below it, so the parts of each month are its own.
                majors
                |> Array.sort
                |> Array.pairwise
                |> Array.collect (fun (a, b) -> Array.init (n - 1) (fun k -> a + (b - a) * float (k + 1) / float n))
            | MinorCount _ -> [||]

        let context =
            match format, ticks with
            | (FormatDate _ | FormatCustom _), _
            | _, TicksNamed _ -> None
            | _ -> Calendar.contextOf zone level (defaultArg context domain)

        let shownLabel =
            match context with
            | Some c when System.String.IsNullOrEmpty label -> c
            | Some c -> label + ", " + c
            | None -> label

        let unitText = zone.Id
        let unitTextTex = if isTexStyle style then Some(Tex.escape zone.Id) else None

        { Title = title shownLabel unitText
          Label = label
          UnitText = unitText
          TitleTex = unitTextTex |> Option.map (title (Tex.escape shownLabel))
          UnitTextTex = unitTextTex
          Prefix = Prefix.none
          Power = 0
          Ticks =
            Array.init values.Length (fun i ->
                { Value = values.[i]
                  Position = scale.Forward(LanguagePrimitives.FloatWithMeasure<'u> values.[i])
                  Label = labels.[i]
                  LabelTex = None })
          Minor = minorValues |> Array.map (fun v -> scale.Forward(LanguagePrimitives.FloatWithMeasure<'u> v)) }

    let private ofScaleTickedPlain<[<Measure>] 'u>
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: Scale<'u>)
        : AxisSpec =
        let lo, hi = scale.Domain
        let domain = float lo, float hi

        let prefix =
            match pin, format with
            | Some p, FormatScientific when p <> Prefix.none ->
                failwithf
                    "Marey: the axis '%s' is pinned to the prefix %s and written in powers of ten. The two are one scaling of the same number; pin Prefix.none or use another format."
                    label
                    p.Name
            | Some p, _ -> p
            | None, FormatScientific -> Prefix.none
            | None, _ -> prefixFor scale.Kind (Prefix.selectForUnit scale.Unit) domain

        let factor = Prefix.factor prefix

        let raw, step =
            match ticks with
            | TicksAuto -> scale.TickHint tickCount, None
            | stated ->
                let values, step = statedTicks stated domain (UnitDisplay.unitText Unicode registry Prefix.none scale.Unit)
                values |> Array.map (fun v -> LanguagePrimitives.FloatWithMeasure<'u> v), step

        let rescaled = raw |> Array.map (fun v -> float v / factor)

        let labelStep = (defaultArg step (float (Ticks.linearStep tickCount scale.Domain))) / factor

        // The common power of ten a scientific axis takes into its title. A linear axis whose
        // numbers no prefix brought near 1 takes one by itself where its labels would run to a
        // row of digits or zeros: from 10⁶ and to 10⁻⁵, matplotlib's limits, which leave a count
        // in the thousands and a year as they are. A stated prefix, `Prefix.none` included, keeps
        // the numbers whole, and so does an animation's pin, under which the power could step
        // from one frame to the next.
        let exponent =
            let largest = rescaled |> Array.fold (fun m v -> max m (abs v)) 0.0
            let order = if largest > 0.0 then int (floor (log10 largest)) else 0

            match format, pin, scale.Kind, ticks with
            | FormatScientific, _, _, _ -> order
            | FormatAuto, None, ScaleKind.Linear, (TicksAuto | TicksEvery _ | TicksAt _) when
                prefix = Prefix.none && (order >= 6 || order <= -5)
                ->
                order
            | _ -> 0

        let labels =
            let step = labelStep

            let formatted =
                match format, scale.Kind with
                | _, ScaleKind.Ordinal _ -> tickLabels style scale.Kind domain step rescaled
                | FormatAuto, _ when exponent = 0 -> tickLabels style scale.Kind domain step rescaled
                | FormatFixed decimals, _ -> rescaled |> Array.map (fun v -> Ticks.format decimals v, None)
                | FormatPercent, _ ->
                    let decimals = Ticks.decimalsFor (step * 100.0)
                    rescaled |> Array.map (fun v -> Ticks.format decimals (v * 100.0) + "%", None)
                | FormatAuto, _
                | FormatScientific, _ ->
                    let power = 10.0 ** float exponent
                    let decimals = Ticks.decimalsFor (step / power)
                    rescaled |> Array.map (fun v -> Ticks.format decimals (v / power), None)
                | FormatCustom f, _ -> rescaled |> Array.map (fun v -> f.Format v, None)
                // Refused before this is reached: only a time axis has dates.
                | FormatDate _, _ -> tickLabels style scale.Kind domain step rescaled

            match ticks with
            | TicksNamed named ->
                // A stated name replaces the number and has no TeX form of its own: it is the
                // caller's prose, escaped by a TeX backend as a title is.
                raw
                |> Array.mapi (fun i v ->
                    match named |> Array.tryFind (fun (value, _) -> value = float v) with
                    | Some(_, name) -> name, None
                    | None -> formatted.[i])
            | _ -> formatted

        let majors = raw |> Array.map float

        // The step the majors are apart: stated, or read off the chosen ladder. Stated or named
        // values have none, so `MinorAuto` divides nothing between them.
        let majorStep =
            match ticks, step with
            | TicksEvery _, Some s -> Some s
            | TicksAuto, _ when majors.Length >= 2 -> Some(abs (majors.[1] - majors.[0]))
            | TicksAuto, _ -> Some(float (Ticks.linearStep tickCount scale.Domain))
            | _ -> None

        let minorPositions =
            minorValues minor scale.Kind domain majors majorStep
            |> Array.map (fun v -> scale.Forward(LanguagePrimitives.FloatWithMeasure<'u> v))

        let ticks =
            Array.init raw.Length (fun i ->
                { Value = rescaled.[i]
                  Position = scale.Forward raw.[i]
                  Label = fst labels.[i]
                  LabelTex = snd labels.[i] })

        // A scientific axis's power stands in front of the unit, as a prefix would: `10⁻³·m`.
        let withPower (style: UnitStyle) (unit: string) =
            if exponent = 0 then
                unit
            else
                let power = powerText style (10.0 ** float exponent)

                if System.String.IsNullOrEmpty unit then power
                else
                    match style with
                    | Unicode -> power + "·" + unit
                    | Ascii -> power + "." + unit
                    | Latex
                    | Siunitx -> power + "\\," + unit

        let unitText =
            UnitDisplay.unitText (plainCounterpart style) registry prefix scale.Unit
            |> withPower (plainCounterpart style)

        let unitTextTex =
            if isTexStyle style then
                Some(UnitDisplay.unitText style registry prefix scale.Unit |> withPower style |> texForText style)
            else
                None

        { Title = title label unitText
          Label = label
          UnitText = unitText
          TitleTex = unitTextTex |> Option.map (title (Tex.escape label))
          UnitTextTex = unitTextTex
          Prefix = prefix
          Power = exponent
          Ticks = ticks
          Minor = minorPositions }

    /// `ofScaleTicked` with the context of a time axis's title read from `context`, when it is
    /// given: a shot's union domain.
    let internal ofScaleTickedIn<[<Measure>] 'u>
        (context: (float * float) option)
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: Scale<'u>)
        : AxisSpec =
        match scale.Kind, format with
        | ScaleKind.Time zone, _ -> ofTimeTicked context ticks minor format style tickCount label zone scale
        | _, FormatDate pattern ->
            failwithf
                "Marey: the axis '%s' is written as dates ('%s'), and only a time axis has dates. Make it one with Chart.withXTime or Chart.withYTime."
                label
                pattern
        | _ -> ofScaleTickedPlain ticks minor format pin style registry tickCount label scale

    let internal ofScaleTicked<[<Measure>] 'u>
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: Scale<'u>)
        : AxisSpec =
        ofScaleTickedIn None ticks minor format pin style registry tickCount label scale

    /// The full form, with the prefix decided somewhere else, as an animation does.
    ///
    /// `pin = None` is `ofScaleWith` exactly: the prefix comes from this scale's own domain.
    /// `Some p` uses `p` instead, and everything downstream of the choice is unchanged — the
    /// tick values are still rescaled to the prefix and the labels still formatted from the
    /// rescaled values, because rescaling is not the part being pinned.
    ///
    /// **Only an animation needs this.** Which decade a prefix is chosen from is a property of
    /// "the numbers", and across a shot the numbers are the union of every frame's domain
    /// rather than the instantaneous one. Without the pin a zoom crossing a decade steps
    /// `mm → µm` mid-shot: the axis *title* changes while the data is the thing supposed to be
    /// moving, and `10⁻¹⁸·m²` can appear and disappear between two frames.
    ///
    /// It is deliberately not a `Prefix` with a "none means auto" convention, because
    /// `Prefix.none` is a real prefix — an axis pinned to unprefixed metres is a thing a caller
    /// may want, and it must not read as "choose for me".
    let internal ofScalePinnedWith<[<Measure>] 'u>
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: Scale<'u>)
        : AxisSpec =
        ofScaleTicked TicksAuto MinorAuto FormatAuto pin style registry tickCount label scale

    /// The full form: choose the registry, the style, the tick count and the label.
    let internal ofScaleWith<[<Measure>] 'u>
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: Scale<'u>)
        : AxisSpec =
        ofScalePinnedWith None style registry tickCount label scale

    /// The payoff, in one call: `Axis.auto Unicode "x" xScale`.
    ///
    /// Registry is `UnitRegistry.si`, tick target is `DefaultTickCount`, prefix selection is
    /// automatic, and the tick *values* are rescaled to match the prefix — which is the whole
    /// point, and the half that a naive implementation forgets.
    let auto<[<Measure>] 'u> (style: UnitStyle) (label: string) (scale: Scale<'u>) : AxisSpec =
        ofScaleWith style UnitRegistry.si DefaultTickCount label scale

    /// Recover the measure from the rank-2 package and take the `Scale<'u>` path. This is
    /// the right way to build an axis from a heterogeneous `PackedSeries list`.
    let internal ofPackedWith (style: UnitStyle) (registry: UnitRegistry) (tickCount: int) (label: string) (packed: PackedScale) =
        packed.Accept
            { new IScaleConsumer<AxisSpec> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) =
                    ofScaleWith style registry tickCount label s }

    let internal ofPacked (style: UnitStyle) (label: string) (packed: PackedScale) =
        ofPackedWith style UnitRegistry.si DefaultTickCount label packed

    /// `ofPackedWith` with the prefix decided elsewhere. See `ofScalePinnedWith`.
    let internal ofPackedPinnedWith
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (packed: PackedScale)
        =
        packed.Accept
            { new IScaleConsumer<AxisSpec> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) =
                    ofScalePinnedWith pin style registry tickCount label s }

    /// `ofPackedTicked` with a time axis's context read from `context`.
    let internal ofPackedTickedIn
        (context: (float * float) option)
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (packed: PackedScale)
        =
        packed.Accept
            { new IScaleConsumer<AxisSpec> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) =
                    ofScaleTickedIn context ticks minor format pin style registry tickCount label s }

    /// `ofPackedPinnedWith` with the ticks stated.
    let internal ofPackedTicked
        (ticks: TickSpec)
        (minor: MinorSpec)
        (format: TickFormat)
        (pin: Prefix option)
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (packed: PackedScale)
        =
        packed.Accept
            { new IScaleConsumer<AxisSpec> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) =
                    ofScaleTicked ticks minor format pin style registry tickCount label s }

    /// The domain a packed scale covers, as plain floats — the half of a pinned prefix that has to
    /// be unioned across an animation's frames before a prefix can be chosen for all of them.
    ///
    /// Plain floats rather than `float<'u>` because the caller is comparing *several* frames'
    /// domains, and the measure is the same on every one of them by construction: it is the
    /// same axis of the same figure at a different time. The measure is recovered where it
    /// matters, in `prefixForPacked`, which is the only thing that consumes this.
    let internal domainOfPacked (packed: PackedScale) : float * float =
        packed.Accept
            { new IScaleConsumer<float * float> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) =
                    let lo, hi = s.Domain
                    float lo, float hi }

    /// The prefix this axis *would* choose if its numbers were `domain` rather than its own —
    /// the other half. The unit comes from the scale, the range from the caller, and a log
    /// scale over a wide range takes none, as `ofScaleWith` would decide.
    let internal prefixForPacked (domain: float * float) (packed: PackedScale) : Prefix =
        packed.Accept
            { new IScaleConsumer<Prefix> with
                member _.Apply<[<Measure>] 'u>(s: Scale<'u>) = prefixFor s.Kind (Prefix.selectForUnit s.Unit) domain }

    /// The reloaded-figure path.
    ///
    /// **This used to be correct for SI-coherent axes only**, because it selected a prefix from
    /// the `Dim` alone and rendered from the `Dim` alone. That made a reloaded electronvolt axis
    /// read `E [kJ]` — same `Dim` as joules, off by 1.6×10⁻¹⁹ — and a reloaded Celsius axis read
    /// `T [K]`, since °C and K also share a `Dim` and differ only by an offset.
    ///
    /// `ToSI` and `OffsetSI` are on `IScaleErased` precisely so this path could be fixed: without
    /// them the information is *destroyed* at save time, and a reloaded non-SI axis can never be
    /// relabelled correctly. Both decisions now go through `Prefix.selectForErased` and
    /// `UnitDisplay.unitTextErased`, which are the same functions the measured path uses, so the
    /// two cannot drift apart again.
    ///
    /// `ofScaleWith` and `ofPackedWith` remain preferable whenever the measure still exists, for
    /// the other reason given in the module note: they own tick formatting, so they can rescale
    /// before formatting rather than after.
    ///
    /// Labels are recomputed from `TickLabel.Value` rather than reused, because the erased
    /// labels were formatted before any prefix was chosen.
    let private ofErasedPlain
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: IScaleErased)
        : AxisSpec =
        let prefix =
            prefixFor scale.Kind (Prefix.selectForErased scale.Symbol scale.Dim scale.ToSI scale.OffsetSI) scale.Domain

        let factor = Prefix.factor prefix
        let raw = scale.Ticks tickCount
        let rescaled = raw |> Array.map (fun t -> t.Value / factor)

        // `float = float<1>`, so the raw erased domain feeds the measure-generic tick helpers
        // unchanged.
        let labels =
            tickLabels style scale.Kind scale.Domain (Ticks.linearStep tickCount scale.Domain / factor) rescaled

        let ticks =
            Array.init raw.Length (fun i ->
                { Value = rescaled.[i]
                  Position = raw.[i].Position
                  Label = fst labels.[i]
                  LabelTex = snd labels.[i] })

        let unitTextIn s =
            UnitDisplay.unitTextErasedWith
                s
                registry
                prefix
                scale.Symbol
                scale.Factors
                scale.Dim
                scale.ToSI
                scale.OffsetSI

        let unitText = unitTextIn (plainCounterpart style)

        let unitTextTex =
            if isTexStyle style then Some(unitTextIn style |> texForText style) else None

        { Title = title label unitText
          Label = label
          UnitText = unitText
          TitleTex = unitTextTex |> Option.map (title (Tex.escape label))
          UnitTextTex = unitTextTex
          Prefix = prefix
          Power = 0
          Ticks = ticks
          Minor = [||] }

    /// The reloaded-figure path, a time axis included: its ticks' labels are the erased scale's
    /// own, which `Erase.scale` writes concisely in the zone.
    let internal ofErasedWith
        (style: UnitStyle)
        (registry: UnitRegistry)
        (tickCount: int)
        (label: string)
        (scale: IScaleErased)
        : AxisSpec =
        match scale.Kind with
        | ScaleKind.Time zone ->
            let lo, hi = scale.Domain
            let level = Calendar.levelOf (Calendar.choose tickCount (hi - lo))

            let shown =
                match Calendar.contextOf zone level scale.Domain with
                | Some c -> if System.String.IsNullOrEmpty label then c else label + ", " + c
                | None -> label

            let unitTextTex = if isTexStyle style then Some(Tex.escape zone.Id) else None

            { Title = title shown zone.Id
              Label = label
              UnitText = zone.Id
              TitleTex = unitTextTex |> Option.map (title (Tex.escape shown))
              UnitTextTex = unitTextTex
              Prefix = Prefix.none
              Power = 0
              Ticks = scale.Ticks tickCount
              Minor = [||] }
        | _ -> ofErasedPlain style registry tickCount label scale

    let internal ofErased (style: UnitStyle) (label: string) (scale: IScaleErased) =
        ofErasedWith style UnitRegistry.si DefaultTickCount label scale
