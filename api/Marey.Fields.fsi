namespace Marey

    type ScalarGrid<[<Measure>] 'x,[<Measure>] 'y,[<Measure>] 'v> =
        {

          Xs: float<'x> array

          Ys: float<'y> array
          Values: float<'v> array
        }

    type VectorGrid<[<Measure>] 'x,[<Measure>] 'y,[<Measure>] 'u,[<Measure>] 'w> =
        {
          Xs: float<'x> array
          Ys: float<'y> array
          U: float<'u> array
          W: float<'w> array
        }

    [<AutoOpen>]
    module GridAxes =

        [<RequireQualifiedAccess>]
        module Grid =

            [<Literal>]
            val DefaultCount: int = 64

            val linear:
              lo: float<'x> -> hi: float<'x> -> count: int -> float<'x> array

            val log:
              lo: float<'x> -> hi: float<'x> -> count: int -> float<'x> array

    [<RequireQualifiedAccess>]
    type PixelOrigin =

        | Upper

        | Lower

    [<RequireQualifiedAccess>]
    module ScalarGrid =

        val create:
          xs: float<'x> seq ->
            ys: float<'y> seq -> values: float<'v> seq -> ScalarGrid<'x,'y,'v>

        val ofPixelRows:
          origin: PixelOrigin ->
            x0: float<'x> * x1: float<'x> ->
              y0: float<'y> * y1: float<'y> ->
                rows: float<'v> seq seq -> ScalarGrid<'x,'y,'v>

        val ofPixels:
          origin: PixelOrigin ->
            x0: float<'x> * x1: float<'x> ->
              y0: float<'y> * y1: float<'y> ->
                a: float<'v> array2d -> ScalarGrid<'x,'y,'v>

        val sample:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            f: (float<'x> -> float<'y> -> float<'v>) -> ScalarGrid<'x,'y,'v>

        val at:
          g: ScalarGrid<'x,'y,'v> -> x: float<'x> -> y: float<'y> -> float<'v>

        val missing: g: ScalarGrid<'x,'y,'v> -> int

        val range: g: ScalarGrid<'x,'y,'v> -> (float<'v> * float<'v>) option

        val map:
          f: (float<'v> -> float<'r>) ->
            g: ScalarGrid<'x,'y,'v> -> ScalarGrid<'x,'y,'r>

    [<RequireQualifiedAccess>]
    module VectorGrid =

        val create:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            u: float<'u> seq -> w: float<'w> seq -> VectorGrid<'x,'y,'u,'w>

        val sample:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            f: (float<'x> -> float<'y> -> struct (float<'u> * float<'w>)) ->
            VectorGrid<'x,'y,'u,'w>

        val at:
          g: VectorGrid<'x,'y,'u,'w> ->
            x: float<'x> -> y: float<'y> -> struct (float<'u> * float<'w>)

        val u: g: VectorGrid<'x,'y,'u,'w> -> ScalarGrid<'x,'y,'u>

        val w: g: VectorGrid<'x,'y,'u,'w> -> ScalarGrid<'x,'y,'w>

        val magnitude: g: VectorGrid<'x,'y,'v,'v> -> ScalarGrid<'x,'y,'v>

        val missing: g: VectorGrid<'x,'y,'u,'w> -> int

namespace Marey

    type TriMesh<[<Measure>] 'x,[<Measure>] 'y> =
        {
          Xs: float<'x> array
          Ys: float<'y> array
          Triangles: int array
        }

        static member Delaunay: xs: float seq * ys: float seq -> TriMesh<1,1>

    [<RequireQualifiedAccess>]
    module TriMesh =

        val delaunay: xs: float<'x> seq -> ys: float<'y> seq -> TriMesh<'x,'y>

        val ofTriangles:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            triangles: (int * int * int) seq -> TriMesh<'x,'y>

        val count: m: TriMesh<'x,'y> -> int

        val withoutLongerThan:
          d: float<'u> -> m: TriMesh<'u,'u> -> TriMesh<'u,'u>

        val edges: m: TriMesh<'x,'y> -> (int * int) array

        val interpolate:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            values: float<'v> seq -> m: TriMesh<'x,'y> -> ScalarGrid<'x,'y,'v>

namespace Marey

    type Flow<[<Measure>] 'x,[<Measure>] 'y,[<Measure>] 't> =
        float<'x> -> float<'y> -> struct (float<'x/'t> * float<'y/'t>)

    type Field2<[<Measure>] 'x,[<Measure>] 'v> = Vec2<'x> -> Vec2<'v>

    type Scalar2<[<Measure>] 'x,[<Measure>] 'v> = Vec2<'x> -> float<'v>

    type Jacobian<[<Measure>] 'x,[<Measure>] 'y,[<Measure>] 'u,[<Measure>] 'w> =
        {
          DuDx: ScalarGrid<'x,'y,'u/'x>
          DuDy: ScalarGrid<'x,'y,'u/'y>
          DwDx: ScalarGrid<'x,'y,'w/'x>
          DwDy: ScalarGrid<'x,'y,'w/'y>
        }

    [<RequireQualifiedAccess>]
    module Field =

        val sampleScalar:
          xs: float<'x> seq ->
            ys: float<'x> seq -> f: Scalar2<'x,'v> -> ScalarGrid<'x,'x,'v>

        val sample:
          xs: float<'x> seq ->
            ys: float<'x> seq -> f: Field2<'x,'v> -> VectorGrid<'x,'x,'v,'v>

        val sampleFlow:
          xs: float<'x> seq ->
            ys: float<'y> seq ->
            f: Flow<'x,'y,'t> -> VectorGrid<'x,'y,'x/'t,'y/'t>

        val grad: g: ScalarGrid<'x,'y,'v> -> VectorGrid<'x,'y,'v/'x,'v/'y>

        val div: g: VectorGrid<'x,'y,'u,'u 'y/'x> -> ScalarGrid<'x,'y,'u/'x>

        val curl: g: VectorGrid<'x,'x,'v,'v> -> ScalarGrid<'x,'x,'v/'x>

        val laplacian: g: ScalarGrid<'x,'x,'v> -> ScalarGrid<'x,'x,'v/'x ^ 2>

        val jacobian: g: VectorGrid<'x,'y,'u,'w> -> Jacobian<'x,'y,'u,'w>

        val withContourLabels: fig: Figure -> Figure

        val withContourLabelFormat: format: TickFormat -> fig: Figure -> Figure

        [<Literal>]
        val DefaultSeparation: float = 16

        val licDefaults: LicOptions

    [<AbstractClass; Sealed; Class>]
    type Field =

        static member
          Bands: g: ScalarGrid<1,1,1> *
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
          BandsWith: ramp: Ramp * levels: float seq * g: ScalarGrid<1,1,1> *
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
          Contours: g: ScalarGrid<1,1,1> *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] xUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          ContoursAt: levels: float seq * g: ScalarGrid<1,1,1> *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Directions: g: VectorGrid<1,1,1,1> *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Heatmap: g: ScalarGrid<1,1,1> *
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
          HeatmapWith: ramp: Ramp * smooth: bool * g: ScalarGrid<1,1,1> *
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
          Lic: g: VectorGrid<1,1,1,1> *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] xUnit: IUnit *
               [<System.Runtime.InteropServices.Optional;
                 System.Runtime.InteropServices.DefaultParameterValue
                 ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          LicBy: g: VectorGrid<1,1,1,1> *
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
          LicByWith: options: LicOptions * g: VectorGrid<1,1,1,1> *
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
          LicWith: options: LicOptions * g: VectorGrid<1,1,1,1> *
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
          Quiver: g: VectorGrid<1,1,1,1> *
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
          QuiverBy: g: VectorGrid<1,1,1,1> *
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
          Streamlines: g: VectorGrid<1,1,1,1> *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] xUnit: IUnit *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          StreamlinesBy: g: VectorGrid<1,1,1,1> *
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
          StreamlinesWith: separation: float<px> * g: VectorGrid<1,1,1,1> *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] xUnit: IUnit *
                           [<System.Runtime.InteropServices.Optional;
                             System.Runtime.InteropServices.DefaultParameterValue
                             ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Tribands: mesh: TriMesh<1,1> * values: float seq *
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
          TribandsWith: ramp: Ramp * levels: float seq * mesh: TriMesh<1,1> *
                        values: float seq *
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
          Tricontours: mesh: TriMesh<1,1> * values: float seq *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] xUnit: IUnit *
                       [<System.Runtime.InteropServices.Optional;
                         System.Runtime.InteropServices.DefaultParameterValue
                         ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          TricontoursAt: levels: float seq * mesh: TriMesh<1,1> *
                         values: float seq *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] xUnit: IUnit *
                         [<System.Runtime.InteropServices.Optional;
                           System.Runtime.InteropServices.DefaultParameterValue
                           ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Tripcolor: mesh: TriMesh<1,1> * values: float seq *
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
          TripcolorWith: ramp: Ramp * smooth: bool * mesh: TriMesh<1,1> *
                         values: float seq *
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
          Triplot: mesh: TriMesh<1,1> *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] xUnit: IUnit *
                   [<System.Runtime.InteropServices.Optional;
                     System.Runtime.InteropServices.DefaultParameterValue
                     ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          WithContourLabels: [<System.Runtime.InteropServices.Optional;
                               System.Runtime.InteropServices.DefaultParameterValue
                               ((null :> obj))>] valueUnit: IUnit ->
                               (Figure -> Figure)

namespace Marey

    [<RequireQualifiedAccess>]
    type FixedPointKind =

        | Saddle

        | Node of stable: bool

        | Focus of stable: bool

        | Centre

        | Degenerate

    [<Struct>]
    type Eigenvalue<[<Measure>] 't> =
        {
          Re: float</'t>
          Im: float</'t>
        }

    type FixedPoint<[<Measure>] 'x,[<Measure>] 'y,[<Measure>] 't> =
        {
          X: float<'x>
          Y: float<'y>
          Kind: FixedPointKind

          Trace: float</'t>

          Determinant: float</'t ^ 2>

          Eigenvalues: Eigenvalue<'t> * Eigenvalue<'t>
        }

    [<RequireQualifiedAccess>]
    module FixedPoint =

        val kindName: kind: FixedPointKind -> string

    [<RequireQualifiedAccess>]
    module Phase =

        [<Literal>]
        val CentreTolerance: float = 0.001

        val classify:
          centreTolerance: float ->
            trace: float</'t> ->
            det: float</'t ^ 2> ->
            FixedPointKind * (Eigenvalue<'t> * Eigenvalue<'t>)

        val fixedPointsWith:
          centreTolerance: float ->
            g: VectorGrid<'x,'y,'x/'t,'y/'t> -> FixedPoint<'x,'y,'t> array

        val fixedPoints:
          g: VectorGrid<'x,'y,'x/'t,'y/'t> -> FixedPoint<'x,'y,'t> array

    [<AbstractClass; Sealed; Class>]
    type Phase =

        static member
          Describe: p: FixedPoint<1,1,1> *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] xUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] yUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] timeUnit: IUnit -> string

        static member
          Marks: points: FixedPoint<1,1,1> seq *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] xUnit: IUnit *
                 [<System.Runtime.InteropServices.Optional;
                   System.Runtime.InteropServices.DefaultParameterValue
                   ((null :> obj))>] yUnit: IUnit -> Figure option

        static member
          Nullclines: g: VectorGrid<1,1,1,1> *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] xUnit: IUnit *
                      [<System.Runtime.InteropServices.Optional;
                        System.Runtime.InteropServices.DefaultParameterValue
                        ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          Portrait: g: VectorGrid<1,1,1,1> *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] xUnit: IUnit *
                    [<System.Runtime.InteropServices.Optional;
                      System.Runtime.InteropServices.DefaultParameterValue
                      ((null :> obj))>] yUnit: IUnit -> Figure

        static member
          PortraitWith: separation: float<px> * g: VectorGrid<1,1,1,1> *
                        [<System.Runtime.InteropServices.Optional;
                          System.Runtime.InteropServices.DefaultParameterValue
                          ((null :> obj))>] xUnit: IUnit *
                        [<System.Runtime.InteropServices.Optional;
                          System.Runtime.InteropServices.DefaultParameterValue
                          ((null :> obj))>] yUnit: IUnit -> Figure

