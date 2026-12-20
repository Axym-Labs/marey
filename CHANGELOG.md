# Changelog

Notable changes to Marey. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Every package is versioned and released together, so a version number identifies the whole set
rather than any one package. Each release's notes say which packages it adds.

**What a version number promises, from 1.0.0.** The public API is what `api/` lists, package by
package. A patch release fixes defects and changes no public signature. A minor release adds, and
removes, renames or retypes nothing a 1.x release published. Anything else waits for a major
release, with five exceptions, which a minor release may make:

- **A new field in a public record.** Records are built from a published value with `with`
  (`{ Theme.modern with … }`, `{ Chart.axis "t" with … }`, `{ Morph.defaults with … }`), made by
  the library's functions, or only read. Code written that way keeps compiling when a field is
  added. A record expression that names every field does not, and is not covered.
- **A new case of a public union**, unless its doc comment calls the union closed. `PathSeg`,
  `TexSeg` and `FormulaSeg`, the four segments that every backend and every reader of a path
  handles, are closed.
  A `match` over any other union keeps a wildcard case; a `match` that names every case is not
  covered.
- **A new member of an interface only Marey implements.** `IScaleErased`, `PackedSeries` and
  `PackedScale` are made by the library and handed to code that reads them. An implementation of
  one outside Marey is not covered.
- **What a figure looks like.** Drawing is not part of the API. A minor release may move a mark, a
  tick or a gutter, and lists it under `Changed` with the baselines that moved. A patch release
  moves a drawing only to fix a defect.
- **A newer Fable, SDK or toolchain** that a release is built and tested with, named under
  `Changed`.

Two formats are versioned on their own rather than by the package. A scene on the wire (`Wire`)
carries its format version, and a reader refuses one it does not know, naming the version. A
`LiveLog` saved as JSON is format version 1, which every 1.x reads. `LiveMsg`, which passes between
a kernel and a page of the same release, is not a format and may change in any release.

The packages are released together and depend on each other by exact version, so upgrading one
means upgrading all of them; referencing `Marey` does that in one line.

Every package targets netstandard2.1, except the GPU backend (net8.0) and the Verso extension
(net8.0 and net10.0), and requires FSharp.Core 8.0.100 or newer. Each release is checked on the .NET
SDK 10.0.100 band and on the newest SDK. The ten packages that carry their sources for Fable are
built and tested with Fable 5.28. A live figure in a notebook needs Verso 1.2.3 or newer. The GPU
window runs on Linux and Windows, not on macOS. `latex`, `dvisvgm`, `ffmpeg`, and Ghostscript or
`pdftops` for EPS, are found on `PATH` and reported when missing; Marey does not require a version
of them.

## [Unreleased]

### Added

