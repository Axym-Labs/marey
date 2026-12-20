# Examples

Twenty-seven standalone scripts, one notebook, and one browser app. Start with
[`reel.fsx`](reel.fsx) if you want to see what the library does before reading how, or with
[`free-fall.fsx`](free-fall.fsx) if you would rather read the smallest complete thing first.

Each file is standalone. Run one with:

```
dotnet fsi examples/free-fall.fsx
```

Each script writes its figure into the working directory. The `#r "nuget: …"` lines at the top
resolve from nuget.org, so nothing needs to be built first. The notebook, `interact.dib`, opens in
Verso with the Marey extension installed; its figure is live in Verso 1.2.3 or newer, and
static anywhere else.

| Example | What it shows |
|---|---|
| [`free-fall.fsx`](free-fall.fsx) | The smallest complete figure. Both axis titles, the tick values and the scale are derived from two unit witnesses, and nothing is configured. |
| [`wave-packet.fsx`](wave-packet.fsx) | Prefix selection: data spanning ±15 mm and ±50 kPa labels itself in millimetres and kilopascals. Renders to SVG and to a `tikzpicture` for LaTeX. |
| [`oscillator.fsx`](oscillator.fsx) | The usual scientific figure, with a model curve, measured points, error bars and a legend. Synthetic data, seeded so the output is reproducible. |
| [`bandgaps.fsx`](bandgaps.fsx) | Grouped bars with error bars, hatched and outlined for a page printed in grey, beside a stacked horizontal budget. Three semiconductors' band gaps at two temperatures stand side by side in each material's band, and a group that lacked a material would leave its slot empty. |
| [`paper-figure.fsx`](paper-figure.fsx) | The last ten minutes of a figure for a paper, done by the library, as one figure. A fit sits over its residuals and shares their time axis, three to one in height, with a rule at zero that moves neither axis. Beside them, spanning both rows, is a spectrum with its lines marked by arrows, ticks every 50 nm stated in metres and written in nanometres, minor ticks, a shaded passband, photon energy along the top and the legend outside. The panels are lettered in reading order, under `Theme.publication`. |
| [`co2-record.fsx`](co2-record.fsx) | Real measurements with real uncertainties, and where the units story stops: a mole fraction in ppm is dimensionless, so the label is written by hand. |
| [`lab-log.fsx`](lab-log.fsx) | Dates on an axis: four days of a lab's temperature and humidity, logged in Berlin's wall clock across the change to summer time. The naive times are read in their zone, the axis is ticked at local midnights with the 29th an hour short, elapsed hours run along the top, and a zoom onto one day ticks its hours. |
| [`temperature-anomaly.fsx`](temperature-anomaly.fsx) | Real data in kelvin, and why an anomaly is **not** degrees Celsius. No compiler can catch that units error, since both witnesses share a dimension. |
| [`shaped-text.fsx`](shaped-text.fsx) | The same figure arranged by two text measurers and drawn by the same renderer, so the only difference in the two PNGs is what measuring text properly does to a layout. Also the vector PDF, and which font the machine actually resolved. |
| [`morph.fsx`](morph.fsx) | Path morphing, and the two things that decide how a shape moves: where a closed ring starts, which the morph aligns unless told not to (this script tells it not to, to show the twist), and subpaths pairing by index. Writes a filmstrip that shows both. |
| [`storyboard.fsx`](storyboard.fsx) | The `scene` block: a figure drawn, morphed and zoomed at once, then one mark picked out by name. Writes a six-frame filmstrip, and checks that the panel holds still across all of it while the data moves. |
| [`draw-on.fsx`](draw-on.fsx) | A figure drawn on: a measured step response arriving in time, its model drawn over it and the residual bars growing below, staggered, then the whole faded out. Writes a six-frame filmstrip, and checks that the line is drawn in data order and that the frame after the reveal is the figure itself. |
| [`incline.fsx`](incline.fsx) | A free-body diagram on a canvas in metres: a block on a slope, its weight, normal force and friction as vectors in newtons with labels kept beside them, a ground mark and an angle mark. The parts are staged hidden and brought on one by one, then the block slides with its forces and labels while a dot follows its position on a plot beside it. Prints the storyboard's outline, writes a six-frame filmstrip, and checks the slide against constant acceleration. |
| [`derivation.fsx`](derivation.fsx) | An RC circuit's charging law derived in three steps, its terms named as parts of the formula: written on, then each step morphed into the next, every term that both steps name moving into its new place and the rest fading. Beside it the charging curve is drawn on and the time constant marked by a dimension line. Typeset by `TexTypesetter` where LaTeX and dvisvgm are installed, plain text elsewhere. Prints the outline and writes a five-frame strip. |
| [`frames.fsx`](frames.fsx) | Rendering an animation is one `map` over the frame times. Because an animation is a pure function of time, three things follow, and the script checks each. A frame rendered alone is the frame rendered in sequence, a concurrent render is the serial one, and the measuring is bounded by the distinct strings in the shot rather than by the frames. |
| [`warming-rate.fsx`](warming-rate.fsx) | The encoding block on a real table: x, y and a colour declared in one place, a fitted trend, and the same record faceted into one panel per era. The fitted slope is a `float<K/yr>`, a warming rate typed as one. |
| [`video.fsx`](video.fsx) | From a storyboard to an `.mp4`, by shelling out to `ffmpeg`. The frame sequence is the product and the mux is a convenience over it, so a machine with no encoder still writes every frame and says so. Reads the container back rather than trusting the exit code. |
| [`fields.fsx`](fields.fsx) | Two line charges, drawn every way `Marey.Fields` draws a field: the potential and its equipotentials, field lines over filled bands, a quiver with its key, and line-integral convolution. The field comes out in V/m and its divergence in V/m², and the script checks Gauss's law on the grid. |
| [`dipole.fsx`](dipole.fsx) | A field in motion: a rotating dipole's potential, equipotentials and field lines, recomputed every frame and encoded to `.mp4`. The panel and the colour scale stay put while the field turns, and the script checks that every frame has the same labels. |
| [`pendulum.fsx`](pendulum.fsx) | A phase space with a different unit on each axis, radians and radians per second. The fixed points are found and classified, with eigenvalues in s⁻¹: centres hanging down, saddles standing up, stable foci once there is friction. Also checks Liouville's theorem on the grid: the flow's divergence is zero, then minus the friction. |
| [`pendulum-uncertainty.fsx`](pendulum-uncertainty.fsx) | g from a pendulum with its uncertainty, as a lab report computes it. Readings, a tape's resolution and a stopwatch certificate go in, and g comes out with its budget and expanded uncertainty. A weighted fit of T² against L sits over its residuals, and a Monte Carlo check covers the release height, whose first-order interval goes below the bob's lowest point. |
| [`gamma-calibration.fsx`](gamma-calibration.fsx) | A γ spectrum of 1024 channels, each counted with Poisson's uncertainty. Four known lines are fitted as Gaussians on a background, a quadratic energy calibration goes through their centres, and a fifth line comes out with its energy and the budget of every channel behind it. Then the ⁶⁰Co pair is fitted again as one model of two peaks on one background. |
| [`integrators.fsx`](integrators.fsx) | Forward Euler, RK4 and velocity Verlet on one oscillator for 100 periods, and the energy each gains or loses, in joules. Euler's grows exponentially, RK4's falls steadily, Verlet's stays in a band. The acceleration is typed in m/s², and each claim is checked. |
| [`heat.fsx`](heat.fsx) | Heat in a steel plate, stepped by Crank–Nicolson at eight times the explicit scheme's limit, which forward Euler refuses with both numbers. The temperature is in kelvin and the diffusivity in m²/s, so the limit is a time. A film with one colour scale throughout, and the same trajectory under a time control as a live figure. |
| [`double-gyre.fsx`](double-gyre.fsx) | A field that changes in time and what it carries: the instantaneous streamlines, three pathlines and a streak released from one point, as a film. In a steady field the three would coincide; here the streak folds into the gyres. Checks that nothing crosses the walls and that a small triangle keeps its area. |
| [`fluid.fsx`](fluid.fsx) | Warm air rising in a closed box, by Stam's stable fluids on a staggered grid, with the heat carried as a dye in kelvin and a buoyancy per kelvin. The warm air pools under the ceiling and its lower edge descends as the box fills. It runs on the GPU when there is one and prints the CPU and GPU step times. The script checks that the flow stays divergence-free, the air rises, nothing crosses the walls, and the GPU agrees with the CPU. |
| [`cylinder.fsx`](cylinder.fsx) | Flow past a cylinder at a Reynolds number of 100 by lattice Boltzmann, where the wake sheds vortices from either side in turn. It is drawn as its vorticity with LIC laid over it at partial opacity, and the LIC is convolved on the GPU when the figure is compiled with its measurer. Also a film of the vortex street. Checks the Strouhal number, and the GPU against the CPU. |
| [`double-pendulum.fsx`](double-pendulum.fsx) | A chaotic system, three ways: the first arm's path over a single pendulum's phase portrait, a Poincaré section of the second arm each time the first swings through the vertical, and a film of the pendulum. The state is a record of angles and rates stepped through a `Tangent`. A start a nanoradian away is a different pendulum within half a minute, which is also why a browser gives a different one. |
| [`interact.dib`](interact.dib) | **A live figure**, in a notebook. Two line charges with a slider over the charge per length, typed `float<C/m>` and labelled `2 nC·m⁻¹`, a slider over their separation and a choice of mark. Drag to zoom onto a charge and the axes and the readout change to millimetres. A recorder keeps what the reader did and replays it as a film. |
| [`reel.fsx`](reel.fsx) | **The demo reel.** The whole library in one shot: unit witnesses, a storyboard that is a value, one arrangement for the whole shot so the panel holds still, a mark addressed by its row, TeX-set axis titles on the poster, a flipbook that plays in a browser with no encoder installed, and an `.mp4` at the end. Written for somebody who has read none of the rest. |

[`web/`](web/) is a page that compiles and draws its figures in the browser, through Fable and
`Marey.Backend.Web`: two sliders over a damped oscillation, and a cloud of up to a million points
drawn by WebGL2. Its README says how to build and serve it. It is compiled in CI and not run, since
running it takes a browser.

## The data

`data/` holds two committed datasets, both works of the US Government and not subject to
copyright. They are committed rather than downloaded so that running an example needs no network
and gives the same figure every time.

- `co2-mauna-loa.csv`, the NOAA Global Monitoring Laboratory's annual mean CO₂ at Mauna Loa. It
  keeps NOAA's own header, including the note about the 2022–23 eruption.
- `gistemp-annual.csv`, the land-ocean index of the NASA GISS Surface Temperature Analysis
  (GISTEMP v4).

## Tested

`tests/Marey.Tests/ExampleTests.fs` runs every file here on each `dotnet test` (the notebook as its
F# cells in order), against the working tree rather than the published packages. It fails if a
script does not compile, writes no figure, or **prints a `false`**. The printed booleans are claims about the library, so a false one means
either the example is wrong or the library has moved under it.
