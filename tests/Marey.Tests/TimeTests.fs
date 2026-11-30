/// Time axes, and the logit and asinh scales: instants in seconds since 1970 read on a calendar
/// in a zone, probabilities on a logit axis, signed decades on an asinh one. Each gate below was
/// made to fail once by the break its comment names before it was trusted.
module Marey.Tests.TimeTests

open System
open System.Globalization
open Xunit
open Marey
open Marey.UnitsOfMeasure

let private extent = Chart.size 640.0 400.0
let private measurer = TextMeasure.approx

let private view (fig: Figure) =
    let shot = Chart.arrangeFor measurer extent fig
    (Chart.panelsIn measurer shot fig).[0]

let private labels (spec: AxisSpec) = spec.Ticks |> Array.map (fun t -> t.Label)

/// Europe/Berlin when this machine's tz data has it; the gates that need a named zone say they
/// skipped when it does not.
let private berlin =
    if Calendar.isKnown "Europe/Berlin" then Some(TimeZone.named "Europe/Berlin") else None

let private skipped (why: string) = Console.WriteLine("SKIPPED: " + why)

/// P1: four days of a lab log every ten minutes from 27 March 2026 00:00 UTC, across the change
/// to summer time in Europe/Berlin on the 29th.
let private p1 (zone: TimeZone) =
    let t0 = Time.ofDate (DateTime(2026, 3, 27, 0, 0, 0, DateTimeKind.Utc))
    let ts = Array.init (4 * 24 * 6) (fun i -> t0 + float i * 600.0<s>)
    let temp = Array.init ts.Length (fun i -> (293.0 + float (i % 144) / 144.0) * 1.0<K>)
    Chart.lineIn U.second U.kelvin ts temp |> Chart.withXTime zone

// ======================================================================================
// A0 — the spikes, kept as checks
// ======================================================================================

module ``calendar arithmetic`` =

    /// Days from a civil date and back, in integers, against `DateTime` for every day from 1900
    /// to 2100. The same walk runs under Node in the Fable gate.
    [<Fact>]
    let ``every day from 1900 to 2100 agrees with DateTime`` () =
        let epoch = DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        let mutable d = DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        let last = DateTime(2100, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        let mutable count = 0

        while d <= last do
            let z = int (d - epoch).TotalDays
            Assert.Equal(z, Calendar.daysFromCivil d.Year d.Month d.Day)
            Assert.Equal((d.Year, d.Month, d.Day), Calendar.civilFromDays z)
            Assert.Equal((int d.DayOfWeek + 6) % 7, Calendar.weekday z)
            d <- d.AddDays 1.0
            count <- count + 1

        Assert.Equal(73414, count)

    /// Europe/Berlin's offset at every hour of 2026 is TimeZoneInfo's; and the transitions are
    /// where the law puts them, 01:00 UTC on the last Sundays of March and October.
    [<Fact>]
    let ``Europe/Berlin's offsets over 2026`` () =
        match berlin with
        | None -> skipped "Europe/Berlin is not in this machine's tz data"
        | Some zone ->
            let info = TimeZoneInfo.FindSystemTimeZoneById "Europe/Berlin"
            let t0 = float (Time.ofDate (DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)))

            for h in 0 .. 8759 do
                let t = t0 + float h * 3600.0
                let expected = info.GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds(int64 t)).TotalSeconds
                Assert.Equal(expected, TimeZone.offsetAt zone t)

            let at (mo: int) (d: int) (h: int) = float (Time.ofDate (DateTime(2026, mo, d, h, 0, 0, DateTimeKind.Utc)))
            Assert.Equal(3600.0, TimeZone.offsetAt zone (at 3 29 1 - 1.0))
            Assert.Equal(7200.0, TimeZone.offsetAt zone (at 3 29 1))
            Assert.Equal(7200.0, TimeZone.offsetAt zone (at 10 25 1 - 1.0))
            Assert.Equal(3600.0, TimeZone.offsetAt zone (at 10 25 1))

    /// The ladder at the default five ticks: 4 days, 6 hours, 90 s and 40 ms. Matplotlib's
    /// `AutoDateLocator` takes 12 h, 1 h, 10 s and 10 ms on the same domains at 640 px: it aims for
    /// three to eleven ticks where Marey aims for five.
    [<Fact>]
    let ``the step chosen for four domains`` () =
        Assert.Equal(Calendar.Every(1, CalendarUnit.Day), Calendar.choose 5 (4.0 * 86400.0))
        Assert.Equal(Calendar.Every(1, CalendarUnit.Hour), Calendar.choose 5 (6.0 * 3600.0))
        Assert.Equal(Calendar.Every(15, CalendarUnit.Second), Calendar.choose 5 90.0)
        Assert.Equal(Calendar.Fraction 0.01, Calendar.choose 5 0.04)

