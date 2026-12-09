# 2. Units are the labels

A chart takes a *witness* for each axis, `U.second`, `U.metre`, `U.electronvolt`, a value of type
`U<'u>` that carries the measure's dimension, symbol and conversion to SI. The compiler checks the
witness against the data, `float<s>` against `U<s>`, and the figure reads everything else from it.

```fsharp
let unitText u = UnitDisplay.unitText Unicode UnitRegistry.si Prefix.none u

printfn "a newton is %s" (Dim.show (U.dim U.newton))
printfn "a degree Celsius is affine: %b" (U.isAffine U.degreeCelsius)
```

## Prefixes come from the data

The prefix on an axis is chosen from the numbers on it, so the ticks are small numbers and the
title says what they count. §1's drop read `t [ms]`. The same call on a nanometre-scale motion:

```fsharp
let creep = tModel |> Array.map (fun t -> 4.0e-9<m/s> * t)
let creepSvg = Chart.lineIn U.second U.metre tModel creep |> Chart.render SvgBackend.render size

printfn "the creep's axis reads nanometres: %b" (creepSvg.Contains "[nm]")
```

## Composed units name themselves

Witnesses compose as their measures do. A product that has a name in SI is shown by that name; a
product that has none is shown as it was composed, with the prefix on its leading factor:

```fsharp
let force = U.mul U.kilogram U.metrePerSecondSquared
let fieldStrength = U.div U.volt U.metre

printfn "kg · m/s² reads %s" (unitText force)
printfn "V / m reads %s" (unitText fieldStrength)
printfn "in siunitx: %s" (UnitDisplay.unitText Siunitx UnitRegistry.si Prefix.none fieldStrength)
```

The name is looked up from the dimension, not from the spelling, so `kg·m/s²` from any route
reads `N`. A dimension is never factorised: `J/K` and `N·m/K` have the same one, and only the
composition a witness was built from is read back.

An angle is dimensionless in SI, so `rad/s` has the dimension of a hertz, and an angular velocity
is not a frequency: they differ by 2π. A composition containing `rad` is shown as written, and an
axis in `rad·s⁻¹` is titled `ω`:

```fsharp
let angularVelocity = U.div U.radian U.second

printfn "rad / s reads %s, a hertz reads %s" (unitText angularVelocity) (unitText U.hertz)
```

## Values that carry their unit

The witness can travel with the values instead of being handed to every chart. `U.second.Of ts`
is a `Q<s>`, the values and their witness, and a chart over `Q`s takes none. Arithmetic computes
the witness of what it makes, so a quantity derived from others names no unit of its own:

```fsharp
let gCarried = U.metrePerSecondSquared.Of 9.81<m/s^2>
let time = U.second.Of tModel
let drop = 0.5 * gCarried * time * time
let speed = gCarried * time

let carriedSvg =
    Chart.line time drop
    |> Chart.above (Chart.line time speed)
    |> Chart.render SvgBackend.render size

printfn "the drop reads metres, the speed metres per second: %b" (carriedSvg.Contains "[m]" && carriedSvg.Contains "m·s⁻¹")
```

`*` and `/` compose witnesses as the units above do. `+` and `-` take a series in another unit
of the same dimension and read it in the left one's. `Of` on one value makes a `Quantity`, a
constant in that arithmetic, as `gCarried` is. What arithmetic does not reach goes through
`Q.map`, which names the unit of its result: `time |> Q.map U.metre (fun t -> …)`. A `Q` is a
sequence of its values, so it goes wherever one does. Each chart's form with witnesses, for
values that carry none, has the same name with `In`: `Chart.lineIn U.second U.metre ts xs`.

## Scaled units

