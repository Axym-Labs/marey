#if FABLE_COMPILER
// Fable recognises an attribute by its full name, so this one, internal and seen only by Fable,
// lets `Marey.Core` reach `Intl` without a reference to Fable.Core: the project takes no
// dependencies, and a named zone under JavaScript has no other way in.
namespace Fable.Core

[<System.AttributeUsage(System.AttributeTargets.All)>]
type internal EmitAttribute(macro: string) =
    inherit System.Attribute()
    member _.Macro = macro
#endif

namespace Marey

open System

/// **The zone an instant is read in**: what a time axis's labels and calendar ticks are counted
/// in. The data never move when the zone changes; only the labels do.
///
/// A record of its name and nothing else, so that it has equality and comparison and a time
/// axis's kind keeps both. `"UTC"`, a fixed offset (`"UTC+01:00"`), or an IANA name
/// (`"Europe/Berlin"`), resolved when an offset is wanted: through `TimeZoneInfo` under .NET and
/// through `Intl` under JavaScript. Made by `TimeZone.utc`, `TimeZone.offset`, `TimeZone.named`
/// and `TimeZone.local`.
type TimeZone = { Id: string }

/// A calendar step's unit, for ticks stated as so many of one (`TicksCalendar (1, CalendarUnit.Month)`).
/// Each is counted from the start of the next one up, in the axis's zone: minutes from the hour,
/// days from the 1st of the month, months from January, ISO weeks from a Monday.
[<RequireQualifiedAccess>]
type CalendarUnit =
    | Second
    | Minute
    | Hour
    | Day
    | Week
    | Month
    | Year

/// Calendar arithmetic in integers, the zones' offsets, and the ticks and labels of a time axis.
///
/// No `DateTime` is used anywhere here. A `DateTime` under JavaScript is a `Date`, which follows
/// the process's zone where .NET's `Utc` kind does not, and has millisecond resolution; integer
/// arithmetic on days and seconds is the same on both runtimes, so the ticks and labels are too.
/// The one thing that is not is a named zone's offset, which comes from the machine's tz data.
[<RequireQualifiedAccess>]
module internal Calendar =

    // ---- Days and civil dates (H. Hinnant's algorithms, proleptic Gregorian) -------------

    /// Floor division and the remainder that goes with it, for negative days before 1970.
    let floorDiv (a: int) (b: int) = if a >= 0 then a / b else (a - b + 1) / b
    let floorMod (a: int) (b: int) = a - b * floorDiv a b

    /// Days since 1970-01-01 of a civil date.
    let daysFromCivil (y: int) (m: int) (d: int) : int =
        let y = if m <= 2 then y - 1 else y
        let era = floorDiv y 400
        let yoe = y - era * 400
        let mp = if m > 2 then m - 3 else m + 9
        let doy = (153 * mp + 2) / 5 + d - 1
        let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy
        era * 146097 + doe - 719468

    /// The civil date of a day since 1970-01-01.
    let civilFromDays (z: int) : int * int * int =
        let z = z + 719468
        let era = floorDiv z 146097
        let doe = z - era * 146097
        let yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365
        let y = yoe + era * 400
        let doy = doe - (365 * yoe + yoe / 4 - yoe / 100)
        let mp = (5 * doy + 2) / 153
        let d = doy - (153 * mp + 2) / 5 + 1
        let m = if mp < 10 then mp + 3 else mp - 9
        (if m <= 2 then y + 1 else y), m, d

    /// The ISO weekday of a day since 1970-01-01, Monday 0 to Sunday 6 (1970-01-01 was a Thursday).
    let weekday (z: int) = floorMod (z + 3) 7

    let daysInMonth (y: int) (m: int) =
        daysFromCivil (if m = 12 then y + 1 else y) (if m = 12 then 1 else m + 1) 1 - daysFromCivil y m 1

    /// A wall-clock reading: the date, the time to the second, and the fraction of a second.
    [<Struct>]
    type Civil =
        { Year: int
          Month: int
          Day: int
          Hour: int
          Minute: int
          Second: int
          Fraction: float }

    /// Seconds since 1970 of a wall clock read as if it were UTC, to its civil reading.
    let civilOfWall (wall: float) : Civil =
        let days = floor (wall / 86400.0)
        let rest = wall - days * 86400.0
        let whole = floor rest
        let s = int whole
        let y, m, d = civilFromDays (int days)

        { Year = y
          Month = m
          Day = d
          Hour = s / 3600
          Minute = (s / 60) % 60
          Second = s % 60
          Fraction = rest - whole }

    let wallOfCivil (y: int) (m: int) (d: int) (h: int) (mi: int) (s: int) : float =
        float (daysFromCivil y m d) * 86400.0 + float (h * 3600 + mi * 60 + s)

    // ---- Zones ----------------------------------------------------------------------------

    /// A fixed offset's seconds east of UTC, from its name, or `None` for a named zone.
    let fixedOffset (id: string) : float option =
        if id = "UTC" then
            Some 0.0
        elif id.Length = 9 && id.StartsWith "UTC" && (id.[3] = '+' || id.[3] = '-') && id.[6] = ':' then
            let digits (s: string) = s |> Seq.forall Char.IsDigit

            let h = id.Substring(4, 2)
            let m = id.Substring(7, 2)

            if digits h && digits m then
                let v = float (int h * 3600 + int m * 60)
                Some(if id.[3] = '-' then -v else v)
            else
                None
        else
            None

