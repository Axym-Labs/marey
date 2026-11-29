namespace Marey

/// **A hatch drawn as lines**, which every backend draws as it is: the compiler puts them under a
/// clip of the mark's outline, so no backend needs a pattern of its own and none can start a
/// pattern's phase somewhere else.
[<RequireQualifiedAccess>]
module internal Hatching =

    /// The colour a hatch is drawn in on a mark: its own, else the mark's edge, else its colour
    /// when the mark is hollow, else its fill darkened halfway to black, so the lines show on it.
    let colourOf (h: Hatch) (fill: Color) (edge: Color option) (hollow: bool) : Color =
        match h.Color, edge with
        | Some c, _ -> c
        | None, Some e -> e
        | None, None when hollow -> fill
        | None, None -> Color.mix 0.5 fill (Color.rgb 0.0 0.0 0.0)

    /// **The hatch's lines over `box`** (device px, y down), as nodes through `toNd`. They are
    /// anchored to `origin`, a point fixed for the whole panel, so the lines of two marks that
    /// share an edge meet across it, as one hatch over a stacked bar should. The lines overrun the
    /// mark; the clip the caller puts them under trims them to it.
    let lines (h: Hatch) (colour: Color) (origin: Vec2<px>) (box: Rect<px>) (toNd: Vec2<px> -> Vec2<nd>) : Node =
        let s = float h.Spacing

        if not (s > 0.0) || box.X1 <= box.X0 || box.Y1 <= box.Y0 then
            Scene.empty
        else
            let x0, x1, y0, y1 = float box.X0, float box.X1, float box.Y0, float box.Y1
            let ox, oy = float origin.X, float origin.Y
            let pt (x: float) (y: float) = toNd { X = x * 1.0<px>; Y = y * 1.0<px> }

            // Lines `a·x + b·y = c` over the box, for c a multiple of `step` from the origin's.
            let family (a: float) (b: float) (step: float) =
                let c0 = a * ox + b * oy
                let corners = [| a * x0 + b * y0; a * x1 + b * y0; a * x0 + b * y1; a * x1 + b * y1 |]
                let k0 = int (floor ((Array.min corners - c0) / step))
                let k1 = int (ceil ((Array.max corners - c0) / step))

                [| for k in k0..k1 do
                       let c = c0 + float k * step

                       if b = 0.0 then
                           let x = c / a
                           yield MoveTo(pt x y0)
                           yield LineTo(pt x y1)
                       elif a = 0.0 then
                           let y = c / b
                           yield MoveTo(pt x0 y)
                           yield LineTo(pt x1 y)
                       else
                           // y = (c - a·x) / b, kept to the box's rows.
                           let ya = (c - a * x0) / b
                           let yb = (c - a * x1) / b

                           if not ((ya < y0 && yb < y0) || (ya > y1 && yb > y1)) then
                               yield MoveTo(pt x0 ya)
                               yield LineTo(pt x1 yb) |]

            let diagonal = s * sqrt 2.0

            let segs =
                match h.Pattern with
                | HatchPattern.Horizontal -> family 0.0 1.0 s
                | HatchPattern.Vertical -> family 1.0 0.0 s
                // Rising to the right with y down: x + y constant.
                | HatchPattern.Diagonal -> family 1.0 1.0 diagonal
                | HatchPattern.BackDiagonal -> family 1.0 -1.0 diagonal
                | HatchPattern.Cross -> Array.append (family 1.0 1.0 diagonal) (family 1.0 -1.0 diagonal)
                | _ -> [||]

            match h.Pattern with
            | HatchPattern.Dots ->
                let i0, i1 = int (ceil ((x0 - ox) / s)), int (floor ((x1 - ox) / s))
                let j0, j1 = int (ceil ((y0 - oy) / s)), int (floor ((y1 - oy) / s))

                Markers
                    { Points =
                        [| for i in i0..i1 do
                               for j in j0..j1 do
                                   yield pt (ox + float i * s) (oy + float j * s) |]
                      Shape = MarkCircle
                      Size = max 1.5<px> (h.Width * 2.0)
                      Fill = Some(Solid colour)
                      Stroke = None }
            | _ when segs.Length = 0 -> Scene.empty
            | _ -> Path(segs, Some { Stroke.solid colour h.Width with Cap = Butt }, None, NonZero)

