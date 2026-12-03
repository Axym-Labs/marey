# 9. Animation

An animation is a pure function of time, `Anim<'a>`: a duration and the value at each instant.
Nothing is stepped, so frame 900 costs what frame 1 costs, frames can be asked for in any order,
and a timeline can be scrubbed.

```fsharp
let climb = Anim.tween 2.0<s> 0.0<m> 100.0<m>

printfn "at 1 s: %.1f m; at 90%%: %.1f m; past the end: %.1f m"
    (float (climb |> Anim.at 1.0<s>)) (float (climb |> Anim.atFraction 0.9)) (float (climb |> Anim.at 9.0<s>))
```

`Anim.tween` interpolates anything Core can: a `float<'u>`, a `Vec2`, a `Rect`, an affine
transform, a `Color` through Oklab, whose lightness changes evenly and which does not darken in the
middle as sRGB does. Between opposite hues it still loses its chroma: blue to yellow is nearly grey
halfway. A shape's paint keeps it (below).

## Composing

`Anim.map2` runs two animations side by side, for the longer of their durations, the shorter
holding its last value; `Anim.andThen` runs one after the other, for the sum. `Anim.map` turns the
values into something else, `Anim.stretch` scales the duration, and `Anim.ease` reparameterises
the clock with one of the twenty-eight easings in `Ease`: quad, cubic, quart, sine, expo, circ,
back, elastic and bounce, each in, out and in-out, and linear.

```fsharp
let upAndDown = Anim.andThen climb (Anim.tween 1.0<s> 100.0<m> 0.0<m>)
let overshoot = Anim.tween 1.0<s> 0.0 1.0 |> Anim.ease Ease.backOut

printfn "up then down lasts %.1f s" (float (Anim.duration upAndDown))
printfn "backOut overshoots to %.3f and lands on %.3f" (overshoot |> Anim.atFraction 0.35) (overshoot |> Anim.atFraction 1.0)
```

`Anim.at` clamps its time to the duration, which is what makes the hold and `andThen` well
defined; the eased fraction is not clamped, which is what lets `backOut` overshoot. `Morph.anim`
turns one path into another, resampled by arc length so the change runs at an even speed.

## Animating a figure

An animation of figures becomes a film with `Film.ofFigures samples extent`. Laid out frame by
frame, a panel would breathe: a y axis climbing past 100 gains a digit on every label, the gutter
widens, and the plot moves while the data was meant to. So a film is laid out once, over the union
of its sampled states, and every frame is drawn inside that layout. The same union holds each
axis's prefix, so a zoom across a decade does not step `mm` to `µm` mid-shot, and each colour
scale, so a field that grows is seen to grow.

## The Bode plot, sweeping its damping

§4's filter, with its damping ratio eased from 0.05 to 1 over three seconds. The resonant peak
falls and broadens, the phase's step softens, and the panel, the ticks' room and both titles stay
where they are:

```fsharp output=bode-sweep frames=20
let bodeFor (damping: float) =
    let gainAt (f: float<Hz>) =
        let r = f / cutoff
        1.0 / sqrt ((1.0 - r * r) ** 2.0 + (2.0 * damping * r) ** 2.0)

    let phaseAt (f: float<Hz>) =
        let r = f / cutoff
        -(atan2 (2.0 * damping * r) (1.0 - r * r)) * 1.0<rad>

    Chart.lineIn U.hertz U.one bodeFrequencies (bodeFrequencies |> Array.map gainAt)
    |> Chart.withName "gain"
    |> Chart.addVLine U.hertz cutoff
    |> Chart.withXLog
    |> Chart.withYLog
    |> Chart.withYDomain 1e-4 20.0
    |> Chart.withRightAxis (
        Chart.lineIn U.hertz U.radian bodeFrequencies (bodeFrequencies |> Array.map phaseAt)
        |> Chart.withName "phase"
        |> Chart.withXLog
        |> Chart.withYTicksNamed U.radian [| 0.0<rad>, "0"; -halfTurn / 2.0, "−π/2"; -halfTurn, "−π" |]
    )
    |> Chart.withXLabel "f"
    |> Chart.withYLabel "|H|"
    |> Chart.withRightYLabel "φ"
    |> Chart.withLegend LegendBottomLeft
    |> Chart.withTitle (sprintf "A second-order low-pass filter, ζ = %.2f" damping)

Anim.tween 3.0<s> 0.05 1.0
|> Anim.ease Ease.sineInOut
|> Anim.map bodeFor
```

![An animation of the Bode plot as the damping ratio rises from 0.05 to 1: the resonant peak falls and the phase step softens](../figures/bode-sweep.svg)

The y domain is stated, because the peak at ζ = 0.05 is ten times the gain at ζ = 1 and a domain
that followed each frame would rescale the axis under the curve. The title is the one thing that
changes with the data.

## Drawing a shape on

