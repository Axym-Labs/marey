/// Calendar arithmetic and zones under JavaScript. The time goldens' ticks and labels are checked
/// byte for byte with the other SVG goldens; this checks what they rest on, the same day count as
/// .NET's for every day from 1900 to 2100, and a named zone read through `Intl`. CI runs it with
/// the process's own zone set to Pacific/Auckland, so a tick or label that went through a
/// JavaScript `Date` in the local zone would come out different from .NET's.
module Marey.Fable.TimeGate

open System
open Marey

let check () : string list =
    let failures = ResizeArray<string>()

    // Every day from 1900 to 2100, against a UTC `DateTime`, which Fable keeps as a `Date` read in
    // UTC: what .NET's suite checks against `DateTime` there.
    let epoch = DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    let mutable d = DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    let last = DateTime(2100, 12, 31, 0, 0, 0, DateTimeKind.Utc)
    let mutable count = 0

    while d <= last && failures.Count < 5 do
        let z = int (Math.Round((d - epoch).TotalDays))

        if Calendar.daysFromCivil d.Year d.Month d.Day <> z || Calendar.civilFromDays z <> (d.Year, d.Month, d.Day) then
            failures.Add(sprintf "day %d (%04d-%02d-%02d)" z d.Year d.Month d.Day)

        d <- d.AddDays 1.0
        count <- count + 1

    if count <> 73414 then
        failures.Add(sprintf "walked %d days, not 73414" count)

    // A naive `DateTime` is UTC, here as in .NET, whatever the process's zone.
    if float (Time.ofDate (DateTime(2026, 3, 29, 2, 30, 0))) <> 1774751400.0 then
        failures.Add(sprintf "a naive 2026-03-29 02:30 is %g s, not 1774751400 s" (float (Time.ofDate (DateTime(2026, 3, 29, 2, 30, 0)))))

    // Europe/Berlin through `Intl`, at its 2026 transitions, and a wall clock in each.
    let berlin = TimeZone.named "Europe/Berlin"
    let at (s: float) (expected: float) =
        let got = TimeZone.offsetAt berlin s
        if got <> expected then failures.Add(sprintf "Europe/Berlin at %g s is %g s east, not %g" s got expected)

    at 1774745999.0 3600.0
    at 1774746000.0 7200.0
    at 1792889999.0 7200.0
    at 1792890000.0 3600.0

    let wall (d: DateTime) = float (Time.inZone berlin [ d ]).[0]

    if wall (DateTime(2026, 3, 29, 2, 30, 0)) <> 1774747800.0 then
        failures.Add "02:30 on 29 March in Berlin is not 01:30 UTC"

    if wall (DateTime(2026, 10, 25, 2, 30, 0)) <> 1792888200.0 then
        failures.Add "02:30 on 25 October in Berlin is not its earlier instant, 00:30 UTC"

    let refused =
        try
            TimeZone.named "Nowhere/Atlantis" |> ignore
            false
        with _ ->
            true

    if not refused then
        failures.Add "an unknown zone was taken"

    List.ofSeq failures
