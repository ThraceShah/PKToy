using E = StepCodeDotNet.Arena.StepEntityRef;
using System.Buffers;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Exchange.Step2Mid")]

#if AP203E1
namespace Exchange.Step2Mid.Ap203;
#elif AP203E2
namespace Exchange.Step2Mid.Ap203e2;
#elif AP214
namespace Exchange.Step2Mid.Ap214e3;
#else
namespace Exchange.Step2Mid.Ap242;
#endif

internal sealed class Step2Mid
{
    readonly MidMgr mid = new();

    public static (Func<MidMgr>, Action<IBufferWriter<byte>>) Read(string path, StepArena arena)
    {
        var rows = Part21<Model>.Resolve(arena, path, out var header, new(true));
        return (() => new Step2Mid().Build(rows), output => Part21<Model>.Write(output, rows, header, new(Compatible: true)));
    }

    static Vector3D Point(E e)
    {
        var c = e.As<Cartesian_pointVisitor>().coordinates;
        return new(c[0], c[1], c[2]);
    }

    static Vector3D Normalize(Vector3D v)
    {
        var length = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        if (!(length > 0)) throw new FormatException("Zero direction");
        return new(v.X / length, v.Y / length, v.Z / length);
    }

    static Vector3D Dir(E e)
    {
        var c = e.As<DirectionVisitor>().direction_ratios;
        return Normalize(new(c[0], c[1], c[2]));
    }

    static Axis3D Frame(E e)
    {
        var p = e.As<Axis2_placement_3dVisitor>();
        var z = p.axis.LineId == 0 ? new Vector3D(0, 0, 1) : Dir(p.axis);
        var x = p.ref_direction.LineId != 0 ? Dir(p.ref_direction) :
            Math.Abs(z.X) < 1 ? new Vector3D(1, 0, 0) : new Vector3D(0, 1, 0);
        double d = x.X * z.X + x.Y * z.Y + x.Z * z.Z;
        return new()
        {
            Location = Point(p.location),
            Axis = z,
            RefDir = Normalize(new(x.X - d * z.X, x.Y - d * z.Y, x.Z - d * z.Z))
        };
    }

    static Knots Knot(long degree, ArenaSpan<double> values, ArenaSpan<long> mult, LOGICAL closed)
        => new(checked((int)degree), values.Span.ToArray(), Array.ConvertAll(mult.Span.ToArray(), Convert.ToInt32), closed == LOGICAL.TRUE);

    static ICurveObj Curve(E e)
    {
        if (e.TryAs<Surface_curveVisitor>(out var s)) e = s.curve_3d;
        if (e.TryAs<LineVisitor>(out var l))
            return new LineObj { BasisSet = new() { Location = Point(l.pnt), Axis = Dir(l.dir.As<VectorVisitor>().orientation) } };
        if (e.TryAs<CircleVisitor>(out var c))
            return new CircleObj { BasisSet = Frame(c.position.Entity), Radius = c.radius };
        if (e.TryAs<EllipseVisitor>(out var el))
            return new EllipseObj { Frame = Frame(el.position.Entity), Major = el.semi_axis_1, Minor = el.semi_axis_2 };
        if (e.TryAs<B_spline_curve_with_knotsVisitor>(out var b))
            return new SplineCurve
            {
                U = Knot(b.degree, b.knots, b.knot_multiplicities, b.closed_curve),
                Poles = Array.ConvertAll(b.control_points_list.Span.ToArray(), Point),
                Weights = e.TryAs<Rational_b_spline_curveVisitor>(out var r) ? r.weights_data.Span.ToArray() : null
            };
        throw new NotSupportedException($"curve #{e.LineId} kind {e.Kind}");
    }

