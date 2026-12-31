using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Exchange.Midlayer;
using Exchange.Step2Mid;

namespace PKToy.Exchange;

unsafe class MidGeom2PKTool
{
    public Unit Unit { get; set; }
    internal PK_GEOM_t MidGeom2PK(IGeoObj midGeom) =>
    midGeom switch
    {
        PointObj midPoint => MidPoint2PK(midPoint),
        LineObj midLine => MidLine2PK(midLine),
        PlaneObj midPlane => MidPlane2PK(midPlane),
        CircleObj midPlane => MidCircle2PK(midPlane),
        ConeSurfObj midPlane => MidCone2PK(midPlane),
        Spline spline => CreateSpline(spline),
        _ => Analytic(midGeom)
    };

    private int Analytic(IGeoObj obj)
    {
        double s = Unit.LengthFactor;
        int tag;
        switch (obj)
        {
            case CylinderObj c:
                PK_CYL_sf_t cyl = new(CastWithUnit(c.Frame), c.Radius * s);
                Kernel.Check(PK_CYL_create(&cyl, &tag)); break;
            case SphereObj b:
                PK_SPHERE_sf_t sphere = new(CastWithUnit(b.Frame), b.Radius * s);
                Kernel.Check(PK_SPHERE_create(&sphere, &tag)); break;
            case TorusObj t:
                PK_TORUS_sf_t torus = new(CastWithUnit(t.Frame), t.Major * s, t.Minor * s);
                Kernel.Check(PK_TORUS_create(&torus, &tag)); break;
            case EllipseObj e:
                PK_ELLIPSE_sf_t ellipse = new(CastWithUnit(e.Frame), e.Major * s, e.Minor * s);
                Kernel.Check(PK_ELLIPSE_create(&ellipse, &tag)); break;
            default: throw new NotSupportedException(obj.GetType().Name);
        }
        return tag;
    }

    private int CreateSpline(Spline spline)
    {
        int dim = spline.Weights == null ? 3 : 4;
        var data = new double[spline.Poles.Length * dim];
        for (int i = 0; i < spline.Poles.Length; i++)
        {
            var p = spline.Poles[i];
            double w = spline.Weights?[i] ?? 1, s = Unit.LengthFactor * w;
            data[i * dim] = p.X * s;
            data[i * dim + 1] = p.Y * s;
            data[i * dim + 2] = p.Z * s;
            if (dim == 4) data[i * dim + 3] = w;
        }
        static PK_LOGICAL_t Flag(bool b) => b ? PK_LOGICAL_true : PK_LOGICAL_false;
        int tag;
        var u = spline.U;
        fixed (double* poles = data, ku = u.Values)
        fixed (int* mu = u.Multiplicities)
        {
            if (u.Values.Length != u.Multiplicities.Length) throw new FormatException("U knot count");
            if (spline is SplineSurface surface)
            {
                var v = surface.V;
                if (v.Values.Length != v.Multiplicities.Length || spline.Poles.Length % surface.Columns != 0)
                    throw new FormatException("Surface grid or V knot count");
                fixed (double* kv = v.Values)
                fixed (int* mv = v.Multiplicities)
                {
                    PK_BSURF_sf_t sf = new(u.Degree, v.Degree, spline.Poles.Length / surface.Columns, surface.Columns,
                        dim, Flag(dim == 4), poles, PK_BSURF_form_unset_c, u.Values.Length, v.Values.Length,
                        mu, mv, ku, kv, PK_knot_unset_c, PK_knot_unset_c, Flag(u.Closed), Flag(v.Closed), Flag(u.Closed), Flag(v.Closed),
                        PK_self_intersect_unset_c, PK_convexity_unset_c);
                    Kernel.Check(PK_BSURF_create(&sf, &tag));
                }
            }
            else
            {
                PK_BCURVE_sf_t sf = new(u.Degree, spline.Poles.Length, dim, Flag(dim == 4), poles, PK_BCURVE_form_unset_c,
                    u.Values.Length, mu, ku, PK_knot_unset_c, 0, Flag(u.Closed), PK_self_intersect_unset_c);
                Kernel.Check(PK_BCURVE_create(&sf, &tag));
            }
        }
        return tag;
    }
    private PK_GEOM_t MidPoint2PK(PointObj midPoint)
    {
        var point = CastWithUnit<Vector3D, PK_POINT_sf_t>(midPoint.Position);
        PK_POINT_t tag;
        Kernel.Check(PK_POINT_create(&point, &tag));
        // Console.WriteLine($"MidPoint2PK->#{midPoint.ImpId}: ({point.position.coord[0]},{point.position.coord[1]},{point.position.coord[2]})");
        return tag;
    }

