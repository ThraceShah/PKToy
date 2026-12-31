using E = StepCodeDotNet.Arena.StepEntityRef;
using System.Buffers;

#if AP203E1
namespace Exchange.Step2Mid.Ap203;
#elif AP203E2
namespace Exchange.Step2Mid.Ap203e2;
#elif AP214
namespace Exchange.Step2Mid.Ap214e3;
#else
namespace Exchange.Step2Mid.Ap242;
#endif

public sealed class Step2Mid
{
    readonly MidMgr mid = new();

    public static (Func<MidMgr>, Action<IBufferWriter<byte>>) Read(string path, StepArena arena)
    {
        var rows = Part21<Model>.Resolve(arena, path, out var header, new(true));
        return (() => new Step2Mid().Build(rows), output => Part21<Model>.Write(output, rows, header, new(true)));
    }

    static Vector3D Point(E e)
    {
        var c = e.As<Cartesian_pointVisitor>().coordinates;
        return new(c[0], c[1], c[2]);
    }

    static Vector3D Normalize(Vector3D v)
    {
        var length = Math.Sqrt(v.X*v.X + v.Y*v.Y + v.Z*v.Z);
        if (!(length > 0)) throw new FormatException("Zero direction");
        return new(v.X/length, v.Y/length, v.Z/length);
    }

    static Vector3D Dir(E e)
    {
        var c = e.As<DirectionVisitor>().direction_ratios;
        return Normalize(new(c[0], c[1], c[2]));
    }

    static Axis3D Frame(E e)
    {
        var p = e.As<Axis2_placement_3dVisitor>();
        var z = p.axis.LineId == 0 ? new Vector3D(0,0,1) : Dir(p.axis);
        var x = p.ref_direction.LineId != 0 ? Dir(p.ref_direction) :
            Math.Abs(z.X) < 1 ? new Vector3D(1,0,0) : new Vector3D(0,1,0);
        double d = x.X*z.X+x.Y*z.Y+x.Z*z.Z;
        return new() { Location=Point(p.location), Axis=z,
            RefDir=Normalize(new(x.X-d*z.X,x.Y-d*z.Y,x.Z-d*z.Z)) };
    }

    static Knots Knot(long degree, ArenaSpan<double> values, ArenaSpan<long> mult, LOGICAL closed)
        => new(checked((int)degree), values.Span.ToArray(), Array.ConvertAll(mult.Span.ToArray(), Convert.ToInt32), closed==LOGICAL.TRUE);

    static ICurveObj Curve(E e)
    {
        if (e.TryAs<Surface_curveVisitor>(out var s)) e=s.curve_3d;
        if (e.TryAs<LineVisitor>(out var l))
            return new LineObj { BasisSet=new() {Location=Point(l.pnt), Axis=Dir(l.dir.As<VectorVisitor>().orientation)} };
        if (e.TryAs<CircleVisitor>(out var c))
            return new CircleObj { BasisSet=Frame(c.position.Entity), Radius=c.radius };
        if (e.TryAs<EllipseVisitor>(out var el))
            return new EllipseObj { Frame=Frame(el.position.Entity), Major=el.semi_axis_1, Minor=el.semi_axis_2 };
        if (e.TryAs<B_spline_curve_with_knotsVisitor>(out var b))
            return new SplineCurve { U=Knot(b.degree,b.knots,b.knot_multiplicities,b.closed_curve),
                Poles=Array.ConvertAll(b.control_points_list.Span.ToArray(), Point),
                Weights=e.TryAs<Rational_b_spline_curveVisitor>(out var r) ? r.weights_data.Span.ToArray() : null };
        throw new NotSupportedException($"curve #{e.LineId} kind {e.Kind}");
    }

    static ISurfaceObj Surface(E e)
    {
        if (e.TryAs<PlaneVisitor>(out var p)) return new PlaneObj { BasisSet=Frame(p.position) };
        if (e.TryAs<Cylindrical_surfaceVisitor>(out var c)) return new CylinderObj { Frame=Frame(c.position), Radius=c.radius };
        if (e.TryAs<Conical_surfaceVisitor>(out var k)) return new ConeSurfObj { BasisSet=Frame(k.position), Radius=k.radius, SemiAngle=k.semi_angle };
        if (e.TryAs<Spherical_surfaceVisitor>(out var s)) return new SphereObj { Frame=Frame(s.position), Radius=s.radius };
        if (e.TryAs<Toroidal_surfaceVisitor>(out var t)) return new TorusObj { Frame=Frame(t.position), Major=t.major_radius, Minor=t.minor_radius };
        if (e.TryAs<B_spline_surface_with_knotsVisitor>(out var b))
            return new SplineSurface { U=Knot(b.u_degree,b.u_knots,b.u_multiplicities,b.u_closed),
                V=Knot(b.v_degree,b.v_knots,b.v_multiplicities,b.v_closed), Columns=b.control_points_list[0].Length,
                Poles=b.control_points_list.Span.ToArray().SelectMany(x=>x.Span.ToArray()).Select(Point).ToArray(),
                Weights=e.TryAs<Rational_b_spline_surfaceVisitor>(out var r) ? r.weights_data.Span.ToArray().SelectMany(x=>x.Span.ToArray()).ToArray() : null };
        throw new NotSupportedException($"surface #{e.LineId} kind {e.Kind}");
    }

