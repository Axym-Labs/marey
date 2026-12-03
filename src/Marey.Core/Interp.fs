namespace Marey

/// "affine transforms (decompose to translate/rotate/scale/skew and interpolate the
/// components, never the matrix entries)."
///
/// Componentwise interpolation of the matrix entries between a 0° and a 180° rotation passes
/// through the *zero matrix*: the shape collapses to a point and pops back out. Decomposing
/// first is the difference between a zoom that looks intentional and one that looks broken.
///
/// **This sits above the witness, and `Interpolate` has an `Affine` overload that delegates here.**
/// An earlier version kept the module outside the witness because `Affine<'a,'b>` carries two
/// measure variables and single-variable overloads keep SRTP resolution predictable. That was a
/// precaution, not a measurement: the two-variable overload resolves, and it resolves for the same
/// reason the one-variable ones do — `^T` is concrete at every call site, so the measures are
/// decided before the constraint is solved.
///
/// The precaution was worth taking and worth dropping. It cost nothing to hold, and holding it past
/// the point where an animation wants to tween a transform would have cost the restated-constraint
/// tax at every wrapper that carries one: the alternative to an overload is a second spelling of
/// `Interp.between` that a caller has to know to reach for.
///
/// The functions stay public. A caller who wants the *components* — a renderer that needs the
/// rotation on its own — should not have to interpolate a matrix to get at them.
[<RequireQualifiedAccess>]
module AffineInterp =

    /// QR-style decomposition: `M = R(theta) · [[sx, sy·k], [0, sy]]`, plus a translation.
    [<Struct>]
    type Decomposed<[<Measure>] 'a, [<Measure>] 'b> =
        { Translate: Vec2<'b>
          Rotation: float<rad>
          ScaleX: float<'b / 'a>
          ScaleY: float<'b / 'a>
          /// Dimensionless shear factor.
          Shear: float }

    let decompose (t: Affine<'a, 'b>) : Decomposed<'a, 'b> =
        let det = Affine.determinant t
        let r = sqrt (t.M11 * t.M11 + t.M21 * t.M21)

        if float r = 0.0 then
            // Degenerate: no recoverable rotation. Preserve what is left rather than
            // producing NaNs that then propagate through an entire animation.
            { Translate = { X = t.Dx; Y = t.Dy }
              Rotation = 0.0<rad>
              ScaleX = LanguagePrimitives.FloatWithMeasure<'b / 'a> 0.0
              ScaleY = t.M22
              Shear = 0.0 }
        else
            let sx = r
            let sy = det / r

            { Translate = { X = t.Dx; Y = t.Dy }
              Rotation = atan2 (float t.M21) (float t.M11) * 1.0<rad>
              ScaleX = sx
              ScaleY = sy
              Shear = if float det = 0.0 then 0.0 else float ((t.M11 * t.M12 + t.M21 * t.M22) / det) }

    let recompose (d: Decomposed<'a, 'b>) : Affine<'a, 'b> =
        let th = d.Rotation / 1.0<rad>
        let c = cos th
        let s = sin th
        let shx = d.ScaleY * d.Shear

        { M11 = c * d.ScaleX
          M12 = c * shx - s * d.ScaleY
          M21 = s * d.ScaleX
          M22 = s * shx + c * d.ScaleY
          Dx = d.Translate.X
          Dy = d.Translate.Y }

    /// Shortest-arc angle interpolation, so a 350° -> 10° tween goes forwards through 0°
    /// rather than backwards through the whole circle.
    let private lerpAngle (a: float<rad>) (b: float<rad>) (t: float) : float<rad> =
        let twoPi = 2.0 * System.Math.PI * 1.0<rad>
        let mutable d = (b - a) % twoPi

        if d > twoPi / 2.0 then d <- d - twoPi
        elif d < -twoPi / 2.0 then d <- d + twoPi

        a + d * t

    let lerp (t: float) (a: Affine<'a, 'b>) (b: Affine<'a, 'b>) : Affine<'a, 'b> =
        let da = decompose a
        let db = decompose b

        recompose
            { Translate = Vec2.lerp t da.Translate db.Translate
              Rotation = lerpAngle da.Rotation db.Rotation t
              ScaleX = da.ScaleX + (db.ScaleX - da.ScaleX) * t
              ScaleY = da.ScaleY + (db.ScaleY - da.ScaleY) * t
              Shear = da.Shear + (db.Shear - da.Shear) * t }


