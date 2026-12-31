using Exchange.Midlayer;
using static PKToy.Exchange.Kernel;

namespace PKToy.Exchange;

public unsafe sealed class FromKernel
{
    double uncertainty;
    readonly MidMgr mid = new();
    readonly Dictionary<int, VertexObj> vertices = [];
    readonly Dictionary<int, EdgeObj> edges = [];

    internal static int[] Tags(int tag, delegate* managed<int, int*, int**, int> ask)
    {
        using PKScopeArray<int> a = new();
        Check(ask(tag, &a.size, &a.data));
        return a.Span.ToArray();
    }

    static int Class(int tag)
    {
        int kind;
        Check(PK_ENTITY_ask_class(tag, &kind));
        return kind;
    }

    static Vector3D Point(PK_VECTOR_t p) => new(p.coord[0], p.coord[1], p.coord[2]);
    static Vector3D Dir(PK_VECTOR1_t p) => new(p.coord[0], p.coord[1], p.coord[2]);
    static Axis3D Frame(PK_AXIS2_sf_t a) => new() { Location = Point(a.location), Axis = Dir(a.axis), RefDir = Dir(a.ref_direction) };

    static Knots Knot(int degree, int n, double* values, int* mult, bool closed)
        => new(degree, new Span<double>(values, n).ToArray(), new Span<int>(mult, n).ToArray(), closed);

    static void Grid(Spline s, int n, int dim, double* data)
    {
        if (dim != 3 && dim != 4) throw new NotSupportedException($"Vertex dimension {dim}");
        s.Poles = new Vector3D[n];
        if (dim == 4) s.Weights = new double[n];
        for (int i = 0; i < n; i++, data += dim)
        {
            double w = 1;
            if (dim == 4) s.Weights![i] = w = data[3];
            s.Poles[i] = new(data[0] / w, data[1] / w, data[2] / w);
        }
    }

    static ICurveObj Curve(int tag)
    {
        switch (Class(tag))
        {
            case PK_CLASS_line:
                PK_LINE_sf_t l;
                Check(PK_LINE_ask(tag, &l));
                return new LineObj { BasisSet = new() { Location = Point(l.basis_set.location), Axis = Dir(l.basis_set.axis) } };
            case PK_CLASS_circle:
                PK_CIRCLE_sf_t c;
                Check(PK_CIRCLE_ask(tag, &c));
                return new CircleObj { BasisSet = Frame(c.basis_set), Radius = c.radius };
            case PK_CLASS_ellipse:
                PK_ELLIPSE_sf_t e;
                Check(PK_ELLIPSE_ask(tag, &e));
                return new EllipseObj { Frame = Frame(e.basis_set), Major = e.R1, Minor = e.R2 };
            case PK_CLASS_bcurve:
                PK_BCURVE_sf_t b;
                Check(PK_BCURVE_ask(tag, &b));
                try
                {
                    if (b.is_periodic) throw new NotSupportedException("Periodic PK spline curve");
                    var result = new SplineCurve { U = Knot(b.degree, b.n_knots, b.knot, b.knot_mult, b.is_closed) };
                    Grid(result, b.n_vertices, b.vertex_dim, b.vertex);
                    return result;
                }
                finally { PK_MEMORY_free(b.vertex); PK_MEMORY_free(b.knot); PK_MEMORY_free(b.knot_mult); }
            default: throw new NotSupportedException($"PK curve class {Class(tag)}");
        }
    }

    static ISurfaceObj Surface(int tag)
    {
        switch (Class(tag))
        {
            case PK_CLASS_plane:
                PK_PLANE_sf_t p;
                Check(PK_PLANE_ask(tag, &p));
                return new PlaneObj { BasisSet = Frame(p.basis_set) };
            case PK_CLASS_cyl:
                PK_CYL_sf_t c;
                Check(PK_CYL_ask(tag, &c));
                return new CylinderObj { Frame = Frame(c.basis_set), Radius = c.radius };
            case PK_CLASS_cone:
                PK_CONE_sf_t k;
                Check(PK_CONE_ask(tag, &k));
                return new ConeSurfObj { BasisSet = Frame(k.basis_set), Radius = k.radius, SemiAngle = k.semi_angle };
            case PK_CLASS_sphere:
                PK_SPHERE_sf_t s;
                Check(PK_SPHERE_ask(tag, &s));
                return new SphereObj { Frame = Frame(s.basis_set), Radius = s.radius };
            case PK_CLASS_torus:
                PK_TORUS_sf_t t;
                Check(PK_TORUS_ask(tag, &t));
                return new TorusObj { Frame = Frame(t.basis_set), Major = t.major_radius, Minor = t.minor_radius };
            case PK_CLASS_bsurf:
                PK_BSURF_sf_t b;
                Check(PK_BSURF_ask(tag, &b));
                try
                {

                    var result = new SplineSurface
                    {
                        Columns = b.n_v_vertices,
                        U = Knot(b.u_degree, b.n_u_knots, b.u_knot, b.u_knot_mult, b.is_u_closed),
                        V = Knot(b.v_degree, b.n_v_knots, b.v_knot, b.v_knot_mult, b.is_v_closed)
                    };
                    Grid(result, checked(b.n_u_vertices * b.n_v_vertices), b.vertex_dim, b.vertex);
                    return result;
                }
                finally
                {
                    PK_MEMORY_free(b.vertex);
                    PK_MEMORY_free(b.u_knot); PK_MEMORY_free(b.u_knot_mult);
                    PK_MEMORY_free(b.v_knot); PK_MEMORY_free(b.v_knot_mult);
                }
            default: throw new NotSupportedException($"PK surface class {Class(tag)}");
        }
    }

