# 17. Diagrams

A plot answers to its data. A diagram is drawn: a block on a slope, the forces on it, a brace
under a length, a label beside an arrow. This chapter is about drawing one with Marey, in the units
of the thing drawn, and telling a story over its parts with §10's `scene` block.

## A canvas and its shapes

`Chart.canvas` is a panel for free objects. Its axes are hidden, one metre is as long across as up,
and it is drawn edge to edge: the stated domain is the least it shows, widened about its centre to
fill an extent of another shape. Everything added to it is in its units and does not widen it.

```fsharp
let board = Chart.canvas U.metre U.metre (-2.0<m>, 2.0<m>) (-1.125<m>, 1.125<m>)

let shapes =
    board
    |> Chart.addCircle U.metre U.metre (-1.2<m>, 0.3<m>) 0.5<m>
    |> Chart.addRect U.metre U.metre (-0.4<m>, -0.2<m>) (0.4<m>, 0.6<m>)
    |> Chart.addPolygon U.metre U.metre [ 0.8<m>; 1.6<m>; 1.2<m> ] [ -0.2<m>; -0.2<m>; 0.6<m> ]
    |> Chart.withStyle (Geom.withFillOpacity 0.3)
    |> Chart.addDot U.metre U.metre (0.0<m>, -0.7<m>) 5.0<px>

Chart.toFile SvgBackend.render "shapes.svg" (Chart.size 640.0 360.0) shapes
```

The circle is round on the page at any extent, because the canvas keeps one unit as long on both
axes. A shape starts outlined; `Geom.withFillOpacity` fills it. A dot's radius is on the page, as a
marker's is, so it is the same size at any domain. `ellipse`, `arc` and `path` (its points in the
axes' own numbers) complete the set, and every shape can be drawn over a plot as well.

## Arrows

An arrow is a segment with a head, and a vector an arrow from a point by a displacement, as a force
is drawn where it acts. Heads are sized on the page, so a domain of millimetres and one of
kilometres draw the same head, and its tip is exactly on the point. `Chart.withHead` puts a head on
a line's last point or on a segment, at either end or both.

```fsharp
let forces =
    board
    |> Chart.addArrow U.metre U.metre (-1.5<m>, -0.5<m>) (-0.5<m>, 0.5<m>)
    |> Chart.addVector U.metre U.metre (0.5<m>, 0.0<m>) (0.0<m>, -0.8<m>)
    |> Chart.addSegmentIn U.metre U.metre [| 0.8<m> |] [| 0.6<m> |] [| 1.8<m> |] [| 0.6<m> |]
    |> Chart.withHead (Some { Geom.headFor 1.5<px> with At = HeadAtBoth })
```

For vectors drawn against coordinates, `Chart.plane` is a canvas with a grid line at every step
and the two axes through the origin. The grid is a layer named "grid" and the axes one named "axes",
so a story can reveal them like any other part.

```fsharp
let coordinatePlane =
    Chart.plane U.metre U.metre (-4.0<m>, 4.0<m>) (-2.25<m>, 2.25<m>) 1.0<m> 1.0<m>
    |> Chart.addVector U.metre U.metre (0.0<m>, 0.0<m>) (2.0<m>, 1.0<m>)
```

## The marks a physics figure draws

A brace, an angle, a dimension line, a number line, a spring and a ground. Each runs from its first
point to its second and stands on the right of that direction on the page: a brace drawn left to
right opens downwards. Sizes across (a brace's depth, a spring's width) are in px.

```fsharp
let physicsMarks =
    board
    |> Chart.addBrace U.metre U.metre (-1.8<m>, 0.6<m>) (-0.6<m>, 0.6<m>) "L"
    |> Chart.addAngle U.metre U.metre (0.0<m>, 0.2<m>) (0.8<m>, 0.2<m>) (0.6<m>, 0.75<m>) "α"
    |> Chart.addDimension U.metre U.metre (-1.8<m>, -0.1<m>) (-1.8<m> + 0.0042<m>, -0.1<m>)
    |> Chart.addNumberLine U.metre U.metre (0.2<m>, -0.2<m>) (1.5<m>, -0.2<m>) U.second (0.0<s>, 0.004<s>) "t"
    |> Chart.addSpring U.metre U.metre (-1.8<m>, -0.7<m>) (-0.4<m>, -0.7<m>) 6
    |> Chart.addGround U.metre U.metre (0.0<m>, -0.9<m>) (1.8<m>, -0.9<m>)
```

The dimension's text is chosen as an axis chooses its unit: 0.0042 m is written `4.2 mm`. The
number line is an axis drawn as an object, ticked and labelled by the same code, `t [ms]` here.
An angle that is right on the page is drawn as a square corner. `Chart.addBraceUnder "name" "F"`
measures a named layer and puts a brace under its whole extent, and `Chart.withMarkSize` changes a
mark's size across.

## Placing one part against another

A label belongs beside the arrow it names, wherever the arrow is. `Chart.nextTo` places the last
layer on a side of a named one, a gap in px from its box, centred on it across. The box is measured
at layout, with the text measurer the figure is drawn with, so the gap holds at any extent and in
every frame of a film.

