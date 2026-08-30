using System.Runtime.InteropServices;

// The KI entry points are part of the same Parasolid shared library as the
// PK API, but are intentionally kept in a separate partial binding because
// they are not declared by parasolid_kernel.h.  Case scripts consume this
// shared declaration instead of carrying their own ABI declarations.
public static unsafe partial class parasolid
{
    [DllImport("pskernel", CallingConvention = CallingConvention.Cdecl, EntryPoint = "CRTRCU")]
    public static extern void CRTRCU(
        PK_CURVE_t* basisCurve,
        double* startParameter,
        double* endParameter,
        PK_CURVE_t* trimmedCurve,
        int* ifail);
}
