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