    VertexObj Vertex(int tag)
    {
        if (vertices.TryGetValue(tag, out var v)) return v;
        double tolerance;
        Check(PK_VERTEX_ask_precision(tag, &tolerance));
        uncertainty = Math.Max(uncertainty, tolerance);
        int point;
        PK_POINT_sf_t p;
        Check(PK_VERTEX_ask_point(tag, &point));
        Check(PK_POINT_ask(point, &p));
        return vertices[tag] = new() { Point = new() { Position = Point(p.position) } };
    }

    FinObj Fin(int tag)
    {
        int edge;
        PK_LOGICAL_t positive;
        Check(PK_FIN_ask_edge(tag, &edge));
        Check(PK_FIN_is_positive(tag, &positive));
        if (!edges.TryGetValue(edge, out var e))
        {
            int* ends = stackalloc int[2];
            Check(PK_EDGE_ask_vertices(edge, ends));
            double precision;
            Check(PK_EDGE_ask_precision(edge, &precision));
            uncertainty = Math.Max(uncertainty, precision);
            bool temporary = false;
            int curve;
            PK_LOGICAL_t sense;
            int kind;
            PK_INTERVAL_t range;
            PK_VECTOR_t* points = stackalloc PK_VECTOR_t[2];
            Check(PK_EDGE_ask_geometry(edge, true, &curve, &kind, points, &range, &sense));
            if (curve == 0)
                Check(PK_EDGE_ask_geometry_nmnl(edge, true, &curve, &kind, points, &range, &sense));
            bool useFin = curve == 0;
            if (useFin)
            {
                Check(PK_FIN_ask_geometry(tag, true, &curve, &kind, points, &range, &sense));
                if (curve == 0) throw new NotSupportedException($"No fin geometry at edge {edge}");
                if (!positive) sense = !sense;
            }
            if (useFin || kind is PK_CLASS_icurve or PK_CLASS_spcurve)
            {
                int status, fit, continuity;
                double deviation;
                PK_CURVE_make_bcurve_o_t options = new() { tolerance = precision / 10 };
                Check(PK_CURVE_make_bcurve_2(curve, range, &options, &status, &fit, &deviation, &continuity));
                if (status != PK_CURVE_make_bcurve_exact_c && (status != PK_CURVE_make_bcurve_approx_c || deviation > options.tolerance))
                {
                    if (fit != 0) Check(PK_ENTITY_delete(1, &fit));
                    throw new InvalidDataException($"Curve fit status {status} deviation {deviation}");
                }
                Console.WriteLine($"Curve fit {status} deviation {deviation} edge precision {precision}");
                curve = fit;
                temporary = true;
            }
            try
            {
                e = edges[edge] = new() { Sense = sense, Curve = Curve(curve) };
                if (ends[0] == 0 && ends[1] == 0)
                {
                    PK_VECTOR_t p = points[0];
                    e.Start = e.End = new() { Point = new() { Position = Point(p) } };
                }
                else { e.Start = Vertex(ends[0]); e.End = Vertex(ends[1]); }
            }
            finally { if (temporary) Check(PK_ENTITY_delete(1, &curve)); }
        }
        return new() { Edge = e, Orientation = positive };
    }

    ILoopObj Loop(int tag)
    {
        var fins = Tags(tag, &PK_LOOP_ask_fins);
        if (fins.Length == 0) return new VertexLoopObj { Vertex = Vertex(Tags(tag, &PK_LOOP_ask_vertices).Single()) };
        return new EdgeLoopObj { Fins = fins.Select(Fin).ToArray() };
    }

    FaceObj Face(int tag)
    {
        int surf;
        PK_LOGICAL_t orientation;
        Check(PK_FACE_ask_oriented_surf(tag, &surf, &orientation));
        return new() { Surf = Surface(surf), Sence = orientation, Loops = Tags(tag, &PK_FACE_ask_loops).Select(Loop).ToArray() };
    }

