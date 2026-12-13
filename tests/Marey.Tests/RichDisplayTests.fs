/// `Marey.Html`'s formatters, resolved the way a RichDisplay host resolves them.
///
/// * **`Resolving`** — every type the Verso bridge accepts, through `Hosting.Resolve`, with no
///   Marey-specific call: what is in the bundle, that the SVG parses, its size and its failures.
/// * **`LoadContexts`** — the gate. A figure built by a set of Marey assemblies in a collectible load
///   context of their own, with their own `RichDisplay.dll`, resolved from this one.
/// * **`Graph`** — no project Fable compiles gains a binary reference.
module Marey.Tests.RichDisplayTests

open System
open System.Globalization
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Xml.Linq
open Xunit
open RichDisplay
open Marey
open Marey.UnitsOfMeasure

module private Fixtures =

    let ts = Array.init 24 (fun i -> float i * 0.4<s>)

    let line = Chart.lineIn U.second U.metre ts (ts |> Array.map (fun t -> 2.0<m / s> * t)) |> Chart.withTitle "a <b> & c"

    /// Two layers whose y axes are in different dimensions, which cannot be compiled.
    let broken =
        line |> Chart.addLineIn U.second U.kelvin ts (ts |> Array.map (fun t -> 293.0<K> + 0.5<K / s> * t))

    let cloud (n: int) =
        let xs = Array.init n (fun i -> float i * 1.0<s>)
        Chart.scatterIn U.second U.metre xs (xs |> Array.map (fun x -> x * 1.0<m / s>))

    let film =
        Storyboard.scene {
            let! curve = Storyboard.draw line |> Storyboard.over 0.5<s>
            do! curve |> Storyboard.zoomToY (0.0, 40.0) |> Storyboard.over 0.5<s>
        }
        |> Film.ofStoryWith 8 TextMeasure.approx (Chart.size 240.0 160.0)

    let live =
        interact {
            let! k = Control.slider U.one "stretch" 1.0 3.0 2.0
            return line |> Chart.withTitle (sprintf "times %g" k)
        }

    /// One value of each type, and a piece of the text it shows as.
    let values: (string * obj * string) list =
        [ "Figure", box line, "Figure: a <b> & c"
          "Film", box film, "Film: "
          "Node", box (Chart.toScene (Chart.size 300.0 200.0) line), "primitives"
          "Color", box (Color.withAlpha 0.5 Palette.vermillion), "oklch("
          "Ramp", box Palette.viridis, "stops"
          "Color[]", box Palette.okabeIto, "1 #"
          "PaletteReport", box (Palette.validate Color.white Palette.okabeIto), "weakest contrast"
          "Dim", box (Dim.sub Dim.length (Dim.pow 2 Dim.time)), "m·s⁻²"
          "U<1>", box U.kelvin, "symbol"
          "IScaleErased", box (Erase.scale (Scale.linear U.second (0.0<s>, 10.0<s>))), "linear"
          "Live", box live, "stretch = 2"
          "Recorder", box (Live.recorder live), "stretch = 2" ]

let private context (accepts: string list) width height =
    DisplayContext(List.toArray accepts, Option.toNullable width, Option.toNullable height, null)

let private everything = context [] None None

let private svgOf (bundle: MimeBundle) = bundle.GetText MimeTypes.Svg

/// The width and height an `<svg>` states.
let private sizeOf (svg: string) =
    let root = XDocument.Parse(svg).Root
    Assert.Equal("svg", root.Name.LocalName)
    let side (name: string) = float (root.Attribute(XName.Get name).Value)
    side "width", side "height"

