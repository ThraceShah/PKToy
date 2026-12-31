namespace Generated.automotive_design;

public static class Derived
{
    public static unsafe void SetFaces(Oriented_closed_shellVisitor shell) => ((oriented_closed_shell_imp*)shell.Raw)->f18_connected_face_set_cfs_faces.Marker = (byte)'*';
    // EXPRESS redeclares both inherited endpoints as derived on ORIENTED_EDGE.
    public static unsafe void SetEndpoints(Oriented_edgeVisitor fin)
    {
        var imp = (oriented_edge_imp*)fin.Raw;
        imp->f4_edge_edge_start.Marker = imp->f4_edge_edge_end.Marker = (byte)'*';
    }
}
