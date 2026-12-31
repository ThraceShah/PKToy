from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import numpy as np,ctypes as ct,subprocess,sys,json,tempfile
src,dest=map(Path,sys.argv[1:])
dest.mkdir(parents=True,exist_ok=True)
with tempfile.TemporaryDirectory() as tmp:
    lib=Path(tmp)/'render.so'
    subprocess.run(['g++','-std=c++17','-shared','-fPIC','-O3','Roundtrip/render.cpp','-o',lib],check=True)
    raster=ct.CDLL(str(lib)).raster
raster.argtypes=[ct.c_void_p,ct.c_int,ct.c_int,ct.c_int,ct.c_void_p]
raster.restype=None
font=lambda n: ImageFont.truetype('DejaVuSans.ttf',n)
w,h=960,720
def project(points,eye):
    z=np.array(eye,dtype=float)
    z/=np.linalg.norm(z)
    x=np.cross([0,0,1] if abs(z[2])<1 else [0,1,0],z)
    x/=np.linalg.norm(x)
    return np.ascontiguousarray(points@np.asarray([x,np.cross(x,z),z],dtype='f').T)
def render(points,center,scale):
    points-=center
    points*=scale
    points[:,:2]+=[w/2,h/2]
    pixels=np.zeros((h,w),dtype='uint8')
    raster(points.ctypes.data,len(points)//3,w,h,pixels.ctypes.data)
    return pixels
def tint(a):
    rgb=np.repeat(a[:,:,None],3,axis=2).astype(float)*[.48,.81,.96]
    rgb[a==0]=[245,248,251]
    return rgb.astype('uint8')
def iou(a,b):
    return float(np.count_nonzero(a&b)/np.count_nonzero(a|b))
for i,model in enumerate(Path('Roundtrip/models.txt').read_text().splitlines(),1):
    meshes=[np.fromfile(src/model/(name+'.tri'),'<f').reshape(-1,3) for name in ('occ','pk','back')]
    if not all(len(m)>0 and len(m)%3==0 and np.isfinite(m).all() for m in meshes): raise ValueError(model)
    record={k:dict(triangles=len(m)//3,box=np.r_[m.min(0),m.max(0)].tolist()) for k,m in zip(('occ','pk','back'),meshes)}
    image=Image.new('RGB',(1600,1360),'white')
    draw=ImageDraw.Draw(image)
    draw.text((32,18),f'{i:02}   /   {model}',font=font(24),fill='#13314c')
    for col,title in enumerate(['FreeCAD  /  OCCT','PKToy  /  Parasolid','PKToy  /  re-import','Silhouette difference']):
        draw.text((34+col*395,54),title,font=font(18),fill='#326079')
    for row,(view,eye) in enumerate([('ISO',(1,-1,1)),('Top',(0,0,1)),('Front',(0,-1,0)),('Right',(1,0,0))]):
        projected=[project(m,eye) for m in meshes]
        lo=np.min([m.min(0) for m in projected],axis=0)
        hi=np.max([m.max(0) for m in projected],axis=0)
        scale=.91*min(w/(hi[0]-lo[0]),h/(hi[1]-lo[1]))
        pixels=[render(m,(lo+hi)/2,scale) for m in projected]
        a,b,c=[m>0 for m in pixels]
        diff=np.full((h,w,3),[245,248,251],dtype='uint8')
        diff[a&b]=[185,202,213]
        diff[a&~b]=[244,94,52]
        diff[b&~a]=[0,143,115]
        record[view]=dict(iou=iou(a,b),roundtrip=iou(b,c),occOnly=int((a&~b).sum()),pkOnly=int((b&~a).sum()))
        y=105+row*310
        for col,m in enumerate([*(tint(x) for x in pixels),diff]):
            image.paste(Image.fromarray(m).resize((380,285),Image.Resampling.LANCZOS),(17+395*col,y))
        draw.text((28,y-21),view,font=font(16),fill='#26465a')
        draw.text((1214,y-21),f'IoU  {iou(a,b):.4%}',font=font(16),fill='#26465a')
    draw.text((25,1330),'Orange   OCCT only          Green   PKToy only          Grey   overlap            Common orthographic camera   /   960 × 720 mask',font=font(16),fill='#26465a')
    image.save(dest/f'{i:02}.png')
    (dest/f'{i:02}.json').write_text(json.dumps(record,indent=2))
    print(model,record['ISO'],flush=True)