    private PK_GEOM_t MidLine2PK(LineObj midLine)
    {
        PK_LINE_sf_t line;
        line.basis_set = CastWithUnit(midLine.BasisSet);
        // Console.Write($"MidLine2PK->#{midLine.ImpId}: ({line.basis_set.location.coord[0]},{line.basis_set.location.coord[1]},{line.basis_set.location.coord[2]})");
        // Console.WriteLine($"-({line.basis_set.axis.coord[0]},{line.basis_set.axis.coord[1]},{line.basis_set.axis.coord[2]})");
        PK_LINE_t tag;
        Kernel.Check(PK_LINE_create(&line, &tag));
        return tag;
    }
    private PK_GEOM_t MidCircle2PK(CircleObj midGeom)
    {
        PK_CIRCLE_sf_t circle;
        circle.basis_set = CastWithUnit(midGeom.BasisSet);
        circle.radius = midGeom.Radius * Unit.LengthFactor;
        PK_CIRCLE_t tag;
        Kernel.Check(PK_CIRCLE_create(&circle, &tag));
        return tag;
    }


    private PK_GEOM_t MidPlane2PK(PlaneObj midGeom)
    {
        PK_PLANE_sf_t plane;
        plane.basis_set = CastWithUnit(midGeom.BasisSet);
        // Console.Write($"MidPlane2PK->#{midPlane.ImpId}: ({plane.basis_set.location.coord[0]},{plane.basis_set.location.coord[1]},{plane.basis_set.location.coord[2]})");
        // Console.Write($"-({plane.basis_set.axis.coord[0]},{plane.basis_set.axis.coord[1]},{plane.basis_set.axis.coord[2]})");
        // Console.WriteLine($"-({plane.basis_set.ref_direction.coord[0]},{plane.basis_set.ref_direction.coord[1]},{plane.basis_set.ref_direction.coord[2]})");
        PK_PLANE_t tag;
        Kernel.Check(PK_PLANE_create(&plane, &tag));
        return tag;
    }

    private PK_GEOM_t MidCone2PK(ConeSurfObj midGeom)
    {
        PK_CONE_sf_t cone;
        cone.basis_set = CastWithUnit(midGeom.BasisSet);
        cone.radius = midGeom.Radius * Unit.LengthFactor;
        cone.semi_angle = midGeom.SemiAngle * Unit.RadianFactor;
        PK_CONE_t tag;
        Kernel.Check(PK_CONE_create(&cone, &tag));
        return tag;
    }

    private static bool IsMakeOfDouble(Type type)
    {
        var fields = type.GetFields();
        foreach (var field in fields)
        {
            var fieldType = field.FieldType;
            if (fieldType != typeof(double))
            {
                if (IsMakeOfDouble(fieldType) == false)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static bool IsMakeOfDouble<T>() where T : unmanaged
    {
        var type = typeof(T);
        return IsMakeOfDouble(type);
    }

    private PK_AXIS2_sf_t CastWithUnit(Axis3D axis)
    {
        PK_AXIS2_sf_t axis2D;
        axis2D.location = CastWithUnit<Vector3D, PK_VECTOR_t>(axis.Location);
        axis2D.axis = UnsafeCast<Vector3D, PK_VECTOR1_t>(axis.Axis);
        axis2D.ref_direction = UnsafeCast<Vector3D, PK_VECTOR1_t>(axis.RefDir);
        return axis2D;
    }

    private PK_AXIS1_sf_t CastWithUnit(Axis2D axis)
    {
        PK_AXIS1_sf_t axis1D;
        axis1D.location = CastWithUnit<Vector3D, PK_VECTOR_t>(axis.Location);
        axis1D.axis = UnsafeCast<Vector3D, PK_VECTOR1_t>(axis.Axis);
        return axis1D;
    }

    private static T2 UnsafeCast<T1, T2>(T1 obj) where T1 : unmanaged where T2 : unmanaged
    {
        Debug.Assert(sizeof(T1) == sizeof(T2), $"Size mismatch: {sizeof(T1)} != {sizeof(T2)}");
        return *(T2*)&obj;
    }


    private T2 CastWithUnit<T1, T2>(T1 obj) where T1 : unmanaged where T2 : unmanaged
    {
        Debug.Assert(sizeof(T1) == sizeof(T2), $"Size mismatch: {sizeof(T1)} != {sizeof(T2)}");
        Debug.Assert((sizeof(T1) % sizeof(double)) == 0, $"Size mismatch: {sizeof(T1)}%{sizeof(double)} != 0");
        Debug.Assert(IsMakeOfDouble<T1>(), $"Type {typeof(T1).Name} is not made of double.");
        Debug.Assert(IsMakeOfDouble<T2>(), $"Type {typeof(T2).Name} is not made of double.");
        var n = sizeof(T1) / sizeof(double);
        var ptr1 = (double*)&obj;
        T2 r;
        var ptr2 = (double*)&r;
        for (int i = 0; i < n; i++)
        {
            ptr2[i] = ptr1[i] * Unit.LengthFactor;
        }
        return r;
    }
}