[<Xunit.Collection(RenderModes.Collection)>]
module Resolving =

    let private names = Fixtures.values |> List.map (fun (n, _, _) -> n)

    /// A type added to the bridge and not here would show in Verso and nowhere else.
    [<Fact>]
    let ``there is a formatter for every type the Verso bridge accepts`` () =
        let source = File.ReadAllText(Path.Combine(Golden.repoRoot.Force(), "src", "Marey.Html", "Html.fs"))
        let from = source.IndexOf "let canRenderForHost"
        let body = source.Substring(from, source.IndexOf("| _ -> false", from) - from)

        let claimed =
            [ for m in Regex.Matches(body, @":\? \(?([\w<>\[\]]+)\)?") -> m.Groups.[1].Value ]

        Assert.Equal<string list>(List.sort claimed, List.sort names)

        for _, value, _ in Fixtures.values do
            Assert.True(Html.canRenderForHost value)

        let formatters =
            typeof<Formatters>.GetMethods(Reflection.BindingFlags.Public ||| Reflection.BindingFlags.Static)

        Assert.Equal(names.Length, formatters.Length)

    [<Fact>]
    let ``every value resolves to an SVG with its size, and to text`` () =
        for name, value, expected in Fixtures.values do
            let bundle = Hosting.Resolve(value, everything)

            Assert.True(bundle.ContainsKey MimeTypes.Svg, name + " has no SVG")
            Assert.False(bundle.ContainsKey MimeTypes.Html, name + " has HTML")
            Assert.Contains(expected, bundle.GetText MimeTypes.Plain)
            Assert.DoesNotContain("could not render", bundle.GetText MimeTypes.Plain)

            let width, height = sizeOf (svgOf bundle)
            use stated = JsonDocument.Parse(bundle.GetMetadata MimeTypes.Svg)
            Assert.Equal(width, stated.RootElement.GetProperty("width").GetDouble(), 3)
            Assert.Equal(height, stated.RootElement.GetProperty("height").GetDouble(), 3)

    [<Fact>]
    let ``a figure is laid out for the width and height the host has`` () =
        for width, height in [ Some 500, None; Some 900, Some 300; Some 10, None; None, None ] do
            let side = Option.map float >> Option.defaultValue 0.0
            let expected = Html.extentForHost (side width, side height)

            for value in [ box Fixtures.line; box Fixtures.live ] do
                let w, h = Hosting.Resolve(value, context [] width height) |> svgOf |> sizeOf
                Assert.Equal(float expected.Width, w, 3)
                Assert.Equal(float expected.Height, h, 3)

    [<Fact>]
    let ``a card is no wider than the host`` () =
        for name, value, _ in Fixtures.values do
            match name with
            | "Film" -> ()
            | _ ->
                let w, _ = Hosting.Resolve(value, context [] (Some 340) None) |> svgOf |> sizeOf
                Assert.True(w <= 340.0, sprintf "%s is %g px wide" name w)

    [<Fact>]
    let ``a figure over the canvas threshold also has its page`` () =
        RenderModes.withRenderMode RenderMode.Auto (fun () ->

        let cloud = Fixtures.cloud (Html.CanvasThreshold + 1000)
        let bundle = Hosting.Resolve(box cloud, everything)
        Assert.Contains("<canvas", bundle.GetText MimeTypes.Html)
        Assert.NotNull(svgOf bundle)

        // A host that shows no page is not sent one, nor the SVG to one that shows no SVG.
        let svgOnly = Hosting.Resolve(box cloud, context [ MimeTypes.Svg; MimeTypes.Plain ] None None)
        Assert.False(svgOnly.ContainsKey MimeTypes.Html)
        let pageOnly = Hosting.Resolve(box cloud, context [ MimeTypes.Html; MimeTypes.Plain ] None None)
        Assert.False(pageOnly.ContainsKey MimeTypes.Svg)
        Assert.True(pageOnly.ContainsKey MimeTypes.Html))

    /// A formatter that threw would be skipped, and the reader shown `ToString()`. Called directly,
    /// so that the resolver does not catch for it.
    [<Fact>]
    let ``no formatter throws, and a failure says why`` () =
        let bundle = Formatters.Figure(Fixtures.broken, everything)
        Assert.Contains("could not render this figure", bundle.GetText MimeTypes.Plain)
        sizeOf (svgOf bundle) |> ignore

        let failing =
            interact {
                let! _ = Control.slider U.one "k" 1.0 3.0 2.0
                return failwith "the <view> failed"
            }

        let bundle = Formatters.Live(failing, everything)
        Assert.Contains("the <view> failed", bundle.GetText MimeTypes.Plain)
        sizeOf (svgOf bundle) |> ignore

        for m in typeof<Formatters>.GetMethods(Reflection.BindingFlags.Public ||| Reflection.BindingFlags.Static) do
            let absent = if m.Name = "Color" then box Palette.blue else null
            let bundle = m.Invoke(null, [| absent; null |]) :?> MimeBundle
            sizeOf (svgOf bundle) |> ignore

    [<Fact>]
    let ``a bundle does not depend on the culture`` () =
        let all () =
            [ for _, value, _ in Fixtures.values -> [ for e in Hosting.Resolve(value, everything) -> e.Key, string e.Value ] ]

        let expected = Generators.Culture.run CultureInfo.InvariantCulture.Name all
        Assert.Equal<(string * string) list list>(expected, Generators.Culture.run Generators.Culture.CommaDecimal all)