`Scene.trim (u0, u1)` keeps the part of every path under a node between two fractions of its
length, so `Scene.trim (0.0, u)` is the node drawn on as far as `u`. A line is cut where the
fraction falls on it and a curve is split there, so the part kept is the original curve, which
every backend draws as it draws any curve. `PathSeg.length` and `PathSeg.trim` do the same for one
path. `Scene.trimBy` gives each path its own two fractions, by its place in drawing order, to
stagger a reveal or send a short stretch along each line. Length is measured in the coordinates the
path is written in, which for a scene are `nd`, normalised per axis.

A morph pairs two closed rings point by point from where each starts. It starts the target at its
point nearest the source's start, measured from each ring's centre, and turns it the same way, so a
square written from a corner becomes a circle written from three o'clock without twisting.
`{ Morph.defaults with AlignStarts = false }` pairs the rings as they were written.

`Anim.tween` interpolates a `Paint` and a `Stroke` as well. Two paints of one kind meet stop by
stop, and a solid meets a gradient as that gradient in the solid's colour, so a paint opaque at both
ends is opaque throughout. Their colours keep their chroma: the hue turns the shorter way round,
the chroma runs straight from one end's to the other's, and it shrinks only where sRGB cannot show
it, so a paint from blue to yellow passes through a teal, not a grey. A stroke's width, dashes and
offset change smoothly, and its caps and joins change halfway.

`Film.ofScene extent frames` films an animation of nodes that has no figure behind it. Here is
manim's first scene: a square drawn on, turned into a pink circle, and faded out.

```fsharp output=square-to-circle size=360x360 frames=36
let at (x: float) (y: float) : Vec2<nd> = { X = x * 1.0<nd>; Y = y * 1.0<nd> }

let square = [| MoveTo(at 0.7 0.7); LineTo(at 0.3 0.7); LineTo(at 0.3 0.3); LineTo(at 0.7 0.3); ClosePath |]

let circle =
    let k = 0.5522847498307936 * 0.2

    [| MoveTo(at 0.7 0.5)
       CubicTo(at 0.7 (0.5 + k), at (0.5 + k) 0.7, at 0.5 0.7)
       CubicTo(at (0.5 - k) 0.7, at 0.3 (0.5 + k), at 0.3 0.5)
       CubicTo(at 0.3 (0.5 - k), at (0.5 - k) 0.3, at 0.5 0.3)
       CubicTo(at (0.5 + k) 0.3, at 0.7 (0.5 - k), at 0.7 0.5)
       ClosePath |]

let blue, pink = Color.rgb 0.23 0.45 0.85, Color.rgb 0.85 0.35 0.55
let backdrop = Scene.rect None (Some(Solid Color.white)) Rect.unit
let shown (n: Node) = Group [| backdrop; n |]

let create =
    Anim.ofFraction 1.0<s> (fun u -> Scene.trim (0.0, u) (Path(square, Some(Stroke.solid blue 4.0<px>), None, NonZero)))

let transform =
    Anim.map2
        (fun segs (stroke: Stroke, fill: Paint) -> Path(segs, Some stroke, Some fill, NonZero))
        (Morph.anim Morph.defaults 1.5<s> square circle)
        (Anim.map2 (fun s f -> s, f) (Anim.tween 1.5<s> (Stroke.solid blue 4.0<px>) (Stroke.solid pink 4.0<px>))
                                     (Anim.tween 1.5<s> (Solid(Color.withAlpha 0.0 pink)) (Solid(Color.withAlpha 0.5 pink))))
    |> Anim.ease Ease.sineInOut

let fade =
    Anim.ofFraction 0.8<s> (fun u ->
        Scene.opacity (1.0 - u) (Path(circle, Some(Stroke.solid pink 4.0<px>), Some(Solid(Color.withAlpha 0.5 pink)), NonZero)))

Film.ofScene (Chart.size 360.0 360.0) (Anim.andThen create (Anim.andThen transform fade) |> Anim.map shown)
```

![manim's quickstart in Marey: a blue square drawn on along its border, turned into a translucent pink circle without twisting, then faded out](../figures/square-to-circle.svg)

## What has happened so far

`Anim.history dt a` is what `a` has been: at each instant, its values every `dt` up to then, and its
value at the instant last. It is the trail behind a point that has no closed form to filter, a
simulated one. The samples are taken once, the first time a frame asks, and each frame after reads
a prefix of them.

```fsharp
let lowerBob (a: Arms) : Vec2<m> =
    { X = armLength * (sin (float a.T1) + sin (float a.T2))
      Y = -armLength * (cos (float a.T1) + cos (float a.T2)) }

let bobTrail = Sim.trajectory 0.25<s> 4.0<s> doublePendulum |> Anim.map lowerBob |> Anim.history 0.02<s>

let trailNow = bobTrail |> Anim.at 1.5<s>
printfn "1.5 s in, the trail holds %d points, the last where the bob is" trailNow.Length
```