/// **Interpolating paint and stroke**, which the witness's `Paint` and `Stroke` members delegate to.
///
/// Two paints of one kind meet stop by stop; a solid meets a gradient as that gradient in the
/// solid's colour throughout; two kinds with no common form (a linear gradient and a radial one, or
/// a kind added later) change at the halfway point, their colours already mixed halfway, so the
/// picture changes shape there and not colour. Nothing fades: a paint opaque at both ends is opaque
/// at every instant. Colours keep their chroma on the way (`colour`), so nothing greys either.
[<RequireQualifiedAccess>]
module PaintInterp =

    /// Whether an Oklab point is inside sRGB: its linear channels in [0, 1], a hair either side
    /// allowed for the round trip's ~1e-6. The matrices are `Color.ofOklab`'s, before its transfer
    /// curve and clamp.
    let private inGamut (l: float) (a: float) (b: float) : bool =
        let l' = l + 0.3963377774 * a + 0.2158037573 * b
        let m' = l - 0.1055613458 * a - 0.0638541728 * b
        let s' = l - 0.0894841775 * a - 1.2914855480 * b
        let l3, m3, s3 = l' * l' * l', m' * m' * m', s' * s' * s'
        let r = 4.0767416621 * l3 - 3.3077115913 * m3 + 0.2309699292 * s3
        let g = -1.2684380046 * l3 + 2.6097574011 * m3 - 0.3413193965 * s3
        let bl = -0.0041960863 * l3 - 0.7034186147 * m3 + 1.7076147010 * s3
        let e = 1e-7
        r >= -e && r <= 1.0 + e && g >= -e && g <= 1.0 + e && bl >= -e && bl <= 1.0 + e

    /// One colour toward another, keeping its chroma: lightness and alpha straight, the hue along
    /// the straight Oklab line between the two (so it turns the shorter way, and stays put when an
    /// end is grey), the chroma straight from one end's to the other's. Plain `Color.mix` drops
    /// blue to yellow to chroma 0.02 halfway; this asks for 0.17. Where sRGB cannot show the
    /// chroma asked for at that lightness and hue, the chroma shrinks until it can, so the hue is
    /// kept and only what the gamut forces is lost. It adds only `+ − × ÷ √` to `Color.mix`'s own
    /// conversions, no trigonometry, whose last bit .NET and Node round differently. `Color`'s own
    /// witness stays on `Color.mix`.
    let colour (t: float) (a: Color) (b: Color) : Color =
        if t = 0.0 then
            a
        elif t = 1.0 then
            b
        else
            let x = Color.toOklab a
            let y = Color.toOklab b
            let cx = sqrt (x.A * x.A + x.B * x.B)
            let cy = sqrt (y.A * y.A + y.B * y.B)
            let ma = x.A + (y.A - x.A) * t
            let mb = x.B + (y.B - x.B) * t
            let m = sqrt (ma * ma + mb * mb)
            let c = cx + (cy - cx) * t

            // The line passes through grey only between two opposite hues of equal chroma; turn
            // a quarter from the first there, so the colour keeps its chroma.
            let ua, ub =
                if m > 1e-12 then ma / m, mb / m
                elif cx > 1e-12 then -x.B / cx, x.A / cx
                else 0.0, 0.0

            let l = x.L + (y.L - x.L) * t
            let mutable k = c

            if not (inGamut l (ua * k) (ub * k)) then
                let mutable lo = 0.0
                let mutable hi = k

                for _ in 1..40 do
                    let mid = 0.5 * (lo + hi)
                    if inGamut l (ua * mid) (ub * mid) then lo <- mid else hi <- mid

                k <- lo

            Color.ofOklab
                { L = l
                  A = ua * k
                  B = ub * k
                  Alpha = x.Alpha + (y.Alpha - x.Alpha) * t }

    /// A gradient's colour at an offset, as a renderer draws it: straight between the stops either
    /// side, held beyond the first and the last.
    let private sample (stops: GradientStop[]) (offset: float) : Color =
        if stops.Length = 0 then
            Color.rgb 0.0 0.0 0.0
        elif offset <= stops.[0].Offset then
            stops.[0].Color
        elif offset >= stops.[stops.Length - 1].Offset then
            stops.[stops.Length - 1].Color
        else
            let mutable i = 0

            while i < stops.Length - 2 && stops.[i + 1].Offset < offset do
                i <- i + 1

            let a, b = stops.[i], stops.[i + 1]
            let span = b.Offset - a.Offset
            let f = if span > 0.0 then (offset - a.Offset) / span else 0.0

            { R = a.Color.R + (b.Color.R - a.Color.R) * f
              G = a.Color.G + (b.Color.G - a.Color.G) * f
              B = a.Color.B + (b.Color.B - a.Color.B) * f
              A = a.Color.A + (b.Color.A - a.Color.A) * f }

    /// Both stop sets over the same offsets: their own when they have the same count, every
    /// offset either has otherwise, each side sampled there.
    let private common (a: GradientStop[]) (b: GradientStop[]) : GradientStop[] * GradientStop[] =
        if a.Length = b.Length then
            a, b
        else
            let offsets = Array.append (a |> Array.map (fun s -> s.Offset)) (b |> Array.map (fun s -> s.Offset)) |> Array.distinct |> Array.sort
            offsets |> Array.map (fun o -> { Offset = o; Color = sample a o }),
            offsets |> Array.map (fun o -> { Offset = o; Color = sample b o })

    let private stops (t: float) (a: GradientStop[]) (b: GradientStop[]) : GradientStop[] =
        let a, b = common a b
        Array.map2 (fun (x: GradientStop) (y: GradientStop) -> { Offset = x.Offset + (y.Offset - x.Offset) * t; Color = colour t x.Color y.Color }) a b

    /// A solid as a gradient of `like`'s kind and geometry, in that colour at each of its offsets.
    let private asGradient (c: Color) (like: Paint) : Paint =
        let flat (ss: GradientStop[]) = ss |> Array.map (fun s -> { s with Color = c })

        match like with
        | LinearGradient(f, u, ss) -> LinearGradient(f, u, flat ss)
        | RadialGradient(o, r, ss) -> RadialGradient(o, r, flat ss)
        | other -> other

    let private stopsOf (p: Paint) : GradientStop[] option =
        match p with
        | LinearGradient(_, _, ss)
        | RadialGradient(_, _, ss) -> Some ss
        | _ -> None

    let private withStops (ss: GradientStop[]) (p: Paint) : Paint =
        match p with
        | LinearGradient(f, u, _) -> LinearGradient(f, u, ss)
        | RadialGradient(o, r, _) -> RadialGradient(o, r, ss)
        | other -> other

    /// `a` toward `b` by `t`. `t = 0` is `a` and `t = 1` is `b`, exactly.
    let lerp (t: float) (a: Paint) (b: Paint) : Paint =
        if t = 0.0 then
            a
        elif t = 1.0 then
            b
        else
            let rec go (a: Paint) (b: Paint) =
                match a, b with
                | Solid x, Solid y -> Solid(colour t x y)
                | LinearGradient(f1, u1, s1), LinearGradient(f2, u2, s2) -> LinearGradient(Vec2.lerp t f1 f2, Vec2.lerp t u1 u2, stops t s1 s2)
                | RadialGradient(o1, r1, s1), RadialGradient(o2, r2, s2) -> RadialGradient(Vec2.lerp t o1 o2, r1 + (r2 - r1) * t, stops t s1 s2)
                | Solid x, (LinearGradient _ | RadialGradient _) -> go (asGradient x b) b
                | (LinearGradient _ | RadialGradient _), Solid y -> go a (asGradient y a)
                | _ ->
                    // No common form: the shape changes at the halfway point, the colours mixed.
                    match stopsOf a, stopsOf b with
                    | Some sa, Some sb ->
                        let mixed = stops t sa sb
                        withStops mixed (if t < 0.5 then a else b)
                    | _ -> if t < 0.5 then a else b

            go a b

    /// A dash pattern repeated until it is `n` entries long.
    let private cycle (n: int) (d: float<px>[]) = Array.init n (fun i -> d.[i % d.Length])

    let rec private gcd (a: int) (b: int) = if b = 0 then a else gcd b (a % b)

    /// `a` toward `b` by `t`: paint as above, width, dash offset and miter limit straight, the
    /// dash patterns entry by entry once each is repeated to a common length (a solid line is a
    /// dash with no gap), and caps and joins changing at the halfway point.
    let stroke (t: float) (a: Stroke) (b: Stroke) : Stroke =
        if t = 0.0 then
            a
        elif t = 1.0 then
            b
        else
            let dash =
                match a.Dash, b.Dash with
                | [||], [||] -> [||]
                | da, db ->
                    let solidLike (other: float<px>[]) = [| other.[0]; 0.0<px> |]
                    let da = if da.Length = 0 then solidLike db else da
                    let db = if db.Length = 0 then solidLike da else db
                    let n = da.Length / gcd da.Length db.Length * db.Length

                    if n > 64 then
                        if t < 0.5 then a.Dash else b.Dash
                    else
                        Array.map2 (fun (x: float<px>) y -> x + (y - x) * t) (cycle n da) (cycle n db)

            { Paint = lerp t a.Paint b.Paint
              Width = a.Width + (b.Width - a.Width) * t
              Dash = dash
              DashOffset = a.DashOffset + (b.DashOffset - a.DashOffset) * t
              Cap = if t < 0.5 then a.Cap else b.Cap
              Join = if t < 0.5 then a.Join else b.Join
              MiterLimit = a.MiterLimit + (b.MiterLimit - a.MiterLimit) * t }

