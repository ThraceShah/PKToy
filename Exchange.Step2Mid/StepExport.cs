using System.Buffers;
using System.Text;
using Exchange.Midlayer;
using Generated.automotive_design;
using StepCodeDotNet.Arena;
using E=StepCodeDotNet.Arena.StepEntityRef;

namespace Exchange.Step2Mid;

public sealed class StepExport(StepArena arena)
{
    readonly List<E> graph=[];
    readonly Dictionary<VertexObj,E> vertices=[];
    readonly Dictionary<EdgeObj,E> edges=[];

    T Make<T>() where T:unmanaged,IConstructible<T>
    {
        var v=arena.Make<T>(graph.Count+1);
        graph.Add(v.Entity);
        return v;
    }

    unsafe E Complex(params string[] names)
    {
        var root=arena.Alloc<ComplexRoot>();
        root->Header=StepRawHeader.Create(graph.Count+1,0,Model.Id);
        root->Parts=arena.Array<E>(names.Length);
        for(int i=0;i<names.Length;i++)
            root->Parts[i]=Model.Allocate(arena,graph.Count+1,Encoding.ASCII.GetBytes(names[i]),true);
        E e=new(root);
        graph.Add(e);
        return e;
    }

    ArenaSpan<T> List<T>(params T[] items) where T:unmanaged
    {
        var result=arena.Array<T>(items.Length);
        items.CopyTo(result.Span);
        return result;
    }

    E Point(Vector3D p)
    {
        var v=Make<Cartesian_pointVisitor>();
        v.coordinates=List(p.X,p.Y,p.Z);
        return v;
    }

    E Dir(Vector3D d)
    {
        var v=Make<DirectionVisitor>();
        v.direction_ratios=List(d.X,d.Y,d.Z);
        return v;
    }

    E Frame(Axis3D a)
    {
        var v=Make<Axis2_placement_3dVisitor>();
        v.location=Point(a.Location);
        v.axis=Dir(a.Axis);
        v.ref_direction=Dir(a.RefDir);
        return v;
    }

    ArenaSpan<long> Multiplicities(Knots k)=>List(Array.ConvertAll(k.Multiplicities,x=>(long)x));
    static LOGICAL Closed(Knots k)=>k.Closed ? LOGICAL.TRUE : LOGICAL.FALSE;

    E Curve(ICurveObj obj)
    {
        switch(obj)
        {
            case LineObj l:
                var line=Make<LineVisitor>();
                line.pnt=Point(l.BasisSet.Location);
                var vector=Make<VectorVisitor>();
                vector.orientation=Dir(l.BasisSet.Axis);
                vector.magnitude=1;
                line.dir=vector;
                return line;
            case CircleObj c:
                var circle=Make<CircleVisitor>();
                circle.position=new Axis2_placementVisitor(Frame(c.BasisSet));
                circle.radius=c.Radius;
                return circle;
            case EllipseObj e:
                var ellipse=Make<EllipseVisitor>();
                ellipse.position=new Axis2_placementVisitor(Frame(e.Frame));
                ellipse.semi_axis_1=e.Major;
                ellipse.semi_axis_2=e.Minor;
                return ellipse;
            case SplineCurve b:
                E curve=b.Weights==null ? Make<B_spline_curve_with_knotsVisitor>().Entity :
                    Complex("BOUNDED_CURVE","B_SPLINE_CURVE","B_SPLINE_CURVE_WITH_KNOTS","CURVE",
                        "GEOMETRIC_REPRESENTATION_ITEM","RATIONAL_B_SPLINE_CURVE","REPRESENTATION_ITEM");
                var spline=curve.As<B_spline_curve_with_knotsVisitor>();
                spline.degree=b.U.Degree;
                spline.curve_form=B_spline_curve_form.unspecified;
                spline.closed_curve=Closed(b.U);
                spline.self_intersect=LOGICAL.UNKNOWN;
                spline.control_points_list=List(Array.ConvertAll(b.Poles,Point));
                spline.knots=List(b.U.Values);
                spline.knot_multiplicities=Multiplicities(b.U);
                spline.knot_spec=Knot_type.unspecified;
                if (b.Weights!=null)
                {
                    var rational=curve.As<Rational_b_spline_curveVisitor>();
                    rational.weights_data=List(b.Weights);
                }
                return curve;
            default: throw new NotSupportedException(obj.GetType().Name);
        }
    }