    IBodyObj Body(int tag)
    {
        // A complete sphere or torus can have no bounds in PK. Part 21
        // requires face bounds. Insert a parametric split on a private copy.
        var unbounded = Tags(tag, &PK_BODY_ask_faces).Where(x => Tags(x, &PK_FACE_ask_loops).Length == 0).ToArray();
        if (unbounded.Length == 0) return BoundedBody(tag, tag);
        int copy;
        Check(PK_ENTITY_copy(tag, &copy));
        try
        {
            foreach (int face in Tags(copy, &PK_BODY_ask_faces))
            {
                if (Tags(face, &PK_FACE_ask_loops).Length != 0) continue;
                int surf;
                Check(PK_FACE_ask_surf(face, &surf));
                if (Class(surf) is not (PK_CLASS_sphere or PK_CLASS_torus)) throw new NotSupportedException("Unbounded PK surface");
                PK_FACE_split_at_param_o_t options = new();
                using PKScopeArray<int> splitEdges = new();
                using PKScopeArray<int> splitFaces = new();
                Check(PK_FACE_split_at_param(face, 0, PK_PARAM_direction_v_c, &options, &splitEdges.size, &splitEdges.data, &splitFaces.size, &splitFaces.data));
                if (Class(surf) == PK_CLASS_torus)
                {
                    using PKScopeArray<int> otherEdges = new();
                    using PKScopeArray<int> otherFaces = new();
                    Check(PK_FACE_split_at_param(face, Math.PI, PK_PARAM_direction_v_c, &options, &otherEdges.size, &otherEdges.data, &otherFaces.size, &otherFaces.data));
                }
            }
            return BoundedBody(copy, tag);
        }
        finally { Check(PK_ENTITY_delete(1, &copy)); }
    }

    IBodyObj BoundedBody(int tag, int original)
    {
        uncertainty = 0;
        int type;
        Check(PK_BODY_ask_type(tag, &type));
        if (type == PK_BODY_type_sheet_c)
        {
            var sheet = mid.GetOrCreateMidObj<SheetBodyObj>(original);
            sheet.Regions = [new VoidRegionObj { Shells = [new FaceShellObj { Faces = Tags(tag, &PK_BODY_ask_faces).Select(Face).ToArray() }] }];
            sheet.Unit = new() { Tolerance = uncertainty, HasUncertainty = true };
            return sheet;
        }
        if (type != PK_BODY_type_solid_c) throw new NotSupportedException($"PK body type {type}");
        var solid = mid.GetOrCreateMidObj<SolidBodyObj>(original);
        var regions = Tags(tag, &PK_BODY_ask_regions);
        List<FaceShellObj> shells = [];
        int solids = 0;
        foreach (int region in regions)
        {
            PK_LOGICAL_t material;
            Check(PK_REGION_is_solid(region, &material));
            if (!material) continue;
            solids++;
            foreach (int shell in Tags(region, &PK_REGION_ask_shells))
            {
                int sign;
                Check(PK_SHELL_find_sign(shell, &sign));
                using PKScopeArray<int> faces = new();
                using PKScopeArray<PK_LOGICAL_t> senses = new();
                Check(PK_SHELL_ask_oriented_faces(shell, &faces.size, &faces.data, &senses.data));
                var result = new FaceShellObj
                {
                    Closed = true,
                    Oriented = sign == PK_SHELL_sign_positive_c,
                    Faces = faces.Span.ToArray().Select(Face).ToArray()
                };
                shells.Add(result);
            }
        }
        if (solids != 1 || shells.Count(x => x.Oriented) != 1) throw new NotSupportedException("Multiple solid regions");
        solid.Regions = [new SolidRegionObj { Shells = shells.OrderByDescending(x => x.Oriented).ToArray() }];
        solid.Unit = new() { Tolerance = uncertainty, HasUncertainty = true };
        return solid;
    }

    IMidObj Part(int tag)
    {
        if (mid.ContainsMidObj(tag)) return mid.GetMidObjByImp<IMidObj>(tag);
        if (Class(tag) == PK_CLASS_body) return Body(tag);
        if (Class(tag) != PK_CLASS_assembly) throw new ArgumentException($"Expected PK part {tag}");
        var assembly = mid.GetOrCreateMidObj<AssemblyObj>(tag);
        foreach (var instance in Tags(tag, &PK_ASSEMBLY_ask_instances))
        {
            PK_INSTANCE_sf_t sf;
            Check(PK_INSTANCE_ask(instance, &sf));
            var placement = Placement.Identity;
            if (sf.transf != 0)
            {
                PK_TRANSF_sf_t m;
                Check(PK_TRANSF_ask(sf.transf, &m));
                placement.RefDir = new(m.matrixI0J0, m.matrixI1J0, m.matrixI2J0);
                placement.Axis = new(m.matrixI0J2, m.matrixI1J2, m.matrixI2J2);
                placement.Location = new(m.matrixI0J3, m.matrixI1J3, m.matrixI2J3);
                var y = Placement.Y(placement);
                static double Norm(Vector3D v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;
                if (Math.Abs(Norm(placement.RefDir) - 1) + Math.Abs(Norm(placement.Axis) - 1) +
                    Math.Abs(Norm(y) - 1) + Math.Abs(y.X - m.matrixI0J1) + Math.Abs(y.Y - m.matrixI1J1) +
                    Math.Abs(y.Z - m.matrixI2J1) + Math.Abs(m.matrixI3J3 - 1) > 1e-10)
                    throw new NotSupportedException("Non-rigid PK instance");
            }
            assembly.Children.Add(new(Part(sf.part), placement));
        }
        return assembly;
    }

    public static MidMgr Extract(params int[] parts)
    {
        var reader = new FromKernel();
        foreach (var part in parts) reader.Part(part);
        return reader.mid;
    }
}
