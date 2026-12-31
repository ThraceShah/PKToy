using System.Runtime.CompilerServices;
namespace PKToy.Exchange;

internal static class Kernel
{
    public static void Check(int error, [CallerArgumentExpression(nameof(error))] string? call = null)
    {
        if (error != 0) throw new InvalidOperationException($"{call} returned {error}");
    }
}