/// Interpolation as a type class.
///
/// F# has no higher-kinded types, so this is SRTP against a witness type. Three findings are baked
/// into the shape of this file, and every one of them cost real time to
/// diagnose:
///
/// * **Every overload is measure-generic from its first line.** An `Interp` declared
///   as `(a: float, ...)` *rejects* `float<m>`: measures are erased at runtime but they are
///   absolutely present during overload resolution. `float<'u>` subsumes the unitless case,
///   because `float = float<1>`.
/// * **The member is called `Interp`, never `Lerp`.** .NET 9 added `System.Double.Lerp`
///   to the numeric interfaces, and it produces an ambiguous-overload error against a witness
///   of the same name. Check `Clamp`, `Sign`, `Abs`, `Min`, `Max`, `CreateChecked` before
///   naming any future SRTP member.
/// * **The constraint is restated in full at every wrapper level.** Omit it and the
///   first call site monomorphises the whole chain; the errors then surface at the *other*
///   call sites, pointing at innocent code.
[<Sealed; AbstractClass>]
type Interpolate private () =

    /// Unit-generic numeric interpolation. `Interp(0.0<m>, 10.0<m>, 0.5) = 5.0<m>`.
    static member inline Interp(a: float<'u>, b: float<'u>, t: float) : float<'u> = a + (b - a) * t

    static member inline Interp(a: float32, b: float32, t: float) : float32 = a + (b - a) * float32 t

    static member inline Interp(a: Vec2<'u>, b: Vec2<'u>, t: float) : Vec2<'u> = Vec2.lerp t a b

    static member inline Interp(a: Vec3<'u>, b: Vec3<'u>, t: float) : Vec3<'u> = Vec3.lerp t a b

    /// Colour interpolation goes through **Oklab**, not sRGB. An sRGB lerp between
    /// two saturated colours passes through a desaturated grey; a perceptual one does not.
    /// Making this the default — rather than an option on a palette somewhere — is what stops
    /// the wrong thing being easy.
    static member inline Interp(a: Color, b: Color, t: float) : Color = Color.mix t a b

    static member inline Interp(a: Rect<'u>, b: Rect<'u>, t: float) : Rect<'u> =
        { X0 = a.X0 + (b.X0 - a.X0) * t
          Y0 = a.Y0 + (b.Y0 - a.Y0) * t
          X1 = a.X1 + (b.X1 - a.X1) * t
          Y1 = a.Y1 + (b.Y1 - a.Y1) * t }

    /// `Affine` joins the witness, and it is the one overload that is not componentwise.
    /// It decomposes to translate/rotate/scale/skew first, because the componentwise answer
    /// collapses a half-turn through the zero matrix. See `AffineInterp` above for the argument
    /// and for the degenerate cases.
    static member inline Interp(a: Affine<'a, 'b>, b: Affine<'a, 'b>, t: float) : Affine<'a, 'b> =
        AffineInterp.lerp t a b

    /// A paint: kind for kind, stop by stop, a solid meeting a gradient as that gradient in its
    /// colour. See `PaintInterp`.
    static member Interp(a: Paint, b: Paint, t: float) : Paint = PaintInterp.lerp t a b

    /// A stroke: its paint as a paint is, its widths and dashes straight, its caps and joins
    /// changing halfway. See `PaintInterp.stroke`.
    static member Interp(a: Stroke, b: Stroke, t: float) : Stroke = PaintInterp.stroke t a b