// ======================================================================================
// A1 — instants. Break: take the later instant in an overlap.
// ======================================================================================

module ``instants`` =

    [<Fact>]
    let ``a DateTime of kind Unspecified is UTC`` () =
        let naive = DateTime(2026, 3, 29, 2, 30, 0)
        let utc = DateTime(2026, 3, 29, 2, 30, 0, DateTimeKind.Utc)
        Assert.Equal(DateTimeKind.Unspecified, naive.Kind)
        Assert.Equal(Time.ofDate utc, Time.ofDate naive)
        Assert.Equal<float<s>[]>((Time.ofDates [ utc ]).Values, (Time.ofDates [ naive ]).Values)
        Assert.Equal<float[]>([| float (Time.ofDate utc) |], Time.seconds [ naive ])
        Assert.Equal(1774751400.0<s>, Time.ofDate utc)

    [<Fact>]
    let ``a wall clock in a gap moves forward, and one in an overlap is the earlier instant`` () =
        match berlin with
        | None -> skipped "Europe/Berlin is not in this machine's tz data"
        | Some zone ->
            let read (d: DateTime) = Time.toDateTimeOffset (Time.inZone zone [ d ]).[0]

            // 02:30 on 29 March does not exist in Berlin: it is 03:30 CEST, 01:30 UTC.
            Assert.Equal(DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), read (DateTime(2026, 3, 29, 2, 30, 0)))
            // 02:30 on 25 October happens twice: the first, in CEST, is 00:30 UTC.
            Assert.Equal(DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), read (DateTime(2026, 10, 25, 2, 30, 0)))
            // A DateTimeOffset names its instant, and so does a Utc DateTime given to inZone.
            let offset = DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours 1.0)
            Assert.Equal((Time.ofOffsets [ offset ]).[0], Time.ofDate (DateTime(2026, 10, 25, 1, 30, 0, DateTimeKind.Utc)))
            Assert.Equal((Time.inZone zone [ DateTime(2026, 10, 25, 1, 30, 0, DateTimeKind.Utc) ]).[0], (Time.ofOffsets [ offset ]).[0])

    [<Fact>]
    let ``a fixed offset's wall clock is that offset`` () =
        let t = (Time.inZone (TimeZone.offset (1, 0)) [ DateTime(2026, 6, 12, 12, 0, 0) ]).[0]
        Assert.Equal(Time.ofDate (DateTime(2026, 6, 12, 11, 0, 0, DateTimeKind.Utc)), t)
        Assert.Equal("UTC+01:00", (TimeZone.offset (1, 0)).Id)
        Assert.Equal("UTC-05:30", (TimeZone.offset (-5, -30)).Id)
        Assert.Equal(TimeZone.utc, TimeZone.offset (0, 0))

    [<Fact>]
    let ``an unknown zone is refused, naming it`` () =
        let e = Assert.Throws<ArgumentException>(fun () -> TimeZone.named "Nowhere/Atlantis" |> ignore)
        Assert.Contains("Nowhere/Atlantis", e.Message)

    [<Fact>]
    let ``instants come back as the DateTimeOffset they were`` () =
        let d = DateTimeOffset(2026, 3, 29, 14, 3, 7, 250, TimeSpan.Zero)
        Assert.Equal(d, Time.toDateTimeOffset (Time.ofOffsets [ d ]).[0])

