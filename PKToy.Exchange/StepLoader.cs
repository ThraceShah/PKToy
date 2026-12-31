using System.Buffers;
using Exchange.Step2Mid;
using StepCodeDotNet.Arena;

namespace PKToy.Exchange;

public static class StepLoader
{
    public static int LoadStep(string path) => Mid2PK.ResolveMid2PK(Step2Mid.ResolveStep2Mid(path));

    public static unsafe int[] Roots(int partition)
    {
        var bodies = FromKernel.Tags(partition, &PK_PARTITION_ask_bodies);
        var assemblies = FromKernel.Tags(partition, &PK_PARTITION_ask_assemblies);
        return bodies.Concat(assemblies).Where(x => FromKernel.Tags(x, &PK_PART_ask_ref_instances).Length == 0).ToArray();
    }

    public static long SaveStep(string path, int partition)
    {
        using var arena = new StepArena();
        var output = new ArrayBufferWriter<byte>();
        var roots = Roots(partition);
        if (roots.Length == 0) throw new InvalidOperationException("No parts in partition");
        new StepExport(arena).Write(FromKernel.Extract(roots), output);
        File.WriteAllBytes(path, output.WrittenSpan);
        return arena.AllocatedBytes;
    }
}
