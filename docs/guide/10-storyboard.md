# 10. The storyboard

An animation is usually a sequence: something arrives, it changes, an axis zooms, one point is
picked out. The `scene` block does the arithmetic of which step is running and how far through it.

```fsharp
open Marey.Storyboard

let resonanceStory =
    scene {
        let! points = draw (Chart.scatterIn U.hertz U.metre drive amplitude) |> over 1.0<s>
        do! wait 0.4<s>

        do!
            parallel'
                [ points |> morphTo (Chart.scatterIn U.hertz U.metre drive (drive |> Array.map (response 25.0))) |> over 1.2<s>
                  points |> zoomToX (960.0, 1040.0) |> over 1.2<s> ]

        do! highlight points.[10] |> over 0.6<s>
        do! wait 0.6<s>
    }

printfn "the story runs for %.1f s" (float (Storyboard.duration resonanceStory))
```

The block is a value: nothing is measured or drawn until it is filmed.

**What `let!` binds** is a handle: a name for something on stage, and the time it took to arrive,
which is the default duration for every verb applied to it later. `points` is used three times
after it is bound, each time to mean the scatter already drawn.

A story over the parts of one figure, a diagram's arrows and labels revealed and moved one by one,
is §17's.

**The verbs.** `draw fig` puts a figure on stage and reveals it; `over d` says how long a step
takes, and `wait d` holds. `parallel'` runs branches together, for the longest of them. `morphTo`
interpolates the data into another figure's, so every instant is a real figure whose ticks and
prefix come from the numbers on screen, and two series in kilometres and metres morph by
converting. `zoomToX` and `zoomToY` animate a domain, `highlight h.[i]` grows one mark and rings it,
`fadeIn` fades a named part in, and `fadeOut` fades it out and leaves it hidden. `drawOn` draws the
layers on, each the way its kind of mark is drawn.

**`points.[10]`** names the eleventh datum. A scatter of 100 000 points is one node, so naming one
splits it into the marks before, the mark, and the marks after; nothing is split until something is
named. When rows have names of their own, `key` in the `plot` block keys each mark by its row's
name, so a morph between two tables pairs rows by name. The rows that stayed hold still, a removed
row fades out where it was, and `points.["S6"]` names a row by its key.

## Filmed

`Film.ofStory samples extent story` samples the story, lays it out once over everything it saw,
and holds every frame inside that layout, as §9's films are:

```fsharp output=resonance-story frames=26
Film.ofStory 32 (Chart.size 720.0 450.0) resonanceStory
```

![A storyboard: the resonance measurements appear, morph onto the model while the axis zooms on the peak, and the peak point is ringed](../figures/resonance-story.svg)

An animation of figures is a film too, with no storyboard: the double pendulum of §8, drawn at
each instant of its trajectory.

```fsharp output=double-pendulum-swing size=480x480 frames=40
let drawArms (a: Arms) =
    let x1, y1 = armLength * sin (float a.T1), -armLength * cos (float a.T1)
    let x2, y2 = x1 + armLength * sin (float a.T2), y1 - armLength * cos (float a.T2)

    Chart.lineIn U.metre U.metre [| 0.0<m>; x1; x2 |] [| 0.0<m>; y1; y2 |]
    |> Chart.addScatterIn U.metre U.metre [| x1; x2 |] [| y1; y2 |]
    |> Chart.withStyle (Geom.withMarkerSize 12.0<px>)
    |> Chart.withXDomain -2.2 2.2
    |> Chart.withYDomain -2.2 2.2
    |> Chart.withXLabel "x"
    |> Chart.withYLabel "y"
    |> Chart.withEqualAspect
    |> Chart.withTitle "A double pendulum"

let swingFilm = Film.ofFigures 40 (Chart.size 480.0 480.0) (Anim.map drawArms (Sim.trajectory 0.25<s> 4.0<s> doublePendulum))
swingFilm
```