// ======================================================================================
// A2 — kinds agree. Break: drop the kind comparison from `agreeOn`.
// ======================================================================================

module ``kinds agree`` =

    let private elapsed =
        Chart.lineIn U.second U.kelvin (Array.init 49 (fun i -> float i * 3600.0<s>)) (Array.create 49 293.0<K>)

    [<Fact>]
    let ``an instants layer on an elapsed-seconds panel is refused, naming both kinds`` () =
        let fig = elapsed |> Chart.overlay (p1 TimeZone.utc)
        let e = Assert.ThrowsAny<exn>(fun () -> Chart.toScene extent fig |> ignore)
        Assert.Contains("linear", e.Message)
        Assert.Contains("time", e.Message)
        Assert.Contains("UTC", e.Message)

    [<Fact>]
    let ``two time axes in different zones are refused, naming both zones`` () =
        let e =
            Assert.ThrowsAny<exn>(fun () ->
                p1 TimeZone.utc |> Chart.above (p1 (TimeZone.offset (1, 0))) |> Chart.shareX |> Chart.toScene extent |> ignore)
        Assert.Contains("UTC+01:00", e.Message)
        Assert.Contains("against UTC", e.Message)

    [<Fact>]
    let ``two time axes in one zone share`` () =
        let fig = p1 TimeZone.utc |> Chart.above (p1 TimeZone.utc) |> Chart.shareX
        Chart.toScene extent fig |> ignore

// ======================================================================================
// A3 — calendar ticks. Break: compute the ticks in UTC.
// ======================================================================================

module ``calendar ticks`` =

    [<Fact>]
    let ``P1 in Europe/Berlin is ticked at local midnights across summer time`` () =
        match berlin with
        | None -> skipped "Europe/Berlin is not in this machine's tz data"
        | Some zone ->
            let v = view (p1 zone)
            let ticks = v.XAxis.Ticks |> Array.map (fun t -> t.Value)

            for t in ticks do
                let c = Calendar.civilAt zone t
                Assert.True((c.Hour, c.Minute, c.Second) = (0, 0, 0), sprintf "a tick at %02d:%02d local" c.Hour c.Minute)

            let gaps = ticks |> Array.pairwise |> Array.map (fun (a, b) -> (b - a) / 3600.0)
            Assert.Equal<float[]>([| 24.0; 24.0; 23.0; 24.0 |], gaps)
            Assert.Equal<string[]>([| "27"; "28"; "29"; "30"; "31" |], labels v.XAxis)
            Assert.Equal("t, Mar 2026 [Europe/Berlin]", v.XAxis.Title)

    [<Fact>]
    let ``stated calendar ticks count from each parent's start`` () =
        let t0 = Time.ofDate (DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc))
        let year =
            Chart.lineIn U.second U.one [| t0; t0 + 364.0 * 86400.0<s> |] [| 0.0; 1.0 |]
            |> Chart.withXTime TimeZone.utc
            |> Chart.withXDomain (float t0) (float t0 + 364.0 * 86400.0)
        Assert.Equal<string[]>([| "2026"; "Apr"; "Jul"; "Oct" |], labels (view (year |> Chart.withXTicksCalendar 3 CalendarUnit.Month)).XAxis)

        let day =
            Chart.lineIn U.second U.one [| t0; t0 + 86399.0<s> |] [| 0.0; 1.0 |]
            |> Chart.withXTime TimeZone.utc
            |> Chart.withXDomain (float t0) (float t0 + 86399.0)
        Assert.Equal<string[]>([| "2026"; "06:00"; "12:00"; "18:00" |], labels (view (day |> Chart.withXTicksCalendar 6 CalendarUnit.Hour)).XAxis)

    [<Fact>]
    let ``a stated pattern writes every tick, and an unknown letter is refused`` () =
        let fig = p1 TimeZone.utc |> Chart.withXDateFormat "dd.MM. HH:mm"
        let v = view fig
        Assert.Equal("27.03. 00:00", (labels v.XAxis).[0])
        Assert.Equal("t [UTC]", v.XAxis.Title)
        let e = Assert.Throws<ArgumentException>(fun () -> p1 TimeZone.utc |> Chart.withXDateFormat "yyyy-MM-ddTHH" |> ignore)
        Assert.Contains("'T'", e.Message)

    [<Fact>]
    let ``calendar ticks on an axis that is not a time axis are refused`` () =
        let fig = Chart.lineIn U.second U.metre [| 0.0<s>; 10.0<s> |] [| 0.0<m>; 1.0<m> |] |> Chart.withXTicksCalendar 1 CalendarUnit.Day
        let e = Assert.ThrowsAny<exn>(fun () -> Chart.toScene extent fig |> ignore)
        Assert.Contains("time axis", e.Message)

    /// A time axis has no prefix and no power of ten: P1 as plain seconds reads `t [Gs]`.
    [<Fact>]
    let ``an instant takes no prefix`` () =
        let plain = Chart.lineIn U.second U.kelvin [| 1.7745e9<s>; 1.7749e9<s> |] [| 1.0<K>; 2.0<K> |]
        Assert.Equal("t [Gs]", (view plain).XAxis.Title)
        let timed = view (plain |> Chart.withXTime TimeZone.utc)
        Assert.Equal(Prefix.none, timed.XAxis.Prefix)
        Assert.Equal(0, timed.XAxis.Power)