    E Surface(ISurfaceObj obj)
    {
        switch(obj)
        {
            case PlaneObj p:
                var plane=Make<PlaneVisitor>();
                plane.position=Frame(p.BasisSet);
                return plane;
            case CylinderObj c:
                var cyl=Make<Cylindrical_surfaceVisitor>();
                cyl.position=Frame(c.Frame);
                cyl.radius=c.Radius;
                return cyl;
            case ConeSurfObj k:
                var cone=Make<Conical_surfaceVisitor>();
                cone.position=Frame(k.BasisSet);
                cone.radius=k.Radius;
                cone.semi_angle=k.SemiAngle;
                return cone;
            case SphereObj s:
                var sphere=Make<Spherical_surfaceVisitor>();
                sphere.position=Frame(s.Frame);
                sphere.radius=s.Radius;
                return sphere;
            case TorusObj t:
                var torus=Make<Toroidal_surfaceVisitor>();
                torus.position=Frame(t.Frame);
                torus.major_radius=t.Major;
                torus.minor_radius=t.Minor;
                return torus;
            case SplineSurface b:
                E surface=b.Weights==null ? Make<B_spline_surface_with_knotsVisitor>().Entity :
                    Complex("BOUNDED_SURFACE","B_SPLINE_SURFACE","B_SPLINE_SURFACE_WITH_KNOTS","GEOMETRIC_REPRESENTATION_ITEM",
                        "RATIONAL_B_SPLINE_SURFACE","REPRESENTATION_ITEM","SURFACE");
                var spline=surface.As<B_spline_surface_with_knotsVisitor>();
                spline.u_degree=b.U.Degree;
                spline.v_degree=b.V.Degree;
                spline.surface_form=B_spline_surface_form.unspecified;
                spline.u_closed=Closed(b.U);
                spline.v_closed=Closed(b.V);
                spline.self_intersect=LOGICAL.UNKNOWN;
                spline.control_points_list=List(b.Poles.Chunk(b.Columns).Select(row=>List(Array.ConvertAll(row,Point))).ToArray());
                spline.u_knots=List(b.U.Values);
                spline.v_knots=List(b.V.Values);
                spline.u_multiplicities=Multiplicities(b.U);
                spline.v_multiplicities=Multiplicities(b.V);
                spline.knot_spec=Knot_type.unspecified;
                if (b.Weights!=null)
                {
                    var rational=surface.As<Rational_b_spline_surfaceVisitor>();
                    rational.weights_data=List(b.Weights.Chunk(b.Columns).Select(row=>List(row)).ToArray());
                }
                return surface;
            default: throw new NotSupportedException(obj.GetType().Name);
        }
    }

    E Vertex(VertexObj v)
    {
        if (vertices.TryGetValue(v,out var found)) return found;
        var p=Make<Vertex_pointVisitor>();
        p.vertex_geometry=Point(v.Point!.Position);
        return vertices[v]=p;
    }

    E Fin(FinObj f)
    {
        var edge=f.Edge!;
        if (!edges.TryGetValue(edge,out var entity))
        {
            var e=Make<Edge_curveVisitor>();
            e.edge_start=Vertex(edge.Start!);
            e.edge_end=Vertex(edge.End!);
            e.edge_geometry=Curve(edge.Curve!);
            e.same_sense=edge.Sense;
            entity=edges[edge]=e;
        }
        var fin=Make<Oriented_edgeVisitor>();
        Derived.SetEndpoints(fin);
        fin.edge_element=entity;
        fin.orientation=f.Orientation;
        return fin;
    }

