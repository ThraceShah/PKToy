
namespace Exchange.Midlayer;

public record struct ImpId(int Id = 0)
{
    public static implicit operator ImpId(int id) => new(id);
    public static implicit operator int(ImpId impId) => impId.Id;
}

public record struct ExpId(int Id = 0)
{
    public static implicit operator ExpId(int id) => new(id);
    public static implicit operator int(ExpId expId) => expId.Id;
}

public struct Vector3D(double x, double y, double z)
{
    public double X = x;
    public double Y = y;
    public double Z = z;
}

public struct Axis2D
{
    public Vector3D Location;

    public Vector3D Axis;
}

public struct Axis3D
{
    public Vector3D Location;

    public Vector3D Axis;

    public Vector3D RefDir;
}

public interface IMidObj
{
    ImpId ImpId { get; internal set; }
    ExpId ExpId { get; internal set; }
}

public interface IGeoObj : IMidObj;

public interface IPointObj : IGeoObj;

public interface ICurveObj : IGeoObj;
public interface ISurfaceObj : IGeoObj;

public class PointObj : IPointObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public Vector3D Position { get; set; }
}

public class LineObj : ICurveObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public Axis2D BasisSet { get; set; }
}

public class CircleObj : ICurveObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public Axis3D BasisSet { get; set; }
    public double Radius { get; set; }
}

public class PlaneObj : ISurfaceObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public Axis3D BasisSet { get; set; }
}

public class ConeSurfObj : ISurfaceObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public Axis3D BasisSet { get; set; }
    public double Radius { get; set; }
    public double SemiAngle { get; set; }

}

public interface ITopolObj : IMidObj;

public class VertexObj : ITopolObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public PointObj? Point { get; set; }
}

public class EdgeObj : ITopolObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public VertexObj? Start { get; set; }
    public VertexObj? End { get; set; }
    public ICurveObj? Curve { get; set; }
    public bool Sense { get; set; } = true;
}

public class FinObj : ITopolObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public EdgeObj? Edge { get; set; }
    public bool Orientation { get; set; }
}

public interface ILoopObj : ITopolObj;

public class EdgeLoopObj : ILoopObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public FinObj[]? Fins { get; set; }
}

public class VertexLoopObj : ILoopObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public VertexObj? Vertex { get; set; }
}

public class FaceObj : ITopolObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public ILoopObj[]? Loops { get; set; }
    public ISurfaceObj? Surf { get; set; }
    public bool Sence { get; set; } = true;
}

public interface IShellObj : ITopolObj;

public class FaceShellObj : IShellObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public FaceObj[]? Faces { get; set; }
    public bool Closed { get; set; } = false;
    public bool Oriented { get; set; } = true;
}

public class WireShellObj : IShellObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public EdgeObj[]? Edges { get; set; }
}

public class VertexShellObj : IShellObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public VertexObj? Vertex { get; set; }
}


public interface IRegionObj : ITopolObj
{
    public IShellObj[]? Shells { get; }
}

public class SolidRegionObj : IRegionObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public FaceShellObj[]? Shells { get; set; }
    IShellObj[]? IRegionObj.Shells => Shells;
}

public class VoidRegionObj : IRegionObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IShellObj[]? Shells { get; set; }
}

public class BoundVoidRegionObj : IRegionObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IShellObj[]? Shells { get; set; }
}

public struct Unit
{
    public const double DEFAULT_LEN_FACTOR = 1;
    public const double DEFAULT_RADIAN_FACTOR = 1;
    public const double DEFAULT_TOLERANCE = 1e-5;
    public Unit()
    {
    }

    public double LengthFactor = DEFAULT_LEN_FACTOR;// m
    public double RadianFactor = DEFAULT_RADIAN_FACTOR;// rad
    public double Tolerance = DEFAULT_TOLERANCE;
    public bool HasUncertainty;
}

public interface IBodyObj : ITopolObj
{
    public IRegionObj[]? Regions { get; set; }
    public Unit Unit { get; set; }
}

public class SolidBodyObj : IBodyObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IRegionObj[]? Regions { get; set; }
    public Unit Unit { get; set; } = new Unit();

}

public class SheetBodyObj : IBodyObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IRegionObj[]? Regions { get; set; }
    public Unit Unit { get; set; } = new Unit();

}

public class WireBodyObj : IBodyObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IRegionObj[]? Regions { get; set; }
    public Unit Unit { get; set; } = new Unit();

}

public class AcornBodyObj : IBodyObj
{
    ImpId impId;
    ExpId expId;
    public ImpId ImpId => impId;
    public ExpId ExpId => expId;
    ImpId IMidObj.ImpId { get => impId; set => impId = value; }
    ExpId IMidObj.ExpId { get => expId; set => expId = value; }
    public IRegionObj[]? Regions { get; set; }
    public Unit Unit { get; set; } = new Unit();

}


public abstract class Geometry : IGeoObj
{
    ImpId IMidObj.ImpId { get; set; }
    ExpId IMidObj.ExpId { get; set; }
}
public sealed class EllipseObj : Geometry, ICurveObj
{
    public Axis3D Frame;
    public double Major, Minor;
}
public sealed class CylinderObj : Geometry, ISurfaceObj
{
    public Axis3D Frame;
    public double Radius;
}
public sealed class SphereObj : Geometry, ISurfaceObj
{
    public Axis3D Frame;
    public double Radius;
}
public sealed class TorusObj : Geometry, ISurfaceObj
{
    public Axis3D Frame;
    public double Major, Minor;
}
public record Knots(int Degree, double[] Values, int[] Multiplicities, bool Closed);
public abstract class Spline : Geometry
{
    public Knots U = null!;
    public Vector3D[] Poles = [];
    public double[]? Weights;
}
public sealed class SplineCurve : Spline, ICurveObj;
public sealed class SplineSurface : Spline, ISurfaceObj
{
    public Knots V = null!;
    public int Columns;
}

public sealed class AssemblyObj : IMidObj
{
    ImpId IMidObj.ImpId { get; set; }
    ExpId IMidObj.ExpId { get; set; }
    public List<Occurrence> Children { get; } = [];
}

public record Occurrence(IMidObj Part, Axis3D Placement);

public static class Placement
{
    public static Axis3D Identity => new() { Axis = new(0, 0, 1), RefDir = new(1, 0, 0) };
    public static Vector3D Y(Axis3D f)
    {
        var a = f.Axis;
        var b = f.RefDir;
        return new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    }

    // Child coordinates are mapped by target * inverse(source).
    public static Axis3D Between(Axis3D source, double sourceScale, Axis3D target, double targetScale)
    {
        var x = target.RefDir;
        var y = Y(target);
        var z = target.Axis;
        Vector3D Rotate(double a, double b, double c) => new(a * x.X + b * y.X + c * z.X, a * x.Y + b * y.Y + c * z.Y, a * x.Z + b * y.Z + c * z.Z);
        var sx = source.RefDir;
        var sy = Y(source);
        var sz = source.Axis;
        var p = source.Location;
        var q = target.Location;
        double Dot(Vector3D v) => sourceScale * (v.X * p.X + v.Y * p.Y + v.Z * p.Z);
        var offset = Rotate(Dot(sx), Dot(sy), Dot(sz));
        return new()
        {
            RefDir = Rotate(sx.X, sy.X, sz.X),
            Axis = Rotate(sx.Z, sy.Z, sz.Z),
            Location = new(q.X * targetScale - offset.X, q.Y * targetScale - offset.Y, q.Z * targetScale - offset.Z)
        };
    }
}