![The double pendulum swinging for four seconds from its release](../figures/double-pendulum-swing.svg)

## Drawing on

`drawOn h` draws on every layer the handle covers, each the way its kind of mark is drawn. A line is
drawn in data order, as far along x as the reveal has gone, and cut at the point interpolated there.
A time series therefore grows in time, and a steep stretch takes no longer than its share of the
axis. A band is uncovered across x the same way. Points, stems, error bars and labels appear one by
one in data order, each whole. Bars grow from their baseline. Contours, streamlines, segments and
rules are drawn along their length, with their heads, labels and fills fading in over the last
fifth. Rectangles and polygons have their borders drawn, then their fills faded in. Anything else
fades in. `drawOnWith lag h` staggers the bars and lines within a layer: each starts `lag` of its
own time after the one before, so 0 draws them together and 1 one after another.

The axes, titles and legend are not layers, so the usual shape is a `draw` with no duration, which
puts the figure on stage at once, followed by `drawOn`. A finished reveal leaves nothing behind, so
the frame after it is the figure as drawn on its own. `fadeOut` leaves its subtree hidden for the
rest of the story, until a `fadeIn` or a `drawOn` of the same handle shows it again.

§3's resonance, drawn on: the model and its band along the frequency axis, the measurements one by
one with their error bars, the half-power band fading in and its rule drawn across.

```fsharp output=resonance-drawn-on frames=24
let resonanceDrawnOn =
    scene {
        let! fig = draw resonance
        do! drawOnWith 0.1 fig |> over 2.4<s>
        do! wait 0.6<s>
    }

Film.ofStory 8 (Chart.size 720.0 450.0) resonanceDrawnOn
```

![The resonance figure drawn on: the model line and its band grow from left to right, the measured points and their error bars appear one by one, and the half-power band fades in](../figures/resonance-drawn-on.svg)

## Two cameras

A story has two ways to look closer, and they answer different questions. `zoomToX` and `zoomToY`
change the domain and draw the data again: an arrow's length is a length in the data and grows, but
its head, its stroke and the text stay at their size in px, and the ticks read the new numbers.
That is what a plot wants. The frame camera looks at the frame as drawn, as a lens would.
`cameraTo (x0, x1) (y0, y1) h` fills the panel's plot area with that rectangle of the panel's data,
and everything in the frame is magnified with it, heads, strokes, markers and text. The rectangle is
centred and fitted, so a circle stays round. `focus h` does the same for a part's bounds, with a
tenth of their size as a margin, and reads them on every frame, so a focused camera follows a part
that moves. `cameraReset h` goes back to the whole frame. A camera move runs straight from the
rectangle in view to the next one. The camera does not change the layout, so a film with a camera
is laid out exactly as the same film without one, and a story whose camera has come back draws its
last frame as the still figure.

The handle names the panel the rectangle is in: a figure of one panel, or a layer. Here is a
swirling flow, looked at closer with the camera:

```fsharp output=swirl-camera size=400x400 frames=16
let swirlGrid = Array.init 17 (fun i -> -2.0<m> + 4.0<m> * float i / 16.0)

let swirl =
    VectorGrid.sample swirlGrid swirlGrid (fun x y -> struct (-y / 1.0<s> - 0.3 * x / 1.0<s>, x / 1.0<s> - 0.3 * y / 1.0<s>))

let swirlIn (x0: float, x1: float) (y0: float, y1: float) =
    Field.quiver U.metre U.metre U.metrePerSecond swirl
    |> Chart.withXDomain x0 x1
    |> Chart.withYDomain y0 y1
    |> Chart.withEqualAspect
    |> Chart.withAxesLook AxisHidden

let closer =
    scene {
        let! flow = draw (swirlIn (-2.0, 2.0) (-2.0, 2.0))
        do! wait 0.4<s>
        do! cameraTo (0.1, 1.3) (0.1, 1.3) flow |> over 1.6<s> |> ease Ease.cubicInOut
        do! wait 0.4<s>
        do! cameraReset flow |> over 1.0<s> |> ease Ease.cubicInOut
    }

Film.ofStory 8 (Chart.size 400.0 400.0) closer
```