// ======================================================================================
// A4 — culture. Break: take month names from `DateTime.ToString "MMM"`.
// ======================================================================================

module ``culture`` =

    let private timeGoldens =
        GoldenScenes.svg |> List.filter (fun (name, _) -> name.StartsWith "figure-time-")

    [<Theory>]
    [<InlineData("de-DE")>]
    [<InlineData("ja-JP")>]
    let ``every time golden is the same in another culture`` (culture: string) =
        Assert.Equal(4, timeGoldens.Length)
        let before = CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture

        try
            CultureInfo.CurrentCulture <- CultureInfo culture
            CultureInfo.CurrentUICulture <- CultureInfo culture

            for name, render in timeGoldens do
                Golden.check (name + ".svg") (render ())
        finally
            CultureInfo.CurrentCulture <- fst before
            CultureInfo.CurrentUICulture <- snd before

// ======================================================================================
// A6 — zoom. Break: restore the relative guard.
// ======================================================================================

module ``zooming a time axis`` =

    [<Fact>]
    let ``a live zoom on P1 reaches a millisecond, ticked and read in milliseconds`` () =
        let l = interact { return p1 TimeZone.utc }
        let first (s: LiveState) = (Live.panels l s).[0]
        let span (s: LiveState) = let lo, hi = (first s).X.Domain in hi - lo

        // Each drag takes the middle tenth of the x axis, flat, so only x zooms.
        let rec zoom (s: LiveState) (n: int) =
            if span s <= 1e-3 || n = 0 then
                s
            else
                let v = first s
                let w = v.Plot.X1 - v.Plot.X0
                let y = (v.Plot.Y0 + v.Plot.Y1) / 2.0
                let x0 = v.Plot.X0 + 0.45 * w
                let next = Live.step l s (Zoom { X0 = x0; Y0 = y; X1 = x0 + 0.1 * w; Y1 = y + 1.0<px> })
                if Object.ReferenceEquals(next, s) then s else zoom next (n - 1)

        let s = zoom (Live.init l) 20
        Assert.True(span s <= 1e-3, sprintf "the zoom stopped at a span of %g s" (span s))

        let v = first s
        let ticks = labels v.XAxis
        Assert.NotEmpty ticks
        // Every tick is seconds and a fraction: `ss.ffff`.
        Assert.All(ticks, fun t -> Assert.Matches(@"^\d\d\.\d{3,}$|^\d\d:\d\d", t))

        let reading =
            PanelView.read { X = (v.Plot.X0 + v.Plot.X1) / 2.0; Y = (v.Plot.Y0 + v.Plot.Y1) / 2.0 } v
            |> Option.get

        Assert.Matches(@"^t = \d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3,} \[UTC\]$", reading.[0])