    static ISurfaceObj Surface(E e)
    {
        if (e.TryAs<PlaneVisitor>(out var p)) return new PlaneObj { BasisSet = Frame(p.position) };
        if (e.TryAs<Cylindrical_surfaceVisitor>(out var c)) return new CylinderObj { Frame = Frame(c.position), Radius = c.radius };
        if (e.TryAs<Conical_surfaceVisitor>(out var k)) return new ConeSurfObj { BasisSet = Frame(k.position), Radius = k.radius, SemiAngle = k.semi_angle };
        if (e.TryAs<Spherical_surfaceVisitor>(out var s)) return new SphereObj { Frame = Frame(s.position), Radius = s.radius };
        if (e.TryAs<Toroidal_surfaceVisitor>(out var t)) return new TorusObj { Frame = Frame(t.position), Major = t.major_radius, Minor = t.minor_radius };
        if (e.TryAs<B_spline_surface_with_knotsVisitor>(out var b))
            return new SplineSurface
            {
                U = Knot(b.u_degree, b.u_knots, b.u_multiplicities, b.u_closed),
                V = Knot(b.v_degree, b.v_knots, b.v_multiplicities, b.v_closed),
                Columns = b.control_points_list[0].Length,
                Poles = b.control_points_list.Span.ToArray().SelectMany(x => x.Span.ToArray()).Select(Point).ToArray(),
                Weights = e.TryAs<Rational_b_spline_surfaceVisitor>(out var r) ? r.weights_data.Span.ToArray().SelectMany(x => x.Span.ToArray()).ToArray() : null
            };
        throw new NotSupportedException($"surface #{e.LineId} kind {e.Kind}");
    }

    VertexObj Vertex(E e)
    {
        var v = mid.GetOrCreateMidObj<VertexObj>(e.LineId);
        v.Point ??= new PointObj { Position = Point(e.As<Vertex_pointVisitor>().vertex_geometry) };
        return v;
    }

    FinObj Fin(E e, bool forward)
    {
        var f = e.As<Oriented_edgeVisitor>();
        var edge = mid.GetOrCreateMidObj<EdgeObj>(f.edge_element.LineId);
        if (edge.Curve == null)
        {
            var c = f.edge_element.As<Edge_curveVisitor>();
            edge.Start = Vertex(c.edge_start);
            edge.End = Vertex(c.edge_end);
            edge.Sense = c.same_sense;
            edge.Curve = Curve(c.edge_geometry);
        }
        return new FinObj { Edge = edge, Orientation = f.orientation == forward };
    }

    ILoopObj Loop(E e)
    {
        var b = e.As<Face_boundVisitor>();
        if (b.bound.TryAs<Vertex_loopVisitor>(out var vl)) return new VertexLoopObj { Vertex = Vertex(vl.loop_vertex) };
        var fins = b.bound.As<Edge_loopVisitor>().edge_list.Span.ToArray().Select(x => Fin(x, b.orientation)).ToArray();
        if (!b.orientation) Array.Reverse(fins);
        return new EdgeLoopObj { Fins = fins };
    }

    FaceObj Face(E e)
    {
        var f = e.As<Face_surfaceVisitor>();
        var face = mid.GetOrCreateMidObj<FaceObj>(e.LineId); face.Surf = Surface(f.face_geometry); face.Sence = f.same_sense; face.Loops = f.bounds.Span.ToArray().Select(Loop).ToArray(); return face;
    }

    FaceShellObj Shell(E e, bool closed) => new()
    {
        Closed = closed,
        Oriented = true,
        Faces = e.As<Connected_face_setVisitor>().cfs_faces.Span.ToArray().Select(Face).ToArray()
    };

    static double Factor(E e, int depth = 0)
    {
        if (depth > 8) throw new FormatException("Unit cycle");
        if (e.TryAs<Si_unitVisitor>(out var si))
            return si.Marker_prefix == '$' ? 1 : Math.Pow(10, new int[] { 18, 15, 12, 9, 6, 3, 2, 1, -1, -2, -3, -6, -9, -12, -15, -18 }[(int)si.prefix]);
        var m = e.As<Conversion_based_unitVisitor>().conversion_factor.As<Measure_with_unitVisitor>();
        var v = m.value_component.Entity;
        return (v.TryAs<Length_measureVisitor>(out var l) ? l.Value : v.As<Plane_angle_measureVisitor>().Value) * Factor(m.unit_component.Entity, depth + 1);
    }