    E Bound(ILoopObj l)
    {
        var bound=Make<Face_boundVisitor>();
        bound.orientation=true;
        if (l is VertexLoopObj v)
        {
            var vertex=Make<Vertex_loopVisitor>();
            vertex.loop_vertex=Vertex(v.Vertex!);
            bound.bound=vertex;
        }
        else
        {
            var loop=Make<Edge_loopVisitor>();
            loop.edge_list=List(Array.ConvertAll(((EdgeLoopObj)l).Fins!,Fin));
            bound.bound=loop;
        }
        return bound;
    }

    E Face(FaceObj f)
    {
        var face=Make<Advanced_faceVisitor>();
        face.bounds=List(Array.ConvertAll(f.Loops!,Bound));
        face.face_geometry=Surface(f.Surf!);
        face.same_sense=f.Sence;
        return face;
    }

    E Body(IBodyObj body)
    {
        var faces=((FaceShellObj)body.Regions!.Single().Shells!.Single()).Faces!;
        if (body is SheetBodyObj)
        {
            var shell=Make<Open_shellVisitor>();
            shell.cfs_faces=List(Array.ConvertAll(faces,Face));
            var sheet=Make<Shell_based_surface_modelVisitor>();
            sheet.sbsm_boundary=List(new ShellVisitor(shell.Entity));
            return sheet;
        }
        var outer=Make<Closed_shellVisitor>();
        outer.cfs_faces=List(Array.ConvertAll(faces,Face));
        var solid=Make<Manifold_solid_brepVisitor>();
        solid.outer=outer;
        return solid;
    }

    public void Write(MidMgr mid, IBufferWriter<byte> output)
    {
        // ISO SI context for kernel coordinates in metres and radians.
        graph.AddRange(Part21<Model>.Resolve(arena,"""
            ISO-10303-21;
            HEADER;
            FILE_DESCRIPTION((''),'2;1');
            FILE_NAME('','2027-01-01T00:00:00',(''),(''),'PKToy','PKToy','');
            FILE_SCHEMA(('AUTOMOTIVE_DESIGN'));
            ENDSEC;
            DATA;
            #1=(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT($,.METRE.));
            #2=(NAMED_UNIT(*)PLANE_ANGLE_UNIT()SI_UNIT($,.RADIAN.));
            #3=(NAMED_UNIT(*)SI_UNIT($,.STERADIAN.)SOLID_ANGLE_UNIT());
            #4=(GEOMETRIC_REPRESENTATION_CONTEXT(3)GLOBAL_UNIT_ASSIGNED_CONTEXT((#1,#2,#3))REPRESENTATION_CONTEXT('','3D'));
            #5=APPLICATION_CONTEXT('automotive design');
            #6=PRODUCT_CONTEXT('',#5,'mechanical');
            #7=PRODUCT_DEFINITION_CONTEXT('part definition',#5,'design');
            ENDSEC;
            END-ISO-10303-21;
            """u8));
        foreach(var body in mid.GetMidObjs<IBodyObj>())
        {
            var product=Make<ProductVisitor>();
            product.id=product.name=arena.Text($"Part {product.Entity.LineId}");
            product.frame_of_reference=List(graph[5]);
            var formation=Make<Product_definition_formationVisitor>();
            formation.of_product=product;
            var def=Make<Product_definitionVisitor>();
            def.formation=formation;
            def.frame_of_reference=graph[6];
            var shape=Make<Product_definition_shapeVisitor>();
            shape.definition=new Characterized_definitionVisitor(def.Entity);
            E rep=body is SolidBodyObj ? Make<Advanced_brep_shape_representationVisitor>().Entity :
                Make<Manifold_surface_shape_representationVisitor>().Entity;
            var r=rep.As<Shape_representationVisitor>();
            r.items=List(Body(body));
            r.context_of_items=graph[3];
            var link=Make<Shape_definition_representationVisitor>();
            link.definition=new Represented_definitionVisitor(shape.Entity);
            link.used_representation=rep;
        }
        Part21<Model>.Write(output,graph.ToArray(),options:new(ValidateCombinations:true));
    }
}
