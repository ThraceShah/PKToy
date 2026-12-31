using System.Numerics;
using Viewer.IContract;
using PKToy.Lib;
using PKToy.Exchange;
using Exchange.Step2Mid;
using Exchange.Midlayer;
using StepCodeDotNet.Arena;
using System.Diagnostics;
using System.Text.Json;
using System.Buffers;

static void Check(int code)
{
    if (code != 0) throw new Exception($"PK error {code}");
}

static unsafe object Measure(int body)
{
    int target = body;
    int Count(delegate* managed<int, int*, int**, int> ask)
    {
        int n; int* tags;
        Check(ask(target, &n, &tags));
        if (tags != null) Check(PK_MEMORY_free(tags));
        return n;
    }
    PK_BODY_check_o_t options = new() { max_faults = 10000 };
    int faults; PK_check_fault_t* details;
    Check(PK_BODY_check(body, &options, &faults, &details));
    if (details != null) Check(PK_MEMORY_free(details));
    if (faults != 0) throw new InvalidDataException($"Verification check returned {faults} faults");
    PK_BOX_t box;
    Check(PK_TOPOL_find_box(body, &box));
    int type;
    Check(PK_BODY_ask_type(body, &type));
    double amount, mass, periphery;
    double* cg = stackalloc double[3]; double* inertia = stackalloc double[9];
    PK_TOPOL_eval_mass_props_o_t opt = new();
    Check(PK_TOPOL_eval_mass_props(1, &body, 1e-6, &opt, &amount, &mass, cg, inertia, &periphery));
    bool solid = type == PK_BODY_type_solid_c;
    return new
    {
        faults,
        solid,
        faces = Count(&PK_BODY_ask_faces),
        edges = Count(&PK_BODY_ask_edges),
        vertices = Count(&PK_BODY_ask_vertices),
        box = new Span<double>(box.coord, 6).ToArray(),
        volume = solid ? amount : 0,
        area = solid ? periphery : amount
    };
}

