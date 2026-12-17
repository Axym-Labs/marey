namespace Marey

open System.Runtime.InteropServices

/// **A measurer that typesets**: `inner`'s measurements, and formulas set by LaTeX and dvisvgm
/// through the same pipeline and the same kind of cache as `Typeset.scene`.
///
/// Hand it to any entry point that takes a measurer (`Chart.toSceneWith`, `Chart.arrangeFor`,
/// `Chart.toSceneIn`, `Film.ofStoryWith`, `Film.ofFiguresWith`), and a figure's formula layers
/// (`Chart.formulaIn`) are laid out by their outlines and drawn as them, each named part a node
/// of its own. Axis titles and tick labels are measured as before, by their plain text, and keep
/// their TeX source for `Typeset.scene`.
///
/// One instance holds one cache, so the frames of a film set each formula once. Safe across
/// threads, as a measurer must be. Where the tools are missing it typesets nothing
/// (`ITypesetter.Typeset` answers `ValueNone`) and every formula is drawn as its plain text;
/// `Typeset.report ()` says what to install.
[<Sealed>]
type TexTypesetter(inner: ITextMeasurer, options: TexOptions, cache: TexCache) =

    /// Over `inner`, with the default options and a cache of its own.
    new(inner: ITextMeasurer) = TexTypesetter(inner, TexOptions.Default, TexCache())

    /// The measurer underneath.
    member _.Inner: ITextMeasurer = inner

    /// The options formulas are set with.
    member _.Options: TexOptions = options

    /// The cache formulas are held in, and its count of engine runs.
    member _.Cache: TexCache = cache

    /// Whether both tools were found, so formulas will be typeset.
    member _.IsAvailable: bool = (Typeset.toolchain ()).IsAvailable

    interface ITextMeasurer with
        member _.Measure (font: FontSpec) (text: string) = inner.Measure font text

    interface ITypesetter with
        member _.Typeset (font: FontSpec) (source: string) =
            let tools = Typeset.toolchain ()

            if not tools.IsAvailable then
                ValueNone
            else
                let result, _ = Typeset.outlineThrough tools.Engine tools.Dvisvgm cache options source
                ValueSome(result |> Result.map (TexOutline.toFormula options.Dpi options.BaseSize font.Size))

    /// The measurer underneath's convolution, when it has one.
    interface ILicConvolver with
        member _.Convolve(job: LicJob) =
            match inner with
            | :? ILicConvolver as c -> c.Convolve job
            | _ -> ValueNone
