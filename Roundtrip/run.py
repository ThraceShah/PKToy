"""Usage from repository root: python3 Roundtrip/run.py NEW_DIRECTORY EXTRACTED_APPIMAGE/usr"""
import hashlib,os,subprocess,sys,json
from pathlib import Path
root,usr=map(lambda x:Path(x).resolve(),sys.argv[1:3])
root.mkdir(parents=True)
data=Path('../StepCodeDotNet/tests/Corpus/data').resolve()
manifest={r['file']:r['sha256'] for r in json.loads((data/'manifest.json').read_text())}
env=dict(os.environ,LD_LIBRARY_PATH=str(usr/'lib'),PYTHONPATH=str(usr/'lib'))
dotnet=['dotnet','Roundtrip/bin/Release/net10.0/Roundtrip.dll']
occ=[usr/'bin/python','Roundtrip/occ.py']
errors=[]
def run(name,command,environment=None):
    with (out/(name+'.log')).open('xb') as log:
        rc=subprocess.run(command,env=environment,stdout=log,stderr=subprocess.STDOUT).returncode
    (out/(name+'.exit')).write_text(str(rc)+'\n')
    if rc:errors.append((model,name,rc))
    return rc
for model in Path('Roundtrip/models.txt').read_text().splitlines():
    src=data/model
    assert hashlib.sha256(src.read_bytes()).hexdigest()==manifest[model]
    out=root/model
    out.mkdir()
    print(model,flush=True)
    for mode in ('arena','pk','occ'):
        d=out/mode
        d.mkdir()
        if mode=='occ':run('bench-occ',occ+[src,d,'bench'],env)
        else:run('bench-'+mode,dotnet+[mode,src,d])
    if '--bench-only' in sys.argv:continue
    run('occ',occ+[src,out],env)
    if not run('pk',dotnet+['verify',src,out]):
        (out/'cross').mkdir()
        run('cross',occ+[out/'pk.stp',out/'cross'],env)
if errors:sys.exit(str(errors))
if '--bench-only' not in sys.argv:
    model='native'
    out=root/model
    out.mkdir()
    if not run('native',dotnet+['native','-',out]):
        run('cross',occ+[out/'native.stp',out],env)
    if errors:sys.exit(str(errors))