#if FABLE_COMPILER
    /// Seconds east of UTC in the named zone at an instant, through `Intl`: the zone's wall clock
    /// at that second, read back as if it were UTC, less the second itself.
    [<Fable.Core.Emit("(function (id, s) { const t = Math.floor(s) * 1000; const f = new Intl.DateTimeFormat('en-US', { timeZone: id, hourCycle: 'h23', year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: 'numeric', second: 'numeric', era: 'short' }); const p = {}; for (const x of f.formatToParts(new Date(t))) p[x.type] = x.value; const y = p.era === 'BC' || p.era === 'B' ? 1 - Number(p.year) : Number(p.year); const d = new Date(0); d.setUTCFullYear(y, Number(p.month) - 1, Number(p.day)); d.setUTCHours(Number(p.hour), Number(p.minute), Number(p.second), 0); return (d.getTime() - t) / 1000; })($0, $1)")>]
    let private namedOffset (_id: string) (_seconds: float) : float = failwith "JavaScript only"

    [<Fable.Core.Emit("(function (id) { try { new Intl.DateTimeFormat('en-US', { timeZone: id }); return true; } catch (e) { return false; } })($0)")>]
    let private knownZone (_id: string) : bool = failwith "JavaScript only"

    [<Fable.Core.Emit("Intl.DateTimeFormat().resolvedOptions().timeZone")>]
    let private machineZone () : string = failwith "JavaScript only"
#else
    let private zones = System.Collections.Concurrent.ConcurrentDictionary<string, TimeZoneInfo>()

    let private find (id: string) =
        zones.GetOrAdd(id, (fun id -> TimeZoneInfo.FindSystemTimeZoneById id))

    let private namedOffset (id: string) (seconds: float) : float =
        // `DateTimeOffset` covers the years 1 to 9999; an instant outside reads the offset at
        // the nearer end, which is the zone's standard time there.
        let s = max -62135596800.0 (min 253402300799.0 (floor seconds))
        (find id).GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds(int64 s)).TotalSeconds

    let private knownZone (id: string) : bool =
        try
            find id |> ignore
            true
        with _ ->
            false

    let private machineZone () : string = TimeZoneInfo.Local.Id
