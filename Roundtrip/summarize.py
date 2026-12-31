"""Produce tables from the recorded processes. Never modify the measurements."""
import csv, hashlib, json, shutil, sys
from pathlib import Path
from statistics import median
from collections import Counter

root,dest=map(Path,sys.argv[1:])
data=Path('../StepCodeDotNet/tests/Corpus/data')
models=Path('Roundtrip/models.txt').read_text().splitlines()
aps={r['file']:r['ap'] for r in csv.DictReader(open('../StepCodeDotNet/arena/results/industrial/models.tsv'),delimiter='\t')}
def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def objects(path):
    return [json.loads(s) for s in path.read_text().splitlines() if s.startswith('{')]
def native(path):
    snapshot=json.loads(path.read_text())
    definitions=snapshot['definitions']
    inst=[definitions[str(n)] for n in snapshot['occurrences']]
    topo=Counter((x['faces'],x['edges'],x['vertices']) for x in inst)
    matrices=Counter(tuple(round(v,12) for v in x['matrix']) for x in snapshot['transforms'])
    result={k:sum(x[k] for x in inst) for k in ('faces','edges','vertices','volume','area')}
    result.update(definitions=len(definitions),occurrences=len(inst),solids=sum(x['solid'] for x in inst),
                  faults=sum(x['faults'] for x in definitions.values()))
    return result,topo,matrices
def counts(item):
    return '/'.join(str(item[k]) for k in ['faces','edges','vertices'])
def diff(a,b):
    return abs(a-b)/abs(a) if a else (0 if b==0 else float('inf'))
def delta(a,b):
    return max(abs(x-y) for x,y in zip(a,b))*1000