`U.scaled "kBq" 1e3 U.becquerel` is a witness for numbers in kilobecquerels. Its measure is still
`Bq`: kilobecquerels and becquerels are one measure, and F# cannot tell them apart. So the witness
says which unit the numbers are in, and Marey keeps to one rule: **a number handed in beside a
witness is in that witness's unit.** `Chart.lineIn kBq …`, `kBq.Of xs`, `U.toSI kBq x`,
`Uncertain.standard "A" kBq a u` and `Uncertain.exact kBq a` all read 2.5 as 2.5 kBq. A
`float<Bq>` with no witness beside it is in becquerels, its measure's SI unit. Numbers you hold in
SI go in with the SI witness, and `Q.convert` or `Uncertain.convert` writes them in another.

```fsharp
let kBq = U.scaled "kBq" 1e3 U.becquerel
let activity = kBq.Of 2.5<Bq>
let countRate = U.perSecond.Of 40.0</s>

printfn "2.5 kBq is %g Bq" (U.toSI kBq activity.Value)
printfn "the counting efficiency is %g" (float (countRate / activity).Value)
printfn "a becquerel reads %s, a hertz %s" (unitText U.becquerel) (unitText U.hertz)
```

A product or quotient whose dimensions cancel is a plain number in SI: counts per second over
kilobecquerels is an efficiency of 0.016, not 16 s⁻¹·kBq⁻¹. A witness is written by its own name
where SI has two for one dimension, so a becquerel reads `Bq` and a sievert `Sv`, not `Hz` and `Gy`.

An axis takes a prefix as it does for any unit, added to the one the symbol carries: 2000 to 9000
in `kBq` is ticked 2 to 9 `MBq`. A prefix on a compound symbol, such as `µSv/h` or `km/h`, cannot be
checked against the unit under it, so such an axis keeps the unit as declared. `Chart.withYPrefix
Prefix.none` keeps any axis in its witness's unit.

## Units read from text

A unit known only at run time, from a file's header or a netCDF attribute, is read in the syntax
of UDUNITS-2, and composes as `U.mul` and `U.div` would. Its measure is not known to the compiler,
so `U.tryAs` asserts one, checked on the dimension:

```fsharp
let parsed = U.parse "W/(m2 K)"
let asMetres: U<m> option = U.tryAs U.metre (U.parse "km")

printfn "W/(m2 K) reads %s" (unitText parsed)
printfn "km as metres: %b; seconds as metres: %b" asMetres.IsSome (U.tryAs U.metre (U.parse "s")).IsNone
```

## Two errors

Seconds on a metres axis is a type error:

```fsharp-error
// error FS0001: Type mismatch. Expecting a 'float<m> []' but given a 'float<s> []'
Chart.lineIn U.second U.metre tModel tModel
```

Two series that are each correct, but of different dimensions on one axis, are not, and the
compiler cannot see them meet. The figure refuses them when it is drawn, naming both:

```fsharp
let displacementAndTemperature =
    Chart.lineIn U.second U.metre tModel xModel
    |> Chart.addLineIn U.second U.kelvin tModel (tModel |> Array.map (fun t -> 293.0<K> + 2.0<K/s> * t))

let refused =
    try
        displacementAndTemperature |> Chart.render SvgBackend.render size |> ignore
        None
    with e ->
        Some e.Message

printfn "metres and kelvin on one axis are refused: %b" refused.IsSome
```

## Without units

`open Marey` without `Marey.UnitsOfMeasure` is the unit-optional mode. A chart takes plain numbers,
and a unit is a named argument that may be left out. A stated unit gives the axis what a witness
gives it, and the check when two layers meet still runs:

```fsharp optional
open Marey

let ts = Array.init 24 (fun i -> float i * 0.025)
let xs = ts |> Array.map (fun t -> 0.5 * 9.81 * t * t)

let stated = Chart.Line(ts, xs, xUnit = U.second, yUnit = U.metre)
let unstated = Chart.Bar([| 1.0; 2.0; 3.0; 4.0 |], [| 12.4; 19.1; 7.8; 15.0 |]) |> Chart.withYLabel "$M"

let statedSvg = stated |> Chart.render SvgBackend.render (Chart.size 480.0 300.0)
printfn "stated units label the axes: %b" (statedSvg.Contains "x [m]")
```