#endif

    /// Whether a named zone is known to this machine.
    let isKnown (id: string) = (fixedOffset id).IsSome || knownZone id

    /// The machine's own zone's name.
    let localId () = machineZone ()

    /// Seconds east of UTC in `zone` at the instant `t`, in seconds since 1970.
    let offsetAt (zone: TimeZone) (t: float) : float =
        match fixedOffset zone.Id with
        | Some v -> v
        | None -> if Double.IsNaN t || Double.IsInfinity t then 0.0 else namedOffset zone.Id t

    /// The wall clock of `zone` at the instant `t`.
    let civilAt (zone: TimeZone) (t: float) : Civil = civilOfWall (t + offsetAt zone t)

    /// The instant a wall clock of `zone` names. A wall clock a spring-forward gap skips is moved
    /// forward by the gap, and one an autumn overlap reads twice is its earlier instant (Python's
    /// `fold=0`). Offsets a day either side are taken to bracket at most one transition.
    let ofWallWith (later: bool) (zone: TimeZone) (wall: float) : float =
        match fixedOffset zone.Id with
        | Some v -> wall - v
        | None ->
            let before = offsetAt zone (wall - 86400.0)
            let after = offsetAt zone (wall + 86400.0)
            let a = wall - before
            let b = wall - after
            let reads (t: float) = t + offsetAt zone t = wall

            match reads a, reads b with
            | true, true -> if later then max a b else min a b
            | true, false -> a
            | false, true -> b
            // In a gap, the offset in force before it: the reading moves on by the gap.
            | false, false -> a

    let ofWall (zone: TimeZone) (wall: float) : float = ofWallWith false zone wall

    // ---- Steps ----------------------------------------------------------------------------

    /// A tick step on a time axis: a decimal fraction of a second, or so many calendar units.
    type Step =
        | Fraction of seconds: float
        | Every of count: int * unit: CalendarUnit

    let unitSeconds (u: CalendarUnit) =
        match u with
        | CalendarUnit.Second -> 1.0
        | CalendarUnit.Minute -> 60.0
        | CalendarUnit.Hour -> 3600.0
        | CalendarUnit.Day -> 86400.0
        | CalendarUnit.Week -> 604800.0
        // The mean Gregorian month and year, which is all a choice of step needs.
        | CalendarUnit.Month -> 2629746.0
        | CalendarUnit.Year -> 31556952.0

    let nominal (step: Step) =
        match step with
        | Fraction s -> s
        | Every(n, u) -> float n * unitSeconds u

    /// Written as literals, not as powers of ten, so that both runtimes read the same doubles.
    let private fractions =
        [| 1e-6; 2e-6; 5e-6; 1e-5; 2e-5; 5e-5; 1e-4; 2e-4; 5e-4; 1e-3; 2e-3; 5e-3; 1e-2; 2e-2; 5e-2; 0.1; 0.2; 0.5 |]

    /// The ladder, finest first: decimals of a second; 1, 2, 5, 10, 15 and 30 seconds and
    /// minutes; 1, 2, 3, 6 and 12 hours; 1 and 2 days; an ISO week; 1, 2, 3 and 6 months; and
    /// 1-2-5 of years.
    let ladder: Step[] =
        [| yield! fractions |> Array.map Fraction
           for n in [ 1; 2; 5; 10; 15; 30 ] -> Every(n, CalendarUnit.Second)
           for n in [ 1; 2; 5; 10; 15; 30 ] -> Every(n, CalendarUnit.Minute)
           for n in [ 1; 2; 3; 6; 12 ] -> Every(n, CalendarUnit.Hour)
           yield Every(1, CalendarUnit.Day)
           yield Every(2, CalendarUnit.Day)
           yield Every(1, CalendarUnit.Week)
           for n in [ 1; 2; 3; 6 ] -> Every(n, CalendarUnit.Month)
           for n in [ 1; 2; 5; 10; 20; 50; 100; 200; 500; 1000; 2000; 5000; 10000; 20000; 50000; 100000 ] -> Every(n, CalendarUnit.Year) |]

    /// The step for about `target` ticks over `span` seconds: the rung nearest `span / target`
    /// by ratio, the coarser of two as near, as `Ticks.niceStep` rounds on its 1-2-5 ladder.
    let choose (target: int) (span: float) : Step =
        let raw = abs span / float (max 1 target)

        if not (raw > 0.0) || Double.IsInfinity raw || Double.IsNaN raw then
            Every(1, CalendarUnit.Day)
        else
            let mutable best = ladder.[0]
            let mutable distance = Double.PositiveInfinity

            for step in ladder do
                let d = abs (log (nominal step / raw))

                if d <= distance + 1e-12 then
                    best <- step
                    distance <- min d distance

            best

    /// The most ticks one call makes, whatever was asked: past it a step is too fine for its axis.
    [<Literal>]
    let MaxTicks = 5000

    /// The instants of `step` inside `[lo, hi]`, in order, counted in `zone`'s wall clock from the
    /// start of each next unit up. `None` when they would be more than `limit`.
    let ticksUpTo (limit: int) (zone: TimeZone) (step: Step) (lo: float, hi: float) : float[] option =
        let a, b = min lo hi, max lo hi

        if Double.IsNaN a || Double.IsNaN b || Double.IsInfinity a || Double.IsInfinity b then
            Some [||]
        elif (b - a) / nominal step > float limit then
            None
        else
            let slack = 1e-9 * max (b - a) (nominal step)
            let within (t: float) = t >= a - slack && t <= b + slack
            let wa = a + offsetAt zone a
            let wb = b + offsetAt zone b
            // Each wall clock a day wider at each end, for a zone whose offset changed in between.
            let ca = civilOfWall (wa - 86400.0)
            let cb = civilOfWall (wb + 86400.0)

            let instants =
                match step with
                | Fraction s ->
                    // Whole seconds of every zone are whole seconds of UTC, so a fraction of one
                    // needs no wall clock: multiples of `s` from each whole second.
                    [| for w in floor a .. floor b do
                           let j0 = max 0 (int (ceil ((a - w) / s - 1e-6)))
                           let j1 = min (int (Num.roundAway (1.0 / s)) - 1) (int (floor ((b - w) / s + 1e-6)))

                           for j in j0..j1 do
                               yield w + float j * s |]
                | Every(n, ((CalendarUnit.Second | CalendarUnit.Minute | CalendarUnit.Hour) as u)) ->
                    let unit = int (unitSeconds u)
                    let parent = if u = CalendarUnit.Hour then 86400 else unit * 60
                    let p0 = floor ((wa - 86400.0) / float parent) * float parent

                    [| let mutable p = p0

                       while p <= wb + 86400.0 do
                           for k in 0..n .. (parent / unit - 1) do
                               yield p + float (k * unit)

                           p <- p + float parent |]
                    |> Array.map (ofWall zone)
                | Every(n, CalendarUnit.Day) ->
                    [| for y in ca.Year .. cb.Year do
                           for m in 1..12 do
                               if (y > ca.Year || m >= ca.Month) && (y < cb.Year || m <= cb.Month) then
                                   for d in 1..n .. daysInMonth y m do
                                       yield wallOfCivil y m d 0 0 0 |]
                    |> Array.map (ofWall zone)
                | Every(n, CalendarUnit.Week) ->
                    let z0 = daysFromCivil ca.Year ca.Month ca.Day
                    let z1 = daysFromCivil cb.Year cb.Month cb.Day

                    [| for z in z0..z1 do
                           // Weeks numbered from the Monday 1970-01-05.
                           if weekday z = 0 && floorMod (floorDiv (z - 4) 7) n = 0 then
                               yield float z * 86400.0 |]
                    |> Array.map (ofWall zone)
                | Every(n, CalendarUnit.Month) ->
                    [| for y in ca.Year .. cb.Year do
                           for m in 1..12 do
                               if (y > ca.Year || m >= ca.Month) && (y < cb.Year || m <= cb.Month) && (m - 1) % n = 0 then
                                   yield wallOfCivil y m 1 0 0 0 |]
                    |> Array.map (ofWall zone)
                | Every(n, CalendarUnit.Year) ->
                    let first = floorDiv ca.Year n * n

                    [| for y in first..n .. cb.Year do
                           yield wallOfCivil y 1 1 0 0 0 |]
                    |> Array.map (ofWall zone)

            let kept = instants |> Array.filter within |> Array.distinct |> Array.sort
            Some(if lo > hi then Array.rev kept else kept)

    /// `ticksUpTo` at `MaxTicks`, with none past it.
    let ticks (zone: TimeZone) (step: Step) (domain: float * float) : float[] =
        defaultArg (ticksUpTo MaxTicks zone step domain) [||]

    /// The minor step under a major one: a step of the ladder, or finer, that divides it into a
    /// few. `None` for a month, which nothing below it divides evenly.
    let minorOf (step: Step) : Step option =
        match step with
        | Fraction s ->
            // Matplotlib's rule: a step whose mantissa reads 1 or 5 is cut in five, any other in four.
            let i = fractions |> Array.findIndex (fun f -> f = s)
            if i = 0 then None
            else
                let mantissa = i % 3
                let parts = if mantissa = 1 then 4.0 else 5.0
                Some(Fraction(s / parts))
        | Every(1, CalendarUnit.Second) -> Some(Fraction 0.2)
        | Every(2, CalendarUnit.Second) -> Some(Fraction 0.5)
        | Every(5, CalendarUnit.Second) -> Some(Every(1, CalendarUnit.Second))
        | Every(10, CalendarUnit.Second) -> Some(Every(2, CalendarUnit.Second))
        | Every((15 | 30), CalendarUnit.Second) -> Some(Every(5, CalendarUnit.Second))
        | Every(1, CalendarUnit.Minute) -> Some(Every(15, CalendarUnit.Second))
        | Every(2, CalendarUnit.Minute) -> Some(Every(30, CalendarUnit.Second))
        | Every(5, CalendarUnit.Minute) -> Some(Every(1, CalendarUnit.Minute))
        | Every(10, CalendarUnit.Minute) -> Some(Every(2, CalendarUnit.Minute))
        | Every((15 | 30), CalendarUnit.Minute) -> Some(Every(5, CalendarUnit.Minute))
        | Every(1, CalendarUnit.Hour) -> Some(Every(15, CalendarUnit.Minute))
        | Every(2, CalendarUnit.Hour) -> Some(Every(30, CalendarUnit.Minute))
        | Every((3 | 6), CalendarUnit.Hour) -> Some(Every(1, CalendarUnit.Hour))
        | Every(12, CalendarUnit.Hour) -> Some(Every(3, CalendarUnit.Hour))
        | Every(1, CalendarUnit.Day) -> Some(Every(6, CalendarUnit.Hour))
        | Every(2, CalendarUnit.Day) -> Some(Every(12, CalendarUnit.Hour))
        | Every(1, CalendarUnit.Week) -> Some(Every(1, CalendarUnit.Day))
        | Every(1, CalendarUnit.Month) -> None
        | Every((2 | 3 | 6), CalendarUnit.Month) -> Some(Every(1, CalendarUnit.Month))
        | Every(1, CalendarUnit.Year) -> Some(Every(3, CalendarUnit.Month))
        | Every(2, CalendarUnit.Year) -> Some(Every(6, CalendarUnit.Month))
        | Every(n, CalendarUnit.Year) ->
            let mantissa = n / int (10.0 ** floor (log10 (float n) + 1e-9))
            Some(Every((if mantissa = 2 then n / 4 else n / 5), CalendarUnit.Year))
        | Every _ -> None

    // ---- Labels ---------------------------------------------------------------------------

    /// What a tick's label is written to: the finest field its level changes.
    type Level =
        | SubSecond of decimals: int
        | Seconds
        | Minutes
        | Days
        | Months
        | Years

    let private rankOf (level: Level) =
        match level with
        | SubSecond _ -> 0
        | Seconds -> 1
        | Minutes -> 2
        | Days -> 3
        | Months -> 4
        | Years -> 5

    let levelOf (step: Step) : Level =
        match step with
        | Fraction s -> SubSecond(Ticks.decimalsFor s)
        | Every(_, CalendarUnit.Second) -> Seconds
        | Every(_, (CalendarUnit.Minute | CalendarUnit.Hour)) -> Minutes
        | Every(_, (CalendarUnit.Day | CalendarUnit.Week)) -> Days
        | Every(_, CalendarUnit.Month) -> Months
        | Every(_, CalendarUnit.Year) -> Years

    /// The level of ticks a stated step of seconds apart, as `TicksEvery` and `TicksAt` give.
    let levelOfSeconds (gap: float) : Level =
        if not (gap > 0.0) || Double.IsInfinity gap then Days
        elif gap < 1.0 then SubSecond(Ticks.decimalsFor gap)
        elif gap < 60.0 then Seconds
        elif gap < 86400.0 then Minutes
        elif gap < 28.0 * 86400.0 then Days
        elif gap < 365.0 * 86400.0 then Months
        else Years

    /// English abbreviations, the same in every culture: never `DateTime.ToString "MMM"`, whose
    /// month names follow the thread's.
    let monthNames = [| "Jan"; "Feb"; "Mar"; "Apr"; "May"; "Jun"; "Jul"; "Aug"; "Sep"; "Oct"; "Nov"; "Dec" |]

    let private two (n: int) = (string n).PadLeft(2, '0')

    let private year (y: int) = if y < 0 then "-" + (string -y).PadLeft(4, '0') else (string y).PadLeft(4, '0')

    let private hhmm (c: Civil) = two c.Hour + ":" + two c.Minute

    /// Seconds and their decimals, `05.25`, the decimals written whole so that one axis's
    /// labels line up.
    let private secondsWith (decimals: int) (c: Civil) =
        let text = Num.fixedPoint decimals (float c.Second + c.Fraction)
        let whole = match text.IndexOf '.' with -1 -> text.Length | i -> i
        String('0', max 0 (2 - whole)) + text

    /// The coarsest field `c` is at the start of.
    let private startOf (c: Civil) : Level =
        if c.Fraction <> 0.0 then SubSecond 3
        elif c.Second <> 0 then Seconds
        elif c.Minute <> 0 || c.Hour <> 0 then Minutes
        elif c.Day <> 1 then Days
        elif c.Month <> 1 then Months
        else Years

    /// **A concise label** (matplotlib's `ConciseDateFormatter`): the finest field the level
    /// changes, `14:00`, `29`, `Mar`, `2027`; a tick where a coarser field rolls over writes that
    /// field instead, `29 Mar` among hours, `Apr` among days, `2027` among months. What every
    /// tick has in common goes once into the title (`contextOf`).
    let concise (level: Level) (c: Civil) : string =
        let at = startOf c

        // A tick off its level's grid, as a stated one can be, writes the finer field it is on.
        match at, level with
        | Years, _ -> year c.Year
        | Months, _ -> monthNames.[c.Month - 1]
        | Days, Days -> string c.Day
        | Days, _ -> string c.Day + " " + monthNames.[c.Month - 1]
        | Minutes, _ -> hhmm c
        | Seconds, Seconds -> two c.Second
        | Seconds, SubSecond d -> secondsWith d c
        | Seconds, _ -> hhmm c + ":" + two c.Second
        | SubSecond _, SubSecond d -> secondsWith d c
        | SubSecond _, _ -> hhmm c + ":" + secondsWith 3 c

    /// What every instant in `[lo, hi]` has in common above what the labels at `level` show, for
    /// the title: `Mar 2026` over days, `29 Mar 2026` over hours, `29 Mar 2026 14:03` over seconds.
    /// `None` when there is nothing.
    let contextOf (zone: TimeZone) (level: Level) (lo: float, hi: float) : string option =
        if Double.IsNaN lo || Double.IsNaN hi || Double.IsInfinity lo || Double.IsInfinity hi then
            None
        else
            let a = civilAt zone (min lo hi)
            let b = civilAt zone (max lo hi)
            let sameYear = a.Year = b.Year
            let sameMonth = sameYear && a.Month = b.Month
            let sameDay = sameMonth && a.Day = b.Day
            let sameMinute = sameDay && a.Hour = b.Hour && a.Minute = b.Minute
            let y = year a.Year
            let my = monthNames.[a.Month - 1] + " " + y
            let dmy = string a.Day + " " + my

            match level with
            | Years -> None
            | Months -> if sameYear then Some y else None
            | Days ->
                if sameMonth then Some my
                elif sameYear then Some y
                else None
            | Minutes ->
                if sameDay then Some dmy
                elif sameMonth then Some my
                elif sameYear then Some y
                else None
            | Seconds
            | SubSecond _ ->
                if sameMinute then Some(dmy + " " + hhmm a)
                elif sameDay then Some dmy
                elif sameMonth then Some my
                elif sameYear then Some y
                else None

    /// Whether ticks at `level` might change a field the context names; with the context held
    /// over a shot, the labels must say what the title no longer does.
    let finerThan (a: Level) (b: Level) = rankOf a < rankOf b

    /// A stated date pattern, `yyyy-MM-dd HH:mm`: `yyyy MM MMM dd HH mm ss fff`, and characters
    /// other than letters as they are. A letter outside those raises, naming it.
    let pattern (text: string) (c: Civil) : string =
        let sb = Text.StringBuilder()
        let mutable i = 0

        while i < text.Length do
            let ch = text.[i]

            if Char.IsLetter ch then
                let mutable j = i
                while j < text.Length && text.[j] = ch do
                    j <- j + 1

                let run = text.Substring(i, j - i)

                let written =
                    match run with
                    | "yyyy" -> year c.Year
                    | "MMM" -> monthNames.[c.Month - 1]
                    | "MM" -> two c.Month
                    | "dd" -> two c.Day
                    | "HH" -> two c.Hour
                    | "mm" -> two c.Minute
                    | "ss" -> two c.Second
                    | "fff" ->
                        let ms = int (floor (c.Fraction * 1000.0 + 1e-6))
                        (string (min 999 ms)).PadLeft(3, '0')
                    | other ->
                        invalidArg
                            "pattern"
                            (sprintf
                                "Marey: the date pattern '%s' has '%s', which is not one of yyyy, MMM, MM, dd, HH, mm, ss and fff."
                                text
                                other)

                sb.Append written |> ignore
                i <- j
            else
                sb.Append ch |> ignore
                i <- i + 1

        sb.ToString()

    /// An instant written to the resolution `r` seconds resolves, in the zone's wall clock:
    /// `2026-03-29 14:03` when a step of `r` is minutes, seconds added below a minute, and their
    /// decimals below a second.
    let reading (zone: TimeZone) (resolution: float) (t: float) : string =
        let c = civilAt zone t
        let date = year c.Year + "-" + two c.Month + "-" + two c.Day

        if resolution >= 86400.0 then
            date
        elif resolution >= 60.0 then
            date + " " + hhmm c
        elif resolution >= 1.0 || not (resolution > 0.0) then
            date + " " + hhmm c + ":" + two c.Second
        else
            date + " " + hhmm c + ":" + secondsWith (min 6 (Ticks.decimalsFor resolution)) c

