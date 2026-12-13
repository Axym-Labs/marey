# Running the notebooks

Marey targets [**Verso**](https://github.com/DataficationSDK/Verso), which is open source under
MIT, imports `.dib` and `.ipynb`, and runs in VS Code, the browser, the terminal and CI. It is the
maintained successor to Polyglot Notebooks, which was retired in March 2026 along with .NET
Interactive.

[`marey-tour.dib`](marey-tour.dib) is the tour.

## Two ways to see a figure

**Without installing anything.** Verso ships an `SvgFormatter` that claims any string beginning
with `<svg`. The SVG backend produces exactly that, so this renders in a stock Verso:

```fsharp
#r "nuget: Marey.Html"

open Marey
open Marey.UnitsOfMeasure

Chart.lineIn U.second U.metre t x
|> Chart.withTitle "Free fall"
|> Chart.render SvgBackend.render (Chart.size 720.0 450.0)
```

**With the `Marey.Verso` extension**, the value itself displays, with no pipe and no size:

```fsharp
Chart.lineIn U.second U.metre t x
|> Chart.withTitle "Free fall"
```

Twelve types then display: `Figure`, `Film`, `Node`, `Color`, `Ramp`, `Color[]`, `PaletteReport`,
`Dim`, `U<'u>`, `IScaleErased`, `Live` and `Recorder`. A `Film` **plays**. An animation built with
the `scene { … }` block loops in the cell as a flipbook, with no encoder installed and no video file
on disk. A `Live`, built with `interact { … }`, is a figure with controls that the kernel redraws as
the reader moves them, in Verso 1.2.3 or newer; [`examples/interact.dib`](../../examples/interact.dib)
is one.

Installing the extension and referencing the library are **separate steps that cannot substitute
for each other**. `#r "nuget: Marey.Html"` in a cell provides the types; the extension provides the
rendering. Verso has no `#r`-time extension hook.

## RichDisplay hosts

RichDisplay is a .NET display protocol: a library declares how its values display, and a host
resolves a value by the name of its type. `Marey.Html` declares the same twelve types, so a host that
supports RichDisplay displays them with no Marey extension. The host has to load `Marey.Html`, which
`#r "nuget: Marey"` and `#r "nuget: Marey.Html"` both reference.

| MIME type | Content |
|---|---|
| `image/svg+xml` | Every type. The metadata holds `width` and `height` in px. |
| `text/plain` | Every type. A figure's title, a colour's hex, a unit's symbol and dimension. |
| `text/html` | A `Figure` of 5000 drawn elements or more (`Html.CanvasThreshold`): a complete page with a canvas and a script. |

A type the host does not accept is omitted. Figures, scenes and live figures are laid out for the
host's `MaxWidth` and `MaxHeight`, within the limits of `Html.extentForHost`, and at 720 × 450 px
when the host states neither. A film keeps its own size. A live figure is static, at its controls'
initial values; moving the controls requires the `Marey.Verso` extension.

The formatters can also be called directly:

```fsharp
open RichDisplay

let bundle = Formatters.Figure(figure, DisplayContext([| MimeTypes.Svg |], 640, 400, "light"))
let svg = bundle.GetText MimeTypes.Svg
```

`Theme` sets the background of colours, ramps, palettes, dimensions, units and scales. A figure uses
its own `Theme`.

## Installing the extension

Install `Marey.Verso` from Verso's **Extensions** panel, then approve it once. Extensions are
executable code that runs inside the notebook host, so Verso asks for approval per version.

Or load it from the first line of the notebook's first cell. Verso reads `#!extension` only at
the top of a cell, and below a `#r` it ignores the line without an error.

```
#!extension Marey.Verso
#r "nuget: Marey"
```

## Setting up

| | |
|---|---|
| .NET SDK | 10.0.301 |
| `Microsoft.NETCore.App` runtime | 10.0.9 |
| `Microsoft.AspNetCore.App` runtime | 10.0.9 |
| Verso | `code --install-extension` the Verso extension for VS Code, or use the browser host |

Verso's VS Code extension carries its own engine. The Python **Jupyter** extension is unrelated and
does nothing for .NET.

## If something does not display

1. **A field table of the object's members.** The extension is not installed, not approved, or not
   enabled for this notebook. Everything else is unaffected, and
   `Chart.render SvgBackend.render (Chart.size w h)` still draws, since that path needs no
   extension.
2. **`Marey.Core` loads but `Chart` and the measures are undefined.** Only `Marey.Core` was
   referenced. `open Marey` succeeds because the namespace exists, but `s` and `m` live in
   `Marey.Units` and `Chart` in `Marey.Plot`. Reference `Marey.Html` and let the graph resolve.
3. **A figure wider than the cell.** It scrolls and does not shrink, on purpose, because scaling
   the SVG would invalidate the text measurements it was laid out with. With the extension
   installed this should not happen, since the size comes from the cell.