- **Canvases and shapes** (M12b). `Chart.canvas ux uy (x0, x1) (y0, y1)` is a panel of free objects
  in data coordinates in a unit: axes hidden, one unit as long on y as on x, drawn edge to edge, its
  stated domain the least it shows (it widens about its centre to fill an extent of another shape).
  A figure of canvases alone has no padding; what is added to a canvas does not widen it, and a live
  view does not zoom or pan one. A canvas draws no legend unless `withLegend` asks for one. On a canvas or over any plot: `circle`, `ellipse`, `arc`,
  `polygon`, `rect`, `path` (its points in the axes' numbers), `dot` (its radius in px), `arrow` and
  `vector` (an arrow from a point by a displacement), each with an `add…` form, in the typed module
  with a witness per axis and unit-optional as `Chart.Canvas(…)`, `Chart.Circle(…)`, … for
  `Chart.add`. Shapes are outlined, and filled by `Geom.withFillOpacity`; they draw on as rectangles
  do. New: `Panel.Canvas`, `PanelView.Canvas`, the `GeomShape` case over the closed `ShapeOf`.
- **A plane.** `Chart.plane ux uy (x0, x1) (y0, y1) dx dy` (`Chart.Plane(…)`) is a canvas with a grid
  line at every multiple of `dx` and `dy`, a layer named "grid", and the axes through the origin, one
  named "axes" (left out where zero is outside the range).
- **Formulas, typeset as part of compilation** (M12c). `Chart.formulaIn ux uy x y sources` and
  `addFormulaIn` (`Chart.Formula(…)`) put TeX formulas at points, centred on them; the geom is the new
  `GeomFormula` case. `ITypesetter` in Core is a capability a measurer may have, as `ILicConvolver`
  is: compiled with one, a formula is drawn as its outline (the new `Formula`, `FormulaPiece` and
  closed `FormulaSeg` types, in px) and laid out by it, so `nextTo` a formula is beside its ink.
  `TexTypesetter` in `Marey.Tools.Tex` wraps any measurer and sets formulas with LaTeX and dvisvgm
  through a `TexCache` of its own; hand it to `Chart.toSceneWith`, `Chart.arrangeFor`,
  `Film.ofStoryWith` or any entry point that takes a measurer. With no typesetter, or a source that
  will not set, a formula is its plain text and keeps its source. `MemoTextMeasurer` forwards the
  capability. Each formula is keyed `Keys.mark` by row; `Keys.part` names a part under it.
  `TexOutline.toFormula` converts an outline. Axis titles are measured and set as before.
- **The parts of a formula.** `\mpart{name}{…}` in a formula's source names a part: the snippet
  document defines it (`Typeset.PartDefinition`) as a pair of dvisvgm raw specials, which change no
  spacing, so a part's glyphs are where they are untagged; parts nest. `TexOutline.Pieces`
  (`TexPiece`) and `FormulaPiece.Parts` carry them; compiled with a typesetter, each part is a node
  keyed `Keys.part`, and `h.Part "name"` (or `h.Part(row, "name")`) on a formula layer's handle
  names it for a storyboard. `Tex.parts`, `Tex.withoutParts` and `Tex.isPartName`: a name is
  ASCII letters, digits, `_`, `.` and `-`, checked before TeX sees it. The TikZ backend writes a
  formula with each part as what it wraps, so pdflatex needs no `\mpart`. A script written just
  after a part attaches to the part and moves it; written inside, it moves nothing. A record
  expression that names every field of `TexOutline`, and C#'s `new TexOutline(…)`, now name
  `Pieces` too; package validation records the old constructor as gone
  (`src/Marey.Tools.Tex/CompatibilitySuppressions.xml`).
- **Writing and matching formulas** (`Storyboard`). `write h` (`writeWith lag h`) writes a formula
  layer or a part, as manim's `Write`: each glyph and rule stroked on along its outline in its own
  colour, glyph after glyph, then filled; `drawOn` a formula layer writes it too. `morphTo` between
  two formula layers matches them on the compiled scene: a named part moves to the part of the same
  name (rigidly, when it is the same glyphs), glyphs no part names move to the nearest glyph of the
  same shape, and what is left fades out of the source and into the target; the last frame is the
  target drawn on its own. Needs the figure compiled with a typesetter; without one, a formula is
  plain text and morphs as other data does.
- **Arrowheads on marks.** `GeomStyle.Head: ArrowHead option` (`HeadShape`, `HeadEnd`), sized in px
  whatever the domain, its tip on the mark's own end and the shaft stopped under it. Read by segments,
  lines (at a run's last point) and annotations; `Chart.withHead` sets it, and `arrow` and `vector`
  start with `Geom.headFor` their width. `Chart.add` keeps a layer's head when it restyles it.
- **The marks a physics figure draws** (M12b). `brace` (from one point to another, its tip to the
  right of that direction on the page, its label beyond), `addBraceUnder key label` (across the last
  panel's layer of that name, along its lowest point), `angle` (an arc 18 px out, or a square corner
  for a right angle, labelled), `dimension` (heads at both ends and its length written as an axis
  writes it: `4.2 mm` between 0 and 0.0042 m), `numberLine` (an axis drawn as an object, ticked and
  titled by the axis compiler, in a unit of its own), `spring` (n coils) and `ground` (hatched on its
  side through the hatching filled marks use), each with an `add…` form and a unit-optional member
  (`Chart.Brace(…)`, …). Their sizes across are px, set by `Chart.withMarkSize`; they are drawn in the
  theme's ink, as annotations are, and draw on by arc length. New: the `GeomMark` case over the open
  `MarkOf`.
- **Placing one layer against another** (M12b). `Chart.nextTo key side gap` puts the last layer on
  a `Side` of the layer named `key`, `gap` px from its box and centred on it; `Chart.alignTo key
  edge` lines up one `Edge`; `Chart.arrange keys side gap` sets layers in a row; `Chart.withPlace`
  takes a `Place` (`NextTo`, `AlignTo`, `At` a point). Places are resolved when the figure is laid
  out, against what each layer measures there with the figure's own measurer, text included, so a
  label stays beside an arrow's tip at any extent and in every frame of a film; a cycle is refused
  naming its layers. A placed layer is moved by one translation inside its key and does not widen
  its panel's domain. New: the field `Layer.Place: Place option`, and `Side`, `Edge`, `Place`.
- **A storyboard over the parts of one figure** (M12b). `Storyboard.stage fig` puts a figure on stage
  with every layer hidden, its layout the whole figure's, and `h.Layer "name"` names one layer of
  it. `reveal` shows a part (at once, or faded in over a duration), `hide` hides it again,
  `growFrom` grows it from the first point it draws (an arrow from its tail), and `indicate` scales
  it up a fifth and back with a colour pulse. `moveBy (dx, dy)` moves a part in its axes' own
  numbers and leaves it there; it moves the figure on stage, so a label placed `nextTo` the part
  goes with it. Each leaves nothing behind once finished.
- **`morphTo` on shapes**: a shape layer morphs into the target's shape at the same place (a square
  into a circle) through `Morph.paths` with aligned starts, so it does not twist, and its colour,
  width and opacities go with it; two dots move and resize together. Anything else morphs by its
  data, as before.
- **`Chart.addTextIn` and `Chart.addText`**: text as a layer of its own on the last panel, as a
  diagram's labels are, to be kept beside a part by `Chart.nextTo`.
- **`examples/incline.fsx`**: a free-body diagram staged part by part, then a block sliding with its
  forces and labels while a dot follows its position on a plot beside it.
- **`examples/derivation.fsx`**: an RC circuit's charging law derived in three steps, written on
  and each step morphed into the next by its named parts, beside the charging curve drawn on with
  the time constant marked by a dimension line.
- **`Storyboard.outline`**: a story as a timeline, one `OutlineStep` per step (its verb, the keys it
  acts on, its start and duration in seconds), read by running the story's builder once and drawing
  nothing, as `Storyboard.duration` does. For a timeline view such as Tambour's.
- **A frame camera** (M12d, `Storyboard`). `cameraTo (x0, x1) (y0, y1) h` fills a panel's plot area
  with that rectangle of its data, centred and fitted, and magnifies the whole frame with it: text,
  strokes, arrowheads and markers too, as a lens would, where `zoomToX`/`zoomToY` draw the data
  again and keep px sizes. `focus h` does the same for a part's bounds with a tenth of their size
  as a margin, read on every frame, so the camera follows a part that moves; `cameraReset h` goes
  back to the whole frame. A move runs straight from one rectangle in view to the next. The layout
  is untouched (a film's `Shot` is the same with a camera or without), a `draw` keeps the camera
  where it stands, and a story whose camera has come back draws its last frame as the still. The
  camera is a field of `Stage` (`Stage.Camera`, `Camera.frame` for none); a record expression
  that names every field of `Stage` now names `Camera` too, and package validation records the old
  constructor as gone (`src/Marey.Plot/CompatibilitySuppressions.xml`). Guide §10, *Two
  cameras*, shows both on a vector field, re-sampling the field under a zoom, and streamlines
  flowing by `Scene.trimBy`.

### Changed

- **`\color` in a formula is honoured.** A fill dvisvgm writes as hex is drawn in its colour, by
  `Typeset.scene` and by the typesetter alike, and is no longer counted in `Recoloured`, which now
  counts only colours this reader cannot honour (a stroke, an unreadable fill). A formula with no
  colour of its own is one path, as before.
- **`Typeset.scene` sets a run inside a `Transform` at the surface's scale**, and maps the outline
  back into the run's own coordinates, so a formula layer's run inside its panel is the size it
  would be at the top level. No run of 1.3.0's figures carries TeX inside a transform, so none moves.

## [1.3.0] — 2026-12-18

### Added

- **An uncertain value times or over a number with a measure.** `Uncertain<'u>` takes a `float<'v>` on
  either side of `*` and `/`, so `fraction / 4.0<s>` and `k * activity`, with `k` a
  `float<Sv m^2/(h Bq)>`, need no `Uncertain.exact`. The number carries no witness, so the result
  names no unit, and its number is in SI: the uncertain operand is read in SI by its own witness
  first, so 2 kBq counts as 2000 Bq. A plain `float` keeps the witness as before, and a `Quantity`
  in place of the number keeps the unit. The new operators are compiled as `op_MultiplyMeasured`
  and `op_DivisionMeasured`, because a measure is erased and the plain ones already take a
  `double`. (#83)
- **`Chart.addPeakFits` draws the fits of `Fit.peaks`, `peaksAt` or `peaksWith` as one series**
  ([#84](https://github.com/Axym-Labs/marey/issues/84)): every group's curve and the band of its
  standard uncertainty in one colour, under one legend entry, "standard uncertainty of the peak
  fits". The peaks of a group share a curve, which is drawn once. A fold of `Chart.addFitBand`
  gave every peak its own colour and entry. `Chart.addPeakFitsWith` takes the band as an
  `ErrorBars option`, `None` for the curves alone (the entry then says "fitted peaks"), and
  `Chart.peakFits` and `peakFitsWith` draw the fits on their own; C# has `AddPeakFits`.
- **`Chart.withUncertaintyName`** words the legend's statement of the series just added, its error
  bars, band or peak fits: `Chart.uncertain l t |> Chart.withUncertaintyName "Standardunsicherheit"`.
  `Chart.renameLegendEntry` renames an entry on every panel by its text.
- **`Layer.JoinsNext`** marks a layer drawn as part of the series of the layer after it, as the
  error bars of `Chart.uncertain` and the band of `Chart.fitBand` are. A record expression that
  names every field, and C#'s `new Layer(…)`, now name it too; package validation records the old
  constructor as gone (`src/Marey.Plot/CompatibilitySuppressions.xml`).
- **A decimal comma in a report.** `ReportFormat` has a `DecimalMark`, so
  `{ Uncertain.reportFormat with DecimalMark = "," }` writes `9,811(44) m·s⁻²` for a German or
  French text. `Latex` writes the comma as `{,}`; `Siunitx` keeps the point, which the document's
  `output-decimal-marker` sets. A record expression that names every field, and C#'s
  `new ReportFormat(form, style, digits)`, now name the mark too: `new ReportFormat(form, style, 2, ".")`.
- **`Uncertain.number` and `Uncertain.toFloat`** for numbers with no unit: `Uncertain.number 2.0` is
  `Uncertain.exact U.one 2.0`, and `Uncertain.toFloat x` is `float (Uncertain.value x)`.
  `withDash`'s documentation says its lengths are pixels, `float<px>`.
- **Marey's values show in a RichDisplay host, with no extension for Marey.** `Marey.Html` declares a
  formatter for each of the twelve types the Verso extension shows, which a host finds by name
  through `RichDisplay.Hosting`. Each gives `image/svg+xml`, with its width and height as metadata,
  and `text/plain`; a figure over `Html.CanvasThreshold` also gives its canvas page as `text/html`.
  A figure is laid out for the width and height the host states. A value that cannot be drawn shows
  why. `Marey.Formatters` holds the formatters, for code that wants a bundle itself. `Marey.Html` now
  depends on the package `RichDisplay`, which has no dependencies of its own; no package that Fable
  compiles does. `Marey.Verso` is unchanged.
- **`Fit.heldPeaks`** keeps the fits of `Fit.peaks`, `peaksAt` or `peaksWith` and drops the guesses
  that failed: `Fit.peaksAt x y 30.0 guesses |> Fit.heldPeaks |> Chart.peakFits`, in place of
  `List.choose Result.toOption`. `Fit.peaks` says that with no guesses every result is `Ok`, and why
  the type is a `Result` list. The guide shows the fits' types, `PeakFit<1, 1>` and
  `CurveFit<1, 1>`, where a fit is kept.

### Changed

- **One rule for scaled witnesses, stated.** A number handed in beside a witness is in that
  witness's unit, everywhere one is taken: `U.toSI`, `Of`, `Chart.lineIn`, `Uncertain.standard`,
  `Uncertain.exact`. With `kBq = U.scaled "kBq" 1e3 U.becquerel`, `Uncertain.standard "A" kBq 2.5<Bq> …`
  is 2.5 kBq, as `Chart.lineIn … kBq` and `kBq.Of` always read it. A `float<Bq>` with no witness
  beside it is in becquerels, and `Uncertain.convert` and `Q.convert` move between witnesses. The
  guide's chapter 2 has a section on it, and `U.scaled` says so. Nothing read numbers otherwise; the
  documentation of `Si.fs` said a `float<m>` was metres "always", which it is only on its own. (#81)
- **A fit's scatter rows name their point by its x.** A budget row of a fit that takes its
  uncertainty from the scatter reads `Scatter about the curve, point 8 (x = 706.5 nm)`, where it
  was `…, point 8` and the point had to be counted out along the data.
- **Where `beside`, `above` and `withLegend` act, stated.** `beside` and `above` say that they read
  in the pipe, `left |> Chart.beside right`, and that `Chart.beside a b` puts `b` on the left.
  `withLegend` says it places the last panel's legend only, and points to `withFigureLegend` for a
  figure of several panels; chapter 6 of the guide has a paragraph on it. `Extent` says
  `Chart.size` makes one.

### Fixed

- **An axis title in the `Latex` unit style compiles.** Its unit is math-mode markup
  (`\mathrm{m}\,\mathrm{s}^{-2}`) and a title is text, so `pdflatex` stopped at "\mathrm allowed
  only in math mode" on every TikZ figure in that style. `AxisSpec.TitleTex` and `UnitTextTex` now
  set the unit between `$…$`: `a [$\mathrm{m}\,\mathrm{s}^{-2}$]`. `Siunitx`, the style
  `Theme.tikz` uses, was not affected. New baseline: `figure-latex-units.tex`.
- **`Chart.withColor` colours an uncertain series' error bars with its points.** It coloured the
  last layer added, which was the points, so the bars kept the palette's colour. It now colours
  every layer of the series: the bars of `Chart.uncertain` and of a `plot` block with
  `yUncertain`, the band of `Chart.fitBand`, and every curve and band of `Chart.peakFits`.
- **A product or quotient whose dimensions cancel is a plain number.** A count rate over an activity
  made in kBq was `4.17(13) 1/s/kBq` under an `Uncertain<1>`; it is now `0.00417(13)`, the same as
  over one made in Bq. The same holds for `Quantity` and `Q`: metres over kilometres is a ratio. An
  angle over a frequency keeps its witness, and so does a dimensionless unit standing alone, such as
  a percentage. (#81)
- **A prefix on a compound symbol is not prefixed again.** An axis in `U.scaled "µSv/h" …` was titled
  `mµSv/h`; one in `U.div km U.hour` or `U.scaled "cm²" …` took a second prefix the same way. Such a
  prefix cannot be checked against the unit under it, so the axis keeps the unit as declared. A
  prefix the scale confirms still adds to the axis's, as in 1.2.0: 2000 to 9000 in `kBq` reads 2
  to 9 `MBq`. (#80)
- **A value made with a becquerel is written in becquerels.** `U.becquerel` read `Hz` and
  `U.sievert` `Gy`, in a report, a budget and an axis title, because the SI registry names each of
  those dimensions by the other. A declared witness that the registry holds by name is now written
  by its own, so `Budget.text` says `Bq` and an axis `kBq`. `U.hertz` and `U.gray` are unchanged, and a
  witness composed to those dimensions still reads `Hz` and `Gy`. (#82)
- **A decimal half rounds away from zero in a report even when the double sits a hair below it.**
  `0.69 - 0.135` is `0.5549999999999999`, and was reported as `0.55(23)` where `0.56(23)` was
  meant; the same quantity could also round differently in Sv/h and after `Uncertain.convert` to
  µSv/h, so a budget and a result disagreed in the last digit. A fraction within half a unit of the
  fifteenth significant digit of one half now counts as one half, under .NET and Fable alike (#85).

## [1.2.0] — 2026-12-04

### Added

- **Drawing a figure on.** `Storyboard.drawOn` and `drawOnWith lag` reveal every layer a handle
  covers, each the way its kind of mark is drawn. A line or a step goes in data order, cut at the
  point interpolated where the reveal has got to along x, and an area or a ribbon is uncovered across
  x. Points, stems, error bars and labels come one by one, each whole, and bars grow from their
  baselines. Contours, streamlines, segments and rules are drawn along their length, rectangles and
  polygons by their borders and then their fills, and anything else fades in. `lag` staggers the bars
  and lines of a layer. A finished reveal leaves nothing behind, so the frame after it is the figure
  as drawn on its own, and the layout is the figure's throughout. `Storyboard.fadeOut` fades a
  subtree out and leaves it hidden.
- **Trimming a path along its length.** `PathSeg.length`, and `PathSeg.trim (u0, u1)`, which keeps the
  part of a path between two fractions of its arc length. A cubic is split at the parameter that has
  that much of its length behind it, so the part kept is the original curve, and every backend draws
  it as it draws any curve. `Scene.trim` does it to every path under a node, and `Scene.trimBy` to
  each line on its own, with fractions of its own: a staggered reveal, or a stretch travelling along
  each streamline. A trim agrees with Node to the bit.
- **Interpolating paint and stroke.** `Interpolate` has `Paint` and `Stroke` members (`PaintInterp`), so
  `Anim.tween` takes them. Two paints of one kind blend stop by stop, and a solid and a gradient as
  that gradient in the solid's colour. A stroke's width, dashes and offset change smoothly, and its
  caps and joins switch halfway. Their colours keep their chroma (`PaintInterp.colour`). The hue turns
  the shorter way and the chroma runs straight from one end's to the other's, shrinking only where
  sRGB cannot show it, so blue to yellow does not grey halfway as it does through `Color.mix`.
- **Start alignment in a morph.** `MorphOptions.AlignStarts`, on in `Morph.defaults`: a closed target
  ring starts at its point nearest the source's start, measured from each ring's centre, and runs the
  same way round, so a square becomes a circle without twisting.
- `Anim.history dt a`: at each instant, `a`'s values every `dt` up to then and its value now, sampled
  once. The trail behind a simulated point.
- `Film.ofScene extent frames`: a film of an animation of nodes, with an empty shot and no figure.
- `examples/draw-on.fsx`: a measured step response drawn on, its model over it and its residuals as
  bars below, staggered.
- **Curves nonlinear in their parameters** (Axym-Labs/marey#73). `Fit.curve model start x y` fits
  `y = f(p, x)` by Levenberg–Marquardt and returns a `CurveFit`. Its `Parameters` are uncertain values
  that carry every point's inputs through the curve's linearisation at the minimum, as `Fit.linear`'s
  coefficients do. The points weigh by their uncertainties, an uncertain x by its effective variance,
  and where no point has an uncertainty the fit takes it from the scatter. `fit.At x` and
  `Chart.fitBand` carry the parameters' correlations; `fit.Parameter(j, unit)` states a parameter's
  unit. `Fit.curveWith options` takes bounds, a gradient, names and a step limit (`CurveOptions`), and
  returns `Error` with a `FitFailure`: no convergence, parameters the points cannot tell apart, a
  parameter on a bound, or a model not finite at the start. `Fit.curve` throws `FitFailedException`
  and names the failure. Checked against NIST's 21 reference problems for nonlinear regression from both
  starts, 39 of 42 runs agree to six digits or more in every parameter, standard deviation and
  residual sum of squares. The other three stop with a failure, never with wrong numbers.
- **Peaks and decays.** `Fit.gaussian` and `Fit.gaussianOnLine` (a Gaussian on a straight
  background) return a `GaussianFit` with its amplitude, centre, σ, background, `Area` and `Fwhm`;
  `Fit.exponential` and `Fit.exponentialOnConstant` an `ExponentialFit` with its amplitude, τ,
  constant and `HalfLife`. Each reads its start values off the points, and its fields are typed
  views of one fit's correlated parameters.
- **Peaks found and fitted on a spectrum** (Axym-Labs/marey#76). `Fit.peaks x y width` searches
  the spectrum and fits every peak it finds, and `Fit.peaksAt x y width guesses` fits peaks from
  rough positions read off the graph. `Fit.peaksWith options` does either or both, with `x` ranges
  left out (`PeakOptions.Exclude`, `Range.between`, `below`, `above`) and the background, window
  and threshold chosen. Peaks within three widths of each other are fitted as one group, Gaussians on
  a shared background, in a window moved to them until they settle, so a doublet's parameters keep
  their correlations. Each result is a `PeakFit` (centre, σ, area, FWHM, the group's `CurveFit`,
  where it started and whether it was given or found) or a `PeakFailure`. A failure names the guess
  and why: no peak there, a centre that ran off, a peak lost to a neighbour that was not given, an
  excluded range, too few points. The search filters the points by a Gaussian's second
  derivative, which a straight background passes as zero.
- `Uncertain.counts label unit n`: the bins of a histogram, each its own input with Poisson's √N and
  1 for an empty bin, so a counted peak's budget names the bins it rests on.
- The C# surface has `Uncertainty.FitCurve` (its options as optional arguments), `FitGaussian`,
  `FitGaussianOnLine`, `FitExponential`, `FitExponentialOnConstant`, `FitPeaks`, `FitPeaksAt`,
  `RangeBetween`, `RangeBelow`, `RangeAbove` and `Counts`.
- `examples/gamma-calibration.fsx`: a γ spectrum's peaks, a quadratic energy calibration through
  four of them, and a fifth line's energy with the budget of every channel counted; the guide's
  chapter on uncertainty has the same analysis.

### Changed

- **A morph aligns the starts of closed rings by default** (`MorphOptions.AlignStarts`). A morph between
  closed subpaths written from different points no longer twists on the way. No baseline moved: no
  golden and no guide figure morphed closed paths before. `examples/morph.fsx` turns the alignment off,
  because its twist is what it shows.
- `Storyboard.fadeIn` drops what earlier steps left standing on its key before fading it in, so a
  subtree faded out comes back.
- **What a minor release may add.** Any public record may gain a field, and any public union may
  gain a case unless its doc comment calls it closed; 1.0.0 named the few records and unions that
  could. Code that builds a record from a published value with `with`, and keeps a wildcard case in
  a `match`, is unaffected. `PathSeg` and `TexSeg` are closed. The statement above and
  `docs/compatibility.md` say the same.

### Fixed

- **A unit whose symbol already carries a prefix is not prefixed again.** An axis over
  `U.scaled "keV" 1e3 U.electronvolt` from 511 to 1332 keV was titled `E [kkeV]` over ticks 0.6 …
  1.2. It is now titled `E [MeV]`, as an electronvolt axis over the same energies is, and
  `Chart.withYPrefix Prefix.none` keeps `keV` over 600 … 1200. The same held for `U.parse "kPa"`
  (`kkPa`) and `U.scaled "km" 1e3 U.metre` (`kkm`), and for a quantity written with
  `UnitDisplay.quantity`. A prefix is believed only when the witness's scale is that prefix on the
  unit under it. A symbol that only looks prefixed, or one with a prefix that is not a step of a
  thousand (`cm`), keeps its numbers in the unit as declared. Under `Siunitx` such a unit is now
  spelled as its parts, `\kilo\electronvolt` rather than `\text{keV}`.

## [1.1.0] — 2026-12-02

### Added

- **Dates and times on an axis.** An instant is seconds since 1970-01-01 00:00 UTC:
  `Time.ofDates` makes them from `DateTime`s (a `DateTime` of kind `Unspecified` is UTC, as in
  matplotlib), `Time.ofOffsets` from `DateTimeOffset`s, `Time.inZone zone` from a zone's naive wall
  clocks (a time skipped by summer time moves forward, one read twice is the earlier), and
  `Time.seconds` as raw numbers. `Chart.withXTime zone`, `withYTime` and `withRightYTime` read an
  axis on a calendar in `TimeZone.utc`, `TimeZone.offset (h, m)`, `TimeZone.named "Europe/Berlin"`
  or `TimeZone.local`: `ScaleKind.Time`. Its ticks fall on the zone's midnights, month starts and
  whole hours, by integer arithmetic that is the same under .NET and Node; its labels are concise
  and culture-independent (`27`, `14:00`, `Mar`, `2027`); the zone is in the title's bracket and
  what every tick shares after the label, `t, Mar 2026 [Europe/Berlin]`. `TicksCalendar`,
  `MinorCalendar` and `FormatDate` state calendar ticks and date patterns (`withXTicksCalendar`,
  `withXDateFormat`); `withXTimeDomain` takes two `DateTime`s; `withTopAxisElapsed` and
  `withTopAxisTime` read elapsed time over instants and the other way round. A time axis meets
  only time axes in its own zone, and the refusal names both kinds or zones. The pointer reads an
  instant to the pixel, a live zoom reaches a microsecond, and a shot keeps one title across a pan
  through midnight. C#: `Time.OfDates`, `.WithXTime(TimeZones.Named("Europe/Berlin"))`.
- **Logit and asinh scales.** `Chart.withXLogit` and `withYLogit` (`ScaleKind.Logit`) for
  probabilities, ticked `0.001 0.01 0.1 0.5 0.9 0.99 0.999` and `1−10⁻⁴` past them, read in the
  probability; a dimensioned axis is refused, naming the unit, and values outside (0, 1) are not
  drawn and are counted on the panel. `withXAsinh` and `withYAsinh` (`ScaleKind.Asinh`) for signed
  data over decades, linear near zero and smooth where symlog has a kink, ticked at zero and ±10ᵏ.
  C#: `.WithYLogit()`, `.WithYAsinh(1.0)`.
- **Rasterised layers in vector output.** `Chart.withRasterized dpi` (`Layer.Rasterize`) draws a
  layer as one image inside a vector figure, as matplotlib's `rasterized=True` does: 10⁵
  translucent points are 1.1 MB of PDF, not 16.3 MB, with the axes and text still text. The Skia
  backend's PDF does it; `SkiaBackend.rasterizeMarked` does it for an SVG or TikZ figure in .NET.
  Elsewhere, under Fable included, the layer stays vector. C#: `.WithRasterized(300)`.
- **EPS.** `SkiaBackend.renderEps` and `renderEpsToFile` convert the PDF with Ghostscript, or
  `pdftops` without it (`Eps.ofPdf` in `Marey.Toolchain`); with neither on `PATH` the error names
  both. Fonts stay embedded; transparency is flattened. C#: `EpsRenderer.Render`.
- `examples/lab-log.fsx`: four days of a lab's log across the change to summer time, with a second
  y axis, elapsed hours along the top and a zoom onto one day.
- **The colour axis.** A panel's continuous colour channels are its third axis, `Panel.ColorAxis`,
  drawn as the colorbar, with the x axis's verbs: a norm (`withColorLog`, `withColorSymlog`,
  `withColorPower`, `withColorScaleKind`), stated ticks (`withColorTicksAt`, `withColorTicksEvery`,
  `withColorTicksNamed`), `withColorTickFormat`, `withColorPrefix`, `withColorMinorTicks` and
  `withColorLook`. `withColorCentre` puts a ramp's middle on a value without stretching the bar, and
  `withColorSymmetric` widens the domain about it. `withColorOutside Drop` leaves values beyond the
  domain undrawn instead of clamping them.
- **Colour bins.** `withColorBins` colours by the bin a value falls in between stated edges
  (`ChannelMap.ColorByBins`), exactly, and the bar is one strip per bin, `Uniform` or
  `withColorbarProportional`.
- **The colorbar's own settings,** `Panel.Colorbar`: `withColorbarBelow` lays it under the plot,
  `withColorbarLength` shortens it, `withColorExtend` states its end triangles, and `withColorbar`
  sets the rest. `Chart.shareColor` gives several panels one colour scale and one bar, beside or
  below them; a facet shares its colour scale.
- **Ramps:** `Palette.inferno`, `plasma`, `redBlue` (ColorBrewer's RdBu), `coolWarm` (Moreland's)
  and `cyclic`, Marey's own for phases and angles, with `Palette.isCyclic`.
  `THIRD-PARTY-NOTICES.md` names their sources.
- **Seven marker shapes:** `MarkStar`, `MarkPentagon`, `MarkHexagon`, `MarkTriangleLeft`,
  `MarkTriangleRight`, `MarkVLine` and `MarkHLine`, in every backend.
- **Edges, hollow marks and hatching.** `withEdge` outlines a layer's filled marks in a colour of
  their own, `withHollow` drops their fill, and `withHatch` (`Hatch`, `HatchPattern`) draws lines
  over them clipped to each mark; `hatchByKey` hatches by a category and `hollowByKey` leaves
  every other level open (`ChannelMap.HollowByLevel`). Legend swatches follow.
- **Bars beyond one series.** `Chart.Category.barsBy` (grouped, with `addErrorbarsBy`),
  `Chart.Category.stackedBy`, `Chart.stackArea`, `Chart.horizontal` and `addBarLabels`. `Geom`
  gains `GeomBarOn`, bars each on a baseline of its own.
- **A last-layer verb on any layer.** `Chart.onLayer name f` runs `withEdge`, `withHatch`,
  `addBarLabels` or any other verb that acts on the last layer on the last panel's layer of that
  name, and `Chart.onLayers f` on each of its layers in turn: an edge on every group of grouped
  bars, labels on a group that is not the last, a hatch per part of a stack. A layer the verb adds
  stands just after the one it belongs to; a name that is no layer's is refused, naming the ones
  there are. C#: `.OnLayer("77 K", g => g.WithHatch(hatch))`, `.OnLayers(g => g.WithEdge(…))`.
- **Meshes.** `Chart.meshIn`/`mesh` and `Field.mesh` (matplotlib's `pcolormesh`): a cell between
  stated edges per value, the three counts checked, a NaN cell not drawn; on any axis kind.
- **2-D histograms.** `Chart.hist2dIn`/`hist2d` and `hist2dWith` over `Stat.bin2d`,
  `bin2dWith` and `bin2dEdges` (the last bin closed at its upper edge), an empty bin NaN and so not
  drawn; `Stat.withMinCount` blanks bins below a count; `Chart.withDensity` colours by density in
  `1/(x·y)`.
- **Triangulations.** `TriMesh.delaunay` (exact predicates, the same triangles under .NET and Node,
  a cocircular tie broken by node order), `ofTriangles`, `withoutLongerThan`, `edges` and
  `interpolate`; `Field.tricontours`/`tricontoursAt`, `tribands`/`tribandsWith`,
  `tripcolor`/`tripcolorWith` (flat or smooth) and `triplot`, through `Geom.GeomTri` (new).
- **Images from arrays.** `ScalarGrid.ofPixels` (`a.[row, col]`, `PixelOrigin.Upper` or `Lower`, pixel
  centres half a pixel inside the extent) and `Image.ofRgb`, on .NET; `ScalarGrid.ofPixelRows`
  everywhere, Fable included.
- **Stems, events and spans.** `Chart.stemIn`/`stem`, `addStem` and `withStemBaseline` through
  `Geom.GeomStem` (new): one layer, one legend entry. `Chart.Category.eventsIn`/`events` and
  `spansIn`/`spans`: ticks and bars in rows named by their keys, over a time axis a schedule.
- **Contour labels.** `Field.withContourLabels` writes each level on its line in the level's unit
  (`5 mm`), the line cut under the label; `withContourLabelFormat` writes the numbers another way.
- All of it in both F# modes and from C#.

### Changed

- **A field heatmap on a grid uneven on its axis is drawn as cells** whose edges lie midway between
  the nodes, and its axis ends at the outer nodes; it was resampled to an even grid, which moved
  rows off the depths they stand for. **`Chart.heatmap` over a full lattice is a field heatmap**,
  one raster when even, where it drew a tile per point at the median pitch: `figure-heatmap` moves
  (the same picture).
- **An image Marey encodes is compressed:** a raster in SVG, a TikZ sidecar `.png`. The encoder
  stored its pixels; it now filters each row and deflates them, still in F# and byte for byte the
  same under Fable. A 300 dpi rasterised layer's SVG is about 1/70 of what it was (8.7 MB to
  112 KB); a heatmap's, smaller by a sixth to a third. Every baseline holding an image moves.
- **A symmetric-log axis is ticked at its decades,** 0 and ±10ᵏ past the threshold, written as
  powers of ten with no prefix. It had linear ticks.
- **A value a colour norm cannot place is not drawn,** and is counted as unmapped: a log colour
  channel drew 0 and negative values in its low end colour. A stated colour domain with an end the
  norm cannot place is refused.
- **A colorbar whose stated domain clips the data draws a triangle at the clipped end.** The
  guide's `dipole.svg` and `cylinder-wake.svg` gain theirs.
- **The continuous colour channels of one panel are one scale,** over the union of their domains,
  with one bar. Only the first was keyed before; two dimensions on one panel are now refused.
- **Field bands are drawn as bins** at their levels, and their bar is one strip per band:
  `figure-field-bands.tex` moves.
- **The wire format is version 2** for a scene that uses one of the new marker shapes. A scene
  without them is still written as version 1, byte for byte, and both versions are read.
- New baselines: `figure-color-norms`, `figure-color-centre`, `figure-color-bins`,
  `figure-markers`, `figure-bars` and `figure-contour-labels`; `figure-mesh`, `figure-hist2d`,
  `figure-tri`, `figure-stem`, `figure-events`, `figure-spans` and `figure-image-array`.

### Fixed

- **A box zoom across the seam of a polar panel's turn reads its angles in that turn.** Across
  θ = 0 of a turn from 0 the rim read `7π/4`, `2π`, `9π/4`; it reads `7π/4`, `0`, `π/4`, ticked
  on the turn's own angles on both sides of the seam, and the pointer reads the same. The turn is
  the panel's own angle domain, so one from −π wraps at ±π. A narrower zoom keeps its 1-2-5 ticks,
  written in the turn.
- **A polar wedge titles each axis by the axis.** Under `Coord.polarBetween` turning less than a
  whole turn, `θ` stood below the plot, under the radius's numbers when the radius ran along the
  bottom, and `r` at the plot's left edge, away from its numbers. The radius's title now stands
  beside its numbers, past them, and the angle's outside the rim at its middle; both are upright
  and take no gutter. A zoomed polar sector is a wedge too. A whole turn keeps its titles below
  and to the left.

## [1.0.0] — 2026-11-23

The first stable release. Its notes, and the history before it back to 0.1.0-rc.1, are in the
[changelog at `v1.0.0`](https://github.com/Axym-Labs/marey/blob/v1.0.0/CHANGELOG.md).

[Unreleased]: https://github.com/Axym-Labs/marey/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/Axym-Labs/marey/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/Axym-Labs/marey/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/Axym-Labs/marey/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/Axym-Labs/marey/releases/tag/v1.0.0
