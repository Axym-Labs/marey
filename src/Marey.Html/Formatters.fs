namespace Marey

open System
open System.Text
open RichDisplay

// ======================================================================================
// MAREY'S VALUES, IN ANY RICHDISPLAY HOST
//
// RichDisplay is a display protocol: a library says how its values show as MIME bundles, and a host
// (a notebook, a console, an application's pane) finds that out by name and needs no extension for
// the library. Marey declares its formatters with an assembly attribute rather than an interface on
// its types: `Marey.Plot` holds no renderer, it is compiled by Fable, and a palette is a `Color[]`,
// which can implement nothing.
//
// Every value has an SVG here, including those `Html` writes as an HTML fragment (a colour, a ramp,
// a dimension), because a host that draws its output itself shows SVG and no HTML. Those are cards:
// the same facts, set in lines, on a background of their own, since a picture cannot ask the page
// what colour its text should be.
//
// The resolver skips a formatter that throws and shows the value's `ToString()` instead, which
// would lose the one message worth reading. So no member here throws: what went wrong is the card.
// ======================================================================================

/// The cards: lines of text, and colours, as one SVG.
module internal Card =

    [<Literal>]
    let private FontSize = 12.0

    /// What one character takes. A monospaced face is 0.6 em in nearly every case; the rest is room
    /// for a substitute that is wider.
    [<Literal>]
    let private Advance = 7.6

    [<Literal>]
    let private LineHeight = 18.0

    [<Literal>]
    let private Pad = 10.0

    type Part =
        | Line of string
        /// Colours side by side, each with a text under it; with no texts, the colours alone.
        | Chips of (Color * string)[]
        /// Colours edge to edge over the card's width.
        | Bar of Color[]

    /// Break a line at spaces so that none is longer than `columns`, or anywhere if a word is.
    let wrap (columns: int) (line: string) : string list =
        let rec go (rest: string) acc =
            if rest.Length <= columns then
                List.rev (rest :: acc)
            else
                match rest.LastIndexOf(' ', columns) with
                | at when at > 0 -> go (rest.Substring(at + 1)) (rest.Substring(0, at) :: acc)
                | _ -> go (rest.Substring columns) (rest.Substring(0, columns) :: acc)

        go line []

    /// Terms and their values in two columns.
    let facts (pairs: (string * string) list) : string list =
        let width = pairs |> List.map (fun (k, _) -> k.Length) |> List.max
        pairs |> List.map (fun (k, v) -> k.PadRight width + "  " + v)

    /// The card, its width and its height. No wider than `maxWidth`, and as narrow as its content.
    let render (dark: bool) (maxWidth: float) (parts: Part list) : string * float * float =
        let theme = if dark then Theme.dark else Theme.modern
        let columns = max 20 (int ((maxWidth - 2.0 * Pad) / Advance))

        let parts =
            parts
            |> List.collect (function
                | Line s ->
                    s.Replace("\r\n", "\n").Split('\n')
                    |> List.ofArray
                    |> List.collect (wrap columns)
                    |> List.map Line
                | p -> [ p ])

        // A chip is as wide as the widest text under one.
        let chipWidth (chips: (Color * string)[]) =
            (chips |> Array.fold (fun w (_, s) -> max w (float s.Length * Advance)) 26.0) + 8.0

        let perRow chips = max 1 (int ((maxWidth - 2.0 * Pad) / chipWidth chips))

        let content =
            parts
            |> List.map (function
                | Line s -> float s.Length * Advance
                | Chips chips -> float (min chips.Length (perRow chips)) * chipWidth chips
                | Bar _ -> 320.0)
            |> List.fold max 0.0

        let inner = min content (maxWidth - 2.0 * Pad)
        let body = StringBuilder()
        let n (v: float) = Html.num v

        let rect x y w h (c: Color) =
            body.AppendFormat(
                Globalization.CultureInfo.InvariantCulture,
                "<rect x=\"{0}\" y=\"{1}\" width=\"{2}\" height=\"{3}\" fill=\"{4}\" fill-opacity=\"{5}\"/>",
                n x, n y, n w, n h, Color.toHex c, n c.A
            )
            |> ignore

        // White and grey behind a colour with alpha, as `Html`'s chip has, so that it is not read as
        // a lighter opaque one.
        let chip x y size (c: Color) =
            if c.A < 1.0 then
                rect x y size size Color.white

                body.AppendFormat(
                    "<path d=\"M{0} {1}V{2}H{3}Z\" fill=\"#b0b0b0\"/>",
                    n (x + size), n y, n (y + size), n x
                )
                |> ignore

            rect x y size size c

        let text x y (s: string) =
            body.AppendFormat("<text x=\"{0}\" y=\"{1}\" xml:space=\"preserve\">", n x, n y)
                .Append(Html.text s)
                .Append("</text>")
            |> ignore

        let draw y part =
            match part with
            | Line s ->
                text Pad (y + FontSize) s
                y + LineHeight
            | Bar colours ->
                let w = inner / float (max 1 colours.Length)

                // Crisp, so that no seam shows between two neighbours.
                body.Append "<g shape-rendering=\"crispEdges\">" |> ignore
                colours |> Array.iteri (fun i c -> rect (Pad + float i * w) y w 22.0 c)
                body.Append "</g>" |> ignore

                y + 22.0 + 6.0
            | Chips chips ->
                let w, per = chipWidth chips, perRow chips
                let labelled = chips |> Array.exists (fun (_, s) -> s <> "")
                let rowHeight = 26.0 + (if labelled then LineHeight + 4.0 else 4.0)

                chips
                |> Array.iteri (fun i (c, s) ->
                    let x = Pad + float (i % per) * w
                    let y = y + float (i / per) * rowHeight
                    chip x y 26.0 c
                    if labelled then text x (y + 26.0 + 2.0 + FontSize) s)

                y + float ((chips.Length + per - 1) / per) * rowHeight

        let bottom = parts |> List.fold draw Pad
        let width, height = ceil (inner + 2.0 * Pad), ceil (bottom + Pad)

        let head =
            String.Format(
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{0}\" height=\"{1}\" viewBox=\"0 0 {0} {1}\" font-family=\"{2}\" font-size=\"{3}\" fill=\"{4}\"><rect width=\"{0}\" height=\"{1}\" rx=\"4\" fill=\"{5}\"/>",
                n width,
                n height,
                Html.Mono,
                n FontSize,
                Color.toHex theme.Foreground,
                Color.toHex theme.Background
            )

        head + body.ToString() + "</svg>\n", width, height

