# 4. Axes and scales

An axis is linear unless it is told otherwise, and its domain, ticks, prefix and title come from
the data and the unit. Each can be stated instead.

**Scales.** `withXLog` and `withYLog` put an axis on a base-10 log scale. `withXScaleKind` takes
any of the others: `ScaleKind.Log b`, `ScaleKind.Symlog (b, linthresh)` for data that crosses zero,
`ScaleKind.Power p` and `ScaleKind.Reciprocal`. `withYLogit`, `withYAsinh` and `withXTime` take the
three below the Bode plot, for probabilities, signed decades and instants. A scale belongs to the
axis, so a layer added afterwards is drawn on it too. `withXDomain` and `withYDomain` pin a domain.
A log axis that spans three decades or fewer is ticked in plain numbers under an SI prefix; a wider
one is ticked in powers of ten, `10⁻⁸`, and takes no prefix.

**Ticks.** Ticks are chosen on a 1-2-5 ladder unless they are stated. A stated tick is in the
axis's own unit, not its prefix, so it means the same on every figure, and the axis still chooses
its prefix: `withXTicksEvery U.metre 50e-9<m>` on a nanometre axis ticks every 50 nm.
`withXTicksAt` states the values and `withXTicksNamed` the labels too, which is how a band
structure's axis reads `X Γ X`. `withXMinorTicks` takes `MinorAuto`, `MinorOff`, `MinorCount n`
or `MinorEvery step`, and on a log axis the automatic minor ticks fill each decade.

```fsharp
let spectrumAxis =
    Chart.lineIn U.metre U.one [| 400e-9<m>; 700e-9<m> |] [| 0.2; 0.8 |]
    |> Chart.withXDomain 400e-9 700e-9
    |> Chart.withXTicksEvery U.metre 50e-9<m>
    |> Chart.withXMinorTicks (MinorEvery 10e-9)

let spectrumSvg = spectrumAxis |> Chart.render SvgBackend.render size
printfn "ticked every 50 nm: %b" (spectrumSvg.Contains ">450<" && spectrumSvg.Contains "[nm]")
```

**Numbers and titles.** `withXPrefix` writes an axis in a prefix of your choosing, `Prefix.none`
for plain metres. `withXTickFormat` takes `FormatFixed n`, `FormatPercent`, `FormatScientific` or
`TickFormat.custom`. An axis no prefix can carry, a dimensionless one or one with no unit stated,
takes a power of ten into its title once its ticks reach 10⁶ or fall to 10⁻⁵. Counts up to
4×10⁹ read `y [10⁹]` over ticks of `0` to `4`. `withXPrefix Prefix.none` keeps the digits.
`withXReversed` runs an axis from its high end, for a depth or a magnitude.
`withXLabel` replaces the quantity in the title and keeps the unit, and `withUnitStyle` spells the
unit in `Unicode`, `Ascii`, `Latex` or `Siunitx`. Each verb has a `Y` form.

**A second y axis.** `withRightAxis` takes a figure built as any other and draws its layers
against an axis on the right, as matplotlib's `twinx` does. The two sides must agree on x, which is
checked when they meet. A side with one series draws its numbers and title in that series' colour,
and the legend takes both sides. `withYLog` sets the left side's scale and `withRightYLog` the
right's. A second axis that reads the *same* quantity in other numbers is
`withTopAxisIn` or `withRightAxisIn`, or a map as in §2.

## A Bode plot

The response of a second-order low-pass filter with a cutoff of 1 kHz and a damping ratio of 0.15.
Its gain is on a log axis against four decades of frequency, and its phase is on the right, ticked
at the multiples of π/2 it passes through.

```fsharp output=bode
let cutoff = 1000.0<Hz>
let zeta = 0.15
let bodeFrequencies = Array.init 241 (fun i -> 10.0<Hz> * 10.0 ** (float i / 60.0))

let gain (f: float<Hz>) =
    let r = f / cutoff
    1.0 / sqrt ((1.0 - r * r) ** 2.0 + (2.0 * zeta * r) ** 2.0)

let phase (f: float<Hz>) =
    let r = f / cutoff
    -(atan2 (2.0 * zeta * r) (1.0 - r * r)) * 1.0<rad>

let halfTurn = System.Math.PI * 1.0<rad>

let phaseSide =
    Chart.lineIn U.hertz U.radian bodeFrequencies (bodeFrequencies |> Array.map phase)
    |> Chart.withName "phase"
    |> Chart.withXLog
    |> Chart.withYTicksNamed U.radian [| 0.0<rad>, "0"; -halfTurn / 2.0, "−π/2"; -halfTurn, "−π" |]

let bode =
    Chart.lineIn U.hertz U.one bodeFrequencies (bodeFrequencies |> Array.map gain)
    |> Chart.withName "gain"
    |> Chart.addVLine U.hertz cutoff
    |> Chart.withXLog
    |> Chart.withYLog
    |> Chart.withRightAxis phaseSide
    |> Chart.withXLabel "f"
    |> Chart.withYLabel "|H|"
    |> Chart.withRightYLabel "φ"
    |> Chart.withLegend LegendBottomLeft
    |> Chart.withTitle "A second-order low-pass filter, ζ = 0.15"

bode
```

![A Bode plot: gain on a log axis falling past a resonant peak at 1 kHz, phase on the right falling from 0 to −π, frequency in powers of ten](../figures/bode.svg)

