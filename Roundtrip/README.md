# PKToy 的 STEP 往返与 OCCT 对照

[实测结论](results/README.md) · [逐件拓扑、几何、视图与耗时](results/tables.md) · [逐轮资源数据](results/samples.csv) · [Metro 四视角](results/08.png)

## 构建与使用

本次测量使用相邻仓库 `../StepCodeDotNet` 的 `cd74d78c4c967310e18930353225b66a99a7bafc`。四个 EXPRESS 文件的 SHA-256 与该仓库 `tests/Corpus/audit/schemas.json` 一致。使用已授权缓存 `~/.cache/stepcode-coverage` 或构建参数 `-p:SchemaRoot=/absolute/path`。生成目标在编译前检查哈希，再用 `arena/Exp2CSharp.Arena` 把每份 schema 编入独立程序集。四个读入项目共享访问代码，各自使用生成的 imp 和 Visitor。旧的四个预编译 DLL 已移除。

本机使用 .NET 10 和项目私有 linux-x64 Parasolid 38.0.150。按项目要求准备对应版本的运行库与 schema。以下命令从 PKToy 根目录运行，验证程序使用 JIT Release。

```bash
dotnet build pktoy.sln -c Release -p:PublishAot=false
dotnet test PKToy.Test -c Release --no-build
```

PKToy 打开 STEP 时按文件头选择 AP203e1、AP203e2、AP214 或 AP242。保存时选择 STEP 并使用 `.stp` 或 `.step`。写出统一使用 AP214 AUTOMOTIVE_DESIGN，长度单位米，角度单位弧度。脚本可在已启动的 PK 会话中调用以下接口。

```csharp
int partition = PKToy.Exchange.StepLoader.LoadStep(inputPath);
PKToy.Exchange.StepLoader.SaveStep(outputPath, partition);
```

已有 PK_BODY 或 PK_ASSEMBLY 时，直接使用 `FromKernel.Extract(partTags)` 提取原生实体。给写出器传入提取结果，使用新建的 StepArena 以及一次性的 StepExport。读取与导出不共享原 STEP 图。纯 Part 21 读写使用 `using var document = new StepDocument(path)`，在释放前调用 `document.Write(buffer)`。构建出的 MidMgr 不借用 Arena 指针。

## 复跑

准备与语料清单匹配的 `../StepCodeDotNet/tests/Corpus/data`。将 FreeCAD AppImage 解压在独立目录，传入解压后的 usr 目录。系统 Python 需要 NumPy、Pillow、DejaVu Sans 字体和 g++。每次运行用新目录，保留原始测量。

```bash
root="$PWD"
mkdir -p out/freecad
(cd out/freecad && "$HOME/.local/bin/freecad.AppImage" --appimage-extract > extract.log)
usr="$root/out/freecad/squashfs-root/usr"
python3 Roundtrip/run.py out/run "$usr"
OPENBLAS_NUM_THREADS=1 python3 Roundtrip/views.py out/run out/report
python3 Roundtrip/summarize.py out/run out/report
```

`run.py` 逐个验证输入 SHA-256，为每个样本分别启动 Arena、PK、OCCT 进程，保存原始日志和退出状态。验证进程另跑首读、写出、回读和截图。目录内的 pk.stp、arena/arena.stp 和 occ.stp 分别来自原生 PK 图、纯 STEP 图和 OCCT。三角形文件为世界坐标米制 float32 小端数据，每九个数构成一个三角形。原生测试另存于 native 目录。下面的动态核查在基准之外单独运行。

```bash
mkdir -p out/trace
gdb -nx -batch -iex "set environment LD_LIBRARY_PATH $usr/lib" \
  -iex "set environment PYTHONPATH $usr/lib" -x Roundtrip/occt.gdb \
  --args "$usr/bin/python" Roundtrip/occ.py \
  ../StepCodeDotNet/tests/Corpus/data/pmix_assembly_two_parts.stp out/trace
```

## 范围

- 读入实体壳、内腔、曲面壳、边环和顶点环，解析直线、圆、椭圆、平面、柱、锥、球、环面及带结点的 B 样条和有理样条。处理形状表示关系、刚体实例、SI 前缀、换算单位和显式长度不确定度。没有完整形状表示的文件可能被拒绝。
- 导出只覆盖可表示的实体和片体。交线及缺失独立边曲线的容差边使用 PK 提供的边或 fin 的实际参数区间，调用 PK_CURVE_make_bcurve_2。接受原生精确结果，或偏差不超过所查边精度十分之一的近似结果。当前不支持任意周期 PK B 曲线、多材料实体、非刚体变换、独立线框、PMI、颜色和产品元数据保真。不能从这些样本推断所有 AP 实体都能双向转换。
- 单个体的完整球面、环面可能没有边界。导出时在 PK 副本上分割面并为无顶点环边引入 STEP 顶点，保留源实体。读入遇到共享顶点的断开面扇时会检查相反的平面边界，并在封闭成对条件下消除重合内面。初始检查和按源文件不确定度执行的修复分别留痕。PK 检查失败时丢弃失败分区并恢复原当前分区。
- 本次测试仅覆盖 linux-x64，未执行 NativeAOT 发布、跨平台测试、交互式 GUI 操作或全部 404 个文件的几何验证。