![A swirling vector field: the camera closes in on one quadrant, magnifying the arrows, their heads and their strokes, and then pulls back](../figures/swirl-camera.svg)

The arrows are the ones drawn at the start, so under the camera they spread apart. A field that
should stay as dense in view is sampled again for every frame, over the domain then in view: an
animation of figures, filmed as any other. Here the domain zoom closes in on the same quadrant while
the field is sampled afresh across it, so the arrows keep their spacing and their px size:

```fsharp output=swirl-resampled size=400x400 frames=16
let resampledIn ((x0, x1), (y0, y1)) =
    let gx = Array.init 17 (fun i -> (x0 + (x1 - x0) * float i / 16.0) * 1.0<m>)
    let gy = Array.init 17 (fun i -> (y0 + (y1 - y0) * float i / 16.0) * 1.0<m>)

    Field.quiver U.metre U.metre U.metrePerSecond (VectorGrid.sample gx gy (fun x y -> struct (-y / 1.0<s> - 0.3 * x / 1.0<s>, x / 1.0<s> - 0.3 * y / 1.0<s>)))
    |> Chart.withXDomain x0 x1
    |> Chart.withYDomain y0 y1
    |> Chart.withEqualAspect
    |> Chart.withAxesLook AxisHidden

let domainInView =
    Anim.tween 2.0<s> 0.0 1.0
    |> Anim.ease Ease.cubicInOut
    |> Anim.map (fun u ->
        let mix a b = a + (b - a) * u
        (mix -2.0 0.1, mix 2.0 1.3), (mix -2.0 0.1, mix 2.0 1.3))

Film.ofFigures 8 (Chart.size 400.0 400.0) (Anim.map resampledIn domainInView)
```

![The same quadrant approached by the domain zoom, the field sampled again over the domain in view at every frame, so the arrows stay as dense and as large as at the start](../figures/swirl-resampled.svg)

A flow can also be shown moving along its lines without a verb for it: `Scene.trimBy` (§9) keeps a
short stretch of each streamline, at a phase of its own, and the stretch travels as the fraction
runs.

```fsharp output=swirl-flowing size=400x400 frames=16
let swirlLines = Chart.toScene (Chart.size 400.0 400.0) (Field.streamlines U.metre U.metre swirl |> Chart.withEqualAspect |> Chart.withAxesLook AxisHidden)

let flowing =
    Anim.ofFraction 2.0<s> (fun u ->
        swirlLines
        |> Scene.mapKey (Keys.layer (Keys.panel 0 0) 0) (Scene.trimBy (fun i ->
            let start = (float ((i * 37) % 100) / 100.0 + u) % 1.0
            start, min 1.0 (start + 0.2))))

Film.ofScene (Chart.size 400.0 400.0) flowing
```