/// What a legend entry's swatch looks like. Derived from the geom, not chosen separately: a
/// legend that does not look like the thing it labels is worse than no legend.
[<NoComparison>]
type internal LegendMark =
    | LegendLine of dash: float<px>[]
    | LegendMarker of MarkerShape
    | LegendLineMarker of dash: float<px>[] * shape: MarkerShape
    /// A filled rectangle: areas and bars.
    | LegendSwatch
    /// A marker drawn at a stated diameter rather than the theme's: the size key of a
    /// continuous size channel, three of them at the domain's ends and middle.
    ///
    /// **A new case here is cheap in a way an IR case is not**, which is "one variant
    /// against six backends" read the other way. `LegendMark` is a `Marey.Plot`
    /// type with exactly one consumer — the `match` inside `Legend.compile` — and it is
    /// compiled into `Path`/`Markers` before any backend sees it. So the size key is a case
    /// and the colorbar is a sibling compiler: the question is never whether a new case is
    /// allowed, it is what the case costs the thing it lives in.
    | LegendSizedMarker of shape: MarkerShape * size: float<px>

[<NoComparison>]
type internal LegendEntry =
    { Name: string
      Color: Color
      Mark: LegendMark
      /// The mark's outline colour and width, when its style has an edge, so the swatch is
      /// outlined as the marks are.
      Edge: (Color * float<px>) option
      /// Whether the mark is drawn without a fill, so the swatch is too.
      Hollow: bool
      /// The mark's hatch, drawn over the swatch too.
      Hatch: Hatch option }

/// Where the legend sits: a corner of the plot area, outside it, the emptiest corner, or off.
///
/// Outside placement is hard because it changes the panel's width and the tick plan is
/// measured against that width. The colorbar shows the way round: a column of the
/// panel's own grid, sized before the ticks are planned, so the loop is still two passes.
///
/// **An open union**: a minor release may add a case, for a new place to put a legend, so a
/// `match` over it keeps a wildcard case.
type LegendPlacement =
    | LegendNone
    | LegendTopRight
    | LegendTopLeft
    | LegendBottomRight
    | LegendBottomLeft
    /// A column of its own to the right of the plot (and of a colorbar).
    | LegendOutsideRight
    /// A row of its own below the x axis's title.
    | LegendOutsideBottom
    /// The inside corner whose box covers the fewest drawn marks, or outside right when
    /// every corner is covered. Decided once for an animation, over all its frames, so the legend
    /// does not jump.
    | LegendBest

/// The legend shared by every panel of a figure (`Chart.withFigureLegend`).
type FigureLegend =
    | FigureLegendRight
    | FigureLegendBottom

