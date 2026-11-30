namespace Marey

open System

// `System.TimeZone`, obsolete since .NET 2.0, shares the name; Marey's is written in full here.

/// **Instants as seconds since 1970-01-01T00:00:00Z**, for a time axis.
///
/// An instant is a time, measured in seconds from a fixed origin, so a time series is a series
/// over `float<s>` and every mark that takes seconds takes instants. `Chart.withXTime zone` then
/// makes the axis read them on a calendar; without it they are drawn as a quantity, `t [Gs]`.
///
/// A `DateTime` of kind `Utc` is that instant, one of kind `Local` is converted from the
/// machine's zone, and one of kind `Unspecified`, which is what parsing a logger's CSV gives, is
/// read as UTC, as matplotlib reads it. A naive log written in another zone's wall clock goes
/// through `Time.inZone`.
[<RequireQualifiedAccess>]
module Time =

    /// Seconds since 1970 of the fields of `d` read as UTC, to the resolution the runtime keeps.
    let private fields (d: DateTime) =
        let whole = Calendar.wallOfCivil d.Year d.Month d.Day d.Hour d.Minute d.Second
#if FABLE_COMPILER
        whole + float d.Millisecond / 1000.0
#else
        whole + float (d.Ticks % TimeSpan.TicksPerSecond) / float TimeSpan.TicksPerSecond
#endif

    let private instant (d: DateTime) =
        fields (if d.Kind = DateTimeKind.Local then d.ToUniversalTime() else d)

    /// One instant, `Time.ofDate stamp`: a `DateTime` of kind `Unspecified` is UTC.
    [<CompiledName("OfDate")>]
    let ofDate (d: DateTime) : float<s> = instant d * 1.0<s>

    /// **Instants from `DateTime`s, as seconds since 1970** (`Chart.withXTime` reads them on a
    /// calendar; without it they draw as `t [Gs]`). A `DateTime` of kind `Unspecified` is UTC.
    [<CompiledName("OfDates")>]
    let ofDates (dates: DateTime seq) : Q<s> =
        Q.ofSeq U.second (dates |> Seq.map ofDate)

    /// Instants from `DateTimeOffset`s, which are never ambiguous.
    [<CompiledName("OfOffsets")>]
    let ofOffsets (dates: DateTimeOffset seq) : Q<s> =
        Q.ofSeq U.second (dates |> Seq.map (fun d -> fields d.UtcDateTime * 1.0<s>))

    /// **Wall clocks of `zone`**, as a naive log written in it has them. A wall clock that a
    /// change to summer time skips is moved forward by the gap; one a change back reads twice
    /// is its earlier instant. A `DateTime` of kind `Utc` or `Local` already names its instant
    /// and is read as `ofDates` reads it.
    [<CompiledName("InZone")>]
    let inZone (zone: Marey.TimeZone) (dates: DateTime seq) : Q<s> =
        Q.ofSeq
            U.second
            (dates
             |> Seq.map (fun d ->
                 match d.Kind with
                 | DateTimeKind.Unspecified -> Calendar.ofWall zone (fields d) * 1.0<s>
                 | _ -> ofDate d))

    /// `ofDates` as raw seconds, for a chart built under `open Marey`:
    /// `Chart.Line(Time.seconds stamps, temperature, yUnit = U.kelvin)`.
    [<CompiledName("Seconds")>]
    let seconds (dates: DateTime seq) : float[] =
        dates |> Seq.map (fun d -> instant d) |> Array.ofSeq

    /// The instant `t` seconds since 1970, as a `DateTimeOffset` at UTC.
    [<CompiledName("ToDateTimeOffset")>]
    let toDateTimeOffset (t: float<s>) : DateTimeOffset =
        let epoch = DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)
#if FABLE_COMPILER
        epoch.AddMilliseconds(Num.roundAway (float t * 1000.0))
#else
        epoch.AddTicks(int64 (Num.roundAway (float t * float TimeSpan.TicksPerSecond)))
#endif
