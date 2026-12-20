namespace Marey

    [<RequireQualifiedAccess>]
    module Keys =

        [<Literal>]
        val Separator: char = '/'

        val figure: Key

        val figureLegend: Key

        val figureColorbar: group: string -> Key

        val panel: row: int -> col: int -> Key

        val layer: panelKey: Key -> ordinal: int -> Key

        val mark: layerKey: Key -> row: int -> Key

        val escape: k: string -> string

        val datum: layerKey: Key -> k: string -> Key

        val part: parent: Key -> name: string -> Key

        val validate: rows: int -> keys: string seq -> unit

        val axisX: panelKey: Key -> Key

        val axisY: panelKey: Key -> Key

        val inset: panelKey: Key -> i: int -> Key

        val axisX2: panelKey: Key -> Key

        val axisY2: panelKey: Key -> Key

        val grid: panelKey: Key -> Key

        val legend: panelKey: Key -> Key

        val colorbar: panelKey: Key -> Key

        val letter: panelKey: Key -> Key

        val covers: Key -> Key -> bool

namespace Marey

    type Cvd =
        | Protanopia
        | Deuteranopia
        | Tritanopia

    type Ramp =
        {
          Name: string
          Stops: (float * Color) array
        }

    [<RequireQualifiedAccess>]
    module Ramp =

        val ofStops: name: string -> stops: (float * Color) seq -> Ramp

        val ofColors: name: string -> cs: Color seq -> Ramp

        val ofHex: name: string -> hexes: string seq -> Ramp

        val at: r: Ramp -> t: float -> Color

        val reverse: r: Ramp -> Ramp

        val sample: n: int -> r: Ramp -> Color array

    [<Struct>]
    type Separation =
        {

          Vision: string

          Minimum: float

          IndexA: int
          IndexB: int
        }

    [<NoComparison>]
    type PaletteReport =
        {
          Size: int

          Separations: Separation array

          WorstSeparation: Separation

          MinContrast: float
          MinContrastIndex: int

          Ok: bool
        }

    [<RequireQualifiedAccess>]
    module Palette =

        val black: Color

        val orange: Color

        val skyBlue: Color

        val bluishGreen: Color

        val yellow: Color

        val blue: Color

        val vermillion: Color

        val reddishPurple: Color

        val okabeIto: Color array

        val okabeItoNames: string array

        val series: Color array

        val seriesDark: Color array

        val pick: cs: Color seq -> i: int -> Color

        val viridis: Ramp

        val cividis: Ramp

        val magma: Ramp

        val inferno: Ramp

        val plasma: Ramp

        val sequential: Ramp array

        val divergingBetween:
          name: string ->
            hueLo: float<deg> ->
            hueHi: float<deg> ->
            chroma: float -> endL: float -> centreL: float -> Ramp

        val diverging: Ramp

        val divergingGreenPurple: Ramp

        val redBlue: Ramp

        val coolWarm: Ramp

        val cyclic: Ramp

        val simulate: kind: Cvd -> c: Color -> Color

        val distance: a: Color -> b: Color -> float

        val minSeparation: cs: Color seq -> float * int * int

        [<Literal>]
        val SeparationFloor: float = 0.065

        [<Literal>]
        val ContrastFloor: float = 3

        val validate: background: Color -> cs: Color seq -> PaletteReport

        val isLightnessMonotone: tolerance: float -> r: Ramp -> bool

        val isCyclic: r: Ramp -> bool

        val lightnessRange: r: Ramp -> float * float

namespace Marey

    type TickDirection =

        | TickOut

        | TickIn

        | TickInOut

    [<RequireQualifiedAccess>]
    type HatchPattern =

        | Diagonal

        | BackDiagonal

        | Cross
        | Horizontal
        | Vertical

        | Dots

    [<NoComparison>]
    type Hatch =
        {
          Pattern: HatchPattern
          Spacing: float<px>
          Width: float<px>
          Color: Color option
        }

        static member Of: pattern: HatchPattern -> Hatch

    [<RequireQualifiedAccess>]
    module Hatch =

        val ofPattern: pattern: HatchPattern -> Hatch

        val cycle: Hatch array

    [<NoComparison>]
    type Theme =
        {
          Name: string
          TitleFont: FontSpec
          SubtitleFont: FontSpec
          PanelTitleFont: FontSpec
          AxisTitleFont: FontSpec
          TickFont: FontSpec
          LegendFont: FontSpec

          Background: Color

          PanelBackground: Color

          Foreground: Color

          MutedForeground: Color

          AxisColor: Color
          GridColor: Color
          LegendBackground: Color
          LegendBorder: Color
          AxisWidth: float<px>
          GridWidth: float<px>
          GridDash: float<px> array
          SeriesWidth: float<px>
          TickLength: float<px>
          TickWidth: float<px>
          MarkerSize: float<px>

          ErrorCapWidth: float<px>

          FigurePadding: float<px>

          PanelGap: float<px>

          LabelGap: float<px>

          TitleGap: float<px>
          LegendPadding: float<px>
          LegendItemGap: float<px>
          LegendSwatchWidth: float<px>

          ColorbarWidth: float<px>
          Categorical: Color array
          Sequential: Ramp
          Diverging: Ramp

          UnitStyle: UnitStyle
          ShowGridX: bool
          ShowGridY: bool

          PanelFrame: bool
          ShowLegendFrame: bool

          FillOpacity: float

          TickCount: int

          MarkerShapes: MarkerShape array

          Hatches: Hatch array
          TickDirection: TickDirection

          MirrorTicks: bool

          MinorTicks: bool
          MinorTickLength: float<px>
        }

    [<NoComparison>]
    type ThemeReport =
        {
          Theme: string

          TextContrast: float

          AxisContrast: float

          GridContrast: float

          Palette: PaletteReport

          Ok: bool
        }

    [<RequireQualifiedAccess>]
    module Theme =

        [<Literal>]
        val Serif: string
          = "Times New Roman, Nimbus Roman, Liberation Serif, serif"

        [<Literal>]
        val Sans: string
          =
          "Inter, -apple-system, BlinkMacSystemFont, Segoe UI, Roboto, Helvetica Neue, Arial, sans-serif"

        val publication: Theme

        val modern: Theme

        val initial: Theme

        val notebook: Theme

        val presentation: Theme

        val dark: Theme

        val tikz: Theme

        val all: Theme array

        val tryByName: name: string -> Theme option

        val withPalette: cs: Color seq -> t: Theme -> Theme

        val withTickDirection: d: TickDirection -> t: Theme -> Theme

        val withMirrorTicks: on: bool -> t: Theme -> Theme

        val withMinorTicks: on: bool -> t: Theme -> Theme

        val withSequential: r: Ramp -> t: Theme -> Theme

        val withDiverging: r: Ramp -> t: Theme -> Theme

        val withGrid: x: bool -> y: bool -> t: Theme -> Theme

        val withTickCount: n: int -> t: Theme -> Theme

        val scaleType: k: float -> t: Theme -> Theme

        val withFontFamily: family: string -> t: Theme -> Theme

        val validate: t: Theme -> ThemeReport

namespace Marey

    [<NoComparison>]
    type Arrangement =
        {

          Region: Rect<px>

          Extent: Extent<px>
          ColSizes: float<px> array
          RowSizes: float<px> array
          Placements: (string * Rect<px>) array
          Regions: (string * Rect<nd>) array
        }

namespace Marey

    type AxisSide =
        | AxisBottom
        | AxisLeft
        | AxisTop
        | AxisRight

namespace Marey

    type LegendPlacement =
        | LegendNone
        | LegendTopRight
        | LegendTopLeft
        | LegendBottomRight
        | LegendBottomLeft

        | LegendOutsideRight

        | LegendOutsideBottom

        | LegendBest

    type FigureLegend =
        | FigureLegendRight
        | FigureLegendBottom

namespace Marey

    type FieldMark =

        | FieldHeatmap of smooth: bool

        | FieldContours of levels: float array

        | FieldBands of levels: float array

        | FieldQuiver of key: QuiverKey option

        | FieldDirections

        | FieldStreamlines of separation: float<px>

        | FieldLic of LicOptions

        | FieldContoursLabelled of levels: float array * labels: ContourLabels

    and LicOptions =
        {

          Length: float<px>

          Oversample: int

          Seed: uint64
        }

    and [<CustomEquality; CustomComparison>] ContourLabels =
        {
          Texts: string array
          Unit: U<1>
          Format: TickFormat
        }
        interface System.IComparable

        override Equals: other: obj -> bool

        override GetHashCode: unit -> int

    and QuiverKey =
        {
          Value: float
          Label: string

          Largest: float
        }

    type FieldPayload<[<Measure>] 'p> =
        {
          Xs: float<'p> array
          Ys: float<'p> array
          Values: float array
          U: float array
          W: float array
        }

    type TriPayload<[<Measure>] 'p> =
        {
          Xs: float<'p> array
          Ys: float<'p> array
          Triangles: int array
          Values: float array
        }