// ======================================================================================
// THE GATE: ACROSS A LOAD CONTEXT
//
// In a notebook the host and the figure's assemblies are never in one context. The test above would
// pass with a type test in the resolver and with a formatter found by accident; here the figure, its
// formatter and their copy of the protocol are all other types than the ones this assembly sees.
// ======================================================================================

module LoadContexts =

    open System.Reflection
    open System.Runtime.Loader

    /// What a cell's `#r "nuget: Marey.Html"` loads: Marey and RichDisplay of its own, with the
    /// framework and FSharp.Core shared.
    type private CellContext() =
        inherit AssemblyLoadContext(name = "marey-test-cell", isCollectible = true)

        override this.Load(name: AssemblyName) =
            if name.Name = "RichDisplay" || name.Name.StartsWith("Marey.", StringComparison.Ordinal) then
                this.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, name.Name + ".dll"))
            else
                null

    [<Fact>]
    let ``a figure built in another load context resolves to its SVG`` () =
        let cell = CellContext()

        try
            let load (name: string) = cell.LoadFromAssemblyName(AssemblyName name)

            // The cell's value, `Chart.Line([0; 1; 2], [0; 1; 4])`, made by that context's assemblies.
            let line =
                (load "Marey.Plot").GetType("Marey.Chart", throwOnError = true).GetMethods()
                |> Array.find (fun m -> m.Name = "Line" && m.GetParameters().Length = 4)

            let figure =
                line.Invoke(null, [| box [| 0.0; 1.0; 2.0 |]; box [| 0.0; 1.0; 4.0 |]; null; null |])

            // It is no `Figure` of this context's, so nothing here could claim it by its type.
            Assert.Equal("Marey.Figure", figure.GetType().FullName)
            Assert.False((figure :? Figure))
            Assert.Same(cell, AssemblyLoadContext.GetLoadContext(figure.GetType().Assembly))

            let asked = context [ MimeTypes.Svg; MimeTypes.Plain ] (Some 500) None

            // Until `Marey.Html` is loaded there, nothing draws it. This assembly's own `Marey.Html`
            // is loaded throughout, and its formatter is for another `Figure`.
            Assert.False(Hosting.Resolve(figure, asked).ContainsKey MimeTypes.Svg)

            // What a host does with each assembly a cell references.
            let html = load "Marey.Html"
            Assert.NotSame(typeof<Formatters>.Assembly, html)
            Assert.Equal(12, Hosting.Scan html)

            let bundle = Hosting.Resolve(figure, asked)

            Assert.True(bundle.ContainsKey MimeTypes.Svg, "resolved to " + String.Join(", ", bundle.Keys))
            Assert.StartsWith("Figure", bundle.GetText MimeTypes.Plain)
            let width, _ = sizeOf (svgOf bundle)
            Assert.Equal(500.0, width, 3)

            // And the formatter was handed that context's protocol, not this one's.
            Assert.Contains(
                cell.Assemblies,
                fun a -> a.GetName().Name = "RichDisplay" && not (obj.ReferenceEquals(a, typeof<MimeBundle>.Assembly))
            )
        finally
            cell.Unload()

module Graph =

    /// Every project a project reaches, itself included.
    let rec private closure (proj: string) : string list =
        let dir = Path.GetDirectoryName proj

        proj
        :: [ for r in XDocument.Load(proj).Descendants(XName.Get "ProjectReference") do
                 let path = r.Attribute(XName.Get "Include").Value.Replace('\\', Path.DirectorySeparatorChar)
                 yield! closure (Path.GetFullPath(Path.Combine(dir, path))) ]
        |> List.distinct

    /// Fable compiles these from source, and a package that is only a binary breaks every consumer.
    [<Fact>]
    let ``no project packed for Fable reaches RichDisplay`` () =
        let projects =
            Directory.GetFiles(Path.Combine(Golden.repoRoot.Force(), "src"), "*.fsproj", SearchOption.AllDirectories)

        let references (proj: string) = File.ReadAllText(proj).Contains "Include=\"RichDisplay\""
        let fable = projects |> Array.filter (fun p -> File.ReadAllText(p).Contains "<MareyFable>true</MareyFable>")

        Assert.Equal(10, fable.Length)
        Assert.Equal<string[]>([| "Marey.Html" |], projects |> Array.filter references |> Array.map Path.GetFileNameWithoutExtension)

        for proj in fable do
            Assert.DoesNotContain(closure proj, Predicate references)
