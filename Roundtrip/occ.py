import FreeCAD, Part
import sys,resource,time,json,struct
from pathlib import Path
src,out=Path(sys.argv[1]),Path(sys.argv[2])
def phase(name,fn):
    cpu=time.process_time()
    tic=time.perf_counter()
    result=fn()
    print(json.dumps(dict(phase=name,ms=1000*(time.perf_counter()-tic),cpu=1000*(time.process_time()-cpu),
        rss=resource.getrusage(resource.RUSAGE_SELF).ru_maxrss)),flush=True)
    return result
print(FreeCAD.Version()[:3],Part.OCC_VERSION,flush=True)
for i in range(4 if len(sys.argv)>3 else 1):
    shape=phase('read',lambda: Part.read(str(src)))
    if shape.isNull(): raise ValueError('empty OCCT shape')
    phase('write',lambda: shape.exportStep(str(out/'occ.stp')))
    if len(sys.argv)>3: del shape
if len(sys.argv)>3: sys.exit(0)
box=shape.optimalBoundingBox(False)
stats=dict(faces=len(shape.Faces),edges=len(shape.Edges),vertices=len(shape.Vertexes),solids=len(shape.Solids),
    box=[n/1000 for n in (box.XMin,box.YMin,box.ZMin,box.XMax,box.YMax,box.ZMax)],
    area=shape.Area/1e6,volume=sum(s.Volume for s in shape.Solids)/1e9,valid=shape.isValid())
print(json.dumps(stats),flush=True)
p,t=shape.tessellate(0.025)
with (out/'occ.tri').open('xb') as f:
    for tri in t:
        for j in tri: f.write(struct.pack('<fff',*(n/1000 for n in p[j])))