// ======================================================================================
// A7 — shots. Break: unpin the context.
// ======================================================================================

module ``a shot across midnight`` =

    /// Six hours of P1, panned over 48 frames from 16:00 on the 29th to 22:00, so that the later
    /// frames are wholly on the 30th.
    let private frame (u: float) =
        let t0 = float (Time.ofDate (DateTime(2026, 3, 29, 16, 0, 0, DateTimeKind.Utc))) + u * 6.0 * 3600.0
        p1 TimeZone.utc |> Chart.withXDomain t0 (t0 + 6.0 * 3600.0)

    let private xTitles (node: Node) =
        node
        |> Scene.fold
            (fun acc n ->
                match n with
                | Text t when t.Text.EndsWith "[UTC]" -> t.Text :: acc
                | _ -> acc)
            []

    let private frames = Array.init 48 (fun i -> float i / 47.0)

    [<Fact>]
    let ``laid out per frame, the title steps at midnight`` () =
        let titles = frames |> Array.collect (fun u -> xTitles (Chart.toScene extent (frame u)) |> Array.ofList)
        Assert.True((Array.distinct titles).Length > 1, "the fixture must cross midnight, or the gate below is vacuous")

    [<Fact>]
    let ``in a shot, one title over all 48 frames`` () =
        let shot = Chart.arrangeUnion 48 measurer extent frame
        let titles = frames |> Array.collect (fun u -> xTitles (Chart.toSceneIn measurer shot (frame u)) |> Array.ofList)
        Assert.Equal(48, titles.Length)
        Assert.Equal<string[]>([| "t, Mar 2026 [UTC]" |], Array.distinct titles)

// ======================================================================================
// A8 — logit. Break: the readout through `Forward` instead of `Inverse`.
// ======================================================================================

module ``logit`` =

    [<Fact>]
    let ``P5 on a logit y is ticked in decades and read in probabilities`` () =
        let v = view GoldenScenes.Time.logitFigure
        Assert.Equal<string[]>([| "0.001"; "0.01"; "0.1"; "0.5"; "0.9"; "0.99"; "0.999" |], labels v.YAxis)

        let h = v.Plot.Y1 - v.Plot.Y0
        let y = v.Plot.Y1 - float (v.Y.Project 0.997) * h
        // The probability, to the places one px resolves there: a pixel near 0.997 is 1.4 × 10⁻⁴
        // of it, so four places. The workaround's log-odds read 5.8 at the same pixel.
        let reading = PanelView.read { X = (v.Plot.X0 + v.Plot.X1) / 2.0; Y = y } v |> Option.get
        Assert.Equal("efficiency = 0.9970", reading.[1])

    [<Fact>]
    let ``past three nines a logit tick is a power of ten`` () =
        Assert.Equal("1−10⁻⁴", Ticks.logitLabelWith Ticks.formatPower "−" (1.0 - 1e-4))
        Assert.Equal("10⁻⁴", Ticks.logitLabelWith Ticks.formatPower "−" 1e-4)
        Assert.Equal("0.999", Ticks.logitLabelWith Ticks.formatPower "−" (1.0 - 1e-3))

    [<Fact>]
    let ``a dimensioned axis is refused, naming the unit`` () =
        let e =
            Assert.ThrowsAny<exn>(fun () ->
                Chart.lineIn U.second U.metre [| 0.0<s>; 1.0<s> |] [| 0.1<m>; 0.9<m> |] |> Chart.withYLogit |> ignore)

        Assert.Contains("m", e.Message)
        Assert.Contains("logit", e.Message)

    [<Fact>]
    let ``values at 0, at 1 and outside are not drawn, and counted`` () =
        let fig =
            Chart.lineIn U.second U.one [| 0.0<s>; 1.0<s>; 2.0<s>; 3.0<s>; 4.0<s> |] [| 0.0; 0.2; 0.7; 1.0; 1.3 |]
            |> Chart.withYLogit

        let rec panels (n: Node) =
            match n with
            | Annotated(s, inner) -> (if s.Role = RoleOther "panel" then [ s ] else []) @ panels inner
            | Group ns -> ns |> Array.toList |> List.collect panels
            | Keyed(_, inner)
            | Clip(_, inner)
            | Transform(_, inner)
            | Opacity(_, inner) -> panels inner
            | _ -> []

        let panel = panels (Chart.toScene extent fig) |> List.exactlyOne
        Assert.Contains(("dropped-values", "3"), panel.Data)
        let (lo, hi) = (view fig).Y.Domain
        Assert.Equal(0.2, lo, 12)
        Assert.Equal(0.7, hi, 12)