def save(filename,rows):
    with (dest/filename).open('x',newline='') as f:
        writer=csv.DictWriter(f,fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
evidence=dest/'raw'
evidence.mkdir()
metrics=[]
samples=[]
bench=[]
links=[]
view_rows=[]
for idx,model in enumerate(models,1):
    src=root/model
    code=f'{idx:02}'
    raw=evidence/code
    raw.mkdir()
    for name in ['pk','occ','cross','bench-arena','bench-pk','bench-occ']:
        for ext in ['log','exit']:
            p=src/(name+'.'+ext)
            shutil.copyfile(p,raw/p.name)
        if int((src/(name+'.exit')).read_text()): raise ValueError((model,name))
    for name in ['pk.json','back.json']:shutil.copyfile(src/name,raw/name)
    pk,topo,placements=native(src/'pk.json')
    back,topo2,placements2=native(src/'back.json')
    occ,cross=[objects(src/(x+'.log'))[-1] for x in ['occ','cross']]
    if not (topo==topo2 and placements==placements2 and pk['faults']==back['faults']==0 and cross['valid']):
        raise ValueError((model,topo==topo2,placements==placements2,cross['valid']))
    v=json.loads((dest/(code+'.json')).read_text())
    link=f'[{code}]({code}.png)'
    links.append(f'| {link} | {aps[model]} | `{model}` | {pk["definitions"]} / {pk["occurrences"]} | {counts(pk)} | {counts(occ)} | {counts(cross)} |')
    masks=[v[k] for k in ['ISO','Top','Front','Right']]
    view_rows.append('| '+link+' | '+' | '.join(f"{m['iou']:.5%}" for m in masks)+f" | {min(m['roundtrip'] for m in masks):.5%} |")
    metrics.append(dict(model=model,source_sha256=digest(data/model),export_sha256=digest(src/'pk.stp'),
        pk=pk,back=back,occ=occ,cross=cross,pk_box_mesh_mm=delta(v['pk']['box'],v['back']['box']),
        occ_box_mesh_mm=delta(v['occ']['box'],v['pk']['box'])))
    for mode in ['arena','pk','occ']:
        output=src/mode/(mode+'.stp')
        phases=objects(src/('bench-'+mode+'.log'))
        if [x['phase'] for x in phases]!=['read','write']*4:raise ValueError('Incomplete timing')
        for i,x in enumerate(phases):
            n=(data/model if x['phase']=='read' else output).stat().st_size
            samples.append(dict(model=model,mode=mode,iteration=i//2,phase=x['phase'],bytes=n,
                ms=x['ms'],MBps=n/1000/x['ms'],cpu_ms=x['cpu'],maxrss_KiB=x['rss'],
                heap_bytes=x.get('heap'),managed_alloc_bytes=x.get('allocated'),arena_bytes=x.get('arena')))
        cpu=[]; rates=[]; heap=[]; arena=[]; cold=[]
        for phase in ['read','write']:
            a=[x for x in samples[-8:] if x['phase']==phase]
            def med(key):return median(x[key] for x in a[1:])
            cold.append(f"{a[0]['ms']:.2f}")
            rates.append(f"{med('ms'):.3f} / {med('MBps'):.2f}")
            cpu.append(f"{med('cpu_ms'):.3f}")
            if mode!='occ':
                heap.append(f"{med('heap_bytes')/2**20:.2f}")
                arena.append(f"{med('arena_bytes')/2**20:.2f}")
        row=[code,mode,*rates,' / '.join(cpu),f"{max(x['rss'] for x in phases)/1024:.2f}",' / '.join(heap) or '—',' / '.join(arena) or '—',' / '.join(cold)]
        bench.append('| '+' | '.join(row)+' |')
save('samples.csv',samples)
(dest/'metrics.json').write_text(json.dumps(metrics,indent=2))
tables=['## 语料、实例与拓扑','','编号链接打开四视角截图。计数顺序为面、边、顶点，按实例展开。最后一列为 OCC 读取 PK 导出文件的结果。','',
'| 图 | 输入 | 文件 | PK 定义 / 实例 | PK 首读与回读 | OCC 原件 | OCC 回读 |','|---|---|---|---:|---:|---:|---:|',*links,'',
'## 几何偏差','','面积单位为 m²，体积单位为 m³。相对差为绝对值，单位为 ppm。包围盒列是世界坐标三角网格的六个边界值中最大绝对差，单位为 mm。','',
'| 图 | PK 面积 | PK 体积 | PK 回读面积 / 体积差 | 对 OCC 原件面积 / 体积差 | 包围盒对 OCC / 回读 |','|---|---:|---:|---:|---:|---:|']
for i,m in enumerate(metrics,1):
    pk=m['pk']
    def ppm(ref,other):
        return ' / '.join(f"{diff(ref[k],other[k])*1e6:.5g}" if ref[k] else '—' for k in ('area','volume'))
    tables.append(f"| {i:02} | {pk['area']:.10g} | {pk['volume']:.10g} | {ppm(pk,m['back'])} | {ppm(m['occ'],pk)} | {m['occ_box_mesh_mm']:.6g} / {m['pk_box_mesh_mm']:.6g} |")
tables+=['','## 轮廓交并比','','| 图 | 轴测 | 俯视 | 正视 | 右视 | PK 回读最低值 |','|---|---:|---:|---:|---:|---:|',*view_rows,'',
'## 同机读写与资源','','各列斜杠分隔读写值，读、写两列分别给出毫秒和十进制 MB/s。其余列为 CPU 毫秒、内存 MiB 和首轮毫秒。','',
'| 图 | 路径 | 读 ms / MB/s | 写 ms / MB/s | CPU | MaxRSS | 托管堆 | Arena | 首轮 |','|---|---|---:|---:|---:|---:|---:|---:|---:|',*bench]
(dest/'tables.md').write_text('\n'.join(tables)+'\n')
n=root/'native'
raw=evidence/'native'
raw.mkdir()
for f in ['native.json','reimport.json','cross.log','cross.exit','native.log','native.exit']:
    shutil.copyfile(n/f,raw/f)
before=native(n/'native.json')[0]
after=native(n/'reimport.json')[0]
cross=objects(n/'cross.log')[-1]
if (int((n/'native.exit').read_text()) or int((n/'cross.exit').read_text()) or not cross['valid']
    or before['solids']!=4 or after['solids']!=4 or cross['solids']!=4):
    raise ValueError('Native export failed')
print('Native',before,after,cross)