/// A legend is not an IR node either. It is a `Path` for the box, a `Path` or `Markers`
/// per swatch, and a `Text` per entry, wrapped in `Annotated` with `RoleLegend` so that a later
/// version can make it clickable without the scene having to be rebuilt to carry the
/// information (retrofitting this is painful; it costs almost nothing now).
///
/// Sizing goes through `ITextMeasurer`, like everything else that has to know how wide a string
/// is. Legend layout is where plotting libraries actually die, which is the reason the box is
/// measured rather than estimated from a character count.
[<RequireQualifiedAccess>]
module internal Legend =

    /// The drawn size of a swatch: the theme's, unless the entry states one.
    let private swatchSize (theme: Theme) (e: LegendEntry) =
        match e.Mark with
        | LegendSizedMarker(_, size) -> size
        | _ -> theme.MarkerSize

    /// Height of one row: the taller of the type and the swatch.
    let private rowHeight (m: ITextMeasurer) (theme: Theme) (e: LegendEntry) =
        let b =
            TextMeasure.bounds m theme.LegendFont AnchorStart BaselineMiddle 0.0<rad> e.Name

        max (Rect.height b) (swatchSize theme e)

    /// The swatch column's width. A sized marker can be wider than the theme's swatch, and a
    /// key whose largest mark is clipped by its own box is worse than no key.
    let private swatchWidth (theme: Theme) (entries: LegendEntry[]) =
        entries
        |> Array.fold (fun acc e -> max acc (swatchSize theme e)) theme.LegendSwatchWidth

    /// The entries split into `columns` columns, filled down then across.
    let private columnsOf (columns: int) (entries: LegendEntry[]) : LegendEntry[][] =
        let columns = max 1 (min columns entries.Length)
        let perColumn = (entries.Length + columns - 1) / columns
        entries |> Array.chunkBySize (max 1 perColumn)

    let private textWidth (m: ITextMeasurer) (theme: Theme) (e: LegendEntry) =
        Rect.width (TextMeasure.bounds m theme.LegendFont AnchorStart BaselineMiddle 0.0<rad> e.Name)

    /// One column's width: its swatches, the gap, and its widest name.
    let private columnWidth (m: ITextMeasurer) (theme: Theme) (all: LegendEntry[]) (column: LegendEntry[]) =
        swatchWidth theme all + theme.LabelGap * 2.0 + (column |> Array.map (textWidth m theme) |> Array.max)

    /// The box the legend needs, in device px, in `columns` columns.
    let measureIn (columns: int) (m: ITextMeasurer) (theme: Theme) (entries: LegendEntry[]) : Extent<px> =
        if entries.Length = 0 then
            { Width = 0.0<px>; Height = 0.0<px> }
        else
            let cols = columnsOf columns entries
            let swatchW = swatchWidth theme entries

            // Summed in the order one column always was, so a one-column legend measures to the bit
            // what it did before columns existed, and no baseline moves for it.
            let mutable width = 2.0 * theme.LegendPadding

            for i in 0 .. cols.Length - 1 do
                if i > 0 then
                    width <- width + theme.LegendPadding

                width <- width + swatchW + theme.LabelGap * 2.0 + (cols.[i] |> Array.map (textWidth m theme) |> Array.max)

            let height (column: LegendEntry[]) =
                2.0 * theme.LegendPadding + Array.sum (column |> Array.map (rowHeight m theme)) + theme.LegendItemGap * float (column.Length - 1)

            { Width = width
              Height = cols |> Array.map height |> Array.max }

    /// The box the legend needs, in device px.
    let measure (m: ITextMeasurer) (theme: Theme) (entries: LegendEntry[]) : Extent<px> = measureIn 1 m theme entries

    /// Position the box inside a plot area, in device px.
    let cornerBox (theme: Theme) (plot: Rect<px>) (size: Extent<px>) (placement: LegendPlacement) : Rect<px> =
        let inset = theme.LegendPadding

        let x0 =
            match placement with
            | LegendTopLeft
            | LegendBottomLeft -> plot.X0 + inset
            | _ -> plot.X1 - inset - size.Width

        let y0 =
            match placement with
            | LegendBottomLeft
            | LegendBottomRight -> plot.Y1 - inset - size.Height
            | _ -> plot.Y0 + inset

        { X0 = x0
          Y0 = y0
          X1 = x0 + size.Width
          Y1 = y0 + size.Height }

    /// Compile the legend into the box `b`, in device px, in `columns` columns, with its
    /// frame drawn or not, and its background filled or not. The corner placements and the
    /// outside ones are both this, at a box chosen for them.
    let compileIn
        (m: ITextMeasurer)
        (theme: Theme)
        (extent: Extent<px>)
        (b: Rect<px>)
        (columns: int)
        (framed: bool)
        (filled: bool)
        (entries: LegendEntry[])
        : Node =
        if entries.Length = 0 then
            Scene.empty
        else
            let pt (x: float<px>) (y: float<px>) : Vec2<nd> = Layout.ndPoint extent { X = x; Y = y }

            let frame =
                let r: Rect<nd> =
                    Layout.ndRect extent b

                let stroke =
                    if framed then
                        Some(Stroke.solid theme.LegendBorder (theme.AxisWidth * 0.75))
                    else
                        None

                if framed || filled then
                    Scene.rect stroke (if filled then Some(Solid theme.LegendBackground) else None) r
                else
                    Scene.empty

            let cols = columnsOf columns entries
            let mutable x0 = b.X0 + theme.LegendPadding

            let items =
                [| for column in cols do
                       let swatchX0 = x0
                       let swatchX1 = swatchX0 + swatchWidth theme entries
                       let textX = swatchX1 + theme.LabelGap * 2.0
                       let mutable y = b.Y0 + theme.LegendPadding

                       for e in column do
                           let h = rowHeight m theme e
                           let cy = y + h / 2.0
                           let mid = (swatchX0 + swatchX1) / 2.0

                           let stroke =
                               { Stroke.solid e.Color theme.SeriesWidth with
                                   Cap = Round }

                           let lineOf (dash: float<px>[]) =
                               Path([| MoveTo(pt swatchX0 cy); LineTo(pt swatchX1 cy) |], Some { stroke with Dash = dash }, None, NonZero)

                           // An edged or hollow mark's swatch is outlined as the mark is; a plain
                           // one is drawn as it always was.
                           let outline =
                               match e.Edge with
                               | Some(c, w) -> Some(Stroke.solid c w)
                               | None when e.Hollow -> Some(Stroke.solid e.Color theme.SeriesWidth)
                               | None -> None

                           let swatchFill = if e.Hollow then None else Some(Solid e.Color)

                           let markerAt (shape: MarkerShape) (size: float<px>) =
                               Markers
                                   { Points = [| pt mid cy |]
                                     Shape = shape
                                     Size = size
                                     Fill = swatchFill
                                     Stroke = outline }

                           let markerOf (shape: MarkerShape) = markerAt shape theme.MarkerSize

                           let swatch =
                               match e.Mark with
                               | LegendLine dash -> lineOf dash
                               | LegendMarker shape -> markerOf shape
                               | LegendLineMarker(dash, shape) -> Group [| lineOf dash; markerOf shape |]
                               | LegendSizedMarker(shape, size) -> markerAt shape size
                               | LegendSwatch ->
                                   let r: Rect<nd> =
                                       Layout.ndRect
                                           extent
                                           { X0 = swatchX0
                                             Y0 = cy - h * 0.3
                                             X1 = swatchX1
                                             Y1 = cy + h * 0.3 }

                                   match e.Hatch with
                                   | None -> Scene.rect outline (if e.Hollow then None else Some(Solid e.Color)) r
                                   | Some hatch ->
                                       let box: Rect<px> =
                                           { X0 = swatchX0
                                             Y0 = cy - h * 0.3
                                             X1 = swatchX1
                                             Y1 = cy + h * 0.3 }

                                       let colour = Hatching.colourOf hatch e.Color (e.Edge |> Option.map fst) e.Hollow
                                       let outlinePath = Scene.rect None None r

                                       let clipPath =
                                           match outlinePath with
                                           | Path(segs, _, _, _) -> segs
                                           | _ -> [||]

                                       Group
                                           [| Scene.rect None (if e.Hollow then None else Some(Solid e.Color)) r
                                              Clip(clipPath, Hatching.lines hatch colour { X = box.X0; Y = box.Y0 } box (Layout.ndPoint extent))
                                              Scene.rect (match outline with Some o -> Some o | None -> Some(Stroke.solid colour 0.75<px>)) None r |]

                           let label =
                               Text
                                   { Text = e.Name
                                     // Caller-supplied series name; a TeX backend escapes it. See
                                     // the note in Figure.fs on why only axis titles carry a `Tex`.
                                     Tex = None
                                     At = pt textX cy
                                     Font = theme.LegendFont
                                     Paint = Solid theme.Foreground
                                     Anchor = AnchorStart
                                     Baseline = BaselineMiddle
                                     Rotation = 0.0<rad> }

                           yield
                               Annotated(
                                   { Role = RoleOther "legend-entry"
                                     Label = e.Name
                                     Data = [| "series", e.Name; "color", Color.toHex e.Color |] },
                                   Group [| swatch; label |]
                               )

                           y <- y + h + theme.LegendItemGap

                       x0 <- x0 + columnWidth m theme entries column + theme.LegendPadding |]

            Annotated(
                { Role = RoleLegend
                  Label = "legend"
                  Data = [| "entries", string entries.Length |] },
                Group(Array.append [| frame |] items)
            )

    /// Compile the legend for a plot area given in **figure nd**, in one of its corners.
    let compile
        (m: ITextMeasurer)
        (theme: Theme)
        (extent: Extent<px>)
        (plot: Rect<nd>)
        (placement: LegendPlacement)
        (entries: LegendEntry[])
        : Node =
        if placement = LegendNone || entries.Length = 0 then
            Scene.empty
        else
            let size = measure m theme entries
            let plotPx = Layout.pxRect extent plot
            compileIn m theme extent (cornerBox theme plotPx size placement) 1 theme.ShowLegendFrame true entries