```fsharp
let labelled =
    board
    |> Chart.addArrow U.metre U.metre (-1.0<m>, -0.3<m>) (0.4<m>, 0.4<m>)
    |> Chart.withName "F"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "F" ]
    |> Chart.nextTo "F" Side.Right 8.0<px>
    |> Chart.addTextIn U.metre U.metre [ 1.3<m> ] [ 0.0<m> ] [ "aligned" ]
    |> Chart.alignTo "F" Edge.Top
    |> Chart.addTextIn U.metre U.metre [ 0.9<m> ] [ -0.8<m> ] [ "one" ]
    |> Chart.withName "a"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "two" ]
    |> Chart.withName "b"
    |> Chart.arrange [ "a"; "b" ] Side.Right 6.0<px>
```

A layer has one place: `alignTo` moves it across until an edge is on the same edge of another's
box, `arrange` puts each named layer after the first on a side of the one before, and
`Chart.withPlace (Some(Place.At(x, y)))` puts it at a point. `nextTo` is beside a part's box;
beside a point, such as an arrow's tip alone, is what `Chart.annotate` does. Placements chain: a
label beside a label beside an arrow is fine, and a circle of them is refused, naming the layers
in it. A placed layer does not widen a plot's domain.

The names are for placing against and, below, for telling a story about. A canvas therefore
draws no legend unless `Chart.withLegend` asks for one.

## A story over a diagram

§10's storyboard draws one figure. A diagram is one figure of many parts, and `stage` puts it on
stage with every part hidden, so that one layout serves the whole film; `h.Layer "name"` is a handle
on one part. `reveal` fades a part in, `growFrom` grows it from its first point (an arrow from its
tail), `indicate` swells it and tints it and leaves nothing behind, and `moveBy` moves it by a
displacement in its axes' own numbers. A label placed against a moved part goes with it, because
placement runs again on every frame.

```fsharp
let block =
    Chart.canvas U.metre U.metre (-1.0<m>, 1.0<m>) (-0.625<m>, 0.625<m>)
    |> Chart.addGround U.metre U.metre (-0.9<m>, -0.3<m>) (0.9<m>, -0.3<m>)
    |> Chart.withName "ground"
    |> Chart.addRect U.metre U.metre (-0.6<m>, -0.3<m>) (-0.2<m>, 0.1<m>)
    |> Chart.withName "block"
    |> Chart.addVector U.metre U.metre (-0.2<m>, -0.1<m>) (0.4<m>, 0.0<m>)
    |> Chart.withName "push"
    |> Chart.addTextIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ "F" ]
    |> Chart.nextTo "push" Side.Above 4.0<px>
    |> Chart.withName "label"

let pushStory =
    scene {
        let! h = stage block
        do! reveal (h.Layer "ground") |> over 0.4<s>
        do! reveal (h.Layer "block") |> over 0.4<s>
        do! growFrom (h.Layer "push") |> over 0.6<s>
        do! reveal (h.Layer "label") |> over 0.2<s>
        do! indicate (h.Layer "push") |> over 0.5<s>

        do!
            parallel'
                [ for part in [ "block"; "push" ] ->
                      moveBy (0.8, 0.0) (h.Layer part) |> over 1.0<s> |> ease (fun u -> u * u) ]
    }

for step in Storyboard.outline pushStory do
    printfn "%4.1f s  %-8s %.1f s" (float step.Start) step.Verb (float step.Duration)
```

Easing a move by u² is constant acceleration from rest, exactly. `morphTo` between two figures
morphs a shape into the shape at the same place in the other, a square into a circle, with their
starts aligned so the outline does not twist on the way, and its colour, width and fill with it.

`Storyboard.outline` is the story as a timeline: every step's verb, the parts it acts on, when it
starts and how long it runs, read without drawing anything. Above, `stage` and the first `reveal`
start at 0 s, the next steps at 0.4, 0.8, 1.4 and 1.6 s, and the two moves together at 2.1 s.

## Formulas as parts

A formula is a layer like a shape, and §10's typesetter sets it. Compiled with `TexTypesetter`,
it is laid out by its ink, so it is placed against like any other part, and each `\mpart` in it is
a part a story can name.

```fsharp
let forceLaw =
    block
    |> Chart.addFormulaIn U.metre U.metre [ 0.0<m> ] [ 0.0<m> ] [ @"$\mpart{F}{F} = \mpart{m}{m}\,\mpart{a}{a}$" ]
    |> Chart.nextTo "block" Side.Above 12.0<px>
    |> Chart.withName "law"
```

`(h.Layer "law").Part "F"` names the force in it, to `indicate` it while the vector grows.

`examples/derivation.fsx` derives an RC circuit's charging law in three steps beside the charging
curve, each step morphing into the next. `examples/incline.fsx` puts it together: a block on a slope with its weight, normal force and
friction as vectors in newtons, staged part by part and then let go, its position plotted beside
it with a dot that keeps up.
