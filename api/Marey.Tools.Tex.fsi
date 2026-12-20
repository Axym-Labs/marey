namespace Marey

    [<RequireQualifiedAccess>]
    type TexSeg =
        | MoveTo of Vec2<pt>
        | LineTo of Vec2<pt>
        | CubicTo of c1: Vec2<pt> * c2: Vec2<pt> * until: Vec2<pt>
        | ClosePath

    [<Struct>]
    type TexBox =
        {

          Width: float<pt>

          Height: float<pt>

          Depth: float<pt>
        }

    [<NoComparison>]
    type TexPiece =
        {

          Parts: string array

          Color: Color option

          Segments: TexSeg array
        }

    [<NoComparison>]
    type TexOutline =
        {
          Box: TexBox

          Segments: TexSeg array

          Recoloured: int

          Pieces: TexPiece array
        }

    [<RequireQualifiedAccess>]
    module TexOutline =

        val toFormula:
          dpi: float<px/mm> ->
            baseSize: float<pt> ->
            size: float<pt> -> outline: TexOutline -> Formula

namespace Marey

    [<NoComparison>]
    type TexReport =
        {

          Engine: ResolvedTool

          Dvisvgm: ResolvedTool

          DvisvgmVersion: string option
        }

        member IsAvailable: bool

    [<NoComparison>]
    type TexOptions =
        {

          Preamble: string

          ClassOptions: string

          BaseSize: float<pt>

          Dpi: float<px/mm>

          TimeoutMs: int
        }

    [<RequireQualifiedAccess>]
    module TexOptions =

        val Default: TexOptions

    [<NoComparison>]
    type TexFailure =
        {

          Source: string

          Reason: string
        }

    [<NoComparison>]
    type TypesetResult =
        {

          Scene: Node

          Typeset: int

          Plain: int

          Failed: TexFailure list

          EngineRuns: int

          Recoloured: int
        }

    [<Sealed>]
    type TexCache =

        new: unit -> TexCache

        member EngineRuns: int

        member Entries: int

    [<NoComparison>]
    type TypesetOutcome =

        | TypesetUnavailable of string

        | Typeset of TypesetResult

    [<RequireQualifiedAccess>]
    module Typeset =

        [<Literal>]
        val Engine: string = "latex"

        val toolchain: unit -> TexReport

        val report: unit -> string

        [<Literal>]
        val PartDefinition: string
          =
          "\providecommand\mpart[2]{\special{dvisvgm:raw <g class='marey-part' id='p-#1'>}#2\special{dvisvgm:raw </g>}}
"

        val sceneWithCache:
          engine: ResolvedTool ->
            dvisvgm: ResolvedTool ->
            cache: TexCache ->
            options: TexOptions ->
            extent: Extent<px> -> node: Node -> TypesetOutcome

        val sceneWith:
          engine: ResolvedTool ->
            dvisvgm: ResolvedTool ->
            options: TexOptions ->
            extent: Extent<px> -> node: Node -> TypesetOutcome

        val scene:
          options: TexOptions ->
            extent: Extent<px> -> node: Node -> TypesetOutcome

        val sceneCached:
          cache: TexCache ->
            options: TexOptions ->
            extent: Extent<px> -> node: Node -> TypesetOutcome

        val sceneOrPlain:
          options: TexOptions ->
            extent: Extent<px> -> node: Node -> Node * string

namespace Marey

    [<Sealed>]
    type TexTypesetter =
        interface ILicConvolver
        interface ITypesetter
        interface ITextMeasurer

        new: inner: ITextMeasurer -> TexTypesetter

        new: inner: ITextMeasurer * options: TexOptions * cache: TexCache ->
               TexTypesetter

        member Cache: TexCache

        member Inner: ITextMeasurer

        member IsAvailable: bool

        member Options: TexOptions