namespace Marey

    type HeadShape =

        | HeadTriangle

        | HeadOpen

    type HeadEnd =

        | HeadAtEnd

        | HeadAtStart

        | HeadAtBoth

    [<NoComparison>]
    type ArrowHead =
        {
          Shape: HeadShape

          Length: float<px>

          Width: float<px>
          At: HeadEnd
        }

    [<NoComparison>]
    type GeomStyle =
        {
          Color: Color
          Width: float<px>
          Dash: float<px> array

          Opacity: float

          FillOpacity: float
          Shape: MarkerShape
          MarkerSize: float<px>
          Cap: LineCap
          Join: LineJoin

          Font: FontSpec

          Edge: Color option

          EdgeWidth: float<px> option

          Hollow: bool

          Hatch: Hatch option

          Head: ArrowHead option
        }

    type StepAlign =

        | StepAfter

        | StepBefore

        | StepMid

    [<NoComparison>]
    type BoxSpan<[<Measure>] 'p> =
        {
          Lower: float<'p>
          Q1: float<'p>
          Median: float<'p>
          Q3: float<'p>
          Upper: float<'p>

          Outliers: float<'p> array
        }

    [<NoComparison>]
    type ViolinProfile<[<Measure>] 'p> =
        {
          At: float<'p> array
          Width: float array
        }

    [<NoComparison>]
    type RuleSpec<[<Measure>] 'p> =

        | RuleH of y: float<'p>

        | RuleV of x: float<'p>

        | RuleThrough of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p>

        | SpanH of lo: float<'p> * hi: float<'p>

        | SpanV of lo: float<'p> * hi: float<'p>

    [<NoComparison>]
    type TextPlacement<[<Measure>] 'p> =

        | TextOffset of Vec2<px>

        | TextAt of x: float<'p> * y: float<'p>

        | TextInPanel of x: float * y: float

    [<NoComparison>]
    type ShapeOf<[<Measure>] 'p> =

        | ShapeEllipse of
          cx: float<'p> * cy: float<'p> * rx: float<'p> * ry: float<'p>

        | ShapeArc of
          cx: float<'p> * cy: float<'p> * rx: float<'p> * ry: float<'p> *
          start: float<rad> * sweep: float<rad>

        | ShapePolygon of xs: float<'p> array * ys: float<'p> array

        | ShapePath of segments: PathSeg array

        | ShapeDot of x: float<'p> * y: float<'p> * radius: float<px>

    [<NoComparison>]
    type MarkOf<[<Measure>] 'p> =

        | MarkBrace of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> *
          depth: float<px> * label: string

        | MarkAngle of
          cx: float<'p> * cy: float<'p> * x0: float<'p> * y0: float<'p> *
          x1: float<'p> * y1: float<'p> * radius: float<px> * label: string

        | MarkDimension of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> *
          offset: float<px> * label: string

        | MarkNumberLine of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> *
          ticks: (float * string) array * title: string

        | MarkSpring of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> *
          coils: int * width: float<px>

        | MarkGround of
          x0: float<'p> * y0: float<'p> * x1: float<'p> * y1: float<'p> *
          depth: float<px>

    type ArrowStyle =
        | ArrowNone
        | ArrowStraight

        | ArrowArc of bend: float

    [<NoComparison>]
    type GeomOf<[<Measure>] 'p> =
        | GeomLine
        | GeomPoint

        | GeomArea of baseline: float<'p>

        | GeomBar of baseline: float<'p> * widthFraction: float

        | GeomBarOn of baselines: float<'p> array * width: float

        | GeomErrorY of low: float<'p> array * high: float<'p> array

        | GeomErrorX of low: float<'p> array * high: float<'p> array

        | GeomStep of align: StepAlign

        | GeomRibbon of low: float<'p> array * high: float<'p> array

        | GeomRect of
          x0: float<'p> array * y0: float<'p> array * x1: float<'p> array *
          y1: float<'p> array

        | GeomPolygon of xs: float<'p> array array * ys: float<'p> array array

        | GeomSegment of x1: float<'p> array * y1: float<'p> array

        | GeomText of
          labels: string array * anchor: TextAnchor * baseline: TextBaseline *
          offset: Vec2<px>

        | GeomFormula of
          sources: string array * anchor: TextAnchor * baseline: TextBaseline *
          offset: Vec2<px>

        | GeomBox of spans: BoxSpan<'p> array * widthFraction: float

        | GeomViolin of profiles: ViolinProfile<'p> array * widthFraction: float

        | GeomImage of image: Image * bounds: Rect<'p> * smooth: bool

        | GeomField of field: FieldPayload<'p> * mark: FieldMark

        | GeomRule of RuleSpec<'p>

        | GeomAnnotation of
          text: string * placement: TextPlacement<'p> * arrow: ArrowStyle

        | GeomStem of baseline: float<'p>

        | GeomTri of tri: TriPayload<'p> * mark: FieldMark

        | GeomShape of shape: ShapeOf<'p>

        | GeomMark of mark: MarkOf<'p>

    type Geom = GeomOf<1>

    [<RequireQualifiedAccess>]
    module Geom =

        val style: theme: Theme -> color: Color -> GeomStyle

        val withColor: c: Color -> s: GeomStyle -> GeomStyle

        val withWidth: w: float<px> -> s: GeomStyle -> GeomStyle

        val withDash: d: float<px> seq -> s: GeomStyle -> GeomStyle

        val withOpacity: o: float -> s: GeomStyle -> GeomStyle

        val withShape: sh: MarkerShape -> s: GeomStyle -> GeomStyle

        val withMarkerSize: sz: float<px> -> s: GeomStyle -> GeomStyle

        val withFillOpacity: o: float -> s: GeomStyle -> GeomStyle

        val withFont: f: FontSpec -> s: GeomStyle -> GeomStyle

        val withHead: h: ArrowHead option -> s: GeomStyle -> GeomStyle

        val headFor: width: float<px> -> ArrowHead

        val errorY: s: Series<'ux,'uy> -> err: float<'uy> seq -> Geom

        val errorYBetween:
          s: Series<'ux,'uy> ->
            low: float<'uy> seq -> high: float<'uy> seq -> Geom

        val errorX: s: Series<'ux,'uy> -> err: float<'ux> seq -> Geom

        val area: _s: Series<'ux,'uy> -> Geom

        val bar: widthFraction: float -> _s: Series<'ux,'uy> -> Geom

        val ribbon:
          s: Series<'ux,'uy> ->
            low: float<'uy> seq -> high: float<'uy> seq -> Geom

        val ribbonAround: s: Series<'ux,'uy> -> err: float<'uy> seq -> Geom

        val rect:
          s: Series<'ux,'uy> ->
            x0: float<'ux> seq ->
            y0: float<'uy> seq ->
            x1: float<'ux> seq -> y1: float<'uy> seq -> Geom

        val tile: w: float<'ux> -> h: float<'uy> -> s: Series<'ux,'uy> -> Geom

        val image:
          _s: Series<'ux,'uy> ->
            img: Image ->
            x0: float<'ux> ->
            y0: float<'uy> ->
            x1: float<'ux> -> y1: float<'uy> -> smooth: bool -> Geom

        val segment:
          s: Series<'ux,'uy> -> x2: float<'ux> seq -> y2: float<'uy> seq -> Geom

        val text: labels: string seq -> GeomOf<'p>

        val textAt:
          anchor: TextAnchor ->
            baseline: TextBaseline ->
            offset: Vec2<px> -> labels: string seq -> GeomOf<'p>

        val formulaAt:
          anchor: TextAnchor ->
            baseline: TextBaseline ->
            offset: Vec2<px> -> sources: string seq -> GeomOf<'p>

        val boxplot:
          widthFraction: float ->
            s: Series<'ux,'uy> -> summaries: Stat.Summary<'uy> seq -> Geom

        val violin:
          widthFraction: float ->
            s: Series<'ux,'uy> -> densities: Stat.Density<'uy> seq -> Geom

namespace Marey

    [<NoComparison>]
    type ChannelMap =

        | ColorByLevel of levels: string array * colors: Color array

        | ShapeByLevel of levels: string array * shapes: MarkerShape array

        | ColorByValue of scale: PackedScale * ramp: Ramp

        | SizeByValue of
          scale: PackedScale * smallest: float<px> * largest: float<px>

        | ColorByBins of
          scale: PackedScale * edges: float array * colors: Color array

        | HatchByLevel of levels: string array * hatches: Hatch array

        | HollowByLevel of levels: string array * hollow: bool array

    type Outside =

        | Clamp

        | Drop

    [<NoComparison>]
    type Channel =
        {

          Label: string

          Values: float array
          Map: ChannelMap

          Outside: Outside

          Centre: float option
        }

namespace Marey

    [<RequireQualifiedAccess>]
    type Side =
        | Left
        | Right
        | Above
        | Below

    [<RequireQualifiedAccess>]
    type Edge =
        | Left
        | Right
        | Top
        | Bottom

    [<RequireQualifiedAccess>]
    type Place =

        | NextTo of key: string * side: Side * gap: float<px>

        | AlignTo of key: string * edge: Edge

        | At of x: float * y: float

    [<NoComparison>]
    type Layer =
        {
          Name: string
          Data: PackedSeries
          Geom: Geom
          Style: GeomStyle

          Channels: Channel array
          ShowInLegend: bool

          Addressed: int array

          RowKeys: string array

          InDomain: bool * bool

          SecondaryY: bool

          Rasterize: float option

          JoinsNext: bool

          Place: Place option
        }

    [<Sealed>]
    type SecondaryMap =

        new: forward: (float -> float) * inverse: (float -> float) ->
               SecondaryMap

        member Forward: value: float -> float

        member Inverse: value: float -> float

        override ToString: unit -> string

    [<NoComparison>]
    type SecondaryAxis =
        {

          Unit: U<1>

          Map: SecondaryMap option

          Label: string option
        }

    [<NoComparison>]
    type AxisConfig =
        {

          Label: string option

          Style: UnitStyle option
          TickCount: int

          Grid: bool option
          Visible: bool
          ShowTitle: bool

          Ticks: TickSpec

          TickUnit: U<1>

          Prefix: Prefix option

          Reversed: bool

          Kind: ScaleKind option

          Minor: MinorSpec

          Format: TickFormat

          ShowTickLabels: bool

          Secondary: SecondaryAxis option

          ShowTicks: bool
        }

    type AxisLook =

        | AxisFull

        | AxisUntitled

        | AxisUnlabelled

        | AxisBare

        | AxisHidden

    [<RequireQualifiedAccess>]
    type Aspect =

        | Equal

        | Box of heightOverWidth: float

    [<RequireQualifiedAccess>]
    type ColorExtend =

        | Auto

        | Neither

        | Min

        | Max

        | Both

    [<RequireQualifiedAccess>]
    type ColorbarSpacing =

        | Uniform

        | Proportional

    type ColorbarPlacement =

        | ColorbarRight

        | ColorbarBelow

        | ColorbarNone

    [<NoComparison>]
    type ColorbarConfig =
        {

          Placement: ColorbarPlacement

          Length: float

          Thickness: float<px> option

          Extend: ColorExtend

          Spacing: ColorbarSpacing
        }

    [<NoComparison>]
    type Panel =
        {
          Title: string

          Row: int
          Col: int

          RowSpan: int
          ColSpan: int

          XShare: int

          YShare: int

          Y2Axis: AxisConfig option

          Aspect: Aspect option

          Insets: Inset array
          Layers: Layer array
          XAxis: AxisConfig
          YAxis: AxisConfig

          Coord: Coord
          Legend: LegendPlacement

          LegendColumns: int

          LegendFrame: bool option

          ColorAxis: AxisConfig

          Colorbar: ColorbarConfig

          ColorShare: int

          Canvas: bool
        }

    and [<NoComparison>] Inset =
        {
          Panel: Panel
          At: Rect<nd>

          Indicate: bool
        }

    type LetterStyle =

        | LetterParen

        | LetterPlain

        | LetterRightParen

        | LetterUpper

    [<NoComparison>]
    type PanelLetters =
        {
          Letter: LetterStyle
          Bold: bool
        }

    [<NoComparison>]
    type Figure =
        {
          Title: string
          Subtitle: string
          Rows: int
          Cols: int
          Panels: Panel array
          Theme: Theme

          Letters: PanelLetters option

          Legend: FigureLegend option

          RowWeights: float array
          ColWeights: float array
        }

    type FacetScales =

        | ShareBoth

        | ShareX

        | ShareY

    type PanelLayout =
        internal

    [<RequireQualifiedAccess>]
    module PanelLayout =

        val legendPlacement:
          stated: LegendPlacement -> g: PanelLayout -> LegendPlacement

    [<NoComparison>]
    type Shot =
        {

          Outer: Arrangement

          Panels: (string * PanelLayout) array

          Samples: int

          ColourDomains: (string * (float * float)) array

          QuiverKeys: (string * QuiverKey) array

          ColourClips: (string * (bool * bool)) array
        }

    [<NoEquality; NoComparison>]
    type PanelView =
        {
          Row: int
          Col: int

          Plot: Rect<px>
          Coord: Coord
          X: IScaleErased
          Y: IScaleErased

          XAxis: AxisSpec
          YAxis: AxisSpec

          Y2: IScaleErased option
          Y2Axis: AxisSpec option

          EqualAspect: bool

          Inset: int option

          Canvas: bool
        }

    [<RequireQualifiedAccess>]
    module PanelView =

        val contains: p: Vec2<px> -> v: PanelView -> bool

        val toUnit: p: Vec2<px> -> v: PanelView -> Vec2<nd> option

        val toData: p: Vec2<px> -> v: PanelView -> (float * float) option

        val fitEqual:
          v: PanelView ->
            dx: (float * float) * dy: (float * float) ->
              (float * float) * (float * float)

        val toY2: p: Vec2<px> -> v: PanelView -> float option

        val y2DomainOf: r: Rect<px> -> v: PanelView -> (float * float) option

        val domainsOf:
          r: Rect<px> ->
            v: PanelView -> ((float * float) * (float * float)) option

        val read: p: Vec2<px> -> v: PanelView -> string array option

    [<RequireQualifiedAccess>]
    module Figure =

        val create: panels: Panel array -> Figure

