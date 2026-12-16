namespace Marey

open System

/// **Why a fit of a curve stopped short of an answer.** A fit that fails says which of these, and
/// never returns parameters it did not find. Parameters are numbered from zero, as the model's
/// array is.
[<RequireQualifiedAccess>]
type FitFailure =
    /// Steps were still being taken after `CurveOptions.MaxIterations`: how many, the parameters
    /// and χ² where the search stopped.
    | NoConvergence of iterations: int * parameters: float[] * chiSquared: float
    /// JᵀWJ is singular where the search ended: at these x values these parameters cannot be told
    /// apart, or one of them changes nothing.
    | Singular of parameters: int[]
    /// A parameter ended at one of its bounds, where its uncertainty is not a standard deviation.
    | AtBound of parameter: int * bound: float
    /// The model was not a finite number at this point (numbered from zero) at the start values.
    | NotFinite of point: int * parameters: float[]

/// What `Fit.curve` throws where `Fit.curveWith` would return an error: the failure, with a message
/// that names the parameters.
type FitFailedException(failure: FitFailure, message: string) =
    inherit Exception(message)
    member _.Failure = failure

/// The least-squares arithmetic behind `Fit`, on numbers: one point's coordinates in the axis's
/// unit, the normal equations, and each coefficient's sensitivity to every point.
module internal LeastSquares =

    /// One coordinate of one point as the fit reads it, in the axis's unit: the value, its
    /// standard uncertainty, and its inputs with their contributions.
    type Coordinate =
        { Value: float
          Standard: float
          Inputs: Input[]
          Parts: float[] }

    /// The values in the first unit anyone stated, as a chart reads them, and that unit.
    let coordinates (values: Uncertain<'u>[]) : U<'u> * Coordinate[] =
        let unit =
            values
            |> Array.tryFind (fun x -> x.Unit.Stated)
            |> Option.map (fun x -> x.Unit)
            |> Option.defaultWith Parts.unstated

        let read (x: Uncertain<'u>) =
            let struct (v, k) = Parts.aligned unit x.Unit x.Value

            { Value = float v
              Standard = k * float x.Uncertainty
              Inputs = x.Inputs
              Parts = Parts.scale k x.Parts }

        unit, Array.map read values

    let private dot (a: float[]) (b: float[]) =
        let mutable s = 0.0

        for i in 0 .. a.Length - 1 do
            s <- s + a.[i] * b.[i]

        s

    let private times (m: float[][]) (v: float[]) : float[] = Array.map (fun row -> dot row v) m

    /// The inverse of a symmetric positive definite matrix by Gauss–Jordan elimination with
    /// partial pivoting, or, where it is singular to working precision, the first column that
    /// depends on the ones before it.
    let inverseOrColumn (m: float[][]) : Result<float[][], int> =
        let p = m.Length
        let a = Array.init p (fun i -> Array.append (Array.copy m.[i]) (Array.init p (fun j -> if i = j then 1.0 else 0.0)))
        let size = m |> Array.map (Array.map abs >> Array.max) |> Array.max
        let mutable regular = size > 0.0
        let mutable c = 0

        while regular && c < p do
            let mutable pivot = c

            for r in c + 1 .. p - 1 do
                if abs a.[r].[c] > abs a.[pivot].[c] then
                    pivot <- r

            if abs a.[pivot].[c] <= 1e-12 * size then
                regular <- false
            else
                let row = a.[pivot]
                a.[pivot] <- a.[c]
                a.[c] <- row
                let lead = row.[c]

                for j in 0 .. 2 * p - 1 do
                    row.[j] <- row.[j] / lead

                for r in 0 .. p - 1 do
                    if r <> c then
                        let k = a.[r].[c]

                        if k <> 0.0 then
                            for j in 0 .. 2 * p - 1 do
                                a.[r].[j] <- a.[r].[j] - k * row.[j]

                c <- c + 1

        if regular then Ok(Array.init p (fun i -> Array.sub a.[i] p p)) else Error c

    /// The inverse of a symmetric positive definite matrix, or `None` where it is singular to
    /// working precision.
    let invert (m: float[][]) : float[][] option =
        match inverseOrColumn m with
        | Ok inverse -> Some inverse
        | Error _ -> None

    /// Inputs and contributions gathered from many points into one value's, summed by input.
    let gather (pairs: (Input * float) list) : struct (Input[] * float[]) =
        // A stable sort, so the sums are taken in one order on every platform.
        let sorted = pairs |> List.sortBy (fun (input, _) -> input.Id)
        let inputs = ResizeArray<Input>()
        let parts = ResizeArray<float>()

        for input, part in sorted do
            if inputs.Count > 0 && inputs.[inputs.Count - 1].Id = input.Id then
                parts.[parts.Count - 1] <- parts.[parts.Count - 1] + part
            else
                inputs.Add input
                parts.Add part

        struct (inputs.ToArray(), parts.ToArray())

    type Solution =
        { Coefficients: float[]
          /// Each coefficient's inputs and contributions.
          Parts: struct (Input[] * float[])[]
          Points: int
          Dof: int
          ChiSquared: float
          Scatter: float
          FromScatter: bool }

    /// The points a fit of `count` parameters can take: as many x values as y values, at least
    /// `count` of them, and every one a finite number.
    let check (what: string) (count: int) (xs: Coordinate[]) (ys: Coordinate[]) =
        let n = xs.Length

        if ys.Length <> n then
            invalidArg "y" (sprintf "Marey: %d x values and %d y values." n ys.Length)

        if n < count then
            invalidArg "y" (sprintf "Marey: %s has %d parameters and needs as many points, and has %d." what count n)

        for i in 0 .. n - 1 do
            let finite (v: float) = not (Double.IsNaN v || Double.IsInfinity v)

            if not (finite xs.[i].Value && finite ys.[i].Value) then
                invalidArg "y" (sprintf "Marey: point %d is not a finite number, and a fit drops nothing silently." (i + 1))

    /// Whether the fit takes its uncertainty from the scatter, given each point's effective
    /// variance at the first estimate: where every point has none. A mixture is refused.
    let fromScatter (what: string) (variances: float[]) : bool =
        let none = Array.forall (fun v -> v = 0.0) variances

        match Array.tryFindIndex (fun v -> v = 0.0) variances with
        | Some i when not none ->
            invalidArg
                "y"
                (sprintf
                    "Marey: point %d has no uncertainty and others have one, so it would weigh infinitely in %s. Give every point an uncertainty, or none, and the fit takes it from the scatter."
                    (i + 1)
                    what)
        | _ -> ()

        none

    /// The uncertainties of a fit found at the parameters `a`, from its linearisation there.
    /// `rows.[i]` is ∂f/∂aⱼ at xᵢ, the basis for a fit linear in its coefficients and the Jacobian
    /// for one that is not; `rowSlope i` is that row's derivative along x and `curveSlope i` the
    /// curve's, both asked only where xᵢ is uncertain. `inverse` is (JᵀWJ)⁻¹ at the weights `w`,
    /// and `fitted.[i]` the curve at xᵢ.
    ///
    /// Every parameter is, to first order, linear in the y values and the x values about the
    /// solution, and those sensitivities carry each point's inputs into it. Where no point has an
    /// uncertainty, their uncertainty is the scatter about the curve, a type A evaluation with
    /// n − p degrees of freedom shared by every point (GUM H.3).
    let propagate
        (what: string)
        (xUnit: IUnit)
        (yUnit: IUnit)
        (xs: Coordinate[])
        (ys: Coordinate[])
        (a: float[])
        (rows: float[][])
        (rowSlope: int -> float[])
        (curveSlope: int -> float)
        (inverse: float[][])
        (w: float[])
        (fromScatter: bool)
        (fitted: float[])
        : Solution =
        let n = xs.Length
        let count = a.Length
        let residuals = Array.init n (fun i -> ys.[i].Value - fitted.[i])
        let dof = n - count

        if fromScatter && dof < 1 then
            invalidArg
                "y"
                (sprintf "Marey: these points have no uncertainty, so %s takes it from their scatter, which needs more points than its %d parameters." what count)

        let scatter =
            if dof < 1 then nan else sqrt (Array.sumBy (fun r -> r * r) residuals / float dof)

        // One estimate of the scatter stands behind every point's uncertainty, so the points'
        // inputs share its degrees of freedom.
        let scatterInputs =
            if not fromScatter then
                [||]
            else
                // A point is named by its x as well as its place, so a budget row reads as the
                // point it is without counting along the data.
                let at (x: float) =
                    let number = sprintf "%g" x
                    if xUnit.Stated && xUnit.Symbol <> "" then number + " " + xUnit.Symbol else number

                let inputs =
                    Array.init n (fun i ->
                        let name = sprintf "Scatter about %s, point %d (x = %s)" what (i + 1) (at xs.[i].Value)
                        Input(Parts.nextId (), name, 0.0, scatter, float dof, InputKind.TypeA, Distribution.StudentT, yUnit))

                let pool = Parts.nextId ()

                for input in inputs do
                    input.Pool <- pool

                inputs

        let parts =
            Array.init count (fun j ->
                [ for i in 0 .. n - 1 do
                      // ∂a/∂yᵢ = wᵢ M⁻¹ Jᵢ.
                      let dy = w.[i] * (times inverse rows.[i]).[j]

                      for k in 0 .. ys.[i].Inputs.Length - 1 do
                          yield ys.[i].Inputs.[k], dy * ys.[i].Parts.[k]

                      if fromScatter then
                          yield scatterInputs.[i], dy * scatter

                      // ∂a/∂xᵢ = wᵢ M⁻¹ (∂Jᵢ/∂x rᵢ − Jᵢ m(xᵢ)), from the normal equations at
                      // fixed weights; the second term is a shift along y by the curve's slope.
                      if xs.[i].Standard > 0.0 then
                          let df = rowSlope i
                          let m = curveSlope i
                          let g = Array.init count (fun k -> df.[k] * residuals.[i] - rows.[i].[k] * m)
                          let dx = w.[i] * (times inverse g).[j]

                          for k in 0 .. xs.[i].Inputs.Length - 1 do
                              yield xs.[i].Inputs.[k], dx * xs.[i].Parts.[k] ]
                |> gather)

        { Coefficients = a
          Parts = parts
          Points = n
          Dof = dof
          ChiSquared = (if fromScatter then nan else Array.fold (+) 0.0 (Array.init n (fun i -> w.[i] * residuals.[i] * residuals.[i])))
          Scatter = scatter
          FromScatter = fromScatter }

    /// A fit of `Σ aⱼ fⱼ(x)` to the points. `basis x` gives each fⱼ(x), and `slope x h` each
    /// fⱼ′(x), taken over ± h where it has to be differenced; it is asked only at an x with an
    /// uncertainty, which `h` is.
    ///
    /// The points are weighted by 1/u², with u² the effective variance u(y)² + (f′(x) u(x))², and
    /// the weights are refined with the curve until the coefficients settle; `propagate` then
    /// carries the points' inputs into the coefficients.
    let solve
        (what: string)
        (count: int)
        (basis: float -> float[])
        (slope: float -> float -> float[])
        (xUnit: IUnit)
        (yUnit: IUnit)
        (xs: Coordinate[])
        (ys: Coordinate[])
        : Solution =
        check what count xs ys
        let n = xs.Length
        let f = xs |> Array.map (fun x -> basis x.Value)

        let solveWith (w: float[]) =
            let m = Array.init count (fun j -> Array.init count (fun k -> Array.fold (+) 0.0 (Array.init n (fun i -> w.[i] * f.[i].[j] * f.[i].[k]))))
            let v = Array.init count (fun j -> Array.fold (+) 0.0 (Array.init n (fun i -> w.[i] * f.[i].[j] * ys.[i].Value)))

            match invert m with
            | Some inverse -> times inverse v, inverse
            | None ->
                invalidArg
                    "x"
                    (sprintf "Marey: %s cannot be fitted to these points: at these x values its terms cannot be told apart (for a line, x does not vary)." what)

        let curveSlope (a: float[]) (i: int) =
            if xs.[i].Standard > 0.0 then dot (slope xs.[i].Value xs.[i].Standard) a else 0.0

        let variances (a: float[]) =
            Array.init n (fun i ->
                let m = curveSlope a i
                ys.[i].Standard * ys.[i].Standard + m * m * xs.[i].Standard * xs.[i].Standard)

        let a0, inverse0 = solveWith (Array.create n 1.0)
        let v0 = variances a0
        let fromScatter = fromScatter what v0

        let a, inverse, w =
            if fromScatter then
                a0, inverse0, Array.create n 1.0
            else
                let anyX = xs |> Array.exists (fun x -> x.Standard > 0.0)
                let mutable w = Array.map (fun v -> 1.0 / v) v0
                let mutable a, inverse = solveWith w
                let mutable go = anyX
                let mutable rounds = 0

                // With an uncertain x the weights hang on the curve's slope, and the slope on the
                // weights: refined until the coefficients stop moving.
                while go do
                    w <- Array.map (fun v -> 1.0 / v) (variances a)
                    let next, nextInverse = solveWith w
                    let size = next |> Array.map abs |> Array.max
                    let moved = Array.map2 (fun p q -> abs (p - q)) next a |> Array.max
                    a <- next
                    inverse <- nextInverse
                    rounds <- rounds + 1
                    go <- moved > 1e-14 * max size 1e-300 && rounds < 200

                a, inverse, w

        let rowSlope i = slope xs.[i].Value xs.[i].Standard
        let fitted = Array.init n (fun i -> dot f.[i] a)
        propagate what xUnit yUnit xs ys a f rowSlope (fun i -> dot (rowSlope i) a) inverse w fromScatter fitted

    /// How a search runs: each parameter's bounds (−∞ and ∞ where it has none), the size it
    /// differences over where it is zero, the most steps it takes, and the relative step below
    /// which it has converged.
    type Search =
        { Lower: float[]
          Upper: float[]
          Scale: float[]
          MaxIterations: int
          Tolerance: float }

    /// Where a search ended: the parameters, the model's gradient in them at each point (the
    /// Jacobian's rows), (JᵀWJ)⁻¹ there, χ² and the steps taken.
    type Minimum =
        { Parameters: float[]
          Jacobian: float[][]
          Inverse: float[][]
          ChiSquared: float
          Iterations: int }

    /// The search a fit runs unless told otherwise: no bounds, each parameter differenced over its
    /// own size, a thousand steps at most, converged at a relative step of 10⁻¹⁰.
    let search (count: int) : Search =
        { Lower = Array.create count Double.NegativeInfinity
          Upper = Array.create count Double.PositiveInfinity
          Scale = Array.zeroCreate count
          MaxIterations = 1000
          Tolerance = 1e-10 }

    let private finite (v: float) = not (Double.IsNaN v || Double.IsInfinity v)

    /// The model's gradient in its parameters at `x`: `gradient` where there is one, else each
    /// ∂f/∂pⱼ as a central difference over 10⁻⁶ of the parameter's size, one-sided where a bound
    /// is nearer than that.
    let gradientAt
        (model: float[] -> float -> float)
        (gradient: (float[] -> float -> float[]) option)
        (search: Search)
        (p: float[])
        (x: float)
        : float[] =
        match gradient with
        | Some g -> g p x
        | None ->
            Array.init p.Length (fun j ->
                let size = if p.[j] <> 0.0 then max (abs p.[j]) search.Scale.[j] else search.Scale.[j]
                let h = 1e-6 * (if size > 0.0 then size else 1.0)
                let up = if p.[j] + h <= search.Upper.[j] then h else 0.0
                let down = if p.[j] - h >= search.Lower.[j] then h else 0.0
                let up, down = if up + down = 0.0 then h, h else up, down

                let at (d: float) =
                    let q = Array.copy p
                    q.[j] <- p.[j] + d
                    model q x

                (at up - at (-down)) / (up + down))

    /// **The minimum of χ² = Σ wᵢ (yᵢ − f(p, xᵢ))²** by Levenberg–Marquardt, from `p0`, at fixed
    /// weights. Each step solves (JᵀWJ + λ diag JᵀWJ) δ = JᵀW r, taken in parameters scaled to make
    /// that diagonal one, so parameters of very different sizes are treated alike; a step that
    /// lowers χ² is taken and λ divided by ten, one that does not is refused and λ multiplied by
    /// ten. A step is clipped to the bounds. The search has converged when a step moves no
    /// parameter by more than `Tolerance` of itself, or when no step, however damped, lowers χ²,
    /// which is a minimum to working precision.
    let minimise
        (model: float[] -> float -> float)
        (gradient: (float[] -> float -> float[]) option)
        (search: Search)
        (xs: float[])
        (ys: float[])
        (w: float[])
        (p0: float[])
        : Result<Minimum, FitFailure> =
        let n = xs.Length
        let count = p0.Length

        for k in 0 .. count - 1 do
            if not (search.Lower.[k] <= p0.[k] && p0.[k] <= search.Upper.[k]) then
                invalidArg
                    "start"
                    (sprintf "Marey: parameter %d starts at %g, outside its bounds [%g, %g]." (k + 1) p0.[k] search.Lower.[k] search.Upper.[k])

        let residuals (p: float[]) : Result<float[], int> =
            let r = Array.zeroCreate n
            let mutable bad = -1

            for i in 0 .. n - 1 do
                let v = model p xs.[i]

                if finite v then r.[i] <- ys.[i] - v
                elif bad < 0 then bad <- i

            if bad < 0 then Ok r else Error bad

        let chiSquared (r: float[]) =
            let mutable s = 0.0

            for i in 0 .. n - 1 do
                s <- s + w.[i] * r.[i] * r.[i]

            s

        // JᵀWJ and JᵀW r at p.
        let normal (p: float[]) (r: float[]) =
            let j = Array.init n (fun i -> gradientAt model gradient search p xs.[i])
            let a = Array.init count (fun _ -> Array.zeroCreate<float> count)
            let g = Array.zeroCreate<float> count

            for i in 0 .. n - 1 do
                let row = j.[i]

                for k in 0 .. count - 1 do
                    g.[k] <- g.[k] + w.[i] * row.[k] * r.[i]

                    for l in 0 .. count - 1 do
                        a.[k].[l] <- a.[k].[l] + w.[i] * row.[k] * row.[l]

            j, a, g

        // The diagonal that scales the parameters. A parameter that moves nothing here has a
        // zero column; during the search it is left where it is (its scale one, its gradient
        // zero), and at the end it is reported as one the points cannot determine.
        let scaled (a: float[][]) (lambda: float) : float[] * float[][] =
            let d = Array.init count (fun k -> if a.[k].[k] > 0.0 then sqrt a.[k].[k] else 1.0)
            let m = Array.init count (fun k -> Array.init count (fun l -> a.[k].[l] / (d.[k] * d.[l]) + (if k = l then lambda else 0.0)))
            d, m

        let clip (p: float[]) = Array.init count (fun k -> min search.Upper.[k] (max search.Lower.[k] p.[k]))

        match residuals p0 with
        | Error i -> Error(FitFailure.NotFinite(i, Array.copy p0))
        | Ok r0 ->
            let mutable p = Array.copy p0
            let mutable r = r0
            let mutable chi2 = chiSquared r0
            let j0, a0, g0 = normal p r
            let mutable jac = j0
            let mutable a = a0
            let mutable g = g0
            // λ is updated by the gain ratio ρ, χ²'s fall over the fall the linearisation
            // predicted (Nielsen 1999; Madsen, Nielsen and Tingleff 2004, 3.2): a step that
            // falls as predicted shrinks λ by up to three, one that rises grows it, faster each
            // time in a row.
            let mutable lambda = 1e-3
            let mutable nu = 2.0
            let mutable iterations = 0
            let mutable outcome: Result<unit, FitFailure> option = None

            let refuse () =
                lambda <- lambda * nu
                nu <- 2.0 * nu
                if lambda > 1e16 then outcome <- Some(Ok())

            // A parameter on a bound that χ² would push it past is held there for the step, so the
            // others take the best step without it rather than one clipped after the fact.
            let held () =
                Array.init count (fun k ->
                    (p.[k] = search.Upper.[k] && g.[k] > 0.0) || (p.[k] = search.Lower.[k] && g.[k] < 0.0))

            // The step at damping λ, or `None` where the damped matrix is singular.
            let stepAt (lambda: float) =
                let d, m = scaled a lambda
                let fixedHere = held ()

                for k in 0 .. count - 1 do
                    if fixedHere.[k] then
                        for l in 0 .. count - 1 do
                            m.[k].[l] <- 0.0
                            m.[l].[k] <- 0.0

                        m.[k].[k] <- 1.0

                match inverseOrColumn m with
                | Error _ -> None
                | Ok inverse ->
                    let gs = Array.init count (fun k -> if fixedHere.[k] then 0.0 else g.[k] / d.[k])
                    let step = Array.init count (fun k -> dot inverse.[k] gs / d.[k])
                    let trial = clip (Array.map2 (+) p step)
                    Some(d, trial, Array.map2 (-) trial p)

            let take (trial: float[]) (rt: float[]) (ct: float) =
                p <- trial
                r <- rt
                chi2 <- ct
                let nj, na, ng = normal p r
                jac <- nj
                a <- na
                g <- ng
                iterations <- iterations + 1

            let relative (taken: float[]) (trial: float[]) =
                Array.init count (fun k -> abs taken.[k] / max (abs trial.[k]) 1e-300) |> Array.max

            while outcome.IsNone do
                match stepAt lambda with
                // Damped, the matrix is singular only where two parameters' columns cannot be
                // separated at working precision; more damping separates them.
                | None -> refuse ()
                | Some(d, trial, taken) ->
                    // The fall the linearisation predicts for the step taken: δᵀg + λ δᵀ D δ.
                    let predicted = Array.init count (fun k -> taken.[k] * (g.[k] + lambda * d.[k] * d.[k] * taken.[k])) |> Array.sum

                    let lower =
                        match residuals trial with
                        | Ok rt ->
                            let ct = chiSquared rt
                            if ct < chi2 && predicted > 0.0 then Some(rt, ct) else None
                        | Error _ -> None

                    match lower with
                    | Some(rt, ct) ->
                        let rho = (chi2 - ct) / predicted
                        let moved = relative taken trial
                        take trial rt ct
                        lambda <- max (lambda * max (1.0 / 3.0) (1.0 - (2.0 * rho - 1.0) ** 3.0)) 1e-15
                        nu <- 2.0

                        if moved <= search.Tolerance then outcome <- Some(Ok())
                        elif iterations >= search.MaxIterations then
                            outcome <- Some(Error(FitFailure.NoConvergence(iterations, Array.copy p, chi2)))
                    | None -> refuse ()

            // Converged, the damping has left the last steps a little short. A few undamped
            // Gauss–Newton steps, each taken only where χ² does not rise but by rounding, finish
            // the descent: one
            // makes a model linear in its parameters exact.
            if outcome = Some(Ok()) then
                let mutable polishing = 0

                while polishing < 5 do
                    polishing <- polishing + 1

                    match stepAt 0.0 with
                    | None -> polishing <- 5
                    | Some(_, trial, taken) ->
                        // At the minimum χ² cannot fall measurably, so a step is taken that
                        // raises it by no more than rounding.
                        match residuals trial with
                        | Ok rt when chiSquared rt <= chi2 * (1.0 + 1e-13) ->
                            let moved = relative taken trial
                            take trial rt (chiSquared rt)
                            if moved <= 1e-15 then polishing <- 5
                        | _ -> polishing <- 5

            match outcome with
            | Some(Error stop) -> Error stop
            | _ ->
                let atBound =
                    [| 0 .. count - 1 |]
                    |> Array.tryPick (fun k ->
                        if p.[k] = search.Lower.[k] then Some(k, search.Lower.[k])
                        elif p.[k] = search.Upper.[k] then Some(k, search.Upper.[k])
                        else None)

                match atBound with
                | Some(k, bound) -> Error(FitFailure.AtBound(k, bound))
                | None ->
                    match Array.tryFindIndex (fun k -> not (a.[k].[k] > 0.0)) [| 0 .. count - 1 |] with
                    | Some k -> Error(FitFailure.Singular [| k |])
                    | None ->
                        let d, m = scaled a 0.0

                        match inverseOrColumn m with
                        | Error k -> Error(FitFailure.Singular [| 0 .. k |])
                        | Ok inverse ->
                            Ok
                                { Parameters = p
                                  Jacobian = jac
                                  Inverse = Array.init count (fun k -> Array.init count (fun l -> inverse.[k].[l] / (d.[k] * d.[l])))
                                  ChiSquared = chi2
                                  Iterations = iterations }

    let range (xs: Coordinate[]) : float * float =
        let values = xs |> Array.map (fun x -> x.Value)
        Array.min values, Array.max values

/// What a chart asks of a fitted curve. `LineFit` and `LinearFit` are both; the members have
/// names of their own because a record's fields and an interface's members share one namespace
/// in JavaScript.
type IFittedCurve<[<Measure>] 'ux, [<Measure>] 'uy> =
    /// The curve at an x, with its uncertainty.
    abstract ValueAt: float<'ux> -> Uncertain<'uy>
    /// The smallest and the largest x fitted.
    abstract Span: float<'ux> * float<'ux>
    abstract XWitness: U<'ux>
    abstract YWitness: U<'uy>

/// **A straight line fitted to uncertain points**, `y = Intercept + Slope · (x − Origin)`. The
/// slope and the intercept are uncertain values whose inputs are the points' own, so anything
/// computed from both (`fit.At x`, a ratio, a root) carries their correlation without a
/// covariance matrix being written down.
[<NoEquality; NoComparison>]
type LineFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { /// The line's value at `Origin`.
      Intercept: Uncertain<'uy>
      Slope: Uncertain<'uy / 'ux>
      /// Where the intercept is read: zero unless `Fit.lineAbout` says otherwise.
      Origin: float<'ux>
      XUnit: U<'ux>
      YUnit: U<'uy>
      Points: int
      /// The degrees of freedom of the residuals, n − 2.
      Dof: int
      /// χ² = Σ (rᵢ/uᵢ)², the residuals weighed by the points' uncertainties. Not a number where
      /// the points had none and the fit took their uncertainty from the scatter.
      ChiSquared: float
      /// The residuals' standard deviation, √(Σ rᵢ² / (n − 2)), in y's unit.
      Scatter: float<'uy>
      /// Whether the points had no uncertainty and the fit took it from their scatter.
      FromScatter: bool
      /// The smallest and the largest x fitted.
      XRange: float<'ux> * float<'ux> }

    /// χ²/ν: near 1 when the stated uncertainties describe the scatter, well above when they
    /// leave some out or the line is the wrong model, well below when they are overstated.
    member f.ReducedChiSquared: float = f.ChiSquared / float f.Dof

    /// The line at `x`, with its uncertainty from the slope's and the intercept's together.
    member f.At(x: float<'ux>) : Uncertain<'uy> =
        let dx = x - f.Origin
        let struct (inputs, parts) = Parts.combine f.Intercept.Inputs f.Intercept.Parts 1.0 f.Slope.Inputs f.Slope.Parts (float dx)
        Uncertain(f.Intercept.Value + f.Slope.Value * dx, f.YUnit, inputs, parts)

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.At x
        member f.Span = f.XRange
        member f.XWitness = f.XUnit
        member f.YWitness = f.YUnit

/// **A curve linear in its coefficients fitted to uncertain points**, `y = Σ aⱼ fⱼ(x)`: a
/// polynomial, a sum of known shapes. The basis functions return numbers, so each coefficient is
/// in y's unit.
[<NoEquality; NoComparison>]
type LinearFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { Coefficients: Uncertain<'uy>[]
      Basis: (float<'ux> -> float)[]
      XUnit: U<'ux>
      YUnit: U<'uy>
      Points: int
      /// The degrees of freedom of the residuals, n minus the number of coefficients.
      Dof: int
      /// χ² = Σ (rᵢ/uᵢ)². Not a number where the fit took the uncertainty from the scatter.
      ChiSquared: float
      /// The residuals' standard deviation, in y's unit.
      Scatter: float<'uy>
      FromScatter: bool
      XRange: float<'ux> * float<'ux> }

    /// χ²/ν, as for a line.
    member f.ReducedChiSquared: float = f.ChiSquared / float f.Dof

    /// The curve at `x`, with its uncertainty from all the coefficients together.
    member f.At(x: float<'ux>) : Uncertain<'uy> =
        let mutable sum = Uncertain(LanguagePrimitives.FloatWithMeasure 0.0, f.YUnit, [||], [||])

        for j in 0 .. f.Coefficients.Length - 1 do
            sum <- sum + f.Coefficients.[j] * f.Basis.[j] x

        sum

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.At x
        member f.Span = f.XRange
        member f.XWitness = f.XUnit
        member f.YWitness = f.YUnit

/// How `Fit.curveWith` searches. Build it from `CurveOptions.Default` with `with`; an empty array
/// means the default for every parameter.
[<NoEquality; NoComparison>]
type CurveOptions =
    { /// Each parameter's lower bound; −∞ where empty.
      Lower: float[]
      /// Each parameter's upper bound; ∞ where empty.
      Upper: float[]
      /// The model's gradient in its parameters at an x, in the axes' numbers: ∂f/∂pⱼ for each j.
      /// Where there is none, each is a central difference over 10⁻⁶ of the parameter's size.
      Gradient: (float[] -> float -> float[]) option
      /// Each parameter's typical size: what it is differenced over where it is zero, and the
      /// least it is differenced over otherwise. Empty: each parameter's own size.
      Scale: float[]
      /// Each parameter's name, for the messages a failed fit throws with. Empty: p[0], p[1], ….
      Names: string[]
      /// The most steps the search takes before it reports `FitFailure.NoConvergence`.
      MaxIterations: int
      /// The relative step below which the search has converged.
      Tolerance: float }

    /// No bounds, a differenced gradient, a thousand steps, converged at a relative step of 10⁻¹⁰.
    static member Default: CurveOptions =
        { Lower = [||]
          Upper = [||]
          Gradient = None
          Scale = [||]
          Names = [||]
          MaxIterations = 1000
          Tolerance = 1e-10 }

/// **A curve nonlinear in its parameters fitted to uncertain points**, `y = f(p, x)`. Each
/// parameter is an uncertain value whose inputs are the points' own, found from the curve's
/// linearisation at the minimum, so the parameters' correlations are carried and anything made
/// from several of them (`fit.At x`, an area, a ratio) has the right uncertainty. The parameters
/// are numbers in whatever unit the model reads them in; `fit.Parameter(j, unit)` states one.
[<NoEquality; NoComparison>]
type CurveFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { Parameters: Uncertain<1>[]
      /// The model fitted, `f p x`.
      Model: float[] -> float<'ux> -> float<'uy>
      /// The model's gradient in its parameters: the one given, or the differenced one.
      Gradient: float[] -> float<'ux> -> float[]
      /// Each parameter's name, `p[j]` where none was given.
      Names: string[]
      XUnit: U<'ux>
      YUnit: U<'uy>
      Points: int
      /// The degrees of freedom of the residuals, n minus the number of parameters.
      Dof: int
      /// χ² = Σ (rᵢ/uᵢ)². Not a number where the fit took the uncertainty from the scatter.
      ChiSquared: float
      /// The residuals' standard deviation, in y's unit.
      Scatter: float<'uy>
      FromScatter: bool
      XRange: float<'ux> * float<'ux>
      /// The steps the search took, summed over the reweightings an uncertain x needs.
      Iterations: int }

    /// χ²/ν, as for a line.
    member f.ReducedChiSquared: float = f.ChiSquared / float f.Dof

    /// Parameter `j` with the unit the model reads it in, stated: `fit.Parameter(1, U.second)`.
    /// The unit is the caller's word; the fit has no way to check it.
    member f.Parameter<[<Measure>] 'v>(j: int, unit: U<'v>) : Uncertain<'v> =
        let p = f.Parameters.[j]
        Uncertain(Parts.tag (float p.Value), unit, p.Inputs, p.Parts)

    /// The curve at `x`, with its uncertainty from all the parameters together, to first order:
    /// Σⱼ ∂f/∂pⱼ · pⱼ's contributions.
    member f.At(x: float<'ux>) : Uncertain<'uy> =
        let p = f.Parameters |> Array.map (fun q -> float q.Value)
        let g = f.Gradient p x

        let pairs =
            [ for j in 0 .. p.Length - 1 do
                  let q = f.Parameters.[j]

                  for k in 0 .. q.Inputs.Length - 1 do
                      yield q.Inputs.[k], g.[j] * q.Parts.[k] ]

        let struct (inputs, parts) = LeastSquares.gather pairs
        Uncertain(f.Model p x, f.YUnit, inputs, parts)

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.At x
        member f.Span = f.XRange
        member f.XWitness = f.XUnit
        member f.YWitness = f.YUnit

/// **A Gaussian peak fitted to uncertain points**, `A · exp(−½ ((x − Centre)/σ)²)`, on a straight
/// background `Level + Slope · (x − Reference)` for `Fit.gaussianOnLine`. The fields are typed
/// views of `Curve`'s parameters, so they carry the fit's correlations: `Area` and `Fwhm` are made
/// from them by the uncertain arithmetic.
[<NoEquality; NoComparison>]
type GaussianFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { /// The peak's height above the background.
      Amplitude: Uncertain<'uy>
      Centre: Uncertain<'ux>
      /// The standard deviation, positive.
      Sigma: Uncertain<'ux>
      /// The background's value at `Reference`; `None` for `Fit.gaussian`.
      Level: Uncertain<'uy> option
      Slope: Uncertain<'uy / 'ux> option
      /// Where the background's level is read: the mean of the x values fitted.
      Reference: float<'ux>
      /// The fit itself: χ², the degrees of freedom, the parameters in the order above.
      Curve: CurveFit<'ux, 'uy> }

    /// The area under the peak above the background, A σ √(2π): the counts in a γ line, the
    /// integral of a resonance.
    member f.Area: Uncertain<'uy * 'ux> = f.Amplitude * f.Sigma * sqrt (2.0 * Math.PI)

    /// The full width at half maximum, 2 √(2 ln 2) σ.
    member f.Fwhm: Uncertain<'ux> = f.Sigma * (2.0 * sqrt (2.0 * log 2.0))

    /// The peak and its background at `x`, with its uncertainty.
    member f.At(x: float<'ux>) : Uncertain<'uy> = f.Curve.At x

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.Curve.At x
        member f.Span = f.Curve.XRange
        member f.XWitness = f.Curve.XUnit
        member f.YWitness = f.Curve.YUnit

/// **An exponential fitted to uncertain points**, `A · exp(−(x − Reference)/τ)`, onto a constant
/// `C` for `Fit.exponentialOnConstant`. A negative τ is a growth.
[<NoEquality; NoComparison>]
type ExponentialFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { /// The exponential's value at `Reference`, above the constant.
      Amplitude: Uncertain<'uy>
      /// The time constant, in x's unit.
      Tau: Uncertain<'ux>
      /// The constant the exponential settles on; `None` for `Fit.exponential`.
      Constant: Uncertain<'uy> option
      /// Where the amplitude is read: the smallest x fitted.
      Reference: float<'ux>
      Curve: CurveFit<'ux, 'uy> }

    /// τ ln 2, the x over which the exponential halves.
    member f.HalfLife: Uncertain<'ux> = f.Tau * log 2.0

    member f.At(x: float<'ux>) : Uncertain<'uy> = f.Curve.At x

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.Curve.At x
        member f.Span = f.Curve.XRange
        member f.XWitness = f.Curve.XUnit
        member f.YWitness = f.Curve.YUnit

/// **A stretch of an axis, both ends included**, in the axis's unit: `Range.between 14.0 16.5`,
/// `Range.below 2.0`, `Range.above 30.0`. An open end is infinite. Made by the functions of
/// `Range`, which refuse an end that is not a number and a low end above the high one.
type Range<[<Measure>] 'u> =
    internal
        { Lo: float<'u>
          Hi: float<'u> }

    /// The low end; −∞ for `Range.below`.
    member r.Low: float<'u> = r.Lo

    /// The high end; ∞ for `Range.above`.
    member r.High: float<'u> = r.Hi

    /// Whether `x` lies in the range, ends included.
    member r.Contains(x: float<'u>) : bool = r.Lo <= x && x <= r.Hi

    override r.ToString() =
        let lo, hi = float r.Lo, float r.Hi

        if Double.IsNegativeInfinity lo && Double.IsPositiveInfinity hi then "everywhere"
        elif Double.IsNegativeInfinity lo then sprintf "below %g" hi
        elif Double.IsPositiveInfinity hi then sprintf "above %g" lo
        else sprintf "%g to %g" lo hi

/// Ranges of an axis: what `PeakOptions.Exclude` leaves out of a peak search and its fits.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Range =

    /// From `low` to `high`, both included. Either end may be infinite; neither may be NaN, and
    /// `low` may not be above `high`.
    let between (low: float<'u>) (high: float<'u>) : Range<'u> =
        if Double.IsNaN(float low) || Double.IsNaN(float high) then
            invalidArg "low" "Marey: a range's end is not a number."

        if low > high then
            invalidArg "high" (sprintf "Marey: a range from %g to %g runs backwards; give its low end first." (float low) (float high))

        { Lo = low; Hi = high }

    /// Everything up to `high`, included.
    let below (high: float<'u>) : Range<'u> = between (LanguagePrimitives.FloatWithMeasure Double.NegativeInfinity) high

    /// Everything from `low`, included.
    let above (low: float<'u>) : Range<'u> = between low (LanguagePrimitives.FloatWithMeasure Double.PositiveInfinity)

    /// Whether `x` lies in `range`, ends included.
    let contains (x: float<'u>) (range: Range<'u>) : bool = range.Contains x

/// The background under a group of peaks in `Fit.peaksWith`.
[<RequireQualifiedAccess>]
type PeakBackground =
    /// A level: `level`.
    | Constant
    /// A straight line, `level + slope · (x − reference)`. The default.
    | Line

/// Where a fitted peak's start came from.
[<RequireQualifiedAccess>]
type PeakSource =
    /// One of the positions the caller gave.
    | Guessed
    /// The search proposed it.
    | Found

/// **Why a peak was not fitted**, said of the position it started from (`Guess`), in x's numbers.
[<RequireQualifiedAccess>]
type PeakFailure =
    /// Nothing stands above the background there: the fitted height is under the
    /// `MinSignificance` standard uncertainties it needed (its height over its uncertainty is
    /// `significance`; zero where the height fell to zero).
    | NoPeak of guess: float * significance: float
    /// The centre ended far from where it started, at `centre`: past one width from the guess,
    /// or at the window's edge. Most often a neighbour that was not given pulled it away.
    | RanOff of guess: float * centre: float
    /// The points show a peak there (filtered as the search filters them, it stands `significance`
    /// standard uncertainties above zero), but the fit could not hold it: its height fell to zero
    /// or its width to nothing.
    /// Most often a stronger neighbour that was not given took the window.
    | Lost of guess: float * significance: float
    /// The guess, or the centre the fit found for it, lies in a range `Exclude` leaves out.
    | Excluded of guess: float * low: float * high: float
    /// After the exclusions, the window around the guess's group has `points` points, and its
    /// fit needs more than its `needed` parameters.
    | TooFewPoints of guess: float * points: int * needed: int
    /// The group's fit failed for this reason, which `message` says in words.
    | FitFailed of guess: float * failure: FitFailure * message: string

    /// The position the peak started from.
    member f.Guess: float =
        match f with
        | NoPeak(g, _)
        | RanOff(g, _)
        | Lost(g, _)
        | Excluded(g, _, _)
        | TooFewPoints(g, _, _)
        | FitFailed(g, _, _) -> g

    /// Why, in a sentence that names the guess.
    member f.Message: string =
        match f with
        | NoPeak(g, s) -> sprintf "near %g: no peak above the background (its height is %.2g of its standard uncertainties)" g s
        | RanOff(g, c) -> sprintf "near %g: the centre ran off to %g; is there a neighbour that was not given?" g c
        | Lost(g, z) -> sprintf "near %g: the points show a peak (%.2g standard uncertainties), but the fit lost it to its window; is there a stronger neighbour that was not given?" g z
        | Excluded(g, lo, hi) -> sprintf "near %g: inside the excluded range %O" g { Lo = lo; Hi = hi }
        | TooFewPoints(g, n, p) -> sprintf "near %g: the window has %d points left, too few for a fit of %d parameters" g n p
        | FitFailed(g, _, m) -> sprintf "near %g: %s" g m

    override f.ToString() = f.Message

/// How `Fit.peaksWith` finds and fits peaks. Build it from `PeakOptions.Default` with `with`.
[<NoEquality; NoComparison>]
type PeakOptions<[<Measure>] 'ux> =
    { /// Whether to search the spectrum for peaks. Where `Guesses` are given too, they are fitted
      /// as well, and a peak found within half a width of one is left to it.
      Search: bool
      /// Rough positions of peaks, read off the graph, in x's unit.
      Guesses: float<'ux> list
      /// Ranges of x left out of everything: their points count for neither the search nor any
      /// fit.
      Exclude: Range<'ux> list
      /// The background under each group of peaks.
      Background: PeakBackground
      /// How far each window reaches past its outermost peaks, in their FWHMs.
      Window: float
      /// The height, in its standard uncertainties, a fitted peak needs to count; also the
      /// significance a peak the search proposes needs to be fitted at all.
      MinSignificance: float
      /// The most times a group is fitted again in a window moved to its fitted peaks.
      MaxRounds: int }

    /// Search, no guesses, nothing excluded, a straight background, windows 2.5 FWHM past their
    /// peaks, peaks of 3 standard uncertainties or more, ten rounds at most.
    static member Default: PeakOptions<'ux> =
        { Search = true
          Guesses = []
          Exclude = []
          Background = PeakBackground.Line
          Window = 2.5
          MinSignificance = 3.0
          MaxRounds = 10 }

/// **One peak of a spectrum fitted with its neighbours**: a Gaussian, `A · exp(−½ ((x − Centre)/σ)²)`,
/// fitted in one model with every peak of its group (those within about three widths of each other)
/// on a shared background, `Level + Slope · (x − Reference)`. `Curve` is that group's fit, so the
/// parameters of a doublet keep their correlations: a ratio of two areas comes out right.
[<NoEquality; NoComparison>]
type PeakFit<[<Measure>] 'ux, [<Measure>] 'uy> =
    { /// The peak's height above the background.
      Amplitude: Uncertain<'uy>
      Centre: Uncertain<'ux>
      /// The standard deviation, positive.
      Sigma: Uncertain<'ux>
      /// The group's background at `Reference`.
      Level: Uncertain<'uy>
      /// The group's background slope; `None` for `PeakBackground.Constant`.
      Slope: Uncertain<'uy / 'ux> option
      /// Where the background's level is read: the middle of the window fitted.
      Reference: float<'ux>
      /// The group's fit: every peak's parameters (amplitude, centre, σ for each, in order of
      /// centre), then the background's.
      Curve: CurveFit<'ux, 'uy>
      /// The position the fit started from.
      Guess: float<'ux>
      /// Whether the position was given or found.
      Source: PeakSource
      /// The height over its standard uncertainty.
      Significance: float }

    /// The area under the peak above the background, A σ √(2π).
    member f.Area: Uncertain<'uy * 'ux> = f.Amplitude * f.Sigma * sqrt (2.0 * Math.PI)

    /// The full width at half maximum, 2 √(2 ln 2) σ.
    member f.Fwhm: Uncertain<'ux> = f.Sigma * (2.0 * sqrt (2.0 * log 2.0))

    /// The group's curve at `x`: every peak of the group and the background, with its uncertainty.
    member f.At(x: float<'ux>) : Uncertain<'uy> = f.Curve.At x

    interface IFittedCurve<'ux, 'uy> with
        member f.ValueAt x = f.Curve.At x
        member f.Span = f.Curve.XRange
        member f.XWitness = f.Curve.XUnit
        member f.YWitness = f.Curve.YUnit

/// Least-squares fits to uncertain points, weighted by their uncertainties, whose coefficients
/// are uncertain values.
[<RequireQualifiedAccess>]
module Fit =

    /// **A straight line through uncertain points** with its intercept read at `origin`, which a
    /// calibration puts at a reference point (GUM H.3 fits a thermometer's correction about
    /// 20 °C). Each point weighs 1/u², where u² is its y uncertainty squared plus its x
    /// uncertainty times the slope, squared (the effective variance). Points with no uncertainty
    /// at all weigh equally and get the residuals' scatter as their uncertainty, type A with
    /// n − 2 degrees of freedom. A mixture of the two is refused.
    let lineAbout (origin: float<'ux>) (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : LineFit<'ux, 'uy> =
        let xUnit, xs = LeastSquares.coordinates (Array.ofSeq x)
        let yUnit, ys = LeastSquares.coordinates (Array.ofSeq y)

        // Solved about the points' mean, where slope and intercept are independent and the normal
        // equations well conditioned, and moved to the origin by the uncertain arithmetic.
        let centre = if xs.Length = 0 then 0.0 else Array.averageBy (fun (c: LeastSquares.Coordinate) -> c.Value) xs

        let s =
            LeastSquares.solve "the line" 2 (fun x -> [| 1.0; x - centre |]) (fun _ _ -> [| 0.0; 1.0 |]) xUnit yUnit xs ys

        let struct (i0, p0) = s.Parts.[0]
        let struct (i1, p1) = s.Parts.[1]
        let shift = float origin - centre
        let struct (inputs, parts) = Parts.combine i0 p0 1.0 i1 p1 shift
        let lo, hi = LeastSquares.range xs

        { Intercept = Uncertain(Parts.tag (s.Coefficients.[0] + s.Coefficients.[1] * shift), yUnit, inputs, parts)
          Slope = Uncertain(Parts.tag s.Coefficients.[1], U.div yUnit xUnit, i1, p1)
          Origin = origin
          XUnit = xUnit
          YUnit = yUnit
          Points = s.Points
          Dof = s.Dof
          ChiSquared = s.ChiSquared
          Scatter = Parts.tag s.Scatter
          FromScatter = s.FromScatter
          XRange = Parts.tag lo, Parts.tag hi }

    /// **A straight line through uncertain points**, its intercept at x = 0. See `lineAbout`.
    /// An exact x is written `Uncertain.exactly t`.
    let line (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : LineFit<'ux, 'uy> =
        lineAbout (LanguagePrimitives.FloatWithMeasure 0.0) x y

    /// **A curve linear in its coefficients**, `y = Σ aⱼ fⱼ(x)`, weighted as `lineAbout` weighs a
    /// line: `Fit.linear [ (fun _ -> 1.0); (fun t -> float t); (fun t -> float t ** 2.0) ] t y`
    /// for a parabola in t's unit. Where x is uncertain, each fⱼ′ is the central difference over
    /// one standard uncertainty either side, as `Uncertain.apply` takes it.
    let linear (basis: seq<float<'ux> -> float>) (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : LinearFit<'ux, 'uy> =
        let basis = Array.ofSeq basis

        if basis.Length = 0 then
            invalidArg "basis" "Marey: a fit needs one basis function or more."

        let xUnit, xs = LeastSquares.coordinates (Array.ofSeq x)
        let yUnit, ys = LeastSquares.coordinates (Array.ofSeq y)
        let at (x: float) = basis |> Array.map (fun f -> f (Parts.tag x))
        let slope (x: float) (h: float) = Array.map2 (fun hi lo -> (hi - lo) / (2.0 * h)) (at (x + h)) (at (x - h))
        let s = LeastSquares.solve "the curve" basis.Length at slope xUnit yUnit xs ys
        let lo, hi = LeastSquares.range xs

        { Coefficients =
            Array.init basis.Length (fun j ->
                let struct (inputs, parts) = s.Parts.[j]
                Uncertain(Parts.tag s.Coefficients.[j], yUnit, inputs, parts))
          Basis = basis
          XUnit = xUnit
          YUnit = yUnit
          Points = s.Points
          Dof = s.Dof
          ChiSquared = s.ChiSquared
          Scatter = Parts.tag s.Scatter
          FromScatter = s.FromScatter
          XRange = Parts.tag lo, Parts.tag hi }

    /// **A curve nonlinear in its parameters**, `y = f(p, x)`, from the start values `start`, or why
    /// it could not be fitted. The points are weighted as `lineAbout` weighs them: by 1/u², with an
    /// uncertain x adding (∂f/∂x · u(x))², refined until the parameters settle; with no
    /// uncertainty at all they weigh equally and take the scatter's, type A with n − p degrees of
    /// freedom. The minimum is found by Levenberg–Marquardt within `options`' bounds.
    ///
    /// The parameters' uncertainties are the curve's linearisation at the minimum, (JᵀWJ)⁻¹ with
    /// J the gradient in the parameters at each point: what the GUM's law of propagation gives,
    /// and what NIST certifies its reference fits with. The term the exact Hessian adds,
    /// Σ wᵢ rᵢ ∂²f/∂p², is left out; it vanishes as the residuals do.
    ///
    /// Bad input (lengths, a mixture of points with and without an uncertainty, a start outside
    /// the bounds) throws `ArgumentException`; a fit that does not succeed is an `Error`.
    let curveWith
        (options: CurveOptions)
        (model: float[] -> float<'ux> -> float<'uy>)
        (start: float[])
        (x: seq<Uncertain<'ux>>)
        (y: seq<Uncertain<'uy>>)
        : Result<CurveFit<'ux, 'uy>, FitFailure> =
        let count = start.Length

        if count = 0 then
            invalidArg "start" "Marey: a curve needs one parameter or more, and its start values say how many."

        let sized (name: string) (values: 'a[]) (fill: 'a) =
            if values.Length = 0 then Array.create count fill
            elif values.Length = count then values
            else invalidArg name (sprintf "Marey: CurveOptions.%s has %d values for a curve of %d parameters." name values.Length count)

        let search: LeastSquares.Search =
            { Lower = sized "Lower" options.Lower Double.NegativeInfinity
              Upper = sized "Upper" options.Upper Double.PositiveInfinity
              Scale = sized "Scale" options.Scale 0.0
              MaxIterations = options.MaxIterations
              Tolerance = options.Tolerance }

        let names =
            if options.Names.Length = 0 then Array.init count (sprintf "p[%d]") else sized "Names" options.Names ""

        let xUnit, xs = LeastSquares.coordinates (Array.ofSeq x)
        let yUnit, ys = LeastSquares.coordinates (Array.ofSeq y)
        LeastSquares.check "the curve" count xs ys
        let n = xs.Length
        let xv = xs |> Array.map (fun c -> c.Value)
        let yv = ys |> Array.map (fun c -> c.Value)
        let f (p: float[]) (x: float) = float (model p (Parts.tag x))
        let gradient (p: float[]) (x: float) = LeastSquares.gradientAt f options.Gradient search p x

        // ∂f/∂x over one standard uncertainty either side, as `Uncertain.apply` takes it.
        let slope (p: float[]) (i: int) =
            let h = xs.[i].Standard
            if h > 0.0 then (f p (xv.[i] + h) - f p (xv.[i] - h)) / (2.0 * h) else 0.0

        let variances (p: float[]) =
            Array.init n (fun i ->
                let m = slope p i
                ys.[i].Standard * ys.[i].Standard + m * m * xs.[i].Standard * xs.[i].Standard)

        let fromScatter = LeastSquares.fromScatter "the curve" (variances start)
        let anyX = not fromScatter && xs |> Array.exists (fun c -> c.Standard > 0.0)

        let weights (p: float[]) =
            if fromScatter then Array.create n 1.0 else variances p |> Array.map (fun v -> 1.0 / v)

        // With an uncertain x the weights hang on the curve's slope, and the slope on the
        // parameters: the minimum is found again at the new weights until they stop moving.
        let rec settle (w: float[]) (p: float[]) (rounds: int) (steps: int) =
            match LeastSquares.minimise f options.Gradient search xv yv w p with
            | Error e -> Error e
            | Ok m ->
                let steps = steps + m.Iterations

                if not anyX then
                    Ok(m, w, steps)
                else
                    let moved =
                        Array.init count (fun j -> abs (m.Parameters.[j] - p.[j]) / max (abs m.Parameters.[j]) 1e-300) |> Array.max

                    if (rounds > 0 && moved <= 1e-13) || rounds >= 100 then Ok(m, w, steps)
                    else settle (weights m.Parameters) m.Parameters (rounds + 1) steps

        match settle (weights start) start 0 0 with
        | Error e -> Error e
        | Ok(m, w, steps) ->
            let p = m.Parameters

            let rowSlope (i: int) =
                let h = xs.[i].Standard
                Array.map2 (fun hi lo -> (hi - lo) / (2.0 * h)) (gradient p (xv.[i] + h)) (gradient p (xv.[i] - h))

            let fitted = Array.map (f p) xv
            let s = LeastSquares.propagate "the curve" xUnit yUnit xs ys p m.Jacobian rowSlope (slope p) m.Inverse w fromScatter fitted
            let lo, hi = LeastSquares.range xs

            Ok
                { Parameters =
                    Array.init count (fun j ->
                        let struct (inputs, parts) = s.Parts.[j]
                        Uncertain(Parts.tag p.[j], Parts.unstated (), inputs, parts))
                  Model = model
                  Gradient = fun p x -> gradient p (float x)
                  Names = names
                  XUnit = xUnit
                  YUnit = yUnit
                  Points = s.Points
                  Dof = s.Dof
                  ChiSquared = s.ChiSquared
                  Scatter = Parts.tag s.Scatter
                  FromScatter = s.FromScatter
                  XRange = Parts.tag lo, Parts.tag hi
                  Iterations = steps }

    /// Why a fit failed, in words, with the parameters named.
    let internal explain (names: string[]) (failure: FitFailure) =
        let listed (p: float[]) =
            p |> Array.mapi (fun j v -> sprintf "%s = %g" names.[j] v) |> String.concat ", "

        match failure with
        | FitFailure.NoConvergence(steps, p, chi2) ->
            sprintf
                "Marey: the curve did not converge in %d steps; it stopped at %s, χ² = %g. Start nearer the answer, or allow more steps (CurveOptions.MaxIterations)."
                steps
                (listed p)
                chi2
        | FitFailure.Singular js ->
            sprintf
                "Marey: at these x values the curve's %s cannot be told apart, or one of them changes nothing. Fit fewer parameters, or points that separate them."
                (js |> Array.map (fun j -> names.[j]) |> String.concat ", ")
        | FitFailure.AtBound(j, bound) ->
            sprintf
                "Marey: %s ended at its bound, %g, where its uncertainty is not a standard deviation. Widen the bound, or look again at the model."
                names.[j]
                bound
        | FitFailure.NotFinite(i, p) ->
            sprintf "Marey: the curve is not a finite number at point %d with the start values %s." (i + 1) (listed p)

    /// **A curve nonlinear in its parameters**, `y = f(p, x)`, from the start values `start`:
    /// `Fit.curve (fun p t -> p.[0] * exp (-float t / p.[1]) * 1.0<V>) [| 5.0; 2.0 |] t v` for a
    /// decay in volts with its time constant in t's unit. See `curveWith`, whose defaults it uses;
    /// a fit that fails throws `FitFailedException`, naming why.
    let curve (model: float[] -> float<'ux> -> float<'uy>) (start: float[]) (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : CurveFit<'ux, 'uy> =
        match curveWith CurveOptions.Default model start x y with
        | Ok fit -> fit
        | Error failure -> raise (FitFailedException(failure, explain (Array.init start.Length (sprintf "p[%d]")) failure))

    /// Start values read off the data, for the shapes that guess their own: numbers in the axes'
    /// units, the points sorted by x.
    module private Guess =

        let mean (v: float[]) = Array.sum v / float v.Length

        /// The points in order of x.
        let sorted (xv: float[]) (yv: float[]) =
            let order = Array.init xv.Length id |> Array.sortBy (fun i -> xv.[i])
            Array.map (fun i -> xv.[i]) order, Array.map (fun i -> yv.[i]) order

        /// The straight line through the means of the first and the last tenth of the points, as
        /// its level at `reference` and its slope.
        let ends (x: float[]) (y: float[]) (reference: float) =
            let n = x.Length
            let k = max 1 (n / 10)
            let x1, y1 = mean x.[.. k - 1], mean y.[.. k - 1]
            let x2, y2 = mean x.[n - k ..], mean y.[n - k ..]
            let slope = if x2 <> x1 then (y2 - y1) / (x2 - x1) else 0.0
            y1 + slope * (reference - x1), slope

        /// A peak in `r` (the points less any background): its height at the point furthest
        /// from zero, its centre the mean of the run of points around it above half that height,
        /// weighted by their heights, and its σ that run's width over 2 √(2 ln 2), or the spacing
        /// of the points where the run is one point wide.
        let peak (x: float[]) (r: float[]) =
            let n = x.Length
            let top = Array.init n id |> Array.maxBy (fun i -> abs r.[i])
            let height = r.[top]
            let inside i = r.[i] * float (sign height) >= abs height / 2.0
            let mutable lo = top
            let mutable hi = top

            while lo > 0 && inside (lo - 1) do
                lo <- lo - 1

            while hi < n - 1 && inside (hi + 1) do
                hi <- hi + 1

            let run = [| lo..hi |]
            let weight = run |> Array.sumBy (fun i -> r.[i])
            let centre = if weight <> 0.0 then (run |> Array.sumBy (fun i -> r.[i] * x.[i])) / weight else x.[top]
            let spacing = if n > 1 then (x.[n - 1] - x.[0]) / float (n - 1) else 1.0
            let width = max (x.[hi] - x.[lo]) spacing
            height, centre, width / (2.0 * sqrt (2.0 * log 2.0))

        /// An exponential onto `constant` from the straight line through ln |y − constant|
        /// against x − reference, weighted by (y − constant)² as a logarithm's points are, over
        /// the points on the same side of the constant as the first and more than a twentieth
        /// of its distance from it.
        let exponential (x: float[]) (y: float[]) (constant: float) (reference: float) =
            let n = x.Length
            let start = y.[0] - constant
            let side = if start < 0.0 then -1.0 else 1.0
            let span = x.[n - 1] - x.[0]

            let used =
                Array.init n id
                |> Array.filter (fun i -> side * (y.[i] - constant) > 0.05 * abs start)

            if used.Length < 2 || span = 0.0 then
                start, (if span > 0.0 then span / 3.0 else 1.0)
            else
                let w = used |> Array.map (fun i -> (y.[i] - constant) ** 2.0)
                let u = used |> Array.map (fun i -> x.[i] - reference)
                let v = used |> Array.map (fun i -> log (side * (y.[i] - constant)))
                let sw = Array.sum w
                let su = Array.fold2 (fun s w u -> s + w * u) 0.0 w u / sw
                let sv = Array.fold2 (fun s w v -> s + w * v) 0.0 w v / sw
                let suu = Array.fold2 (fun s w u -> s + w * (u - su) ** 2.0) 0.0 w u

                let suv =
                    Array.init used.Length (fun k -> w.[k] * (u.[k] - su) * (v.[k] - sv)) |> Array.sum

                let slope = if suu > 0.0 then suv / suu else 0.0

                if slope = 0.0 || Double.IsNaN slope then
                    start, span / 3.0
                else
                    side * exp (sv - slope * su), -1.0 / slope

    /// A shape fitted by `curveWith` from its guess, thrown with its parameters' names if it fails.
    let private shape
        (names: string[])
        (lower: float[])
        (model: float[] -> float<'ux> -> float<'uy>)
        (start: float[])
        (x: Uncertain<'ux>[])
        (y: Uncertain<'uy>[])
        : CurveFit<'ux, 'uy> =
        match curveWith { CurveOptions.Default with Names = names; Lower = lower } model start x y with
        | Ok fit -> fit
        | Error failure -> raise (FitFailedException(failure, explain names failure))

    /// The points as numbers, checked, sorted by x, with the units they were read in.
    let private numbers (what: string) (count: int) (x: Uncertain<'ux>[]) (y: Uncertain<'uy>[]) =
        let xUnit, xs = LeastSquares.coordinates x
        let yUnit, ys = LeastSquares.coordinates y
        LeastSquares.check what count xs ys
        let xv, yv = Guess.sorted (xs |> Array.map (fun c -> c.Value)) (ys |> Array.map (fun c -> c.Value))
        xUnit, yUnit, xv, yv

    let private gaussianModel (p: float[]) (x: float) = p.[0] * exp (-0.5 * ((x - p.[1]) / p.[2]) ** 2.0)

    /// **A Gaussian peak**, `A · exp(−½ ((x − centre)/σ)²)`, fitted from start values read off the
    /// points, weighted as `curveWith` weighs them; σ is held positive. For a peak on a
    /// background, `gaussianOnLine`. A fit that fails throws `FitFailedException`.
    let gaussian (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : GaussianFit<'ux, 'uy> =
        let x, y = Array.ofSeq x, Array.ofSeq y
        let xUnit, yUnit, xv, yv = numbers "a Gaussian" 3 x y
        let a, c, s = Guess.peak xv yv
        let model (p: float[]) (x: float<'ux>) : float<'uy> = Parts.tag (gaussianModel p (float x))
        let fit = shape [| "amplitude"; "centre"; "σ" |] [| Double.NegativeInfinity; Double.NegativeInfinity; 0.0 |] model [| a; c; s |] x y

        { Amplitude = fit.Parameter(0, yUnit)
          Centre = fit.Parameter(1, xUnit)
          Sigma = fit.Parameter(2, xUnit)
          Level = None
          Slope = None
          Reference = Parts.tag (Guess.mean xv)
          Curve = fit }

    /// **A Gaussian peak on a straight background**, `A · exp(−½ ((x − centre)/σ)²) + level +
    /// slope · (x − x̄)`, the background read about the mean x so that its level and the peak's
    /// centre do not correlate through the origin. The start values are read off the points: the
    /// background from the window's first and last tenths, the peak from what stands above it. A
    /// window around one peak, wide enough to show the background either side, fits best. In a
    /// window with no peak the fit settles on the largest fluctuation, which over many channels is
    /// often past 3 σ: judge a peak searched for with that in mind (the look-elsewhere effect). A
    /// fit that fails throws `FitFailedException`.
    let gaussianOnLine (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : GaussianFit<'ux, 'uy> =
        let x, y = Array.ofSeq x, Array.ofSeq y
        let xUnit, yUnit, xv, yv = numbers "a Gaussian on a line" 5 x y
        let reference = Guess.mean xv
        let level, slope = Guess.ends xv yv reference
        let a, c, s = Guess.peak xv (Array.map2 (fun x y -> y - level - slope * (x - reference)) xv yv)

        let model (p: float[]) (x: float<'ux>) : float<'uy> =
            Parts.tag (gaussianModel p (float x) + p.[3] + p.[4] * (float x - reference))

        let free = Double.NegativeInfinity

        let fit =
            shape [| "amplitude"; "centre"; "σ"; "level"; "slope" |] [| free; free; 0.0; free; free |] model [| a; c; s; level; slope |] x y

        { Amplitude = fit.Parameter(0, yUnit)
          Centre = fit.Parameter(1, xUnit)
          Sigma = fit.Parameter(2, xUnit)
          Level = Some(fit.Parameter(3, yUnit))
          Slope = Some(fit.Parameter(4, U.div yUnit xUnit))
          Reference = Parts.tag reference
          Curve = fit }

    /// **An exponential**, `A · exp(−(x − x₀)/τ)`, with x₀ the smallest x, fitted from start values
    /// read off the points (the straight line through ln y). A negative τ is a growth. For a decay
    /// onto a background, `exponentialOnConstant`. A fit that fails throws `FitFailedException`.
    let exponential (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : ExponentialFit<'ux, 'uy> =
        let x, y = Array.ofSeq x, Array.ofSeq y
        let xUnit, yUnit, xv, yv = numbers "an exponential" 2 x y
        let reference = xv.[0]
        let a, tau = Guess.exponential xv yv 0.0 reference
        let model (p: float[]) (x: float<'ux>) : float<'uy> = Parts.tag (p.[0] * exp (-(float x - reference) / p.[1]))
        let fit = shape [| "amplitude"; "τ" |] [||] model [| a; tau |] x y

        { Amplitude = fit.Parameter(0, yUnit)
          Tau = fit.Parameter(1, xUnit)
          Constant = None
          Reference = Parts.tag reference
          Curve = fit }

    /// **An exponential onto a constant**, `A · exp(−(x − x₀)/τ) + C`, with x₀ the smallest x:
    /// a decay over a background, a capacitor charging. The constant's start value is the mean
    /// of the last tenth of the points, so the points should reach well into the tail. A fit that
    /// fails throws `FitFailedException`.
    let exponentialOnConstant (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) : ExponentialFit<'ux, 'uy> =
        let x, y = Array.ofSeq x, Array.ofSeq y
        let xUnit, yUnit, xv, yv = numbers "an exponential onto a constant" 3 x y
        let reference = xv.[0]
        let constant = Guess.mean yv.[yv.Length - max 1 (yv.Length / 10) ..]
        let a, tau = Guess.exponential xv yv constant reference

        let model (p: float[]) (x: float<'ux>) : float<'uy> =
            Parts.tag (p.[0] * exp (-(float x - reference) / p.[1]) + p.[2])

        let fit = shape [| "amplitude"; "τ"; "constant" |] [||] model [| a; tau; constant |] x y

        { Amplitude = fit.Parameter(0, yUnit)
          Tau = fit.Parameter(1, xUnit)
          Constant = Some(fit.Parameter(2, yUnit))
          Reference = Parts.tag reference
          Curve = fit }

    /// The search for peaks and the fits of their groups, on numbers in the axes' units.
    module private Peaks =

        let fwhmPerSigma = 2.0 * sqrt (2.0 * log 2.0)

        /// A peak to fit: where it starts, whether it was given or found, and, for a given one,
        /// its place among the guesses.
        type Seed =
            { StartsAt: float
              Origin: PeakSource
              Rank: int }

        let seed (at: float) (origin: PeakSource) (rank: int) : Seed = { StartsAt = at; Origin = origin; Rank = rank }

        let median (v: float[]) =
            let s = Array.sort v
            let n = s.Length
            if n = 0 then nan elif n % 2 = 1 then s.[n / 2] else 0.5 * (s.[n / 2 - 1] + s.[n / 2])

        /// **The points filtered for peaks** of FWHM about `width`: `px`, `py` sorted by x, each
        /// with the standard uncertainty `pu`, convolved with the second derivative of a Gaussian
        /// of that width (a Mexican hat, the filter of Mariscotti's search), the kernel at each
        /// point made orthogonal to a constant and a slope about it so that a straight background
        /// filters to zero. Each point's filtered value, and that value over its standard
        /// uncertainty. Where no point has an uncertainty, each is taken as the scatter of
        /// neighbouring points' differences.
        let filter (px: float[]) (py: float[]) (pu: float[]) (width: float) : float[] * float[] =
            let n = px.Length
            let response = Array.zeroCreate<float> n
            let significance = Array.zeroCreate<float> n

            if n >= 5 then
                let pu =
                    if Array.exists (fun u -> u > 0.0) pu then
                        pu
                    else
                        let noise = median (Array.init (n - 1) (fun i -> abs (py.[i + 1] - py.[i]))) / (0.6745 * sqrt 2.0)
                        Array.create n (if noise > 0.0 then noise else 1.0)

                let s = width / fwhmPerSigma
                let reach = 4.0 * s
                let mutable lo = 0
                let mutable hi = 0

                for i in 0 .. n - 1 do
                    while px.[lo] < px.[i] - reach do
                        lo <- lo + 1

                    while hi < n - 1 && px.[hi + 1] <= px.[i] + reach do
                        hi <- hi + 1

                    let m = hi - lo + 1
                    let d = Array.init m (fun k -> px.[lo + k] - px.[i])

                    let k =
                        d
                        |> Array.map (fun d ->
                            let t = d / s
                            (1.0 - t * t) * exp (-0.5 * t * t))

                    // Less the straight line that fits the kernel best (unweighted), so that a
                    // constant and a slope under the peak filter to zero.
                    let sd = Array.sum d
                    let sdd = Array.sumBy (fun d -> d * d) d
                    let sk = Array.sum k
                    let sdk = Array.fold2 (fun a d k -> a + d * k) 0.0 d k
                    let det = float m * sdd - sd * sd

                    let a, b =
                        if m >= 2 && det > 0.0 then (sk * sdd - sd * sdk) / det, (float m * sdk - sd * sk) / det
                        else sk / float m, 0.0

                    let k = Array.init m (fun j -> k.[j] - a - b * d.[j])
                    let r = Array.init m (fun j -> k.[j] * py.[lo + j]) |> Array.sum
                    let v = Array.init m (fun j -> k.[j] * k.[j] * pu.[lo + j] * pu.[lo + j]) |> Array.sum
                    response.[i] <- r
                    significance.[i] <- if v > 0.0 then r / sqrt v else 0.0

            response, significance

        /// **Candidate peaks**: the local maxima of the filtered points that stand `threshold`
        /// standard uncertainties above zero, with that significance. A shoulder on a strong
        /// peak is a maximum of the filter of its own. Maxima closer than half a width are one
        /// peak's, and the most significant stays.
        let candidates (px: float[]) (response: float[], significance: float[]) (width: float) (threshold: float) : (float * float) list =
            let n = px.Length

            let maxima =
                [ for i in 0 .. n - 1 do
                      let left = i = 0 || response.[i] >= response.[i - 1]
                      let right = i = n - 1 || response.[i] > response.[i + 1]

                      if left && right && response.[i] > 0.0 && significance.[i] >= threshold then
                          yield px.[i], significance.[i] ]

            let merged = ResizeArray<float * float>()

            for x, z in maxima do
                if merged.Count > 0 && x - fst merged.[merged.Count - 1] < 0.5 * width then
                    if z > snd merged.[merged.Count - 1] then
                        merged.[merged.Count - 1] <- (x, z)
                else
                    merged.Add(x, z)

            List.ofSeq merged

        /// The most significant filtered value within half a width of `at`; zero where no point is.
        let near (px: float[]) (significance: float[]) (width: float) (at: float) : float =
            let mutable best = 0.0

            for i in 0 .. px.Length - 1 do
                if abs (px.[i] - at) <= 0.5 * width && significance.[i] > best then
                    best <- significance.[i]

            best

        /// The seeds in order of position, in groups of those closer than three widths: further apart, the window of
        /// one ends halfway to the next, where a neighbour of the same height has fallen below a
        /// five-hundredth of it.
        let groups (width: float) (seeds: Seed list) : Seed list list =
            let sorted = seeds |> List.sortBy (fun s -> s.StartsAt)

            let rec go (current: Seed list) (acc: Seed list list) (rest: Seed list) =
                match rest, current with
                | [], [] -> List.rev acc
                | [], _ -> List.rev (List.rev current :: acc)
                | s :: tail, [] -> go [ s ] acc tail
                | s :: tail, last :: _ when s.StartsAt - last.StartsAt < 3.0 * width -> go (s :: current) acc tail
                | s :: tail, _ -> go [ s ] (List.rev current :: acc) tail

            go [] [] sorted

    /// One group of peaks fitted together in a window that follows them, and each seed's result.
    /// `left` and `right` are as far as the window may reach: halfway to the neighbouring groups.
    let private fitGroup
        (options: PeakOptions<'ux>)
        (x: Uncertain<'ux>[])
        (y: Uncertain<'uy>[])
        (xv: float[])
        (yv: float[])
        (kept: int[])
        (exclude: (float * float)[])
        (localSignificance: float -> float)
        (width: float)
        (left: float)
        (right: float)
        (group: Peaks.Seed list)
        : (Peaks.Seed * Result<PeakFit<'ux, 'uy>, PeakFailure>) list =
        let line = options.Background = PeakBackground.Line
        let nb = if line then 2 else 1
        let sigma0 = width / Peaks.fwhmPerSigma

        // The points inside [lo, hi] that are kept, in order of x.
        let inside (lo: float) (hi: float) = kept |> Array.filter (fun i -> lo <= xv.[i] && xv.[i] <= hi)

        let rec attempt (seeds: Peaks.Seed list) (failed: (Peaks.Seed * Result<PeakFit<'ux, 'uy>, PeakFailure>) list) =
            match seeds with
            | [] -> failed
            | _ ->
                let seeds = Array.ofList seeds
                let n = seeds.Length
                let count = 3 * n + nb
                let guess = seeds |> Array.map (fun s -> s.StartsAt)

                let names =
                    Array.append
                        (seeds
                         |> Array.collect (fun s -> [| sprintf "amplitude near %g" s.StartsAt; sprintf "centre near %g" s.StartsAt; sprintf "σ near %g" s.StartsAt |]))
                        (if line then [| "level"; "slope" |] else [| "level" |])

                let drop (j: int) (why: PeakFailure) =
                    attempt (seeds |> Array.indexed |> Array.filter (fun (i, _) -> i <> j) |> Array.map snd |> List.ofArray) ((seeds.[j], Error why) :: failed)

                let all (why: Peaks.Seed -> PeakFailure) =
                    (seeds |> Array.map (fun s -> s, Error(why s)) |> List.ofArray) @ failed

                // A centre that ran off from where nothing stands out was not pulled by a
                // neighbour: there is no peak there.
                let ranOff (g: float) (c: float) =
                    let z = localSignificance g
                    if z < options.MinSignificance then PeakFailure.NoPeak(g, z) else PeakFailure.RanOff(g, c)

                let lost (g: float) =
                    let z = localSignificance g
                    if z < options.MinSignificance then PeakFailure.NoPeak(g, 0.0) else PeakFailure.Lost(g, z)

                // One round: the window around the centres and σs given, the fit in it from `start`
                // (`None`: read off the window's points).
                let rec round (k: int) (centres: float[]) (sigmas: float[]) (previous: (float[] * float) option) (lastWindow: int[]) =
                    let reach j = options.Window * (min (4.0 * width) (max (0.25 * width) (Peaks.fwhmPerSigma * sigmas.[j])))
                    let lo = max left (Array.init n (fun j -> centres.[j] - reach j) |> Array.min)
                    let hi = min right (Array.init n (fun j -> centres.[j] + reach j) |> Array.max)
                    let window = inside lo hi

                    if window.Length <= count then
                        all (fun s -> PeakFailure.TooFewPoints(s.StartsAt, window.Length, count))
                    else
                        let wx = window |> Array.map (fun i -> xv.[i])
                        let wy = window |> Array.map (fun i -> yv.[i])
                        let reference = 0.5 * (wx.[0] + wx.[wx.Length - 1])
                        let level0, slope0 = Guess.ends wx wy reference
                        let level0, slope0 = if line then level0, slope0 else Guess.mean [| level0 + slope0 * (wx.[0] - reference); level0 + slope0 * (wx.[wx.Length - 1] - reference) |], 0.0
                        let size = (wy |> Array.map abs |> Array.max) + 1e-300

                        let start =
                            match previous with
                            | Some(p, oldReference) ->
                                let p = Array.copy p
                                // The level, read at the old reference, moved to the new one.
                                if line then p.[3 * n] <- p.[3 * n] + p.[3 * n + 1] * (reference - oldReference)
                                p
                            | None ->
                                Array.append
                                    (Array.init n (fun j ->
                                        let c = guess.[j]
                                        let nearest = wx |> Array.mapi (fun i v -> i, abs (v - c)) |> Array.minBy snd |> fst
                                        let h = wy.[nearest] - (level0 + slope0 * (wx.[nearest] - reference))
                                        [| max h (1e-3 * size); c; sigma0 |])
                                     |> Array.concat)
                                    (if line then [| level0; slope0 |] else [| level0 |])

                        // Centres held inside the window, heights and σs above zero.
                        for j in 0 .. n - 1 do
                            start.[3 * j] <- max start.[3 * j] (1e-3 * size)
                            start.[3 * j + 1] <- min wx.[wx.Length - 1] (max wx.[0] start.[3 * j + 1])
                            start.[3 * j + 2] <- max start.[3 * j + 2] (1e-3 * sigma0)

                        let lower = Array.init count (fun k -> if k < 3 * n then (if k % 3 = 1 then wx.[0] else 0.0) else Double.NegativeInfinity)
                        let upper = Array.init count (fun k -> if k < 3 * n && k % 3 = 1 then wx.[wx.Length - 1] else Double.PositiveInfinity)

                        let value (p: float[]) (x: float) =
                            let mutable s = p.[3 * n] + (if line then p.[3 * n + 1] * (x - reference) else 0.0)

                            for j in 0 .. n - 1 do
                                let t = (x - p.[3 * j + 1]) / p.[3 * j + 2]
                                s <- s + p.[3 * j] * exp (-0.5 * t * t)

                            s

                        let gradient (p: float[]) (x: float) =
                            let g = Array.zeroCreate<float> count

                            for j in 0 .. n - 1 do
                                let a, c, s = p.[3 * j], p.[3 * j + 1], p.[3 * j + 2]
                                let t = (x - c) / s
                                let e = exp (-0.5 * t * t)
                                g.[3 * j] <- e
                                g.[3 * j + 1] <- a * e * t / s
                                g.[3 * j + 2] <- a * e * t * t / s

                            g.[3 * n] <- 1.0
                            if line then g.[3 * n + 1] <- x - reference
                            g

                        let model (p: float[]) (x: float<'ux>) : float<'uy> = Parts.tag (value p (float x))

                        let curveOptions =
                            { CurveOptions.Default with
                                Lower = lower
                                Upper = upper
                                Gradient = Some gradient
                                Names = names }

                        match curveWith curveOptions model start (window |> Array.map (fun i -> x.[i])) (window |> Array.map (fun i -> y.[i])) with
                        | Error(FitFailure.AtBound(k, bound)) when k < 3 * n ->
                            let j = k / 3

                            match k % 3 with
                            | 0 -> drop j (lost guess.[j])
                            | 1 -> drop j (ranOff guess.[j] bound)
                            | _ -> drop j (lost guess.[j])
                        | Error failure -> all (fun s -> PeakFailure.FitFailed(s.StartsAt, failure, explain names failure))
                        | Ok fit ->
                            let p = fit.Parameters |> Array.map (fun q -> float q.Value)
                            let c = Array.init n (fun j -> p.[3 * j + 1])
                            let s = Array.init n (fun j -> p.[3 * j + 2])
                            let away = Array.init n (fun j -> abs (c.[j] - guess.[j]))
                            let far = Array.init n id |> Array.maxBy (fun j -> away.[j])

                            if away.[far] > width then
                                drop far (ranOff guess.[far] c.[far])
                            else
                                let settled =
                                    window = lastWindow
                                    || (Array.forall2 (fun a b -> abs (a - b) <= 0.02 * width) c centres
                                        && Array.forall2 (fun a b -> abs (a / b - 1.0) <= 0.1) s sigmas)

                                if not settled && k < options.MaxRounds then
                                    round (k + 1) c s (Some(p, reference)) window
                                else
                                    let z = Array.init n (fun j -> let a = fit.Parameters.[3 * j] in float a.Value / float a.Uncertainty)
                                    let weakest = Array.init n id |> Array.minBy (fun j -> z.[j])

                                    let outside =
                                        Array.init n id
                                        |> Array.tryPick (fun j ->
                                            exclude |> Array.tryFind (fun (lo, hi) -> lo <= c.[j] && c.[j] <= hi) |> Option.map (fun r -> j, r))

                                    if not (z.[weakest] >= options.MinSignificance) then
                                        drop weakest (PeakFailure.NoPeak(guess.[weakest], z.[weakest]))
                                    else
                                        match outside with
                                        | Some(j, (lo, hi)) -> drop j (PeakFailure.Excluded(guess.[j], lo, hi))
                                        | None ->
                                            let xUnit, yUnit = fit.XUnit, fit.YUnit

                                            let fits =
                                                seeds
                                                |> Array.mapi (fun j seed ->
                                                    seed,
                                                    Ok
                                                        { Amplitude = fit.Parameter(3 * j, yUnit)
                                                          Centre = fit.Parameter(3 * j + 1, xUnit)
                                                          Sigma = fit.Parameter(3 * j + 2, xUnit)
                                                          Level = fit.Parameter(3 * n, yUnit)
                                                          Slope = (if line then Some(fit.Parameter(3 * n + 1, U.div yUnit xUnit)) else None)
                                                          Reference = Parts.tag reference
                                                          Curve = fit
                                                          Guess = Parts.tag seed.StartsAt
                                                          Source = seed.Origin
                                                          Significance = z.[j] })
                                                |> List.ofArray

                                            fits @ failed

                round 1 guess (Array.create n sigma0) None [||]

        attempt group []

    /// **Peaks fitted on a spectrum**, found by a search, started from rough positions, or both,
    /// as `options` say: each peak a Gaussian, fitted in one model with the peaks within about three
    /// widths of it on a shared background (`PeakFit`). `width` is a rough FWHM of the peaks in x's
    /// unit, as read off the graph; the fit finds each peak's own.
    ///
    /// Points in a range of `options.Exclude` are left out first, of the search and of every fit.
    /// Each group is fitted in a window reaching `options.Window` FWHMs past its outermost peaks
    /// (and no further than halfway to the next group), moved to the fitted centres and fitted
    /// again until the centres move by under a fiftieth of a width and the σs by under a tenth,
    /// or `options.MaxRounds` times. A peak whose height is under `options.MinSignificance`
    /// standard uncertainties, whose centre ends more than a width from where it started or in an
    /// excluded range, is taken out and its group fitted again without it.
    ///
    /// The search (`options.Search`) filters the points by the second derivative of a Gaussian of
    /// the width given, which a straight background passes as zero, and proposes each maximum
    /// that stands `options.MinSignificance` standard uncertainties above zero; a given guess
    /// within half a width of one takes its place. A peak the search proposed that the fit then
    /// rejects is left out of the results; a guess that fails is reported, with why.
    ///
    /// Each guess has its result in the guesses' order where there is no search, and every result
    /// is in order of position where there is one. The points may have uncertainties (Poisson
    /// counts, net counts with a stated uncertainty) or none (the uncertainty is then the scatter,
    /// as in `curveWith`). Bad input (no search and no guesses, a width that is not positive, a
    /// mixture of points with and without an uncertainty) throws `ArgumentException`.
    let peaksWith
        (options: PeakOptions<'ux>)
        (x: seq<Uncertain<'ux>>)
        (y: seq<Uncertain<'uy>>)
        (width: float<'ux>)
        : Result<PeakFit<'ux, 'uy>, PeakFailure> list =
        let x, y = Array.ofSeq x, Array.ofSeq y
        let width = float width

        if not (width > 0.0) || Double.IsInfinity width then
            invalidArg "width" (sprintf "Marey: the peaks' width is %g; give a rough FWHM above zero, in x's unit." width)

        if not options.Search && List.isEmpty options.Guesses then
            invalidArg "options" "Marey: with no search and no guesses there are no peaks to fit. Search, or give rough positions."

        if not (options.Window > 0.0) then
            invalidArg "options" (sprintf "Marey: PeakOptions.Window is %g FWHMs; it must be above zero." options.Window)

        if options.MaxRounds < 1 then
            invalidArg "options" "Marey: PeakOptions.MaxRounds must be one or more."

        for g in options.Guesses do
            if Double.IsNaN(float g) || Double.IsInfinity(float g) then
                invalidArg "options" "Marey: a guess is not a finite number."

        let _, xs = LeastSquares.coordinates x
        let _, ys = LeastSquares.coordinates y
        LeastSquares.check "the peaks" 1 xs ys
        LeastSquares.fromScatter "the peaks" (ys |> Array.map (fun c -> c.Standard * c.Standard)) |> ignore
        let xv = xs |> Array.map (fun c -> c.Value)
        let yv = ys |> Array.map (fun c -> c.Value)

        let exclude =
            options.Exclude |> List.map (fun r -> float r.Low, float r.High) |> Array.ofList

        let excludedAt (v: float) = exclude |> Array.tryFind (fun (lo, hi) -> lo <= v && v <= hi)

        let kept =
            Array.init xv.Length id
            |> Array.filter (fun i -> (excludedAt xv.[i]).IsNone)
            |> Array.sortBy (fun i -> xv.[i])

        let given =
            options.Guesses |> List.mapi (fun i g -> Peaks.seed (float g) PeakSource.Guessed i)

        let refused, seeded =
            given
            |> List.partition (fun s -> (excludedAt s.StartsAt).IsSome)

        let refused =
            refused
            |> List.map (fun s ->
                let lo, hi = (excludedAt s.StartsAt).Value
                s, Error(PeakFailure.Excluded(s.StartsAt, lo, hi)))

        let px = kept |> Array.map (fun i -> xv.[i])
        let filtered = Peaks.filter px (kept |> Array.map (fun i -> yv.[i])) (kept |> Array.map (fun i -> ys.[i].Standard)) width

        let found =
            if not options.Search then
                []
            else
                Peaks.candidates px filtered width options.MinSignificance
                |> List.filter (fun (c, _) -> seeded |> List.forall (fun s -> abs (s.StartsAt - c) >= 0.5 * width))
                |> List.map (fun (c, _) -> Peaks.seed c PeakSource.Found -1)

        let groups = Peaks.groups width (seeded @ found) |> Array.ofList

        let results =
            groups
            |> Array.mapi (fun k group ->
                let first = (List.head group).StartsAt
                let last = (List.last group).StartsAt
                let left = if k = 0 then Double.NegativeInfinity else 0.5 * ((List.last groups.[k - 1]).StartsAt + first)
                let right = if k = groups.Length - 1 then Double.PositiveInfinity else 0.5 * (last + (List.head groups.[k + 1]).StartsAt)
                fitGroup options x y xv yv kept exclude (Peaks.near px (snd filtered) width) width left right group)
            |> List.concat
            |> List.append refused
            |> List.filter (fun (s, r) -> s.Origin = PeakSource.Guessed || Result.isOk r)

        if options.Search then
            results |> List.sortBy (fun (s, _) -> s.StartsAt) |> List.map snd
        else
            results |> List.sortBy (fun (s, _) -> s.Rank) |> List.map snd

    /// **Every peak of a spectrum, found and fitted**: `Fit.peaks channels counts 4.0` for peaks
    /// about four channels wide (FWHM). See `peaksWith`, whose defaults it uses with the search on.
    /// The results are in order of position. A peak the search found that the fit then rejects is
    /// left out, so with no guesses every result is `Ok`; the type is a `Result` list because a
    /// guess given to `peaksAt` or `peaksWith` that fails stays in it as an `Error`, with why.
    /// `Fit.heldPeaks` keeps the fits alone.
    let peaks (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) (width: float<'ux>) : Result<PeakFit<'ux, 'uy>, PeakFailure> list =
        peaksWith { PeakOptions.Default with Search = true } x y width

    /// **Peaks fitted from rough positions**, read off the graph, with no search: one result per
    /// guess, in the guesses' order, a fit or why there is none. See `peaksWith`.
    let peaksAt (x: seq<Uncertain<'ux>>) (y: seq<Uncertain<'uy>>) (width: float<'ux>) (guesses: seq<float<'ux>>) : Result<PeakFit<'ux, 'uy>, PeakFailure> list =
        peaksWith { PeakOptions.Default with Search = false; Guesses = List.ofSeq guesses } x y width

    /// **The peaks that held**, in the order given, without the guesses that failed:
    /// `Fit.peaksAt x y 30.0 [ 372.0; 482.0 ] |> Fit.heldPeaks`, ready for `Chart.addPeakFits`.
    let heldPeaks (results: seq<Result<PeakFit<'ux, 'uy>, PeakFailure>>) : PeakFit<'ux, 'uy> list =
        results |> Seq.choose Result.toOption |> List.ofSeq
