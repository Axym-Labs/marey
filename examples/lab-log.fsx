(*  A laboratory's temperature and humidity over four days: dates on an axis.

    Run it:  dotnet fsi examples/lab-log.fsx
    Writes:  lab-log.svg, lab-log-29-march.svg and lab-log-live.html in the current directory.

    The logger's clock is set to Berlin's wall clock, as a lab's usually is, and its CSV holds
    naive times. Between them the four days cross the change to summer time on Sunday
    29 March 2026, when the clocks went from 02:00 to 03:00: that day is 23 hours long, and the
    log has no line between 02:00 and 03:00.

    `Time.inZone` reads the naive times as Berlin's wall clock and gives the instants;
    `Chart.withXTime` puts them on a calendar in that zone, ticked at local midnights; the humidity
    is on a second y axis; elapsed hours since the log began run along the top; and a zoom onto
    the 29th, as a reader's drag would make it, ticks the hours of that day. *)

#r "nuget: Marey.Plot"
#r "nuget: Marey.Interact"
#r "nuget: Marey.Html"
#r "nuget: Marey.Backend.Svg"

open System
open Marey
open Marey.UnitsOfMeasure

let berlin = TimeZone.named "Europe/Berlin"

// The log, as the logger wrote it: every ten minutes of Berlin's wall clock from Friday 27 March
// 2026, 00:00, as naive `DateTime`s. The wall clock comes from the instants here only so that
// the script has a log to read; a real one would be parsed from the file.
let firstInstant = Time.ofDate (DateTime(2026, 3, 26, 23, 0, 0, DateTimeKind.Utc))
let instants = Array.init (4 * 24 * 6) (fun i -> firstInstant + float i * 600.0<s>)

let wallClock (t: float<s>) =
    let offset = TimeZone.offsetAt berlin (float t)
    (Time.toDateTimeOffset (t + offset * 1.0<s>)).DateTime |> fun d -> DateTime.SpecifyKind(d, DateTimeKind.Unspecified)

let log = instants |> Array.map wallClock

// What a reader of the file does: the naive times are Berlin's.
let stamps = Time.inZone berlin log

printfn "the log has no line between 02:00 and 03:00 on 29 March: %b"
    (log |> Array.forall (fun d -> not (d.Day = 29 && d.Hour = 2)))

printfn "Time.inZone gives back the logger's instants: %b" (stamps.Values = instants)

// A heated lab: warm in the working day, cooler at night, the humidity the other way round.
let hourOfDay (d: DateTime) = float d.Hour + float d.Minute / 60.0
let working (d: DateTime) = if hourOfDay d >= 7.0 && hourOfDay d < 19.0 then 1.0 else 0.0

let temperature =
    log |> Array.map (fun d -> (293.2 + 1.6 * working d + 0.4 * sin (2.0 * Math.PI * hourOfDay d / 24.0)) * 1.0<K>)

let humidity =
    log |> Array.map (fun d -> (0.46 - 0.08 * working d + 0.02 * cos (2.0 * Math.PI * hourOfDay d / 24.0)) * 1.0<1>)

let humiditySide =
    Chart.line stamps (U.one.Of humidity)
    |> Chart.withName "humidity"
    |> Chart.withXTime berlin
    |> Chart.withYTickFormat FormatPercent

let labLog =
    Chart.line stamps (U.kelvin.Of temperature)
    |> Chart.withName "temperature"
    |> Chart.withXTime berlin
    |> Chart.withRightAxis humiditySide
    |> Chart.withRightYLabel "relative humidity"
    |> Chart.withYLabel "T"
    |> Chart.withTopAxisElapsed U.hour (Time.toDateTimeOffset firstInstant).UtcDateTime
    |> Chart.withTopAxisLabel "since the log began"
    |> Chart.withLegend LegendBottomRight
    |> Chart.withTitle "The lab, 27 to 30 March 2026"

let size = Chart.size 760.0 440.0
let out (name: string) = IO.Path.Combine(Environment.CurrentDirectory, name)

labLog |> Chart.toFile SvgBackend.render (out "lab-log.svg") size
printfn "wrote %s" (out "lab-log.svg")

// The axis as a reader sees it: local midnights, the 29th an hour short.
let view (fig: Figure) =
    let shot = Chart.arrangeFor TextMeasure.approx size fig
    (Chart.panelsIn TextMeasure.approx shot fig).[0]

let axis = (view labLog).XAxis
printfn "x axis: %s, ticks %s" axis.Title (axis.Ticks |> Array.map (fun t -> t.Label) |> String.concat " ")

let hoursBetween =
    axis.Ticks |> Array.pairwise |> Array.map (fun (a, b) -> (b.Value - a.Value) / 3600.0)

printfn "hours between the ticks: %s" (hoursBetween |> Array.map string |> String.concat ", ")
printfn "the 29th is 23 hours long: %b" (Array.contains 23.0 hoursBetween)

// The same figure live: a drag across the 29th, from its midnight to the next, zooms onto it.
let live = interact { return labLog }
let atStart = Live.init live
let before = (Live.panels live atStart).[0]

let pxOf (t: float<s>) =
    before.Plot.X0 + float (before.X.Project(float t)) * (before.Plot.X1 - before.Plot.X0)

let midnight (day: int) = (Time.inZone berlin [ DateTime(2026, 3, day, 0, 0, 0) ]).[0]
let y = (before.Plot.Y0 + before.Plot.Y1) / 2.0
let zoomed = Live.step live atStart (Zoom { X0 = pxOf (midnight 29); Y0 = y; X1 = pxOf (midnight 30); Y1 = y + 1.0<px> })
let day = (Live.panels live zoomed).[0]

printfn "zoomed onto the 29th: %s, ticks %s" day.XAxis.Title (day.XAxis.Ticks |> Array.map (fun t -> t.Label) |> String.concat " ")
printfn "the pointer reads: %s" (PanelView.read { X = (day.Plot.X0 + day.Plot.X1) / 2.0; Y = y } day |> Option.map (String.concat "; ") |> Option.defaultValue "")

Live.view live zoomed |> Chart.toFile SvgBackend.render (out "lab-log-29-march.svg") size
printfn "wrote %s" (out "lab-log-29-march.svg")

IO.File.WriteAllText(out "lab-log-live.html", Html.widget live atStart false)
printfn "wrote %s" (out "lab-log-live.html")