/// **How Marey's values show in a RichDisplay host.** The host finds these members through the
/// assembly's `DisplayFormatters` attribute; nothing has to call them, and code that wants a value's
/// bundle itself can. Each returns `image/svg+xml`, with its width and height in px as metadata, and
/// `text/plain`; a figure that draws on a canvas (`Html.CanvasThreshold`) also returns that page as
/// `text/html`. A type the context does not accept is left out. None of them throws: a value that
/// cannot be drawn shows why.
[<AbstractClass; Sealed>]
type Formatters private () =

    static let metadata (w: float) (h: float) =
        sprintf "{\"width\": %s, \"height\": %s}" (Html.exact w) (Html.exact h)

    static let extentOf (ctx: DisplayContext) =
        let side (n: Nullable<int>) = if n.HasValue then float n.Value else 0.0
        Html.extentForHost (side ctx.MaxWidth, side ctx.MaxHeight)

    /// A bundle of `svg ctx` and the plain text, or of what went wrong.
    static let bundle (what: string) (ctx: DisplayContext) (plain: unit -> string) (html: DisplayContext -> string) svg =
        let ctx = if isNull (box ctx) then DisplayContext.Default else ctx

        let build (plain: string) (html: string) svg =
            let b = MimeBundle.Builder().Text(MimeTypes.Plain, plain)

            if ctx.Accept MimeTypes.Svg then
                let (markup: string), (w: float), (h: float) = svg ()
                b.Text(MimeTypes.Svg, markup).Metadata(MimeTypes.Svg, metadata w h) |> ignore

            if html <> "" then
                b.Text(MimeTypes.Html, html) |> ignore

            b.Build()

        let card parts () =
            let dark = String.Equals(ctx.Theme, "dark", StringComparison.OrdinalIgnoreCase)
            Card.render dark (float (extentOf ctx).Width) parts

        try
            let html = if ctx.Accept MimeTypes.Html then html ctx else ""
            build (plain ()) html (fun () -> svg ctx card)
        with e ->
            let why = sprintf "Marey could not render this %s: %s\n%s" what (e.GetType().Name) e.Message
            build why "" (card [ Card.Line why ])

    static let noHtml (_: DisplayContext) = ""

    /// A value whose card and plain text are the same lines.
    static let lines what ctx (text: unit -> string list) (drawn: unit -> Card.Part list) =
        bundle what ctx (fun () -> String.Join("\n", text ())) noHtml (fun _ card ->
            card (drawn () @ List.map Card.Line (text ())) ())

    static let sized (extent: Extent<px>) (svg: string) =
        svg, float extent.Width, float extent.Height

    static let titled (kind: string) (f: Figure) =
        if String.IsNullOrWhiteSpace f.Title then kind else kind + ": " + f.Title

    static let live ctx (value: unit -> Live) =
        // The figure at the size there is, once: the text reads the controls off the same state.
        let state = lazy (Live.initAt (extentOf (if isNull (box ctx) then DisplayContext.Default else ctx)) (value ()))

        let plain () =
            let l = value ()
            let shown = Live.shown l (state.Force())

            titled "Live figure" (Live.view l (state.Force()))
            :: [ for i in 0 .. shown.Length - 1 -> sprintf "%s = %s" l.Controls.[i].Label shown.[i] ]
            |> String.concat "\n"

        bundle "live figure" ctx plain noHtml (fun _ _ ->
            let s = state.Force()
            let extent = s.Shot.Outer.Extent
            sized extent (SvgBackend.render extent (Live.scene (value ()) s)))

    /// A figure, laid out for the width and height there are.
    static member Figure(value: Figure, context: DisplayContext) : MimeBundle =
        let page (ctx: DisplayContext) =
            let e = extentOf ctx
            Html.documentForHost (float e.Width, float e.Height, box value)

        bundle "figure" context (fun () -> titled "Figure" value) page (fun ctx _ ->
            let extent = extentOf ctx
            sized extent (Chart.render SvgBackend.render extent value))

    /// A film, as the flipbook `Html.film` plays, at the film's own size.
    static member Film(value: Film, context: DisplayContext) : MimeBundle =
        let plain () =
            sprintf "Film: %s s, %s × %s px" (Html.num (float value.Duration)) (Html.num (float value.Extent.Width)) (Html.num (float value.Extent.Height))

        bundle "film" context plain noHtml (fun _ _ ->
            sized value.Extent (fst (Html.filmSvg Html.FlipbookFrames value)))

    /// A scene.
    static member Scene(value: Node, context: DisplayContext) : MimeBundle =
        let plain () =
            sprintf "Scene: %d nodes, %d primitives" (Scene.count value) (Scene.primitiveCount value)

        bundle "scene" context plain noHtml (fun ctx _ ->
            let extent = extentOf ctx
            sized extent (SvgBackend.render extent value))

    /// A live figure at its controls' initial values.
    static member Live(value: Live, context: DisplayContext) : MimeBundle = live context (fun () -> value)

    /// The live figure of a recorder, as `Live`.
    static member Recorder(value: Recorder, context: DisplayContext) : MimeBundle =
        live context (fun () -> value.Live)

    /// A colour: the colour, its hex and its Oklch coordinates.
    static member Color(value: Color, context: DisplayContext) : MimeBundle =
        lines
            "colour"
            context
            (fun () -> [ Color.toHex value + "  " + Html.oklch value ])
            (fun () -> [ Card.Chips [| value, "" |] ])

    /// A ramp: its name, how many stops it has, and the ramp.
    static member Ramp(value: Ramp, context: DisplayContext) : MimeBundle =
        lines
            "ramp"
            context
            (fun () -> [ sprintf "%s, %d stops" value.Name value.Stops.Length ])
            (fun () -> [ Card.Bar(Ramp.sample Html.RampSamples value) ])

    /// A palette: each colour with its index and its hex.
    static member Palette(value: Color[], context: DisplayContext) : MimeBundle =
        let entry i c = sprintf "%d %s" i (Color.toHex c)

        bundle
            "palette"
            context
            (fun () -> String.Join("\n", Array.mapi entry value))
            noHtml
            (fun _ card -> card [ Card.Chips(value |> Array.mapi (fun i c -> c, entry i c)) ] ())

    /// What `Palette.validate` found: the verdict, and the closest pair under each vision.
    static member PaletteReport(value: PaletteReport, context: DisplayContext) : MimeBundle =
        let text () =
            [ sprintf "%d colours, %s" value.Size (if value.Ok then "passes" else "FAILS")
              yield!
                  Card.facts
                      [ for s in value.Separations ->
                            s.Vision, sprintf "min Δ %s between %d and %d" (Html.num s.Minimum) s.IndexA s.IndexB ]
              sprintf "weakest contrast %s:1 at entry %d" (Html.num value.MinContrast) value.MinContrastIndex ]

        lines "palette report" context text (fun () -> [])

    /// A dimension: its name, its SI unit and its exponents.
    static member Dimension(value: Dim, context: DisplayContext) : MimeBundle =
        lines "dimension" context (fun () -> Card.facts (Html.dimFacts value)) (fun () -> [])

    /// A unit witness, of any unit: measures are erased, so `U<1>` is every `U<'u>` at run time.
    static member Unit(value: U<1>, context: DisplayContext) : MimeBundle =
        lines "unit" context (fun () -> Card.facts (Html.witnessFacts value)) (fun () -> [])

    /// An erased scale: its unit, kind, domain and ticks.
    static member Scale(value: IScaleErased, context: DisplayContext) : MimeBundle =
        lines "scale" context (fun () -> Card.facts (Html.scaleFacts value)) (fun () -> [])

module internal FormattersDeclaration =

    [<assembly: DisplayFormatters(typeof<Formatters>)>]
    do ()