    static Unit Units(E context)
    {
        Unit unit = new();
        if (context.TryAs<Global_unit_assigned_contextVisitor>(out var u))
            foreach (var item in u.units.Span)
            {
                if (item.Entity.Is<Length_unitVisitor>()) unit.LengthFactor = Factor(item.Entity);
                if (item.Entity.Is<Plane_angle_unitVisitor>()) unit.RadianFactor = Factor(item.Entity);
            }
        if (context.TryAs<Global_uncertainty_assigned_contextVisitor>(out var g))
            foreach (var x in g.uncertainty.Span)
            {
                var m = x.As<Measure_with_unitVisitor>();
                if (m.value_component.Entity.TryAs<Length_measureVisitor>(out var l))
                { unit.Tolerance = l.Value * Factor(m.unit_component.Entity); unit.HasUncertainty = true; }
            }
        return unit;
    }

    static IEnumerable<E> Items(Shape_representationVisitor rep)
    {
        var queue = new Queue<E>(rep.items.Span.ToArray());
        HashSet<int> seen = [];
        while (queue.TryDequeue(out var item))
        {
            if (!seen.Add(item.LineId)) continue;
            yield return item;
#if !AP203E1
            if (!item.TryAs<Compound_representation_itemVisitor>(out var compound)) continue;
            var value = compound.item_element.Entity;
            if (value.TryAs<Set_representation_itemVisitor>(out var set))
                foreach (var member in set.Value.Span.ToArray()) queue.Enqueue(member);
            if (value.TryAs<List_representation_itemVisitor>(out var list))
                foreach (var member in list.Value.Span.ToArray()) queue.Enqueue(member);
#endif
        }
    }

    void Assemblies(E[] rows, Dictionary<int, List<IBodyObj>> bodies)
    {
        var links = rows.OfVisitor<Representation_relationship_with_transformationVisitor>().ToArray();
        if (links.Length == 0) return;
        Dictionary<int, int> parent = [];
        int Root(int id)
        {
            while (parent.TryGetValue(id, out int next)) id = next;
            return id;
        }
        foreach (var relation in rows.OfVisitor<Shape_representation_relationshipVisitor>())
        {
            if (relation.Entity.Is<Representation_relationship_with_transformationVisitor>()) continue;
            var a = Root(((E)relation.rep_1).LineId);
            var b = Root(((E)relation.rep_2).LineId);
            if (a != b) parent[a] = b;
        }
        Dictionary<int, List<IBodyObj>> groups = [];
        Dictionary<int, double> scales = [];
        foreach (var rep in rows.OfVisitor<Shape_representationVisitor>())
        {
            int id = Root(rep.Entity.LineId);
            scales[id] = Units(rep.context_of_items).LengthFactor;
            if (!groups.ContainsKey(id)) groups[id] = [];
            foreach (var item in Items(rep))
                if (bodies.TryGetValue(item.LineId, out var parts)) groups[id].AddRange(parts);
        }
        var assemblies = links.Select(x => Root(((E)x.rep_2).LineId)).ToHashSet();
        Dictionary<int, IMidObj> partsByRep = [];
        IMidObj Part(int id)
        {
            if (partsByRep.TryGetValue(id, out var existing)) return existing;
            var defs = groups[id].Distinct().ToArray();
            if (!assemblies.Contains(id))
            {
                if (defs.Length == 1) return partsByRep[id] = defs[0];
                if (defs.Length == 0) throw new NotSupportedException($"Empty representation #{id}");
            }
            var group = mid.CreateMidObj<AssemblyObj>();
            foreach (var def in defs) group.Children.Add(new(def, Placement.Identity));
            return partsByRep[id] = group;
        }
        foreach (var link in links)
        {
            int child = Root(((E)link.rep_1).LineId), owner = Root(((E)link.rep_2).LineId);
            var op = link.transformation_operator.Entity.As<Item_defined_transformationVisitor>();
            var frame = Placement.Between(Frame(op.transform_item_1), scales[child], Frame(op.transform_item_2), scales[owner]);
            ((AssemblyObj)Part(owner)).Children.Add(new(Part(child), frame));
        }
    }