    VertexObj Vertex(E e)
    {
        var v=mid.GetOrCreateMidObj<VertexObj>(e.LineId);
        v.Point ??= new PointObj {Position=Point(e.As<Vertex_pointVisitor>().vertex_geometry)};
        return v;
    }

    FinObj Fin(E e, bool forward)
    {
        var f=e.As<Oriented_edgeVisitor>();
        var edge=mid.GetOrCreateMidObj<EdgeObj>(f.edge_element.LineId);
        if (edge.Curve==null)
        {
            var c=f.edge_element.As<Edge_curveVisitor>();
            edge.Start=Vertex(c.edge_start);
            edge.End=Vertex(c.edge_end);
            edge.Sense=c.same_sense;
            edge.Curve=Curve(c.edge_geometry);
        }
        return new FinObj { Edge=edge, Orientation=f.orientation==forward };
    }

    ILoopObj Loop(E e)
    {
        var b=e.As<Face_boundVisitor>();
        if (b.bound.TryAs<Vertex_loopVisitor>(out var vl)) return new VertexLoopObj {Vertex=Vertex(vl.loop_vertex)};
        var fins=b.bound.As<Edge_loopVisitor>().edge_list.Span.ToArray().Select(x=>Fin(x,b.orientation)).ToArray();
        if (!b.orientation) Array.Reverse(fins);
        return new EdgeLoopObj {Fins=fins};
    }

    FaceObj Face(E e)
    {
        var f=e.As<Face_surfaceVisitor>();
        return new FaceObj { Surf=Surface(f.face_geometry), Sence=f.same_sense, Loops=f.bounds.Span.ToArray().Select(Loop).ToArray() };
    }

    FaceShellObj Shell(E e, bool closed) => new() { Closed=closed, Oriented=true,
        Faces=e.As<Connected_face_setVisitor>().cfs_faces.Span.ToArray().Select(Face).ToArray() };

    static double Factor(E e, int depth=0)
    {
        if (depth>8) throw new FormatException("Unit cycle");
        if (e.TryAs<Si_unitVisitor>(out var si))
            return si.Marker_prefix=='$' ? 1 : Math.Pow(10,new int[]{18,15,12,9,6,3,2,1,-1,-2,-3,-6,-9,-12,-15,-18}[(int)si.prefix]);
        var m=e.As<Conversion_based_unitVisitor>().conversion_factor.As<Measure_with_unitVisitor>();
        var v=m.value_component.Entity;
        return (v.TryAs<Length_measureVisitor>(out var l) ? l.Value : v.As<Plane_angle_measureVisitor>().Value)*Factor(m.unit_component.Entity,depth+1);
    }

    static Unit Units(E context)
    {
        Unit unit=new();
        if (context.TryAs<Global_unit_assigned_contextVisitor>(out var u))
            foreach (var item in u.units.Span)
            {
                if (item.Entity.Is<Length_unitVisitor>()) unit.LengthFactor=Factor(item.Entity);
                if (item.Entity.Is<Plane_angle_unitVisitor>()) unit.RadianFactor=Factor(item.Entity);
            }
        if (context.TryAs<Global_uncertainty_assigned_contextVisitor>(out var g))
            foreach (var x in g.uncertainty.Span)
            {
                var m=x.As<Measure_with_unitVisitor>();
                if (m.value_component.Entity.TryAs<Length_measureVisitor>(out var l))
                    unit.Tolerance=l.Value*Factor(m.unit_component.Entity);
            }
        return unit;
    }

    MidMgr Build(E[] rows)
    {
        Dictionary<int,Unit> units=new();
        foreach (var rep in rows.OfVisitor<Shape_representationVisitor>())
        {
            var unit=Units(rep.context_of_items);
            foreach (var item in rep.items.Span) units[item.LineId]=unit;
        }
        foreach (var e in rows)
        {
            if (e.TryAs<Manifold_solid_brepVisitor>(out var b))
            {
                var outer=Shell(b.outer,true);
                List<FaceShellObj> shells=[outer];
                var solid=new SolidRegionObj();
                List<IRegionObj> regions=[new VoidRegionObj {Shells=[new FaceShellObj {Closed=true,Oriented=false,Faces=outer.Faces}]},solid];
                if (e.TryAs<Brep_with_voidsVisitor>(out var bv))
                    foreach (var x in bv.voids.Span)
                    {
                        var v=x.As<Oriented_closed_shellVisitor>();
                        var inner=Shell(v.closed_shell_element,true);
                        inner.Oriented=v.orientation;
                        shells.Add(inner);
                        regions.Add(new BoundVoidRegionObj { Shells=[new FaceShellObj {Closed=true, Oriented=!v.orientation,Faces=inner.Faces}] });
                    }
                solid.Shells=shells.ToArray();
                var body=mid.GetOrCreateMidObj<SolidBodyObj>(e.LineId);
                body.Regions=regions.ToArray();
                body.Unit=units[e.LineId];
            }
            if (e.TryAs<Shell_based_surface_modelVisitor>(out var sheet))
                foreach (var boundary in sheet.sbsm_boundary.Span)
                {
                    var body=mid.GetOrCreateMidObj<SheetBodyObj>(boundary.Entity.LineId);
                    body.Regions=[new VoidRegionObj {Shells=[Shell(boundary.Entity,false)]}];
                    body.Unit=units[e.LineId];
                }
        }
        if (!mid.GetMidObjs<IBodyObj>().Any()) throw new NotSupportedException("No B-rep or sheet");
        return mid;
    }
}