// ======================================================================================
// A9 — asinh. Break: swap in symlog's forward.
// ======================================================================================

module ``asinh`` =

    [<Fact>]
    let ``P5's signed current is ticked at zero and signed decades`` () =
        let v =
            let shot = Chart.arrangeFor measurer GoldenScenes.Time.asinhSurface GoldenScenes.Time.asinhFigure
            (Chart.panelsIn measurer shot GoldenScenes.Time.asinhFigure).[0]

        let factor = Prefix.factor v.YAxis.Prefix
        let values = v.YAxis.Ticks |> Array.map (fun t -> Num.roundAway (t.Value * factor * 1e6) / 1e6)

        for expected in [ 0.0; 1.0; -1.0; 10.0; -10.0; 100.0; -100.0; 1000.0; -1000.0 ] do
            Assert.Contains(expected, values)

        for value in values do
            Assert.True(value = 0.0 || Array.contains (abs value) Ticks.decades, sprintf "%g is not zero or a decade" value)

    /// The logarithm logit and asinh project through, written in IEEE arithmetic so that Node
    /// gets the same double: within an ulp of `Math.Log` over twenty decades either side of one,
    /// and exact where the logarithm is.
    [<Fact>]
    let ``the portable logarithm is within an ulp of Math.Log`` () =
        let ulp (v: float) = abs (BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits v + 1L) - v)
        let rng = Random 7

        for _ in 1..200000 do
            let x = 10.0 ** (rng.NextDouble() * 40.0 - 20.0)
            let expected = Math.Log x
            Assert.True(abs (Num.ln x - expected) <= ulp expected, sprintf "ln %.17g: %.17g against %.17g" x (Num.ln x) expected)

        Assert.Equal(0.0, Num.ln 1.0)
        Assert.Equal(Math.Log 2.0, Num.ln 2.0)
        Assert.Equal(Math.Log 5e-324, Num.ln 5e-324)
        Assert.True(Double.IsNaN(Num.ln -1.0))
        Assert.Equal(Double.NegativeInfinity, Num.ln 0.0)

    /// The first derivative of the projection from either side of ±w, by Richardson's
    /// extrapolation of one-sided differences, agrees to 1e-9 of itself.
    [<Fact>]
    let ``the projection is smooth at the linear width`` () =
        let w = 1.0
        let s = Scale.asinh w U.ampere (-30000.0<A>, 30000.0<A>)
        let f (x: float) = float (s.Forward(x * 1.0<A>))

        let slope (x: float) (side: float) =
            let d (h: float) = (f (x + side * h) - f x) / (side * h)
            let h = 1e-3 * w
            // Two rounds of Richardson: the error is then of order h³.
            let r1 (h: float) = 2.0 * d (h / 2.0) - d h
            (4.0 * r1 (h / 2.0) - r1 h) / 3.0

        for x in [ w; -w ] do
            let left = slope x -1.0
            let right = slope x 1.0
            Assert.True(abs (left - right) <= 1e-9 * abs right, sprintf "at %g the slope is %.15g from the left and %.15g from the right" x left right)