    // Some exporters share a vertex between disconnected fans of incident
    // faces. Check for a coincident internal partition before building a solid.
    static bool Disconnected(FaceShellObj shell)
    {
        Dictionary<VertexObj, List<HashSet<EdgeObj>>> fans = [];
        foreach (var face in shell.Faces!)
            foreach (var loop in face.Loops!.OfType<EdgeLoopObj>())
            {
                var fins = loop.Fins!;
                var previous = fins[^1].Edge!;
                foreach (var fin in fins)
                {
                    var edge = fin.Edge!;
                    var vertex = (fin.Orientation ? edge.Start : edge.End)!;
                    if (previous.Start != vertex && previous.End != vertex) throw new FormatException("Disconnected edge loop");
                    if (!fans.TryGetValue(vertex, out var sets)) fans[vertex] = sets = [];
                    var first = sets.Find(s => s.Contains(previous));
                    var second = sets.Find(s => s.Contains(edge));
                    if (first == null && second == null) sets.Add([previous, edge]);
                    else if (first == null) second!.Add(previous);
                    else if (second == null) first.Add(edge);
                    else if (first != second) { first.UnionWith(second); sets.Remove(second); }
                    previous = edge;
                }
            }
        return fans.Values.Any(sets => sets.Count > 1);
    }

    // A zero-thickness internal partition in a solid has two opposite
    // planar faces with the same boundary. Only cancel exact pairs, using
    // shared STEP vertices and matching directed curves, never a proximity weld.
    static void CancelInternalPartitions(FaceShellObj shell)
    {
        var faces = shell.Faces!;
        var removed = new HashSet<FaceObj>();
        var replacements = new Dictionary<EdgeObj, EdgeObj>();
        static bool Same(EdgeObj a, EdgeObj b) =>
            a.Start == b.Start && a.End == b.End && a.Sense == b.Sense &&
            (a.Curve is LineObj && b.Curve is LineObj ||
             a.Curve is CircleObj x && b.Curve is CircleObj y && x.Radius == y.Radius &&
             x.BasisSet.Location.Equals(y.BasisSet.Location) && x.BasisSet.Axis.Equals(y.BasisSet.Axis));
        var candidates = faces.Where(f => f.Surf is PlaneObj && f.Loops is [EdgeLoopObj]);
        static FinObj[] Fins(FaceObj f) => ((EdgeLoopObj)f.Loops![0]).Fins!;
        foreach (var pair in candidates.GroupBy(f => string.Join(",", Fins(f).Select(x => x.Edge!.Start!.ImpId.Id).Order())))
        {
            if (pair.Count() != 2) continue;
            var a = pair.First();
            var b = pair.Last();
            var p = ((PlaneObj)a.Surf!).BasisSet;
            var q = ((PlaneObj)b.Surf!).BasisSet;
            if (a.Sence == b.Sence || !p.Axis.Equals(q.Axis)) continue;
            double offset = (p.Location.X - q.Location.X) * p.Axis.X + (p.Location.Y - q.Location.Y) * p.Axis.Y +
                (p.Location.Z - q.Location.Z) * p.Axis.Z;
            if (Math.Abs(offset) > 1e-12) continue;
            var left = Fins(a);
            var right = Fins(b);
            var matches = left.Select(x => right.SingleOrDefault(y => x.Orientation != y.Orientation && Same(x.Edge!, y.Edge!))).ToArray();
            if (matches.Any(x => x == null) || matches.Distinct().Count() != left.Length) continue;
            removed.Add(a);
            removed.Add(b);
            for (int i = 0; i < left.Length; i++)
            {
                var x = left[i].Edge!;
                var y = matches[i]!.Edge!;
                if (x == y) continue;
                if (x.ImpId.Id < y.ImpId.Id) replacements[y] = x;
                else replacements[x] = y;
            }
        }
        if (removed.Count == 0) return;
        // Each surviving edge must still have precisely two opposite uses.
        var remaining = faces.Where(f => !removed.Contains(f)).ToArray();
        var uses = remaining.SelectMany(f => f.Loops!.OfType<EdgeLoopObj>()).SelectMany(l => l.Fins!)
            .GroupBy(fin => replacements.GetValueOrDefault(fin.Edge!, fin.Edge!));
        if (uses.Any(g => g.Count() != 2 || g.First().Orientation == g.Last().Orientation))
            throw new InvalidDataException("Internal partition is not a closed opposite face pair");
        shell.Faces = remaining;
        foreach (var f in shell.Faces)
            foreach (var l in f.Loops!.OfType<EdgeLoopObj>())
                foreach (var fin in l.Fins!)
                    if (replacements.TryGetValue(fin.Edge!, out var other)) fin.Edge = other;
        Console.WriteLine($"Cancelled {removed.Count} coincident opposite internal faces, joined {replacements.Count} edges");
    }