The frequency axis spans four decades, so it is ticked in powers of ten, `10¹` to `10⁵`.
The gain peaks at `1/(2ζ)` near the cutoff and falls as `f⁻²` past it, two decades of gain per
decade of frequency on the log-log axes. Each side's numbers are in its series' colour.

## Dates and times

An instant is a time: seconds since 1970-01-01 00:00 UTC, as `Time.ofDates` makes them from
`DateTime`s and `Time.ofOffsets` from `DateTimeOffset`s. A time series is then a series over
seconds, and `withXTime` says to read its x axis on a calendar in a zone. Without it the same
instants are drawn as a quantity, `t [Gs]`, which is what they are.

```fsharp output=lab-week
let logStart = System.DateTime(2026, 6, 8, 0, 0, 0)
let stamps = Array.init (7 * 24) (fun i -> logStart.AddHours(float i))
let roomTemperature = stamps |> Array.mapi (fun i _ -> 295.0 + 1.5 * sin (float i * 2.0 * System.Math.PI / 24.0))

let labWeek =
    Chart.line (Time.ofDates stamps) (U.kelvin.Of(roomTemperature |> Array.map (fun t -> t * 1.0<K>)))
    |> Chart.withXTime (TimeZone.offset (1, 0))
    |> Chart.withYLabel "T"
    |> Chart.withTitle "A week of the lab's temperature"

labWeek
```

![A week of hourly temperatures oscillating daily, ticked at local midnights 8 to 15, the axis titled t, Jun 2026 at UTC+01:00](../figures/lab-week.svg)

A `DateTime` of kind `Unspecified`, which is what parsing a logger's CSV gives, is read as UTC, as
matplotlib reads it; so is `logStart` above. A log written in a zone's wall clock is read with
`Time.inZone zone`. It moves a time that the change to summer time skips forward by the gap, and
takes the earlier of the two instants a change back reads twice. `TimeZone.utc`,
`TimeZone.offset (1, 0)` and `TimeZone.named "Europe/Berlin"` are the zones; a named one takes its
offsets from the machine's tz data, so `TimeZone.local`, the machine's own, gives a figure that
depends on where it was drawn.

```fsharp
let berlinNight = Time.inZone (TimeZone.named "Europe/Berlin") [ System.DateTime(2026, 3, 29, 2, 30, 0) ]
printfn "02:30 on 29 March in Berlin is %O" (Time.toDateTimeOffset berlinNight.[0])
```

The ticks fall on the zone's own midnights, month starts and whole hours, so in a zone with
summer time the day it changes is 23 hours long between its ticks. Each label is the finest field
its step changes (`27`, `14:00`, `Mar`, `2027`) and a tick where a coarser one rolls over writes
that instead (`29 Mar` among hours). The zone is in the title's bracket, where a unit would be, and
what every tick shares is after the label: `t, Jun 2026 [UTC+01:00]`. Month names are English
whatever the culture. `withXTicksCalendar 6 CalendarUnit.Hour` states a calendar step and
`withXDateFormat "yyyy-MM-dd HH:mm"` the labels; `withXTimeDomain (from, until)` takes the domain
as two `DateTime`s. A layer of other numbers on a time axis is refused, naming both kinds, and so
is a time axis shared with one in another zone. `withTopAxisElapsed U.hour start` reads the
instants again along the top as hours since `start`, and `withTopAxisTime zone start` reads an
elapsed axis as instants.

Under `open Marey` the instants are `Time.seconds stamps`, a `float[]`:
`Chart.Line(Time.seconds stamps, temperature, yUnit = U.kelvin) |> Chart.withXTime TimeZone.utc`.

## Logit and asinh

`withYLogit` reads a probability on `ln(p / (1 − p))`, so the decades toward 0 and toward 1 are
equally far apart. The axis is ticked `0.001 0.01 0.1 0.5 0.9 0.99 0.999` as far as its domain
reaches, and `1−10⁻⁴` past three nines. The axis must be dimensionless. A value at 0, at 1 or
outside cannot be drawn on it, and the panel counts those it leaves out. `withYAsinh U.ampere
1.0<A>` reads `asinh(I / 1 A)`, linear within about an ampere of zero and logarithmic beyond,
without the kink symlog has where the two meet; it is ticked at zero and at ±10ᵏ.

```fsharp output=logit-asinh size=720x560
let threshold = Array.init 81 (fun i -> (-4.0 + 0.1 * float i) * 1.0<V>)
let efficiency = threshold |> Array.map (fun v -> 1.0 / (1.0 + exp (-1.8 * float v)))
let signedCurrent = threshold |> Array.map (fun v -> 30.0 * pown (float v) 5 * 1.0<A>)

let logitSide =
    Chart.lineIn U.volt U.one threshold efficiency
    |> Chart.withYLogit
    |> Chart.withYLabel "efficiency"

let asinhSide =
    Chart.lineIn U.volt U.ampere threshold signedCurrent
    |> Chart.withYAsinh U.ampere 1.0<A>
    |> Chart.withYLabel "I"

logitSide |> Chart.beside asinhSide |> Chart.withTitle "A logit axis and an asinh axis"
```

![Two panels: a sigmoid efficiency on a logit axis, a straight-looking curve at its ends, and a signed current over five decades on an asinh axis](../figures/logit-asinh.svg)

The pointer reads the probability on a logit axis, not its log-odds, and the current on an asinh
axis, in the numbers each axis is ticked in.