namespace Marey.UnitsOfMeasure

    [<RequireQualifiedAccess>]
    module Field =

        val heatmapWith:
          ramp: Marey.Ramp ->
            smooth: bool ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val mesh:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> ->
            xEdges: float<'x> seq ->
            yEdges: float<'y> seq -> values: float<'v> seq -> Marey.Figure

        val heatmap:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val withContourLabels:
          uv: Marey.U<'v> -> fig: Marey.Figure -> Marey.Figure

        val contoursAt:
          levels: float<'v> seq ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val contours:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val bandsWith:
          ramp: Marey.Ramp ->
            levels: float<'v> seq ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val bands:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.ScalarGrid<'x,'y,'v> -> Marey.Figure

        val tricontoursAt:
          levels: float<'v> seq ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val tricontours:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val tribandsWith:
          ramp: Marey.Ramp ->
            levels: float<'v> seq ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val tribands:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val tripcolorWith:
          ramp: Marey.Ramp ->
            smooth: bool ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val tripcolor:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> ->
            m: Marey.TriMesh<'x,'y> -> values: float<'v> seq -> Marey.Figure

        val triplot:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> m: Marey.TriMesh<'x,'y> -> Marey.Figure

        val quiver:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.VectorGrid<'x,'y,'v,'v> -> Marey.Figure

        val quiverBy:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.VectorGrid<'x,'y,'v,'v> -> Marey.Figure

        val directions:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val streamlinesWith:
          separation: float<Marey.px> ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val streamlines:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val streamlinesBy:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.VectorGrid<'x,'y,'v,'v> -> Marey.Figure

        val licWith:
          options: Marey.LicOptions ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val lic:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val licByWith:
          options: Marey.LicOptions ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.VectorGrid<'x,'y,'v,'v> -> Marey.Figure

        val licBy:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            uv: Marey.U<'v> -> g: Marey.VectorGrid<'x,'y,'v,'v> -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes the values' witness: Field.withContourLabels. Field.WithContourLabels(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val WithContourLabels: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.heatmapWith. Field.HeatmapWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val HeatmapWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tricontoursAt. Field.TricontoursAt(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val TricontoursAt: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tricontours. Field.Tricontours(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Tricontours: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tribandsWith. Field.TribandsWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val TribandsWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tribands. Field.Tribands(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Tribands: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tripcolorWith. Field.TripcolorWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val TripcolorWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.tripcolor. Field.Tripcolor(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Tripcolor: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.triplot. Field.Triplot(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Triplot: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.mesh. Field.Mesh(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Mesh: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.heatmap. Field.Heatmap(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Heatmap: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.contoursAt. Field.ContoursAt(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val ContoursAt: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.contours. Field.Contours(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Contours: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.bandsWith. Field.BandsWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val BandsWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.bands. Field.Bands(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Bands: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.quiver. Field.Quiver(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Quiver: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.quiverBy. Field.QuiverBy(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val QuiverBy: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.directions. Field.Directions(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Directions: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.streamlinesWith. Field.StreamlinesWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val StreamlinesWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.streamlines. Field.Streamlines(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Streamlines: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.streamlinesBy. Field.StreamlinesBy(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val StreamlinesBy: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.licWith. Field.LicWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val LicWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.lic. Field.Lic(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Lic: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.licByWith. Field.LicByWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val LicByWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Field.licBy. Field.LicBy(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val LicBy: obj -> Marey.Figure

    [<RequireQualifiedAccess>]
    module Phase =

        val nullclines:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> -> g: Marey.VectorGrid<'x,'y,'u,'w> -> Marey.Figure

        val marks:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            points: Marey.FixedPoint<'x,'y,'t> seq -> Marey.Figure option

        val portraitWith:
          separation: float<Marey.px> ->
            ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            g: Marey.VectorGrid<'x,'y,'x/'t,'y/'t> -> Marey.Figure

        val portrait:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            g: Marey.VectorGrid<'x,'y,'x/'t,'y/'t> -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Phase.nullclines. Phase.Nullclines(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Nullclines: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Phase.marks. Phase.Marks(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Marks: obj -> Marey.Figure option

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Phase.portraitWith. Phase.PortraitWith(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val PortraitWith: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: Phase.portrait. Phase.Portrait(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Portrait: obj -> Marey.Figure

        [<System.Obsolete
          ("Marey.UnitsOfMeasure is open, so this takes a witness per unit: FixedPoint.describe. Phase.Describe(…) is the unit-optional spelling, for code that does not open this namespace.",
           true)>]
        val Describe: obj -> string

    [<RequireQualifiedAccess>]
    module FixedPoint =

        val describe:
          ux: Marey.U<'x> ->
            uy: Marey.U<'y> ->
            ut: Marey.U<'t> -> p: Marey.FixedPoint<'x,'y,'t> -> string

namespace Marey.CSharp

    [<AbstractClass; Sealed; Class>]
    type Grids =

        static member
          Curl: g: Marey.VectorGrid<1,1,1,1> -> Marey.ScalarGrid<1,1,1>

        static member
          Divergence: g: Marey.VectorGrid<1,1,1,1> -> Marey.ScalarGrid<1,1,1>

        static member
          FixedPoints: g: Marey.VectorGrid<1,1,1,1> ->
                         Marey.FixedPoint<1,1,1> array

        static member
          Gradient: g: Marey.ScalarGrid<1,1,1> -> Marey.VectorGrid<1,1,1,1>

        static member
          Laplacian: g: Marey.ScalarGrid<1,1,1> -> Marey.ScalarGrid<1,1,1>

        static member Linear: lo: float * hi: float * count: int -> float array

        static member Log: lo: float * hi: float * count: int -> float array

        static member
          OfPixels: origin: Marey.PixelOrigin * x0: float * x1: float *
                    y0: float * y1: float * a: float array2d ->
                      Marey.ScalarGrid<1,1,1>

        static member
          Scalar: xs: float seq * ys: float seq *
                  f: System.Func<float,float,float> -> Marey.ScalarGrid<1,1,1>

        static member
          Vector: xs: float seq * ys: float seq *
                  f: System.Func<float,float,struct (float * float)> ->
                    Marey.VectorGrid<1,1,1,1>