    MidMgr Build(E[] rows)
    {
        Dictionary<int, Unit> units = new();
        Dictionary<int, List<IBodyObj>> bodies = [];
        foreach (var rep in rows.OfVisitor<Shape_representationVisitor>())
        {
            var unit = Units(rep.context_of_items);
            foreach (var item in Items(rep)) units[item.LineId] = unit;
        }
        foreach (var e in rows)
        {
            if (e.TryAs<Manifold_solid_brepVisitor>(out var b))
            {
                var outer = Shell(b.outer, true);
                if (Disconnected(outer)) CancelInternalPartitions(outer);
                List<FaceShellObj> shells = [outer];
                var solid = new SolidRegionObj();
                List<IRegionObj> regions = [new VoidRegionObj { Shells = [new FaceShellObj { Closed = true, Oriented = false, Faces = outer.Faces }] }, solid];
                if (e.TryAs<Brep_with_voidsVisitor>(out var bv))
                    foreach (var x in bv.voids.Span)
                    {
                        var v = x.As<Oriented_closed_shellVisitor>();
                        var inner = Shell(v.closed_shell_element, true);
                        if (v.orientation) throw new FormatException("Expected reversed void shell");
                        shells.Add(inner);
                        regions.Add(new BoundVoidRegionObj { Shells = [new FaceShellObj { Closed = true, Oriented = false, Faces = inner.Faces }] });
                    }
                solid.Shells = shells.ToArray();
                var body = mid.GetOrCreateMidObj<SolidBodyObj>(e.LineId);
                body.Regions = regions.ToArray();
                body.Unit = units[e.LineId];
                if (!bodies.ContainsKey(e.LineId)) bodies[e.LineId] = [];
                bodies[e.LineId].Add(body);
            }
            if (e.TryAs<Shell_based_surface_modelVisitor>(out var sheet))
                foreach (var boundary in sheet.sbsm_boundary.Span)
                {
                    var body = mid.GetOrCreateMidObj<SheetBodyObj>(boundary.Entity.LineId);
                    body.Regions = [new VoidRegionObj { Shells = [Shell(boundary.Entity, false)] }];
                    body.Unit = units[e.LineId];
                    if (!bodies.ContainsKey(e.LineId)) bodies[e.LineId] = [];
                    bodies[e.LineId].Add(body);
                }
        }
        if (!mid.GetMidObjs<IBodyObj>().Any()) throw new NotSupportedException("No B-rep or sheet");
        Assemblies(rows, bodies);
        return mid;
    }
}