namespace Marey

    type Levels<'k when 'k: equality> =
        {

          Values: 'k array

          Labels: string array
        }

    [<RequireQualifiedAccess>]
    module Levels =

        val ofSeqWith:
          label: ('k -> string) -> keys: 'k seq -> Levels<'k> when 'k: equality

        val ofSeq: keys: 'k seq -> Levels<'k> when 'k: equality

        val sorted: ls: Levels<'k> -> Levels<'k> when 'k: comparison

        val reverse: ls: Levels<'k> -> Levels<'k> when 'k: equality

        val count: ls: Levels<'k> -> int when 'k: equality

        val tryIndexOf: ls: Levels<'k> -> k: 'k -> int when 'k: equality

        val positions:
          ls: Levels<'k> -> keys: 'k seq -> float array when 'k: equality

        val scale: ls: Levels<'k> -> Scale<1> when 'k: equality

namespace Marey

    [<RequireQualifiedAccess>]
    module Chart =

        val size: w: float -> h: float -> Extent<px>

        val defaultSize: Extent<px>

        val ofSeries: g: Geom -> s: Series<'ux,'uy> -> Figure

        val ofPacked: g: Geom -> p: PackedSeries -> Figure

        val overlay: top: Figure -> fig: Figure -> Figure

        val add: top: Figure -> fig: Figure -> Figure

        val histogramSeries:
          name: string -> h: Stat.Histogram<'u> -> Series<'u,1> * Geom

        val densitySeries:
          name: string -> d: Stat.Density<'u> -> Series<'u,/'u> * Geom

        val ecdfSeries: name: string -> e: Stat.Ecdf<'u> -> Series<'u,1> * Geom

        val ofHistogram: h: Stat.Histogram<'u> -> Figure

        val ofDensity: d: Stat.Density<'u> -> Figure

        val ofEcdf: e: Stat.Ecdf<'u> -> Figure

        [<RequireQualifiedAccess>]
        module Category =

            [<Literal>]
            val RowHeight: float = 0.8

            [<Literal>]
            val GroupWidth: float = 0.8

            val count: keys: 'k seq -> Figure when 'k: equality

        [<AbstractClass; Sealed; Class>]
        type Category =

            static member
              AddErrorbarsBy: keys: 'k seq * groups: 'g seq * values: float seq *
                              errors: float seq *
                              [<System.Runtime.InteropServices.Optional;
                                System.Runtime.InteropServices.DefaultParameterValue
                                ((null :> obj))>] yUnit: IUnit ->
                                (Figure -> Figure)
                                when 'k: equality and 'g: equality

            static member
              Bar: keys: 'k seq * values: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure when 'k: equality

            static member
              BarsBy: keys: 'k seq * groups: 'g seq * values: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure
                        when 'k: equality and 'g: equality

            static member
              Boxplot: keys: 'k seq * values: float seq *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] yUnit: IUnit -> Figure
                         when 'k: equality

            static member
              Events: rows: ('k * float seq) seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit -> Figure
                        when 'k: equality

            static member
              Scatter: keys: 'k seq * values: float seq *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] yUnit: IUnit -> Figure
                         when 'k: equality

            static member
              Series: name: string * keys: 'k seq * values: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit ->
                        Levels<'k> * Series<1,1> when 'k: equality

            static member
              Spans: rows: ('k * (float * float) seq) seq *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] xUnit: IUnit -> Figure
                       when 'k: equality

            static member
              StackedBy: keys: 'k seq * groups: 'g seq * values: float seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] yUnit: IUnit -> Figure
                           when 'k: equality and 'g: equality

            static member
              Violin: keys: 'k seq * values: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure
                        when 'k: equality

        val withTitle: t: string -> fig: Figure -> Figure

        val withSubtitle: t: string -> fig: Figure -> Figure

        val withTheme: t: Theme -> fig: Figure -> Figure

        val withName: n: string -> fig: Figure -> Figure

        val withColor: c: Color -> fig: Figure -> Figure

        val withStyle: f: (GeomStyle -> GeomStyle) -> fig: Figure -> Figure

        val withDash: d: float<px> seq -> fig: Figure -> Figure

        val withMarker: s: MarkerShape -> fig: Figure -> Figure

        val addressMarks: rows: int seq -> fig: Figure -> Figure

        val withKeys: keys: string seq -> fig: Figure -> Figure

        val withOpacity: o: float -> fig: Figure -> Figure

        val withEdge: color: Color -> width: float<px> -> fig: Figure -> Figure

        val withHatch: hatch: Hatch -> fig: Figure -> Figure

        val withHollow: fig: Figure -> Figure

        val withRasterized: dpi: float -> fig: Figure -> Figure

        val onLayer:
          name: string -> f: (Figure -> Figure) -> fig: Figure -> Figure

        val onLayers: f: (Figure -> Figure) -> fig: Figure -> Figure

        val withStemBaseline: baseline: float -> fig: Figure -> Figure

        val withDomainIncluded: fig: Figure -> Figure

        val withTextOffset:
          dx: float<px> -> dy: float<px> -> fig: Figure -> Figure

        val withTextAt: x: float -> y: float -> fig: Figure -> Figure

        val withArrow: arrow: ArrowStyle -> fig: Figure -> Figure

        val addPanelText:
          x: float -> y: float -> text: string -> fig: Figure -> Figure

        val withPanelLetters: letter: LetterStyle -> fig: Figure -> Figure

        val withPanelLettersWith:
          letter: LetterStyle -> bold: bool -> fig: Figure -> Figure

        val addLabels: labels: string seq -> fig: Figure -> Figure

        val colorByKey: keys: 'k seq -> fig: Figure -> Figure when 'k: equality

        val shapeByKey: keys: 'k seq -> fig: Figure -> Figure when 'k: equality

        val hatchByKey: keys: 'k seq -> fig: Figure -> Figure when 'k: equality

        val hollowByKey: keys: 'k seq -> fig: Figure -> Figure when 'k: equality

        val withColorLabel: label: string -> fig: Figure -> Figure

        val withColorAxis: cfg: AxisConfig -> fig: Figure -> Figure

        val withColorScaleKind: k: ScaleKind -> fig: Figure -> Figure

        val withColorLog: fig: Figure -> Figure

        val withColorSymlog:
          logBase: float -> linthresh: float -> fig: Figure -> Figure

        val withColorPower: p: float -> fig: Figure -> Figure

        val withColorTicksEvery: step: float -> fig: Figure -> Figure

        val withColorTicksAt: values: float seq -> fig: Figure -> Figure

        val withColorTicksNamed:
          ticks: (float * string) seq -> fig: Figure -> Figure

        val withColorTickFormat: format: TickFormat -> fig: Figure -> Figure

        val withColorPrefix: prefix: Prefix -> fig: Figure -> Figure

        val withColorMinorTicks: minor: MinorSpec -> fig: Figure -> Figure

        val withColorLook: look: AxisLook -> fig: Figure -> Figure

        val withColorOutside: outside: Outside -> fig: Figure -> Figure

        val withColorSymmetric: fig: Figure -> Figure

        val withColorBins: edges: float seq -> fig: Figure -> Figure

        val withColorBinsColored:
          edges: float seq -> colors: Color seq -> fig: Figure -> Figure

        val withColorbarBelow: fig: Figure -> Figure

        val withColorbarLength: fraction: float -> fig: Figure -> Figure

        val shareColor: fig: Figure -> Figure

        val withColorbarProportional: fig: Figure -> Figure

        val withContourLabelFormat: format: TickFormat -> fig: Figure -> Figure

        val withColorExtend: extend: ColorExtend -> fig: Figure -> Figure

        val withColorbar:
          f: (ColorbarConfig -> ColorbarConfig) -> fig: Figure -> Figure

        val ofBin2d: b: Stat.Bin2d<'ux,'uy> -> Figure

        val withDensity: fig: Figure -> Figure

        val ofHexbin: h: Stat.Hexbin<'ux,'uy> -> Figure

        val axis: label: string -> AxisConfig

        val withXAxis: cfg: AxisConfig -> fig: Figure -> Figure

        val withYAxis: cfg: AxisConfig -> fig: Figure -> Figure

        val withXLook: look: AxisLook -> fig: Figure -> Figure

        val withYLook: look: AxisLook -> fig: Figure -> Figure

        val withAxesLook: look: AxisLook -> fig: Figure -> Figure

        val withXLabel: l: string -> fig: Figure -> Figure

        val withYLabel: l: string -> fig: Figure -> Figure

        val withUnitStyle: s: UnitStyle -> fig: Figure -> Figure

        val withXScaleKind: k: ScaleKind -> fig: Figure -> Figure

        val withYScaleKind: k: ScaleKind -> fig: Figure -> Figure

        val withRightYScaleKind: k: ScaleKind -> fig: Figure -> Figure

        val withXLog: fig: Figure -> Figure

        val withYLog: fig: Figure -> Figure

        val withRightYLog: fig: Figure -> Figure

        val withXTime: zone: TimeZone -> fig: Figure -> Figure

        val withYTime: zone: TimeZone -> fig: Figure -> Figure

        val withRightYTime: zone: TimeZone -> fig: Figure -> Figure

        val withXLogit: fig: Figure -> Figure

        val withYLogit: fig: Figure -> Figure

        val withXAsinh: linearWidth: float -> fig: Figure -> Figure

        val withYAsinh: linearWidth: float -> fig: Figure -> Figure

        val withXDomain: lo: float -> hi: float -> fig: Figure -> Figure

        val withYDomain: lo: float -> hi: float -> fig: Figure -> Figure

        val withXTimeDomain:
          lo: System.DateTime * hi: System.DateTime -> fig: Figure -> Figure

        val withYTimeDomain:
          lo: System.DateTime * hi: System.DateTime -> fig: Figure -> Figure

        val withXTicksEvery: step: float -> fig: Figure -> Figure

        val withYTicksEvery: step: float -> fig: Figure -> Figure

        val withXTicksAt: values: float seq -> fig: Figure -> Figure

        val withYTicksAt: values: float seq -> fig: Figure -> Figure

        val withXTicksNamed:
          ticks: (float * string) seq -> fig: Figure -> Figure

        val withYTicksNamed:
          ticks: (float * string) seq -> fig: Figure -> Figure

        val withXTicksCalendar:
          count: int -> unit: CalendarUnit -> fig: Figure -> Figure

        val withYTicksCalendar:
          count: int -> unit: CalendarUnit -> fig: Figure -> Figure

        val withXDateFormat: pattern: string -> fig: Figure -> Figure

        val withYDateFormat: pattern: string -> fig: Figure -> Figure

        val withXPrefix: prefix: Prefix -> fig: Figure -> Figure

        val withYPrefix: prefix: Prefix -> fig: Figure -> Figure

        val withXReversed: fig: Figure -> Figure

        val withYReversed: fig: Figure -> Figure

        val withXMinorTicks: minor: MinorSpec -> fig: Figure -> Figure

        val withYMinorTicks: minor: MinorSpec -> fig: Figure -> Figure

        val withXTickFormat: format: TickFormat -> fig: Figure -> Figure

        val withYTickFormat: format: TickFormat -> fig: Figure -> Figure

        val withGrid: x: bool -> y: bool -> fig: Figure -> Figure

        val withLegend: placement: LegendPlacement -> fig: Figure -> Figure

        val withLegendColumns: columns: int -> fig: Figure -> Figure

        val withLegendFrame: framed: bool -> fig: Figure -> Figure

        val renameLegendEntry:
          from: string -> into: string -> fig: Figure -> Figure

        val hideLegendEntry: name: string -> fig: Figure -> Figure

        val withFigureLegend: placement: FigureLegend -> fig: Figure -> Figure

        val withCoord: c: Coord -> fig: Figure -> Figure

        val horizontal: fig: Figure -> Figure

        val addBarLabels: format: TickFormat -> fig: Figure -> Figure

        val withPanelTitle: t: string -> fig: Figure -> Figure

        val beside: b: Figure -> a: Figure -> Figure

        val above: b: Figure -> a: Figure -> Figure

        val withRightAxis: right: Figure -> fig: Figure -> Figure

        val toRightAxis: fig: Figure -> Figure

        val withRightYDomain: lo: float -> hi: float -> fig: Figure -> Figure

        val withRightYLabel: label: string -> fig: Figure -> Figure

        val withEqualAspect: fig: Figure -> Figure

        val withBoxAspect: heightOverWidth: float -> fig: Figure -> Figure

        val withHead: head: ArrowHead option -> fig: Figure -> Figure

        val withMarkSize: size: float<px> -> fig: Figure -> Figure

        val withPlace: place: Place option -> fig: Figure -> Figure

        val nextTo:
          key: string -> side: Side -> gap: float<px> -> fig: Figure -> Figure

        val alignTo: key: string -> edge: Edge -> fig: Figure -> Figure

        val arrange:
          keys: string seq ->
            side: Side -> gap: float<px> -> fig: Figure -> Figure

        val withInset:
          x0: float * y0: float * x1: float * y1: float ->
            inset: Figure -> fig: Figure -> Figure

        val withInsetZoom: fig: Figure -> Figure

        val withTopAxisIn: u: U<'v> -> fig: Figure -> Figure

        val withRightAxisIn: u: U<'v> -> fig: Figure -> Figure

        val withTopAxisMapped:
          u: U<'v> ->
            forward: (float -> float) ->
            inverse: (float -> float) -> fig: Figure -> Figure

        val withRightAxisMapped:
          u: U<'v> ->
            forward: (float -> float) ->
            inverse: (float -> float) -> fig: Figure -> Figure

        val withTopAxisElapsed:
          u: U<'v> -> start: System.DateTime -> fig: Figure -> Figure

        val withTopAxisTime:
          zone: TimeZone -> start: System.DateTime -> fig: Figure -> Figure

        val withTopAxisLabel: label: string -> fig: Figure -> Figure

        val shareX: fig: Figure -> Figure

        val shareY: fig: Figure -> Figure

        val shareAxes: fig: Figure -> Figure

        val withRowHeights: heights: float seq -> fig: Figure -> Figure

        val withColWidths: widths: float seq -> fig: Figure -> Figure

        val mosaic: layout: string -> parts: (char * Figure) list -> Figure

        val wrapCols: n: int -> int

        val facetWith:
          mode: FacetScales ->
            cols: int -> parts: (string * Figure) seq -> Figure

        val facet: parts: (string * Figure) seq -> Figure

        val facetIn: cols: int -> parts: (string * Figure) seq -> Figure

        val toScene: extent: Extent<px> -> fig: Figure -> Node

        val toSceneWith:
          m: ITextMeasurer -> extent: Extent<px> -> fig: Figure -> Node

        val arrangeFor:
          m: ITextMeasurer -> extent: Extent<px> -> fig: Figure -> Shot

        val arrangeUnion:
          samples: int ->
            m: ITextMeasurer ->
            extent: Extent<px> -> sample: (float -> Figure) -> Shot

        val arrangeOver:
          m: ITextMeasurer -> extent: Extent<px> -> states: Figure seq -> Shot

        val fitsIn: m: ITextMeasurer -> shot: Shot -> fig: Figure -> bool

        val toSceneIn: m: ITextMeasurer -> shot: Shot -> fig: Figure -> Node

        val panelsIn:
          m: ITextMeasurer -> shot: Shot -> fig: Figure -> PanelView array

        val withPanelDomains:
          row: int * col: int ->
            dx: (float * float) option ->
            dy: (float * float) option -> fig: Figure -> Figure

        val arrangement:
          m: ITextMeasurer -> extent: Extent<px> -> fig: Figure -> Arrangement

        val renderTo:
          backend: IBackend -> extent: Extent<px> -> fig: Figure -> unit

        val render:
          renderer: (Extent<px> -> Node -> 'a) ->
            extent: Extent<px> -> fig: Figure -> 'a

        val toFile:
          renderer: (Extent<px> -> Node -> string) ->
            path: string -> extent: Extent<px> -> fig: Figure -> unit

        val toSvg:
          renderer: (Extent<px> -> Node -> string) ->
            path: string -> extent: Extent<px> -> fig: Figure -> unit

        val toFileBytes:
          renderer: (Extent<px> -> Node -> byte array) ->
            path: string -> extent: Extent<px> -> fig: Figure -> unit

    [<AbstractClass; Sealed; Class>]
    type Chart =

        static member
          Angle: vx: float * vy: float * ax: float * ay: float * bx: float *
                 by: float * label: string *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Annotation: x: float * y: float * text: string *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Arc: cx: float * cy: float * r: float * start: float * sweep: float *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] xUnit: IUnit *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Area: x: float seq * y: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Arrow: x0: float * y0: float * x1: float * y1: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Bar: x: float seq * y: float seq *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] xUnit: IUnit *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Brace: x0: float * y0: float * x1: float * y1: float * label: string *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Canvas: x0: float * x1: float * y0: float * y1: float *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Circle: cx: float * cy: float * r: float *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          ColorBy: values: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          ColorByWith: ramp: Ramp * values: float seq *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          Density: x: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] unit: IUnit -> Figure

        static member
          Dimension: x0: float * y0: float * x1: float * y1: float *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] xUnit: IUnit *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Dot: x: float * y: float * radius: float *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] xUnit: IUnit *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Ecdf: x: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] unit: IUnit -> Figure

        static member
          Ellipse: cx: float * cy: float * rx: float * ry: float *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Errorbar: x: float seq * y: float seq * err: float seq *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] xUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Fit: x: float seq * y: float seq *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] xUnit: IUnit *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Formula: x: float seq * y: float seq * sources: string seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Ground: x0: float * y0: float * x1: float * y1: float *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          HLine: y: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] unit: IUnit -> Figure

        static member
          HSpan: lo: float * hi: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] unit: IUnit -> Figure

        static member
          Heatmap: x: float seq * y: float seq * z: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] valueUnit: IUnit -> Figure

        static member
          Hexbin: x: float seq * y: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          HexbinWith: across: int * x: float seq * y: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Hist2d: x: float seq * y: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Hist2dWith: nx: int * ny: int * x: float seq * y: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Histogram: x: float seq *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] unit: IUnit -> Figure

        static member
          HistogramWith: bins: int * x: float seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] unit: IUnit -> Figure

        static member
          Image: img: Image * x0: float * y0: float * x1: float * y1: float *
                 smooth: bool *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Line: x: float seq * y: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          LineThrough: x: float * y: float * slope: float *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] xUnit: IUnit *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Loess: x: float seq * y: float seq *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          LoessWith: span: float * x: float seq * y: float seq *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] xUnit: IUnit *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Mesh: xEdges: float seq * yEdges: float seq * values: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] valueUnit: IUnit -> Figure

        static member
          NumberLine: x0: float * y0: float * x1: float * y1: float * lo: float *
                      hi: float *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        (("" :> obj))>] label: string *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] unit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Path: segments: PathSeg seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Plane: x0: float * x1: float * y0: float * y1: float * dx: float *
                 dy: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Polygon: x: float seq * y: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Rect: x0: float * y0: float * x1: float * y1: float *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Ribbon: x: float seq * low: float seq * high: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Scatter: x: float seq * y: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Segment: x0: float seq * y0: float seq * x1: float seq * y1: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Series: name: string * x: float seq * y: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Series<1,1>

        static member
          SizeBy: values: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          SizeByWith: smallest: float<px> * largest: float<px> *
                      values: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          Spring: x0: float * y0: float * x1: float * y1: float * coils: int *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          StackArea: x: float seq * series: (string * float seq) seq *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] xUnit: IUnit *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Stem: x: float seq * y: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Step: x: float seq * y: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          StepWith: align: StepAlign * x: float seq * y: float seq *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] xUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Text: x: float seq * y: float seq * labels: string seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Tile: width: float * height: float * x: float seq * y: float seq *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] xUnit: IUnit *
                [<System.Runtime.InteropServices.Optional;
                  System.Runtime.InteropServices.DefaultParameterValue
                  ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          VLine: x: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] unit: IUnit -> Figure

        static member
          VSpan: lo: float * hi: float *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] unit: IUnit -> Figure

        static member
          Vector: x: float * y: float * dx: float * dy: float *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: IUnit *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          WithColorBins: edges: float seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          WithColorBins: edges: float seq * colors: Color seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          WithColorCentre: value: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          WithColorDomain: lo: float * hi: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: IUnit -> (Figure -> Figure)

        static member
          WithColorTicksAt: values: float seq *
                            [<System.Runtime.InteropServices.Optional;
                              System.Runtime.InteropServices.DefaultParameterValue
                              ((null :> obj))>] unit: IUnit ->
                              (Figure -> Figure)

        static member
          WithColorTicksEvery: step: float *
                               [<System.Runtime.InteropServices.Optional;
                                 System.Runtime.InteropServices.DefaultParameterValue
                                 ((null :> obj))>] unit: IUnit ->
                                 (Figure -> Figure)

        static member
          WithColorTicksNamed: ticks: (float * string) seq *
                               [<System.Runtime.InteropServices.Optional;
                                 System.Runtime.InteropServices.DefaultParameterValue
                                 ((null :> obj))>] unit: IUnit ->
                                 (Figure -> Figure)