![The swirl's streamlines, a short stretch of each travelling along it towards the centre](../figures/swirl-flowing.svg)

## Frames and video

`Frames.write` renders a film's frames, on every core, to numbered files at a frame rate. It reports
any file of the same pattern it did not write, since a frame left from a longer render would
otherwise be read on into the video. `Marey.Tools.Video` encodes the frames with `ffmpeg`, found on
`PATH`; a missing `ffmpeg` is an outcome that says what to install, and the frames stay on disk.
`Video.args` is the command as a value, and `Video.inspect` reads the result back with `ffprobe`.

```fsharp
#r "nuget: Marey.Tools.Video"

let swingFrames =
    swingFilm |> Frames.write FramePass.Concurrent SkiaBackend.renderPng (FrameTarget.into "swing" ".png") 20.0

match Video.mux MuxOptions.Default swingFrames "swing.mp4" with
| MuxRan run when run.Succeeded ->
    match Video.inspect run.Output with
    | Inspected info -> printfn "swing.mp4: %s, %d × %d, %d frames at %g fps" info.Codec info.Width info.Height info.FrameCount info.Fps
    | other -> printfn "%A" other
| MuxUnavailable why -> printfn "%s" why
| other -> printfn "%A" other
```

## Typeset text

`Marey.Tools.Tex` sets TeX with `latex` and turns it into outlines with `dvisvgm`, so every
backend draws a formula with the code it already has. A formula is a layer of its own:
`Chart.formulaIn` puts TeX sources at points, each centred on its point. Compiled with
`TexTypesetter`, a measurer that also typesets, a formula is drawn as its outline and laid out by
it, so a label `nextTo` it sits beside its ink. Hand the typesetter to anything that takes a
measurer: `Chart.toSceneWith`, `Chart.arrangeFor`, `Film.ofStoryWith`. It keeps a `TexCache`, so
the frames of a film set each formula once.

`\mpart{name}{…}` names a part of a formula, and `h.Part "name"` names it in a storyboard. A part
moves no glyph: TeX sets the formula once and the part is only marked. `\color` inside a formula is
drawn in its colour. `write` writes a formula, as a hand would: each glyph stroked on along its
outline, one after another, and then filled. `morphTo` between two formulas moves each part to the
part of the same name, each glyph no part names to the nearest glyph of its shape, and fades the
rest:

```fsharp
#r "nuget: Marey.Tools.Tex"

let identityAt (source: string) =
    Chart.canvas U.one U.one (-2.0, 2.0) (-1.125, 1.125)
    |> Chart.addFormulaIn U.one U.one [ 0.0 ] [ 0.0 ] [ source ]
    |> Chart.withName "euler"
    |> Chart.withStyle (fun st -> Geom.withFont { st.Font with Size = 24.0<pt> } st)

let identityStory =
    scene {
        let! h = stage (identityAt @"$\mpart{lhs}{e^{i\pi}} \mpart{plus}{+ 1} = 0$")
        do! write (h.Layer "euler") |> over 1.5<s>
        do! indicate ((h.Layer "euler").Part "lhs") |> over 0.6<s>
        do! morphTo (identityAt @"$\mpart{lhs}{e^{i\pi}} = \mpart{minus}{-1}$") (h.Layer "euler") |> over 1.2<s>
    }

let typesetter = TexTypesetter(TextMeasure.approx)
let identityFilm = Film.ofStoryWith 24 typesetter (Chart.size 640.0 360.0) identityStory
```

`e^{iπ}` moves to its new place without changing shape, `+ 1` fades out and `−1` fades in, and the
`=` moves because its shape is the same. Write a script inside the part it belongs to
(`\mpart{lr}{\left(…\right)^2}`). Written after the part, it attaches to the part and moves it.

Without TeX on the machine, `typesetter.IsAvailable` is false, every formula is drawn as its plain
text, and the morph moves that text as data. A source TeX rejects is drawn as its text, alone.

Any text run can also carry a TeX form beside its plain one, and the axis titles under
`Theme.tikz` carry theirs. `Typeset.sceneOrPlain` sets those after layout, on a scene already
drawn:

```fsharp
#r "nuget: Marey.Tools.Tex"

let equationOfMotion: Node =
    Text
        { Text = "θ'' = −(g/l) sin θ"
          Tex = Some @"$\ddot\theta = -\frac{g}{l}\sin\theta$"
          At = { X = 0.5<nd>; Y = 0.5<nd> }
          Font = { Family = Theme.Serif; Size = 20.0<pt>; Weight = 400; Italic = false }
          Paint = Solid(Color.rgb 0.1 0.1 0.12)
          Anchor = AnchorMiddle
          Baseline = BaselineAlphabetic
          Rotation = 0.0<rad> }

let typeset, typesetNote = Typeset.sceneOrPlain TexOptions.Default (Chart.size 360.0 100.0) equationOfMotion

printfn "%s" typesetNote
```
