"""Makes the rocks in assets/rocks with BadRocks, and scripts/RockShapes.cs: which circles on the ground each one blocks.
   python tools/rocks.py <badrocks.exe>"""
import json, os, shutil, struct, subprocess, sys
exe, out = sys.argv[1], 'assets/rocks'
ROCKS = {  # name: (kind, rock, seed, settings)
 'boulder_a': ('boulder','basalt',3,dict(width=3,height=2,depth=2.6)), 'boulder_b': ('boulder','basalt',8,dict(width=2.2,height=2.2,depth=2)), 'boulder_c': ('boulder','slate',5,dict(width=4,height=2.4,depth=3)),
 'group': ('boulder_group','basalt',4,{}), 'jagged': ('jagged_rocks','slate',2,dict(width=6,height=4.5,depth=4)), 'spire': ('spire','basalt',6,dict(width=6,height=15,depth=5.5)), 'spire_b': ('spire','basalt',11,dict(width=4,height=8,depth=4)),
 'arch': ('arch','basalt',7,dict(width=20,height=11,depth=5,opening=0.72)), 'arch_b': ('arch','slate',12,dict(width=17,height=8.5,depth=4,opening=0.7)), 'hoodoo': ('hoodoo','slate',5,dict(height=8)),
 'outcrop': ('outcrop','basalt',9,dict(width=9,height=4.5,depth=6)), 'columns': ('basalt_columns','basalt',3,dict(width=8,height=5.5,depth=6)), 'standing': ('standing_stone','slate',4,dict(height=4.5)),
}
known = {k: subprocess.run([exe,'settings',k],capture_output=True,text=True).stdout for k in {r[0] for r in ROCKS.values()}}
shutil.rmtree(out, ignore_errors=True); os.makedirs(out)
for name,(kind,rock,seed,sets) in ROCKS.items():
    use = {'moss':0,'lichen':0.12,**sets}; args = [x for k,v in use.items() if '\n  '+k+' ' in '\n'+known[kind] for x in ('--set',f'{k}={v}')]
    r = subprocess.run([exe,'make',kind,'--rock',rock,'--style','realistic','--seed',str(seed),'--name',name,'--out',out,'--texture','1024','--no-levels',*args],capture_output=True,text=True)
    if r.returncode: sys.exit(name+': '+r.stdout+r.stderr)

def solid(path):
    b=open(path,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+n]); d=b[28+n:]; tris=[]
    def arr(i,fmt,k):
        a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]; o=v.get('byteOffset',0)+a.get('byteOffset',0); s=struct.calcsize(fmt)*k; st=v.get('byteStride',s)
        return [struct.unpack_from('<'+fmt*k,d,o+q*st) for q in range(a['count'])]
    for m in j['meshes']:
        for p in m['primitives']:
            P=arr(p['attributes']['POSITION'],'f',3); a=j['accessors'][p['indices']]; I=[x[0] for x in arr(p['indices'],{5121:'B',5123:'H',5125:'I'}[a['componentType']],1)]
            tris+=[(P[I[q]],P[I[q+1]],P[I[q+2]]) for q in range(0,len(I),3)]
    return tris
def column(tris,x,z):
    ys=[]
    for a,b,c in tris:
        if min(a[0],b[0],c[0])>x or max(a[0],b[0],c[0])<x or min(a[2],b[2],c[2])>z or max(a[2],b[2],c[2])<z: continue
        den=(b[2]-c[2])*(a[0]-c[0])+(c[0]-b[0])*(a[2]-c[2])
        if abs(den)<1e-9: continue
        u=((b[2]-c[2])*(x-c[0])+(c[0]-b[0])*(z-c[2]))/den; v=((c[2]-a[2])*(x-c[0])+(a[0]-c[0])*(z-c[2]))/den
        if u>=0 and v>=0 and u+v<=1: ys.append(u*a[1]+v*b[1]+(1-u-v)*c[1])
    return ys
lines=[]
for name in ROCKS:
    t=solid(f'{out}/{name}_collision.glb'); xs=[p[0] for q in t for p in q]; zs=[p[2] for q in t for p in q]; step=max(0.2,max(max(xs)-min(xs),max(zs)-min(zs))/60); cells={}
    x=min(xs)+step*0.503
    while x<max(xs):
        z=min(zs)+step*0.507
        while z<max(zs):
            ys=column(t,x,z)
            if ys and any(sum(y>h for y in ys)%2 for h in (0.35,0.9,1.5)): cells[(x,z)]=max(ys)   # blocks somebody between knee and chest
            z+=step
        x+=step
    left=dict(cells); rings=[]; key=lambda c:(round((c[0]-min(xs))/step),round((c[1]-min(zs))/step)); full={key(c) for c in cells}
    def room(c):
        i,j=key(c); r=1
        while all((i+a,j+b) in full for a in range(-r,r+1) for b in range(-r,r+1) if r-1<(a*a+b*b)**.5<=r+0.01) and r<60: r+=1
        return (r-0.5)*step
    size={c:room(c) for c in cells}
    while left and len(rings)<12:
        c=max(left,key=lambda q:size[q]); r=max(size[c],step); rings.append((c[0],c[1],r+step*0.3,max(h for q,h in cells.items() if (q[0]-c[0])**2+(q[1]-c[1])**2<=r*r+1e-6)))
        left={q:h for q,h in left.items() if (q[0]-c[0])**2+(q[1]-c[1])**2>(r+0.45)**2}
    lines.append(f'        ["{name}"] = new Vector4[] {{ '+', '.join(f'new({a:.2f}f, {b:.2f}f, {r:.2f}f, {h:.2f}f)' for a,b,r,h in rings)+' },')
    print(name,len(t),'triangles',len(rings),'circles')
open('scripts/RockShapes.cs','w',newline='\n').write('''using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Made by tools/rocks.py. Where each rock blocks the way, as circles: x, z, radius, height.</summary>
public static class RockShapes
{
    public static readonly Dictionary<string, Vector4[]> All = new()
    {
'''+'\n'.join(lines)+'\n    };\n}\n')
for f in os.listdir(out):
    if f.endswith('_collision.glb') or f.endswith('.rock.json'): os.remove(f'{out}/{f}')