/// Time zones, for a time axis's labels and calendar ticks.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module TimeZone =

    /// Coordinated Universal Time: the default, and what a goldens-safe figure uses.
    let utc: TimeZone = { Id = "UTC" }

    /// A fixed offset east of UTC, `TimeZone.offset (1, 0)` for `UTC+01:00`, `(-5, -30)` for
    /// `UTC-05:30`. The sign is the hours' unless they are zero; at most 18 hours either way.
    let offset (hours: int, minutes: int) : TimeZone =
        let negative = hours < 0 || (hours = 0 && minutes < 0)
        let h, m = abs hours, abs minutes

        if m > 59 || h * 60 + m > 18 * 60 then
            invalidArg "hours" (sprintf "Marey: a fixed offset of %d h %d min is not one: at most 18 hours either way, and minutes from 0 to 59." hours minutes)

        if h = 0 && m = 0 then
            utc
        else
            { Id = sprintf "UTC%s%s:%s" (if negative then "-" else "+") ((string h).PadLeft(2, '0')) ((string m).PadLeft(2, '0')) }

    /// An IANA zone, `TimeZone.named "Europe/Berlin"`, its offsets from the machine's tz data:
    /// `TimeZoneInfo` under .NET, `Intl` under JavaScript. A name the machine does not know is
    /// refused here, naming it.
    let named (id: string) : TimeZone =
        if System.String.IsNullOrWhiteSpace id then
            invalidArg "id" "Marey: a time zone needs a name, such as \"Europe/Berlin\"."

        if not (Calendar.isKnown id) then
            invalidArg "id" (sprintf "Marey: no time zone named '%s' is known on this machine. IANA names such as \"Europe/Berlin\" are; so are TimeZone.utc and TimeZone.offset." id)

        { Id = id }

    /// The machine's own zone. A figure drawn with it depends on where it was drawn, so no
    /// golden uses it.
    let local: TimeZone = { Id = Calendar.localId () }

    /// Seconds east of UTC in `zone` at the instant `t`, in seconds since 1970.
    let offsetAt (zone: TimeZone) (t: float) : float = Calendar.offsetAt zone t
