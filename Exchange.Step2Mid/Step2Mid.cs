using Exchange.Midlayer;
using StepCodeDotNet.Arena;
using System.Buffers;

namespace Exchange.Step2Mid;

public static class Step2Mid
{
    public static MidMgr ResolveStep2Mid(string path)
    {
        using var document = new StepDocument(path);
        return document.Build();
    }
}

/// <summary>Single-threaded owner of the generated graph. Midlayer data is copied out.</summary>
public sealed class StepDocument : IDisposable
{
    readonly StepArena arena = new();
    readonly Func<MidMgr> build;
    readonly Action<IBufferWriter<byte>> write;
    bool disposed;

    public StepDocument(string path)
    {
        try
        {
            (build, write) = StepHeader.Read(path).ApplicationProtocol switch
            {
                "AP203e1" => Ap203.Step2Mid.Read(path, arena),
                "AP203e2" => Ap203e2.Step2Mid.Read(path, arena),
                "AP214" => Ap214e3.Step2Mid.Read(path, arena),
                "AP242" => Ap242.Step2Mid.Read(path, arena),
                var ap => throw new NotSupportedException(ap)
            };
        }
        catch { arena.Dispose(); throw; }
    }

    public long AllocatedBytes => arena.AllocatedBytes;
    public MidMgr Build()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return build();
    }
    public void Write(IBufferWriter<byte> output)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        write(output);
    }
    public void Dispose()
    {
        disposed = true;
        arena.Dispose();
    }
}