C# is in this mode, with the witnesses under `Units` (§14).

## A spectrum in two units

Planck's law gives the radiance of a black body per unit wavelength. `Constants` holds the
physical constants, CODATA 2022's values each in its unit, so the compiler works out that the
radiance is a `float<W/(sr m^3)>`, and the witness for the y axis is composed to match. The top
axis reads the same wavelengths as photon energies, `E = hc/λ`, through the map and its inverse:

```fsharp output=black-body
let h, c, k = Constants.h, Constants.c, Constants.kB

let radiance (temperature: float<K>) (wavelength: float<m>) =
    let l5 = wavelength * wavelength * wavelength * wavelength * wavelength
    let x = h * c / (wavelength * k * temperature)
    2.0 * h * c * c / l5 / (exp x - 1.0) / 1.0<sr>

let spectralRadiance = U.div U.watt (U.mul U.steradian (U.mul U.metre (U.mul U.metre U.metre)))
let wavelengths = Array.init 291 (fun i -> (250.0 + 5.0 * float i) * 1e-9<m>)

let curve (temperature: float<K>) =
    Chart.lineIn U.metre spectralRadiance wavelengths (wavelengths |> Array.map (radiance temperature))
    |> Chart.withName (sprintf "%g K" (float temperature))

let toEnergy (l: float<m>) = U.convert U.joule U.electronvolt (h * c / l)
let toWavelength (e: float<eV>) = h * c / U.convert U.electronvolt U.joule e

let blackBody =
    curve 3000.0<K>
    |> Chart.add (curve 4500.0<K>)
    |> Chart.add (curve 5772.0<K>)
    |> Chart.withTopAxisMapped U.electronvolt toEnergy toWavelength
    |> Chart.withXLabel "λ"
    |> Chart.withYLabel "B"
    |> Chart.withTopAxisLabel "E"
    |> Chart.withLegend LegendBest
    |> Chart.withTitle "Black-body radiance"

blackBody
```

![Black-body radiance against wavelength in µm at 3000 K, 4500 K and 5772 K, with photon energy in eV along the top](../figures/black-body.svg)

The wavelengths are given in metres and the axis reads µm; the radiance is near 10¹³ W·sr⁻¹·m⁻³
and the axis reads `TW·sr⁻¹·m⁻³`, which is the kW·sr⁻¹·m⁻²·nm⁻¹ a spectroscopist would write. The
energies are chosen as round numbers of eV and placed through the inverse map, so on a reciprocal
they crowd toward short wavelengths. A map that is not monotone over the axis, or whose inverse
does not return each point, is refused when the figure is drawn.

The constants are `float`s in their units. The ones physics writes most go by their symbols:
`Constants.c`, `h`, `hbar`, `e`, `kB`, `NA`, `G`, `eps0`, `mu0`, and the electron, proton and
neutron masses `me`, `mp` and `mn`. The rest are spelled out where a symbol would mean more than
one thing: `molarGas`, `faraday`, `standardGravity`, `atomicMass`, `stefanBoltzmann`,
`wienDisplacement`, `fineStructure`, `rydberg`, `bohrRadius`, `bohrMagneton` and `electronvolt`.
A script that wants other names binds them, as `k` above. The ones that define the SI are exact,
and so are those computed from them; the doc comment of a measured one gives its standard
uncertainty.
`Constants.Quantities` holds each with its witness, for arithmetic with a `Q`:

```fsharp
let flight = U.second.Of [ 0.0<s>; 1e-9<s>; 2e-9<s> ]
let lightPath = Constants.Quantities.c * flight

printfn "light travels %.1f cm in a nanosecond, a Q<m>: %b" (float lightPath.[1] * 100.0) (lightPath.Unit.Dim = Dim.length)
```
