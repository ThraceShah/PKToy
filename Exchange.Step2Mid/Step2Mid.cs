using Exchange.Midlayer;
using StepCodeDotNet.Arena;
using System.Buffers;

namespace Exchange.Step2Mid;

public static class Step2Mid
{
    public static MidMgr ResolveStep2Mid(string path)
    {
        using var arena = new StepArena();
        return Read(path, arena).Build();
    }

    public static (Func<MidMgr> Build, Action<IBufferWriter<byte>> Write) Read(string path, StepArena arena)
        => StepHeader.Read(path).ApplicationProtocol switch
        {
            "AP203e1" => Ap203.Step2Mid.Read(path, arena),
            "AP203e2" => Ap203e2.Step2Mid.Read(path, arena),
            "AP214" => Ap214e3.Step2Mid.Read(path, arena),
            "AP242" => Ap242.Step2Mid.Read(path, arena),
            var ap => throw new NotSupportedException(ap)
        };
}