/// The SRTP call sites. `betweenWith` names the witness explicitly; `between` fixes it to the
/// built-in `Interpolate` and is what everything else in the library calls.
[<RequireQualifiedAccess>]
module Interp =

    /// Generic over the witness type, so a downstream package can supply its own overloads
    /// for its own types without reopening `Interpolate`.
    let inline betweenWith< ^W, ^T when (^W or ^T): (static member Interp: ^T * ^T * float -> ^T)>
        (a: ^T)
        (b: ^T)
        (t: float)
        : ^T =
        ((^W or ^T): (static member Interp: ^T * ^T * float -> ^T) (a, b, t))

    /// The constraint below is *not* redundant with the one on `betweenWith`. Deleting it
    /// compiles, and then breaks the second call site in the program with a type error naming
    /// the first call site's type. Every public wrapper restates it.
    let inline between< ^T when (Interpolate or ^T): (static member Interp: ^T * ^T * float -> ^T)>
        (a: ^T)
        (b: ^T)
        (t: float)
        : ^T =
        betweenWith<Interpolate, ^T> a b t

    /// Interpolate along a sequence of stops given as `(position, value)` in ascending
    /// position order. Colour ramps, multi-stop gradients and keyframed properties are all
    /// this function.
    let inline stops< ^T when (Interpolate or ^T): (static member Interp: ^T * ^T * float -> ^T)>
        (xs: (float * ^T)[])
        (t: float)
        : ^T =
        if xs.Length = 0 then
            invalidArg "xs" "Marey: interpolation needs at least one stop."
        elif xs.Length = 1 || t <= fst xs.[0] then
            snd xs.[0]
        elif t >= fst xs.[xs.Length - 1] then
            snd xs.[xs.Length - 1]
        else
            // Linear scan: stop counts are small (a colour ramp has 3-11 stops) and a scan
            // beats a binary search plus branch misprediction at that size.
            let mutable i = 0

            while i < xs.Length - 2 && fst xs.[i + 1] < t do
                i <- i + 1

            let x0, v0 = xs.[i]
            let x1, v1 = xs.[i + 1]
            let span = x1 - x0
            let local = if span = 0.0 then 0.0 else (t - x0) / span
            between< ^T> v0 v1 local