static unsafe void Snapshot(int partition, string prefix)
{
    var definitions = new Dictionary<int, object>();
    List<int> occurrences = [];
    List<object> transforms = [];
    void Walk(int tag)
    {
        int kind;
        Check(PK_ENTITY_ask_class(tag, &kind));
        if (kind == PK_CLASS_body)
        {
            if (!definitions.ContainsKey(tag)) definitions[tag] = Measure(tag);
            occurrences.Add(tag);
            return;
        }
        int n; int* children;
        Check(PK_ASSEMBLY_ask_instances(tag, &n, &children));
        try
        {
            for (int i = 0; i < n; i++)
            {
                PK_INSTANCE_sf_t instance;
                Check(PK_INSTANCE_ask(children[i], &instance));
                PK_TRANSF_sf_t m = new(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
                if (instance.transf != 0) Check(PK_TRANSF_ask(instance.transf, &m));
                transforms.Add(new { parent = tag, child = instance.part, matrix = new Span<double>(&m, 16).ToArray() });
                Walk(instance.part);
            }
        }
        finally { if (children != null) Check(PK_MEMORY_free(children)); }
    }
    var roots = StepLoader.Roots(partition);
    foreach (var root in roots) Walk(root);
    File.WriteAllText(prefix + ".json", JsonSerializer.Serialize(new { roots, definitions, occurrences, transforms }));
    var scene = PKSession.OpenPartition(partition);
    using var file = new BinaryWriter(File.Create(prefix + ".tri"));
    int count = 0;
    foreach (var component in scene.Components)
    {
        if (scene.Parts[component.PartIndex] is not StripFacePart part) continue;
        count++;
        foreach (var face in part.TagFaces.Values)
        {
            int a = -1, b = -1;
            foreach (int c in face.Indices)
            {
                if (c < 0) { a = b = -1; continue; }
                if (a >= 0)
                {
                    Emit(a); Emit(b); Emit(c);
                }
                a = b; b = c;
            }
            void Emit(int index)
            {
                var p = Vector3.Transform(face.Points[index], component.CompMatrix);
                file.Write(p.X); file.Write(p.Y); file.Write(p.Z);
            }
        }
    }
    if (count != occurrences.Count || file.BaseStream.Length == 0) throw new InvalidDataException("Missing rendered occurrences");
}

static T Phase<T>(string phase, Func<T> work, Func<T, long> bytes)
{
    using var process = Process.GetCurrentProcess();
    var allocated = GC.GetTotalAllocatedBytes(true);
    var cpu = Linux.Cpu();
    long tic = Stopwatch.GetTimestamp();
    T value = work();
    var ms = Stopwatch.GetElapsedTime(tic).TotalMilliseconds;
    process.Refresh();
    var elapsed = Linux.Cpu() - cpu;
    var rss = process.PeakWorkingSet64 / 1024;
    var heap = GC.GetTotalMemory(false);
    var delta = GC.GetTotalAllocatedBytes(true) - allocated;
    Console.WriteLine(JsonSerializer.Serialize(new { phase, ms, cpu = elapsed, rss, heap, allocated = delta, arena = bytes(value) }));
    return value;
}

if (args.Length != 3 || args[0] is not ("verify" or "pk" or "arena" or "native"))
    throw new ArgumentException("Expected verify|pk|arena|native INPUT OUTPUT_DIRECTORY");
string path = args[1], dir = args[2];
int iterations = args[0] == "verify" ? 1 : 4;
if (args[0] == "arena")
{
    for (int sample = 0; sample < iterations; sample++)
    {
        using var graph = Phase("read", () => new StepDocument(path), doc => doc.AllocatedBytes);
        Phase("write", () =>
        {
            var buffer = new ArrayBufferWriter<byte>();
            graph.Write(buffer);
            File.WriteAllBytes(Path.Combine(dir, "arena.stp"), buffer.WrittenSpan);
            return buffer.WrittenCount;
        }, _ => graph.AllocatedBytes);
    }
    return;
}
PKSession.Init();
try
{
    unsafe
    {
        PK_SESSION_kernel_version_t v;
        Check(PK_SESSION_ask_kernel_version(&v));
        Console.WriteLine($"PK {v.major_revision}.{v.minor_revision}.{v.build_number}");
    }
    if (args[0] == "native")
    {
        unsafe
        {
            int block, cylinder, sphere, torus, partition;
            Check(PK_SESSION_ask_curr_partition(&partition));
            Check(PK_BODY_create_solid_block(.025, .03, .04, null, &block));
            Check(PK_BODY_create_solid_cyl(.012, .043, null, &cylinder));
            Check(PK_BODY_create_solid_sphere(.014, null, &sphere));
            Check(PK_BODY_create_solid_torus(.02, .003, null, &torus));
            var native = Path.Combine(dir, "native.stp");
            PKSession.SavePart(native, partition);
            Snapshot(partition, Path.Combine(dir, "native"));
            Snapshot(StepLoader.LoadStep(native), Path.Combine(dir, "reimport"));
            return;
        }
    }
    for (int sample = 0; sample < iterations; sample++)
    {
        int partition = Phase("read", () =>
        {
            using var arena = new StepDocument(path);
            var mid = arena.Build();
            return (id: Mid2PK.ResolveMid2PK(mid), arena.AllocatedBytes);
        }, x => x.AllocatedBytes).id;
        string file = Path.Combine(dir, "pk.stp");
        Phase("write", () => StepLoader.SaveStep(file, partition), x => x);
        if (args[0] == "verify")
        {
            Snapshot(partition, Path.Combine(dir, "pk"));
            var back = StepLoader.LoadStep(file);
            Snapshot(back, Path.Combine(dir, "back"));
        }
        unsafe
        {
            PK_PARTITION_delete_o_t options = new(true);
            Check(PK_PARTITION_delete(partition, &options));
        }
    }
}
finally { PKSession.StopSession(); }

static class Linux
{
    [System.Runtime.InteropServices.DllImport("libc")]
    static extern unsafe int clock_gettime(int clock, long* ts);
    public static unsafe double Cpu()
    {
        long* ts = stackalloc long[2];
        if (clock_gettime(2, ts) != 0) throw new InvalidOperationException("CLOCK_PROCESS_CPUTIME_ID");
        return ts[0] * 1000 + ts[1] / 1e6;
    }
}