namespace Marey

    [<NoComparison; NoEquality>]
    type PlotSpec =
        internal

    type PlotBuilderBase<'r> =

        new: rows: 'r array -> PlotBuilderBase<'r>

        [<CustomOperation ("area")>]
        member Area: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("areaWith")>]
        member
          AreaWith: spec: PlotSpec * restyle: (GeomStyle -> GeomStyle) ->
                      PlotSpec

        [<CustomOperation ("bars")>]
        member Bars: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("barsWith")>]
        member
          BarsWith: spec: PlotSpec * restyle: (GeomStyle -> GeomStyle) ->
                      PlotSpec

        [<CustomOperation ("color")>]
        member
          Color: spec: PlotSpec * key: ('r -> 'k) -> PlotSpec when 'k: equality

        [<CustomOperation ("colorBy")>]
        member
          ColorBy<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> *
                                    f: ('r -> float<'u>) -> PlotSpec

        [<CustomOperation ("colorByWith")>]
        member
          ColorByWith<[<Measure>] 'u> : spec: PlotSpec * ramp: Ramp * u: U<'u> *
                                        f: ('r -> float<'u>) -> PlotSpec

        [<CustomOperation ("colorLabel")>]
        member ColorLabel: spec: PlotSpec * label: string -> PlotSpec

        [<CustomOperation ("coord")>]
        member Coord: spec: PlotSpec * c: Coord -> PlotSpec

        member Delay: f: (unit -> PlotSpec) -> PlotSpec

        [<CustomOperation ("density")>]
        member Density: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("densityWith")>]
        member DensityWith: spec: PlotSpec * points: int -> PlotSpec

        [<CustomOperation ("ecdf")>]
        member Ecdf: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("errorLabel")>]
        member ErrorLabel: spec: PlotSpec * label: string -> PlotSpec

        [<CustomOperation ("facetScales")>]
        member FacetScales: spec: PlotSpec * mode: FacetScales -> PlotSpec

        [<CustomOperation ("facetWrap")>]
        member
          FacetWrap: spec: PlotSpec * key: ('r -> 'k) -> PlotSpec
                       when 'k: equality

        [<CustomOperation ("facetWrapIn")>]
        member
          FacetWrapIn: spec: PlotSpec * cols: int * key: ('r -> 'k) -> PlotSpec
                         when 'k: equality

        [<CustomOperation ("fit")>]
        member Fit: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("fitWith")>]
        member
          FitWith: spec: PlotSpec * restyle: (GeomStyle -> GeomStyle) ->
                     PlotSpec

        [<CustomOperation ("histogram")>]
        member Histogram: spec: PlotSpec -> PlotSpec

        [<CustomOperation ("histogramWith")>]
        member HistogramWith: spec: PlotSpec * bins: int -> PlotSpec

        [<CustomOperation ("key")>]
        member Key: spec: PlotSpec * f: ('r -> 'k) -> PlotSpec

        [<CustomOperation ("layer")>]
        member Layer: spec: PlotSpec * g: Geom -> PlotSpec

        [<CustomOperation ("layerWith")>]
        member
          LayerWith: spec: PlotSpec * g: Geom *
                     restyle: (GeomStyle -> GeomStyle) -> PlotSpec

        [<CustomOperation ("name")>]
        member Name: spec: PlotSpec * n: string -> PlotSpec

        member Run: spec: PlotSpec -> Figure

        [<CustomOperation ("shape")>]
        member
          Shape: spec: PlotSpec * key: ('r -> 'k) -> PlotSpec when 'k: equality

        [<CustomOperation ("size")>]
        member
          Size<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> *
                                 f: ('r -> float<'u>) -> PlotSpec

        [<CustomOperation ("sizeWith")>]
        member
          SizeWith<[<Measure>] 'u> : spec: PlotSpec * smallest: float<px> *
                                     largest: float<px> * u: U<'u> *
                                     f: ('r -> float<'u>) -> PlotSpec

        [<CustomOperation ("theme")>]
        member Theme: spec: PlotSpec * t: Theme -> PlotSpec

        [<CustomOperation ("x")>]
        member
          X<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> * f: ('r -> float<'u>) ->
                                PlotSpec

        [<CustomOperation ("xError")>]
        member
          XError<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> *
                                   f: ('r -> float<'u>) -> PlotSpec

        [<CustomOperation ("y")>]
        member
          Y<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> * f: ('r -> float<'u>) ->
                                PlotSpec

        [<CustomOperation ("yError")>]
        member
          YError<[<Measure>] 'u> : spec: PlotSpec * u: U<'u> *
                                   f: ('r -> float<'u>) -> PlotSpec

        member Yield: unit -> PlotSpec

        member Zero: unit -> PlotSpec

        member Rows: 'r array

    type PlotBuilder<'r> =
        inherit PlotBuilderBase<'r>

        new: rows: 'r array -> PlotBuilder<'r>

        [<CustomOperation ("colorBy")>]
        member ColorBy: spec: PlotSpec * f: ('r -> float) -> PlotSpec

        [<CustomOperation ("colorByWith")>]
        member
          ColorByWith: spec: PlotSpec * ramp: Ramp * f: ('r -> float) ->
                         PlotSpec

        [<CustomOperation ("size")>]
        member Size: spec: PlotSpec * f: ('r -> float) -> PlotSpec

        [<CustomOperation ("sizeWith")>]
        member
          SizeWith: spec: PlotSpec * smallest: float<px> * largest: float<px> *
                    f: ('r -> float) -> PlotSpec

        [<CustomOperation ("x")>]
        member X: spec: PlotSpec * f: ('r -> float) -> PlotSpec

        [<CustomOperation ("xError")>]
        member XError: spec: PlotSpec * f: ('r -> float) -> PlotSpec

        [<CustomOperation ("y")>]
        member Y: spec: PlotSpec * f: ('r -> float) -> PlotSpec

        [<CustomOperation ("yError")>]
        member YError: spec: PlotSpec * f: ('r -> float) -> PlotSpec

    [<AutoOpen>]
    module Grammar =

        val plot: data: 'r seq -> PlotBuilder<'r>

namespace Marey

    [<NoComparison; NoEquality>]
    type Stage =
        {
          Figure: Figure option
          Edits: (Key * (Node -> Node)) array

          Camera: Camera
        }

    and [<NoComparison; NoEquality>] Camera =
        internal
        | CameraFrame
        | CameraOnData of scope: Key * x: float * float * y: float * float
        | CameraOnKey of key: Key * margin: float
        | CameraBetween of from: Camera * until: Camera * u: float

    [<RequireQualifiedAccess>]
    module Camera =

        val frame: Camera

    [<RequireQualifiedAccess>]
    module Stage =

        val empty: Stage

    [<NoComparison>]
    type Handle =
        internal

        member Layer: name: string -> Handle

        member Part: name: string -> Handle

        member Part: row: int * name: string -> Handle

        member Item: row: int -> Handle with get

        member Item: key: string -> Handle with get

    [<NoComparison; NoEquality>]
    type Story<'a> =
        internal
        | Story of (Stage -> 'a * Anim<(Stage -> Stage)> * OutlineStep list)

    and [<NoComparison>] OutlineStep =
        {
          Verb: string
          Keys: Key array
          Start: float<Data.UnitSystems.SI.UnitSymbols.s>
          Duration: float<Data.UnitSystems.SI.UnitSymbols.s>
        }

    [<NoComparison; NoEquality>]
    type Step<'a> =
        internal

    module Storyboard =

        [<Sealed>]
        type Builder =

            new: unit -> Builder

            member Bind: s: Step<'a> * f: ('a -> Story<'b>) -> Story<'b>

            member Bind: m: Story<'a> * f: ('a -> Story<'b>) -> Story<'b>

            member Combine: a: Story<unit> * b: Story<'a> -> Story<'a>

            member Delay: f: (unit -> Story<'a>) -> Story<'a>

            member Return: v: 'a -> Story<'a>

            member ReturnFrom: s: Step<'a> -> Story<'a>

            member ReturnFrom: m: Story<'a> -> Story<'a>

            member Zero: unit -> Story<unit>

        val scene: Builder

        val over:
          d: float<Data.UnitSystems.SI.UnitSymbols.s> ->
            step: Step<'a> -> Story<'a>

        val wait: d: float<Data.UnitSystems.SI.UnitSymbols.s> -> Story<unit>

        val ease: f: (float -> float) -> story: Story<'a> -> Story<'a>

        val parallel': branches: Story<unit> list -> Story<unit>

        val draw: fig: Figure -> Step<Handle>

        val fadeIn: h: Handle -> Step<unit>

        val fadeOut: h: Handle -> Step<unit>

        val drawOnWith: lag: float -> h: Handle -> Step<unit>

        val drawOn: h: Handle -> Step<unit>

        val stage: fig: Figure -> Step<Handle>

        val reveal: h: Handle -> Step<unit>

        val writeWith: lag: float -> h: Handle -> Step<unit>

        val write: h: Handle -> Step<unit>

        val hide: h: Handle -> Step<unit>

        val growFrom: h: Handle -> Step<unit>

        val indicate: h: Handle -> Step<unit>

        val moveBy: dx: float * dy: float -> h: Handle -> Step<unit>

        val morphTo: target: Figure -> h: Handle -> Step<unit>

        val zoomToX: float * float -> h: Handle -> Step<unit>

        val zoomToY: float * float -> h: Handle -> Step<unit>

        val cameraTo:
          x0: float * x1: float ->
            y0: float * y1: float -> h: Handle -> Step<unit>

        val focus: h: Handle -> Step<unit>

        val cameraReset: h: Handle -> Step<unit>

        val highlight: h: Handle -> Step<unit>

        val stages: story: Story<unit> -> Anim<Stage>

        val outline: story: Story<unit> -> OutlineStep array

        val duration:
          story: Story<unit> -> float<Data.UnitSystems.SI.UnitSymbols.s>

        val shoot:
          samples: int ->
            m: ITextMeasurer ->
            extent: Extent<px> -> story: Story<unit> -> Shot * Anim<Node>

        val animateWith:
          samples: int ->
            m: ITextMeasurer ->
            extent: Extent<px> -> story: Story<unit> -> Anim<Node>

        val animate:
          samples: int -> extent: Extent<px> -> story: Story<unit> -> Anim<Node>

namespace Marey

    [<Sealed>]
    type MemoTextMeasurer =
        interface ILicConvolver
        interface ITypesetter
        interface ITextMeasurer

        new: inner: ITextMeasurer -> MemoTextMeasurer

        member Entries: int

        member Inner: ITextMeasurer

        member Measurements: int

    [<RequireQualifiedAccess>]
    type FramePass =

        | Serial

        | Concurrent

    [<NoComparison; NoEquality>]
    type Film =
        {

          Frames: Anim<Node>

          Shot: Shot
        }

        member Duration: float<Data.UnitSystems.SI.UnitSymbols.s>

        member Extent: Extent<px>

    [<RequireQualifiedAccess>]
    module Film =

        val ofFiguresWith:
          samples: int ->
            m: ITextMeasurer -> extent: Extent<px> -> anim: Anim<Figure> -> Film

        val ofFigures:
          samples: int -> extent: Extent<px> -> anim: Anim<Figure> -> Film

        val ofScene: extent: Extent<px> -> frames: Anim<Node> -> Film

        val ofStoryWith:
          samples: int ->
            m: ITextMeasurer -> extent: Extent<px> -> story: Story<unit> -> Film

        val ofStory:
          samples: int -> extent: Extent<px> -> story: Story<unit> -> Film

    [<NoComparison>]
    type FrameTarget =
        {

          Directory: string

          Stem: string

          Extension: string

          Digits: int
        }

    [<RequireQualifiedAccess>]
    module FrameTarget =

        val into: directory: string -> extension: string -> FrameTarget

        val pattern: t: FrameTarget -> string

        val fileFor: t: FrameTarget -> index: int -> string

    [<NoComparison>]
    type FrameSequence =
        {
          Directory: string

          Pattern: string

          Files: string array
          Fps: float
          Extent: Extent<px>

          Duration: float<Data.UnitSystems.SI.UnitSymbols.s>
          Pass: FramePass

          Stale: string array
        }

    [<RequireQualifiedAccess>]
    module Frames =

        val count:
          fps: float ->
            duration: float<Data.UnitSystems.SI.UnitSymbols.s> -> int

        val times:
          fps: float ->
            duration: float<Data.UnitSystems.SI.UnitSymbols.s> ->
            float<Data.UnitSystems.SI.UnitSymbols.s> array

        val render:
          pass: FramePass ->
            renderer: (Extent<px> -> Node -> 'a) ->
            fps: float -> film: Film -> 'a array

        val write:
          pass: FramePass ->
            renderer: (Extent<px> -> Node -> byte array) ->
            target: FrameTarget -> fps: float -> film: Film -> FrameSequence

        val writeText:
          pass: FramePass ->
            renderer: (Extent<px> -> Node -> string) ->
            target: FrameTarget -> fps: float -> film: Film -> FrameSequence

namespace Marey.UnitsOfMeasure

    [<RequireQualifiedAccess>]
    module Chart =

        val seriesIn:
          name: string ->
            ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Series<'ux,'uy>

        val series:
          name: string ->
            x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Series<'ux,'uy>

        val lineIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val line: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val scatterIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val scatter: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val areaIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val area: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val stackAreaIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            series: (string * float<'uy> seq) seq -> Marey.Figure

        val stackArea:
          x: Marey.Q<'ux> -> series: (string * Marey.Q<'uy>) seq -> Marey.Figure

        val barIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val bar: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val stemIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val stem: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val errorbarIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> err: float<'uy> seq -> Marey.Figure

        val errorbar:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> err: Marey.Q<'uy> -> Marey.Figure

        val stepIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val step: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val stepWithIn:
          align: Marey.StepAlign ->
            ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val stepWith:
          align: Marey.StepAlign ->
            x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val ribbonIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            low: float<'uy> seq -> high: float<'uy> seq -> Marey.Figure

        val ribbon:
          x: Marey.Q<'ux> ->
            low: Marey.Q<'uy> -> high: Marey.Q<'uy> -> Marey.Figure

        val tileIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            w: float<'ux> ->
            h: float<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val tile:
          w: float<'ux> ->
            h: float<'uy> -> x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val image:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            img: Marey.Image ->
            x0: float<'ux> ->
            y0: float<'uy> ->
            x1: float<'ux> -> y1: float<'uy> -> smooth: bool -> Marey.Figure

        val segmentIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x0: float<'ux> seq ->
            y0: float<'uy> seq ->
            x1: float<'ux> seq -> y1: float<'uy> seq -> Marey.Figure

        val segment:
          x0: Marey.Q<'ux> ->
            y0: Marey.Q<'uy> ->
            x1: Marey.Q<'ux> -> y1: Marey.Q<'uy> -> Marey.Figure

        val textIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> labels: string seq -> Marey.Figure

        val text:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> labels: string seq -> Marey.Figure

        val addTextIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq ->
            labels: string seq -> fig: Marey.Figure -> Marey.Figure

        val addText:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> ->
            labels: string seq -> fig: Marey.Figure -> Marey.Figure

        val formulaIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> sources: string seq -> Marey.Figure

        val formula:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> sources: string seq -> Marey.Figure

        val addFormulaIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq ->
            sources: string seq -> fig: Marey.Figure -> Marey.Figure

        val addFormula:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> ->
            sources: string seq -> fig: Marey.Figure -> Marey.Figure

        val addLineIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addLine:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addScatterIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addScatter:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addStemIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addStem:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addAreaIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addArea:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addErrorbarIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq ->
            err: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addErrorbar:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> ->
            err: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addStepIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addStep:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addRibbonIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            low: float<'uy> seq ->
            high: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addRibbon:
          x: Marey.Q<'ux> ->
            low: Marey.Q<'uy> ->
            high: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addSegmentIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x0: float<'ux> seq ->
            y0: float<'uy> seq ->
            x1: float<'ux> seq ->
            y1: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addSegment:
          x0: Marey.Q<'ux> ->
            y0: Marey.Q<'uy> ->
            x1: Marey.Q<'ux> ->
            y1: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val canvas:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'ux> -> float<'uy> * float<'uy> -> Marey.Figure

        val plane:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'ux> ->
              float<'uy> * float<'uy> ->
                dx: float<'ux> -> dy: float<'uy> -> Marey.Figure

        val circle:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> r: float<'ux> -> Marey.Figure

        val addCircle:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              r: float<'ux> -> fig: Marey.Figure -> Marey.Figure

        val ellipse:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              rx: float<'ux> -> ry: float<'uy> -> Marey.Figure

        val addEllipse:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              rx: float<'ux> ->
              ry: float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val arc:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              r: float<'ux> ->
              start: float<Marey.rad> -> sweep: float<Marey.rad> -> Marey.Figure

        val addArc:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              r: float<'ux> ->
              start: float<Marey.rad> ->
              sweep: float<Marey.rad> -> fig: Marey.Figure -> Marey.Figure

        val polygon:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val addPolygon:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val rect:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> float<'ux> * float<'uy> -> Marey.Figure

        val addRect:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val path:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> -> segments: Marey.PathSeg seq -> Marey.Figure

        val addPath:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            segments: Marey.PathSeg seq -> fig: Marey.Figure -> Marey.Figure

        val dot:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> radius: float<Marey.px> -> Marey.Figure

        val addDot:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              radius: float<Marey.px> -> fig: Marey.Figure -> Marey.Figure

        val arrow:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> float<'ux> * float<'uy> -> Marey.Figure

        val addArrow:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val vector:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> float<'ux> * float<'uy> -> Marey.Figure

        val addVector:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val brace:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> label: string -> Marey.Figure

        val addBrace:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                label: string -> fig: Marey.Figure -> Marey.Figure

        val addBraceUnder:
          key: string -> label: string -> fig: Marey.Figure -> Marey.Figure

        val angle:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                float<'ux> * float<'uy> -> label: string -> Marey.Figure

        val addAngle:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                float<'ux> * float<'uy> ->
                  label: string -> fig: Marey.Figure -> Marey.Figure

        val dimension:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> float<'ux> * float<'uy> -> Marey.Figure

        val addDimension:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val numberLine:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                v: Marey.U<'v> ->
                float<'v> * float<'v> -> label: string -> Marey.Figure

        val addNumberLine:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                v: Marey.U<'v> ->
                float<'v> * float<'v> ->
                  label: string -> fig: Marey.Figure -> Marey.Figure

        val spring:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> coils: int -> Marey.Figure

        val addSpring:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> ->
                coils: int -> fig: Marey.Figure -> Marey.Figure

        val ground:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> -> float<'ux> * float<'uy> -> Marey.Figure

        val addGround:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            float<'ux> * float<'uy> ->
              float<'ux> * float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val histogramIn: u: Marey.U<'u> -> xs: float<'u> seq -> Marey.Figure

        val histogram: xs: Marey.Q<'u> -> Marey.Figure

        val histogramWithIn:
          u: Marey.U<'u> -> bins: int -> xs: float<'u> seq -> Marey.Figure

        val histogramWith: bins: int -> xs: Marey.Q<'u> -> Marey.Figure

        val densityIn: u: Marey.U<'u> -> xs: float<'u> seq -> Marey.Figure

        val density: xs: Marey.Q<'u> -> Marey.Figure

        val ecdfIn: u: Marey.U<'u> -> xs: float<'u> seq -> Marey.Figure

        val ecdf: xs: Marey.Q<'u> -> Marey.Figure

        val addFitIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addFit:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addLoessIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addLoess:
          x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addLoessWithIn:
          span: float ->
            ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure

        val addLoessWith:
          span: float ->
            x: Marey.Q<'ux> ->
            y: Marey.Q<'uy> -> fig: Marey.Figure -> Marey.Figure

        val fitIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val fit: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val loessIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val loess: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val loessWithIn:
          span: float ->
            ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val loessWith:
          span: float -> x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val colorByWithIn:
          ramp: Marey.Ramp ->
            u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val colorByWith:
          ramp: Marey.Ramp ->
            values: Marey.Q<'u> -> fig: Marey.Figure -> Marey.Figure

        val colorByIn:
          u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val colorBy: values: Marey.Q<'u> -> fig: Marey.Figure -> Marey.Figure

        val withColorDomain:
          u: Marey.U<'u> ->
            lo: float<'u> -> hi: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val heatmapIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            uz: Marey.U<'uz> ->
            x: float<'ux> seq ->
            y: float<'uy> seq -> z: float<'uz> seq -> Marey.Figure

        val heatmap:
          x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> z: Marey.Q<'uz> -> Marey.Figure

        val hexbinWithIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            across: int ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val hexbinWith:
          across: int -> x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val hexbinIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val hexbin: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val meshIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            uv: Marey.U<'uv> ->
            xEdges: float<'ux> seq ->
            yEdges: float<'uy> seq -> values: float<'uv> seq -> Marey.Figure

        val mesh:
          xEdges: Marey.Q<'ux> ->
            yEdges: Marey.Q<'uy> -> values: Marey.Q<'uv> -> Marey.Figure

        val hist2dIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val hist2d: x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val hist2dWithIn:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            int * int -> x: float<'ux> seq -> y: float<'uy> seq -> Marey.Figure

        val hist2dWith:
          int * int -> x: Marey.Q<'ux> -> y: Marey.Q<'uy> -> Marey.Figure

        val sizeByWithIn:
          smallest: float<Marey.px> ->
            largest: float<Marey.px> ->
            u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val sizeByWith:
          smallest: float<Marey.px> ->
            largest: float<Marey.px> ->
            values: Marey.Q<'u> -> fig: Marey.Figure -> Marey.Figure

        val sizeByIn:
          u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val sizeBy: values: Marey.Q<'u> -> fig: Marey.Figure -> Marey.Figure

        val withTopAxisMapped:
          u: Marey.U<'v> ->
            forward: (float<'ux> -> float<'v>) ->
            inverse: (float<'v> -> float<'ux>) ->
            fig: Marey.Figure -> Marey.Figure

        val withRightAxisMapped:
          u: Marey.U<'v> ->
            forward: (float<'uy> -> float<'v>) ->
            inverse: (float<'v> -> float<'uy>) ->
            fig: Marey.Figure -> Marey.Figure

        val addHLine:
          uy: Marey.U<'uy> -> y: float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addVLine:
          ux: Marey.U<'ux> -> x: float<'ux> -> fig: Marey.Figure -> Marey.Figure

        val addHSpan:
          uy: Marey.U<'uy> ->
            lo: float<'uy> ->
            hi: float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val addVSpan:
          ux: Marey.U<'ux> ->
            lo: float<'ux> ->
            hi: float<'ux> -> fig: Marey.Figure -> Marey.Figure

        val addLineThrough:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> ->
            y: float<'uy> ->
            slope: float<'uy/'ux> -> fig: Marey.Figure -> Marey.Figure

        val hLine: uy: Marey.U<'uy> -> y: float<'uy> -> Marey.Figure

        val vLine: ux: Marey.U<'ux> -> x: float<'ux> -> Marey.Figure

        val hSpan:
          uy: Marey.U<'uy> -> lo: float<'uy> -> hi: float<'uy> -> Marey.Figure

        val vSpan:
          ux: Marey.U<'ux> -> lo: float<'ux> -> hi: float<'ux> -> Marey.Figure

        val lineThrough:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> ->
            y: float<'uy> -> slope: float<'uy/'ux> -> Marey.Figure

        val annotate:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> ->
            y: float<'uy> -> text: string -> fig: Marey.Figure -> Marey.Figure

        val annotation:
          ux: Marey.U<'ux> ->
            uy: Marey.U<'uy> ->
            x: float<'ux> -> y: float<'uy> -> text: string -> Marey.Figure

        val withTextAt:
          _ux: Marey.U<'ux> ->
            _uy: Marey.U<'uy> ->
            x: float<'ux> -> y: float<'uy> -> fig: Marey.Figure -> Marey.Figure

        val withXTicksEvery:
          u: Marey.U<'u> -> step: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val withYTicksEvery:
          u: Marey.U<'u> -> step: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val withXTicksAt:
          u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val withYTicksAt:
          u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val withXTicksNamed:
          u: Marey.U<'u> ->
            ticks: (float<'u> * string) seq -> fig: Marey.Figure -> Marey.Figure

        val withYTicksNamed:
          u: Marey.U<'u> ->
            ticks: (float<'u> * string) seq -> fig: Marey.Figure -> Marey.Figure

        val withColorTicksEvery:
          u: Marey.U<'u> -> step: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val withColorTicksAt:
          u: Marey.U<'u> ->
            values: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val withColorTicksNamed:
          u: Marey.U<'u> ->
            ticks: (float<'u> * string) seq -> fig: Marey.Figure -> Marey.Figure

        val withColorCentre:
          u: Marey.U<'u> -> at: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val withColorBins:
          u: Marey.U<'u> ->
            edges: float<'u> seq -> fig: Marey.Figure -> Marey.Figure

        val withColorBinsColored:
          u: Marey.U<'u> ->
            edges: float<'u> seq ->
            colors: Marey.Color seq -> fig: Marey.Figure -> Marey.Figure

        val withXAsinh:
          u: Marey.U<'u> ->
            linearWidth: float<'u> -> fig: Marey.Figure -> Marey.Figure

        val withYAsinh:
          u: Marey.U<'u> ->
            linearWidth: float<'u> -> fig: Marey.Figure -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so an annotation takes a witness per axis: Chart.annotate or Chart.annotation. Chart.Annotation(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Annotation: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a rule takes a witness: Chart.addHLine or Chart.hLine. Chart.HLine(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val HLine: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a rule takes a witness: Chart.addVLine or Chart.vLine. Chart.VLine(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val VLine: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a span takes a witness: Chart.addHSpan or Chart.hSpan. Chart.HSpan(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val HSpan: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a span takes a witness: Chart.addVSpan or Chart.vSpan. Chart.VSpan(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val VSpan: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a rule takes a witness per axis: Chart.addLineThrough or Chart.lineThrough. Chart.LineThrough(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val LineThrough: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.line. Chart.Line(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Line: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.scatter. Chart.Scatter(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Scatter: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.area. Chart.Area(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Area: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stackArea. Chart.StackArea(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val StackArea: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.bar. Chart.Bar(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Bar: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.errorbar. Chart.Errorbar(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Errorbar: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.step. Chart.Step(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Step: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stepWith. Chart.StepWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val StepWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ribbon. Chart.Ribbon(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Ribbon: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.tile. Chart.Tile(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Tile: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.image. Chart.Image(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Image: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.segment. Chart.Segment(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Segment: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.canvas. Chart.Canvas(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Canvas: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.plane. Chart.Plane(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Plane: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.circle. Chart.Circle(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Circle: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ellipse. Chart.Ellipse(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Ellipse: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.arc. Chart.Arc(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Arc: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.polygon. Chart.Polygon(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Polygon: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.rect. Chart.Rect(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Rect: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.path. Chart.Path(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Path: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.dot. Chart.Dot(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Dot: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.arrow. Chart.Arrow(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Arrow: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.vector. Chart.Vector(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Vector: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.brace. Chart.Brace(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Brace: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.angle. Chart.Angle(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Angle: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.dimension. Chart.Dimension(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Dimension: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.numberLine. Chart.NumberLine(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val NumberLine: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.spring. Chart.Spring(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Spring: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ground. Chart.Ground(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Ground: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.text. Chart.Text(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Text: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.formulaIn. Chart.Formula(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Formula: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.fit. Chart.Fit(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Fit: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.loess. Chart.Loess(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Loess: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.loessWith. Chart.LoessWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val LoessWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.histogram. Chart.Histogram(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Histogram: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.histogramWith. Chart.HistogramWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val HistogramWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.density. Chart.Density(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Density: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.ecdf. Chart.Ecdf(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Ecdf: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.heatmap. Chart.Heatmap(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Heatmap: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hexbin. Chart.Hexbin(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Hexbin: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hexbinWith. Chart.HexbinWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val HexbinWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.stem. Chart.Stem(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Stem: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.mesh. Chart.Mesh(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Mesh: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hist2d. Chart.Hist2d(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Hist2d: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.hist2dWith. Chart.Hist2dWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Hist2dWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.series. Chart.Series(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Series: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.colorBy. Chart.ColorBy(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val ColorBy: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.colorByWith. Chart.ColorByWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val ColorByWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.withColorDomain. Chart.WithColorDomain(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorDomain: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so colour bins take a witness: Chart.withColorBins. Chart.WithColorBins(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorBins: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a colour centre takes a witness: Chart.withColorCentre. Chart.WithColorCentre(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorCentre: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksEvery. Chart.WithColorTicksEvery(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorTicksEvery: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksAt. Chart.WithColorTicksAt(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorTicksAt: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so the colour ticks take a witness: Chart.withColorTicksNamed. Chart.WithColorTicksNamed(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithColorTicksNamed: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.sizeBy. Chart.SizeBy(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val SizeBy: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so a chart takes a witness per axis: Chart.sizeByWith. Chart.SizeByWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val SizeByWith: obj -> Marey.Figure

        [<RequireQualifiedAccess>]
        module Category =

            val seriesIn:
              name: string ->
                uy: Marey.U<'uy> ->
                keys: 'k seq ->
                values: float<'uy> seq -> Marey.Levels<'k> * Marey.Series<1,'uy>
                when 'k: equality

            val series:
              name: string ->
                keys: 'k seq ->
                values: Marey.Q<'uy> -> Marey.Levels<'k> * Marey.Series<1,'uy>
                when 'k: equality

            val barIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality

            val bar:
              keys: 'k seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality

            val eventsIn:
              ux: Marey.U<'ux> ->
                rows: ('k * float<'ux> seq) seq -> Marey.Figure
                when 'k: equality

            val events:
              rows: ('k * Marey.Q<'ux>) seq -> Marey.Figure when 'k: equality

            val spansIn:
              ux: Marey.U<'ux> ->
                rows: ('k * (float<'ux> * float<'ux>) seq) seq -> Marey.Figure
                when 'k: equality

            val spans:
              rows: ('k * Marey.Q<'ux> * Marey.Q<'ux>) seq -> Marey.Figure
                when 'k: equality

            val barsByIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq ->
                groups: 'g seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality and 'g: equality

            val barsBy:
              keys: 'k seq ->
                groups: 'g seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality and 'g: equality

            val stackedByIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq ->
                groups: 'g seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality and 'g: equality

            val stackedBy:
              keys: 'k seq ->
                groups: 'g seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality and 'g: equality

            val addErrorbarsByIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq ->
                groups: 'g seq ->
                values: float<'uy> seq ->
                errors: float<'uy> seq -> fig: Marey.Figure -> Marey.Figure
                when 'k: equality and 'g: equality

            val scatterIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality

            val scatter:
              keys: 'k seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality

            val boxplotIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality

            val boxplot:
              keys: 'k seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality

            val violinIn:
              uy: Marey.U<'uy> ->
                keys: 'k seq -> values: float<'uy> seq -> Marey.Figure
                when 'k: equality

            val violin:
              keys: 'k seq -> values: Marey.Q<'uy> -> Marey.Figure
                when 'k: equality

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.series. Chart.Category.Series(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Series: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.bar. Chart.Category.Bar(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Bar: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so the instants take a witness: Chart.Category.events. Chart.Category.Events(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Events: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so the intervals take a witness: Chart.Category.spans. Chart.Category.Spans(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Spans: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.barsBy. Chart.Category.BarsBy(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val BarsBy: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.stackedBy. Chart.Category.StackedBy(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val StackedBy: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so the values take a witness: Chart.Category.addErrorbarsByIn. Chart.Category.AddErrorbarsBy(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val AddErrorbarsBy: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.scatter. Chart.Category.Scatter(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Scatter: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.boxplot. Chart.Category.Boxplot(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Boxplot: obj -> Marey.Figure

            [<System.Obsolete
              ("Marey.UnitsOfMeasure is open, so a categorical chart takes the values' witness: Chart.Category.violin. Chart.Category.Violin(…) is the unit-optional spelling, for code that does not open this namespace.",
               true)>]
            val Violin: obj -> Marey.Figure

    type PlotBuilder<'r> =
        inherit Marey.PlotBuilderBase<'r>

        new: rows: 'r array -> PlotBuilder<'r>

    [<AutoOpen>]
    module Grammar =

        val plot: data: 'r seq -> PlotBuilder<'r>

namespace Marey.CSharp

    [<System.Runtime.CompilerServices.Extension; AbstractClass; Sealed; Class>]
    type FigureExtensions =

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Above: fig: Marey.Figure * below: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member Add: fig: Marey.Figure * top: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member AddBarLabels: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AddBarLabels: fig: Marey.Figure * format: Marey.TickFormat ->
                          Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AddBraceUnder: fig: Marey.Figure * key: string * label: string ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AddErrorbarsBy: fig: Marey.Figure * keys: 'k seq * groups: 'g seq *
                          values: float seq * errors: float seq *
                          [<System.Runtime.InteropServices.Optional;
                            System.Runtime.InteropServices.DefaultParameterValue
                            ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                            when 'k: equality and 'g: equality

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AddLabels: fig: Marey.Figure * labels: string seq -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AddPanelText: fig: Marey.Figure * x: float * y: float * text: string ->
                          Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          AlignTo: fig: Marey.Figure * key: string * edge: Marey.Edge ->
                     Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Arrange: fig: Marey.Figure * keys: string seq * side: Marey.Side *
                   gap: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Beside: fig: Marey.Figure * right: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          ColorBy: fig: Marey.Figure * values: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          ColorByKey: fig: Marey.Figure * keys: 'k seq -> Marey.Figure
                        when 'k: equality

        [<System.Runtime.CompilerServices.Extension>]
        static member
          ColorByWith: fig: Marey.Figure * ramp: Marey.Ramp * values: float seq *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          HatchByKey: fig: Marey.Figure * keys: 'k seq -> Marey.Figure
                        when 'k: equality

        [<System.Runtime.CompilerServices.Extension>]
        static member
          HideLegendEntry: fig: Marey.Figure * name: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          HollowByKey: fig: Marey.Figure * keys: 'k seq -> Marey.Figure
                         when 'k: equality

        [<System.Runtime.CompilerServices.Extension>]
        static member Horizontal: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          NextTo: fig: Marey.Figure * key: string * side: Marey.Side *
                  gap: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          OnLayer: fig: Marey.Figure * name: string *
                   verb: System.Func<Marey.Figure,Marey.Figure> -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          OnLayers: fig: Marey.Figure *
                    verb: System.Func<Marey.Figure,Marey.Figure> -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Overlay: fig: Marey.Figure * top: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          RenameLegendEntry: fig: Marey.Figure * from: string * into: string ->
                               Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Render: fig: Marey.Figure *
                  renderer: System.Func<Marey.Extent<Marey.px>,Marey.Node,'a> *
                  width: float * height: float -> 'a

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Save: fig: Marey.Figure *
                renderer: System.Func<Marey.Extent<Marey.px>,Marey.Node,
                                      byte array> * path: string * width: float *
                height: float -> unit

        [<System.Runtime.CompilerServices.Extension>]
        static member
          Save: fig: Marey.Figure *
                renderer: System.Func<Marey.Extent<Marey.px>,Marey.Node,string> *
                path: string * width: float * height: float -> unit

        [<System.Runtime.CompilerServices.Extension>]
        static member
          ShapeByKey: fig: Marey.Figure * keys: 'k seq -> Marey.Figure
                        when 'k: equality

        [<System.Runtime.CompilerServices.Extension>]
        static member ShareAxes: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member ShareColor: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member ShareX: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member ShareY: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          SizeBy: fig: Marey.Figure * values: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          SizeByWith: fig: Marey.Figure * smallest: float<Marey.px> *
                      largest: float<Marey.px> * values: float seq *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member ToRightAxis: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          ToScene: fig: Marey.Figure * width: float * height: float ->
                     Marey.Node

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithArrow: fig: Marey.Figure * arrow: Marey.ArrowStyle -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithAxesLook: fig: Marey.Figure * look: Marey.AxisLook -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithBoxAspect: fig: Marey.Figure * heightOverWidth: float ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColWidths: fig: Marey.Figure *
                         [<System.ParamArray>] widths: float array ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColor: fig: Marey.Figure * color: Marey.Color -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorAxis: fig: Marey.Figure * axis: Marey.AxisConfig ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorBins: fig: Marey.Figure * edges: float seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorBins: fig: Marey.Figure * edges: float seq *
                         colors: Marey.Color seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorCentre: fig: Marey.Figure * value: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorDomain: fig: Marey.Figure * lo: float * hi: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorExtend: fig: Marey.Figure * extend: Marey.ColorExtend ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorLabel: fig: Marey.Figure * label: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithColorLog: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorLook: fig: Marey.Figure * look: Marey.AxisLook ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorMinorTicks: fig: Marey.Figure * minor: Marey.MinorSpec ->
                                 Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorOutside: fig: Marey.Figure * outside: Marey.Outside ->
                              Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorPower: fig: Marey.Figure * p: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorPrefix: fig: Marey.Figure * prefix: Marey.Prefix ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorScaleKind: fig: Marey.Figure * kind: Marey.ScaleKind ->
                                Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorSymlog: fig: Marey.Figure * logBase: float * linthresh: float ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithColorSymmetric: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorTickFormat: fig: Marey.Figure *
                               format: System.Func<float,string> -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorTickFormat: fig: Marey.Figure * format: Marey.TickFormat ->
                                 Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorTicksAt: fig: Marey.Figure * values: float seq *
                            [<System.Runtime.InteropServices.Optional;
                              System.Runtime.InteropServices.DefaultParameterValue
                              ((null :> obj))>] unit: Marey.IUnit ->
                              Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorTicksEvery: fig: Marey.Figure * step: float *
                               [<System.Runtime.InteropServices.Optional;
                                 System.Runtime.InteropServices.DefaultParameterValue
                                 ((null :> obj))>] unit: Marey.IUnit ->
                                 Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorTicksNamed: fig: Marey.Figure * values: float seq *
                               labels: string seq *
                               [<System.Runtime.InteropServices.Optional;
                                 System.Runtime.InteropServices.DefaultParameterValue
                                 ((null :> obj))>] unit: Marey.IUnit ->
                                 Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorbar: fig: Marey.Figure *
                        f: System.Func<Marey.ColorbarConfig,Marey.ColorbarConfig> ->
                          Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithColorbarBelow: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorbarLength: fig: Marey.Figure * fraction: float ->
                                Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithColorbarProportional: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithContourLabelFormat: fig: Marey.Figure * format: Marey.TickFormat ->
                                    Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithContourLabels: fig: Marey.Figure *
                             [<System.Runtime.InteropServices.Optional;
                               System.Runtime.InteropServices.DefaultParameterValue
                               ((null :> obj))>] unit: Marey.IUnit ->
                               Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithCoord: fig: Marey.Figure * coord: Marey.Coord -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithDash: fig: Marey.Figure * dash: float<Marey.px> seq ->
                      Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithDensity: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithDomainIncluded: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithEdge: fig: Marey.Figure * color: Marey.Color * width: float ->
                      Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithEqualAspect: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithFigureLegend: fig: Marey.Figure * placement: Marey.FigureLegend ->
                              Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithGrid: fig: Marey.Figure * x: bool * y: bool -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithHatch: fig: Marey.Figure * hatch: Marey.Hatch -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithHead: fig: Marey.Figure * head: Marey.ArrowHead -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithHollow: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithInset: fig: Marey.Figure * x0: float * y0: float * x1: float *
                     y1: float * inset: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithInsetZoom: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithKeys: fig: Marey.Figure * keys: string seq -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithLegend: fig: Marey.Figure * placement: Marey.LegendPlacement ->
                        Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithLegendColumns: fig: Marey.Figure * columns: int -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithLegendFrame: fig: Marey.Figure * framed: bool -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithMarkSize: fig: Marey.Figure * size: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithMarker: fig: Marey.Figure * shape: Marey.MarkerShape ->
                        Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithName: fig: Marey.Figure * name: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithOpacity: fig: Marey.Figure * opacity: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithPanelLetters: fig: Marey.Figure * letter: Marey.LetterStyle *
                            [<System.Runtime.InteropServices.Optional;
                              System.Runtime.InteropServices.DefaultParameterValue
                              ((true :> obj))>] bold: bool -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithPanelTitle: fig: Marey.Figure * title: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithPanelXDomain: fig: Marey.Figure * row: int * col: int * lo: float *
                            hi: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithPanelYDomain: fig: Marey.Figure * row: int * col: int * lo: float *
                            hi: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithPlace: fig: Marey.Figure * place: Marey.Place -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRasterized: fig: Marey.Figure * dpi: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightAxis: fig: Marey.Figure * right: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightAxisIn: fig: Marey.Figure * unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightAxisMapped: fig: Marey.Figure * unit: Marey.IUnit *
                               forward: System.Func<float,float> *
                               inverse: System.Func<float,float> -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightYDomain: fig: Marey.Figure * lo: float * hi: float ->
                              Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightYLabel: fig: Marey.Figure * label: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithRightYLog: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightYScaleKind: fig: Marey.Figure * kind: Marey.ScaleKind ->
                                 Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRightYTime: fig: Marey.Figure * zone: Marey.TimeZone ->
                            Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithRowHeights: fig: Marey.Figure *
                          [<System.ParamArray>] heights: float array ->
                            Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithStemBaseline: fig: Marey.Figure * baseline: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithStyle: fig: Marey.Figure *
                     restyle: System.Func<Marey.GeomStyle,Marey.GeomStyle> ->
                       Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithSubtitle: fig: Marey.Figure * subtitle: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTextAt: fig: Marey.Figure * x: float * y: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTextOffset: fig: Marey.Figure * dx: float * dy: float ->
                            Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTheme: fig: Marey.Figure * theme: Marey.Theme -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTitle: fig: Marey.Figure * title: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTopAxisElapsed: fig: Marey.Figure * unit: Marey.IUnit *
                              start: System.DateTime -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTopAxisIn: fig: Marey.Figure * unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTopAxisLabel: fig: Marey.Figure * label: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTopAxisMapped: fig: Marey.Figure * unit: Marey.IUnit *
                             forward: System.Func<float,float> *
                             inverse: System.Func<float,float> -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithTopAxisTime: fig: Marey.Figure * zone: Marey.TimeZone *
                           start: System.DateTime -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithUnitStyle: fig: Marey.Figure * style: Marey.UnitStyle ->
                           Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXAsinh: fig: Marey.Figure * linearWidth: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXAxis: fig: Marey.Figure * config: Marey.AxisConfig ->
                       Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXDateFormat: fig: Marey.Figure * pattern: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXDomain: fig: Marey.Figure * lo: float * hi: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXLabel: fig: Marey.Figure * label: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithXLog: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithXLogit: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXLook: fig: Marey.Figure * look: Marey.AxisLook -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXMinorTicks: fig: Marey.Figure * minor: Marey.MinorSpec ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXPrefix: fig: Marey.Figure * prefix: Marey.Prefix -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithXReversed: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXScaleKind: fig: Marey.Figure * kind: Marey.ScaleKind ->
                            Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTickFormat: fig: Marey.Figure * format: System.Func<float,string> ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTickFormat: fig: Marey.Figure * format: Marey.TickFormat ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTicksAt: fig: Marey.Figure * values: float seq *
                        [<System.Runtime.InteropServices.Optional;
                          System.Runtime.InteropServices.DefaultParameterValue
                          ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTicksCalendar: fig: Marey.Figure * count: int *
                              unit: Marey.CalendarUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTicksEvery: fig: Marey.Figure * step: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTicksNamed: fig: Marey.Figure * values: float seq *
                           labels: string seq *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTime: fig: Marey.Figure * zone: Marey.TimeZone -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTimeDomain: fig: Marey.Figure * from: System.DateTimeOffset *
                           until: System.DateTimeOffset -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithXTimeDomain: fig: Marey.Figure * from: System.DateTime *
                           until: System.DateTime -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYAsinh: fig: Marey.Figure * linearWidth: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYAxis: fig: Marey.Figure * config: Marey.AxisConfig ->
                       Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYDateFormat: fig: Marey.Figure * pattern: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYDomain: fig: Marey.Figure * lo: float * hi: float -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYLabel: fig: Marey.Figure * label: string -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithYLog: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithYLogit: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYLook: fig: Marey.Figure * look: Marey.AxisLook -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYMinorTicks: fig: Marey.Figure * minor: Marey.MinorSpec ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYPrefix: fig: Marey.Figure * prefix: Marey.Prefix -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithYReversed: fig: Marey.Figure -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYScaleKind: fig: Marey.Figure * kind: Marey.ScaleKind ->
                            Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTickFormat: fig: Marey.Figure * format: System.Func<float,string> ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTickFormat: fig: Marey.Figure * format: Marey.TickFormat ->
                             Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTicksAt: fig: Marey.Figure * values: float seq *
                        [<System.Runtime.InteropServices.Optional;
                          System.Runtime.InteropServices.DefaultParameterValue
                          ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTicksCalendar: fig: Marey.Figure * count: int *
                              unit: Marey.CalendarUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTicksEvery: fig: Marey.Figure * step: float *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTicksNamed: fig: Marey.Figure * values: float seq *
                           labels: string seq *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] unit: Marey.IUnit -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTime: fig: Marey.Figure * zone: Marey.TimeZone -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTimeDomain: fig: Marey.Figure * from: System.DateTimeOffset *
                           until: System.DateTimeOffset -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member
          WithYTimeDomain: fig: Marey.Figure * from: System.DateTime *
                           until: System.DateTime -> Marey.Figure

        [<System.Runtime.CompilerServices.Extension>]
        static member WithoutHead: fig: Marey.Figure -> Marey.Figure

    [<AbstractClass; Sealed; Class>]
    type Figures =

        static member Axis: label: string -> Marey.AxisConfig

        static member
          Facet: titles: string seq * parts: Marey.Figure seq -> Marey.Figure

        static member
          FacetIn: cols: int * titles: string seq * parts: Marey.Figure seq ->
                     Marey.Figure

        static member
          FacetWith: mode: Marey.FacetScales * cols: int * titles: string seq *
                     parts: Marey.Figure seq -> Marey.Figure

        static member
          Mosaic: layout: string * names: string *
                  [<System.ParamArray>] parts: Marey.Figure array ->
                    Marey.Figure

    [<AbstractClass; Sealed; Class>]
    type Themes =

        static member All: Marey.Theme array

        static member Dark: Marey.Theme

        static member Default: Marey.Theme

        static member Modern: Marey.Theme

        static member Notebook: Marey.Theme

        static member Presentation: Marey.Theme

        static member Publication: Marey.Theme

        static member Tikz: Marey.Theme

    [<AbstractClass; Sealed; Class>]
    type Coords =

        static member Flipped: inner: Marey.Coord -> Marey.Coord

        static member
          PolarBetween: startAngle: float * endAngle: float * innerRadius: float ->
                          Marey.Coord

        static member Cartesian: Marey.Coord

        static member Polar: Marey.Coord

    [<AbstractClass; Sealed; Class>]
    type Category =

        static member
          Bar: keys: 'k seq * values: float seq *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                 when 'k: equality

        static member
          BarsBy: keys: 'k seq * groups: 'g seq * values: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                    when 'k: equality and 'g: equality

        static member
          Boxplot: keys: 'k seq * values: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                     when 'k: equality

        static member Count: keys: 'k seq -> Marey.Figure when 'k: equality

        static member
          Events: rows: ('k * float seq) seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] xUnit: Marey.IUnit -> Marey.Figure
                    when 'k: equality

        static member
          Scatter: keys: 'k seq * values: float seq *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                     when 'k: equality

        static member
          Spans: rows: ('k * (float * float) seq) seq *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: Marey.IUnit -> Marey.Figure
                   when 'k: equality

        static member
          StackedBy: keys: 'k seq * groups: 'g seq * values: float seq *
                     [<System.Runtime.InteropServices.Optional;
                       System.Runtime.InteropServices.DefaultParameterValue
                       ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                       when 'k: equality and 'g: equality

        static member
          Violin: keys: 'k seq * values: float seq *
                  [<System.Runtime.InteropServices.Optional;
                    System.Runtime.InteropServices.DefaultParameterValue
                    ((null :> obj))>] yUnit: Marey.IUnit -> Marey.Figure
                    when 'k: equality
