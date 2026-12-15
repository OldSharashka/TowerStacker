"""Harbor kit for TowerStacker. Blender 5.3, local X/Y plan, Z up.
Run blender --background --factory-startup --python harbor.py -- output-folder
Colors and surface IDs are stored on each mesh. To export an edited .blend use
blender Harbor.blend --background --python harbor.py -- output-folder --export
"""
import bpy, sys, struct
from pathlib import Path
from math import cos, sin, pi, tau
args=sys.argv[sys.argv.index('--')+1:]
out=Path(args[0])
out.mkdir(exist_ok=True,parents=True)
V,F,C,lookup=[],[],[],{}
DARK=0x314358
IVORY=0xffe2a4
PLASTER=0xf8daa5
PALE=0xfff0c7
BASE=0x966048
TRIM=0xb25135
RIDGE=0xffad6a
TILE=0xde6345
BRASS=0xe1994c
PATINA=0x459c95
METAL=0x50718c
# A surface tag controls material response independently of the base color.
def face(pts,color,tag=8,light=1):
    ids=[]
    for i,p in enumerate(pts):
        l=light[i] if isinstance(light,list) else light
        rgb=tuple(min(255,round(((color>>k)&255)*l)) for k in (16,8,0))
        key=tuple(round(v,5) for v in p)+(rgb,tag)
        if key not in lookup:
            lookup[key]=len(V)
            V.append(key[:3]);C.append((rgb,tag))
        ids.append(lookup[key])
    if len(set(ids))>=3:F.append(ids)
def connect(a,b,c,tag=8,lo=1,hi=1):
    for i in range(len(a)):
        j=(i+1)%len(a)
        face([a[i],a[j],b[j],b[i]],c,tag,[lo,lo,hi,hi])
def rect(x,y,z,w,d,r=0):
    a,b=w/2,d/2
    pts=[(-a,-b),(a,-b),(a,b),(-a,b)] if not r else [
        (-a+r,-b),(a-r,-b),(a,-b+r),(a,b-r),(a-r,b),(-a+r,b),(-a,b-r),(-a,-b+r)]
    return [(x+i,y+j,z) for i,j in pts]
def box(x,y,z,w,d,h,c,r=0,tag=8,lo=.89):
    bot=rect(x,y,z,w,d,r)
    b=min(r*.65,h*.4)
    lip=rect(x,y,z+h-b,w,d,r)
    connect(bot,lip,c,tag,lo,1)
    if r:
        top=rect(x,y,z+h,w-b*2,d-b*2,r*.6)
        connect(lip,top,c,tag,1,1.1)
        lip=top
    face(lip,c,tag)
def roundpart(x,y,profile,n=12,tag=11):
    last=None
    for row in profile:
        z,r,c,*kind=row
        ring=[(x+r*cos((i+.5)*tau/n),y+r*sin((i+.5)*tau/n),z) for i in range(n)]
        if last:connect(last,ring,c,kind[0] if kind else tag,.91,1)
        last=ring
    face(last,c,kind[0] if kind else tag)
def ball(x,y,z,r,c,n=8):
    roundpart(x,y,[(z-r,.13*r,c),(z-.35*r,.91*r,c),(z+.35*r,r,c),(z+.8*r,.68*r,c),(z+r,.25*r,c)],n,15)
def part(name,x,y):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(V,[],F)
    mesh.update()
    assert not mesh.validate(),name
    colors=mesh.color_attributes.new(name="Paint",type="BYTE_COLOR",domain="POINT")
    mat=mesh.attributes.new(name="Surface",type='INT',domain='POINT')
    colors=mesh.color_attributes["Paint"]
    for i,(rgb,k) in enumerate(C):
        colors.data[i].color_srgb=(*(v/255 for v in rgb),1)
        mat.data[i].value=k
    mesh.materials.append(paint)
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    obj.location=x,y,0
    obj['HarborModule']=True
    print(name,len(V),len(F))
    V.clear();F.clear();C.clear();lookup.clear()
# Fronts are authored in elevation, then wrapped around each side.
def wall(s,u,v,z):
    return [(u,-v,z),(v,u,z),(-u,v,z),(-v,-u,z)][s]
def opening(s,u,v,z,w,h,arch=False):
    a=w*.5
    def p(i,k,b=0):return wall(s,u+i,v+b,z+k)
    pts=[(-a,0),(a,0)]
    if arch:
        pts+=[(a*cos(i*pi/6),h-a+a*sin(i*pi/6)) for i in range(7)]
    else:pts+=[(a,h),(-a,h)]
    face([p(i,k,.035) for i,k in pts],0x3d5167,12,[1.12,1.12]+[.73]*(len(pts)-2))
    if arch:
        for (i,k),(j,l) in zip(pts[1:],pts[2:]):
            face([p(i,k,.09),p(j,l,.09),p(j*1.16,l+.35,.11),p(i*1.16,k+.35,.11)],PALE)
        face([p(-a,.48,.06),p(a,.48,.06),p(a,1,.06),p(-a,1,.06)],0x957055)
        face([p(-a,h-a,.06),p(a,h-a,.06),p(a,h-a+.23,.06),p(-a,h-a+.23,.06)],0xf6be77)
    else:
        face([p(-a,-.25,.13),p(a,-.25,.13),p(a,.14,.13),p(-a,.14,.13)],PALE)
        face([p(-.12,0,.08),p(.12,0,.08),p(.12,h,.08),p(-.12,h,.08)],IVORY)
def housebase(w,d,z,arc=True):
    box(0,0,-1.6,w,d,z+1.6,PLASTER,.43,8,.68)
    box(0,0,-1,w+.34,d+.34,2.35,BASE)
    box(0,0,z-.8,w+.75,d+.75,.8,BASE)
    for s in range(4):
        l,v=(w,d/2) if s%2==0 else (d,w/2)
        for i in [-1,0,1]:
            opening(s,i*l*.308,v,1.4,l*.24,4.45,arc)
            if z>10:opening(s,i*l*.308,v,7.7,l*.155,2.85)
    if z>10:box(0,0,6.25,w+1,d+1,.68,TRIM,.35)
def gable(w,d,z,h,c=TILE):
    for s in [-1,1]:
        edge=s*d/2
        face([(s*w/2,-d/2,z-.4),(s*w/2,d/2,z-.4),(s*w/2,0,z+h-.1)],IVORY)
        def plane(y,dy):
            return [(-w/2,y,z+dy),(w/2,y,z+dy)]
        a=plane(edge,0);b=plane(0,h)
        face(a+b[::-1],c,9,[1.04,1.04,.91,.91])
        face(a+plane(edge,-.78)[::-1],TRIM)
        for x in [-w/2,w/2]:
            face([(x,edge,z),(x,0,z+h),(x,0,z+h-.55),(x,edge,z-.55)],TRIM)
    box(0,0,z+h-.32,w+.1,.91,.66,RIDGE,.23)
def canopy(w,y,z,d,sgn=1):
    for i in range(7):
        a=w*(i/7-.5);b=a+w/7
        c=0x2c958e if i%2==0 else PALE
        k=13 if i%2==0 else 8
        def line(t,h):return [(a,y+sgn*d*t,z+h),(b,y+sgn*d*t,z+h)]
        p=line(0,0);q=line(.44,-.27);r=line(1,-1.52)
        face(p+q[::-1],c,k,[.81,.81,1,1]);face(q+r[::-1],c,k)
        face(r+line(1,-2.12)[::-1]+[((a+b)/2,y+sgn*d,z-2.43)],c,k,.93)
def market():
    housebase(21.4,20.5,12.1)
    box(0,0,11.6,23,22,1.1,TRIM,.55)
    box(0,0,12.65,22.8,21.8,.48,RIDGE)
    box(0,0,13.1,19,18,4.4,IVORY,.3,8,.83)
    for s in range(4):
        for i in [-6,-2,2,6]:opening(s,i,9 if s%2==0 else 9.5,13.55,2.6,2.8)
    # Swept hip roof. Only the landmark has raised corners.
    def crown(s,w,z,curve):
        return [wall(s,t*w,w,z+curve*t*t) for t in (-1,-.5,0,.5,1)]
    for s in range(4):
        rings=[crown(s,*r) for r in [(11.7,16.45,1.55),(11.7,17.36,1.55),(11.22,17.57,1.49),(7.8,18.3,.7),(5.35,19.9,.26),(3.55,22.3,0)]]
        for j,c in enumerate([TRIM,RIDGE,TILE,TILE,TILE]):
            for i in range(4):face(rings[j][i:i+2]+rings[j+1][i:i+2][::-1],c,9 if j>=2 else 8)
            if j>=2:
                a,b=rings[j][0],rings[j+1][0]
                def bead(p,amount):
                    x,y,z=p
                    return (x+amount*(1,0,-1,0)[s],y+amount*(0,1,0,-1)[s],z+.11)
                face([bead(a,0),bead(b,0),bead(b,.62),bead(a,.62)],RIDGE)
    roundpart(0,0,[(21.7,4,DARK),(22.5,4,BASE),(23,4.05,BRASS),(23.1,3.55,BRASS),(25.6,3.55,0x42afaa,10),(25.65,3.93,BRASS),(26.14,3.93,BRASS),(27.8,2.48,PATINA),(28.65,.65,0x308285)],8)
    for i in range(8):
        a=(i+.5)*tau/8
        box(3.5*cos(a),3.5*sin(a),23,.38,.38,2.8,BRASS)
    ball(0,0,29,.85,0xffc465)
    part("Lantern",0,0)
    housebase(17.75,14.55,12.25)
    gable(19,16,12.28,4.8)
    # Inset dormer and skylight facing the main street.
    box(-2,4.36,13.55,4.8,4.24,2.7,IVORY,.28)
    box(-2,6.51,14,3.15,.25,1.92,DARK)
    box(-2,6.7,14,.35,.18,2.03,IVORY)
    box(-2,4.36,16,5.46,5,.87,TRIM,.27)
    for edge in (-1,1):
        x=-2+2.85*edge
        face([(x,1.98,16.84),(x,6.85,16.84),(-2,6.85,18.54),(-2,1.98,18.54)],0xd45339)
        face([(x,6.85,16.84),(-2,6.85,18.54),(-2,6.85,16.84)],PALE)
    box(-2,4.36,18.4,.47,4.94,.33,RIDGE)
    box(5,2,14,2.1,2.1,5,IVORY,.2)
    box(5,2,18.84,2.5,2.5,.69,TRIM)
    # projecting balcony
    for side in (-1,1):
        box(0,7.65*side,6.5,10,1.6,.56,BASE)
        box(0,8.27*side,6.9,10,.36,1.05,PATINA)
    part("Apartment",27,0)
    housebase(14,9.25,7.25,False)
    gable(15,10.25,7.35,3.1)
    canopy(13.8,4,6.9,3.65)
    box(3.6,2,8.15,2.35,2.35,2.75,IVORY)
    box(3.6,2,10.8,2.74,2.74,.68,TRIM)
    part("Store",49,0)
    box(0,0,-.6,8,5.2,3.6,BASE,.28)
    box(0,0,2.84,8.55,5.7,.57,IVORY)
    for x in (-3.64,3.64):box(x,0,3,.48,.56,4.4,BASE)
    for s in (-1,1):canopy(9,0,7.55,3.48,s)
    part("Stall",65,0)

def industry():
    box(0,0,-2,28.4,22.8,11.4,0x6385a0,.65,8,.64)
    box(0,0,-.5,28.9,23.3,2.2,DARK)
    for s in (1,3):
        for y in (-7,0,7):
            opening(s,y,14.21,2,5,6.1,True)
            face([wall(s,y+i,14.39,z) for i,z in [(-1.91,5.15),(1.91,5.15),(1.91,6.41),(-1.91,6.41)]],0xf3bb70,12)
    # Three barrel vaults and their glazed fanlights.
    for x in (-10,0,10):
        for i in range(8):
            a,b=i*pi/8,(i+1)*pi/8
            def p(t,y,r=5):return (x+r*cos(t),y,9.15+r*sin(t)*.88)
            face([p(a,-12),p(a,12),p(b,12),p(b,-12)],0x6489aa,14)
            for s in (-1,1):
                y=12*s
                face([p(a,y),p(b,y),p(b,y,4.25),p(a,y,4.25)],DARK)
                face([p(a,y,4.25),p(b,y,4.25),(x,y,9.15)],0xefba73 if i%2 else 0xffd89a,12)
                if i%2==0:
                    face([p(a,y+.04*s,4.3),p(a+.085,y+.04*s,4.3),(x,y+.04*s,9.13)],METAL)
        for s in (-1,1):
            box(x,s*11.51,1.4,7.7,.45,6.8,DARK,.15)
            box(x,s*11.82,1.6,6,.22,5.2,METAL)
            box(x,s*11.54,7.4,8.85,1.44,.65,BRASS)
        for y in (-8,8):
            for i in range(8):
                a,b=i*pi/8,(i+1)*pi/8
                face([p(a,y,5.12),p(a,y+.6,5.12),p(b,y+.6,5.12),p(b,y,5.12)],0x9fb7c1)
    for x in (-10,0,10):
        box(x,0,13.52,2.15,11.7,.43,0x829eac,.25,11)
    box(0,0,8.55,29.9,24,.74,METAL)
    part('Workshop',0,33)
    roundpart(0,0,[(10,4.3,DARK),(14,4.3,DARK),(14.56,3.85,BRASS),(14.66,3.65,BRASS),
        (17,3.4,0xf9dba9),(19.65,3.17,TRIM),(22.6,2.92,PALE),(22.7,3.25,BRASS),
        (23.6,3.25,IVORY),(23.7,2.47,PALE),(22.7,2.42,DARK),(22.68,2.38,0x212837)])
    part('Funnel',24,30)
    roundpart(0,0,[(-1,5.5,DARK),(1.6,5.5,METAL),(1.7,5.24,BRASS),(7.9,5.24,IVORY),
        (8,5.45,BRASS),(8.6,5.45,0xdb8043),(8.8,5.25,BRASS),(10.1,4.94,0xffe7b6),
        (11.5,3.85,PALE),(12.65,1.95,PALE),(12.7,1.85,BRASS),(13.65,1.85,BRASS),
        (13.8,1.31,IVORY),(13.8,1.24,DARK)])
    part('Cistern',36,30)
    box(0,0,-1,9.8,5.9,5.4,0xd18a49,.48)
    for x in (-3,3):box(x,0,0,.86,6.02,4.54,IVORY)
    part('Cargo',52,30)
def garden():
    box(0,0,-2,19.6,30.7,4.0,0x347768,.25)
    box(0,0,1.95,19.48,30.5,5.12,0x58bba1,0,10)
    for s in (-1,1):
        face([(-9.7,15.3*s,7.06),(9.7,15.3*s,7.06),(0,15.3*s,13.2)],0x58caad,10)
        box(0,15.38*s,.6,5.6,.45,6,0x286453)
        box(0,15.63*s,2,4.18,.21,4.1,0x78d5b6,0,10)
        box(0,15.52*s,6.6,19.5,.46,.7,PALE)
        for x in (-9.55,-3.1,3.1,9.55):box(x,15.47*s,1,.73,.55,6.25,IVORY)
        def p(x,y,a):return (s*x,y,13.2-.625*x+a)
        for j in range(4):
            y=-15.5+j*7.75
            face([p(0,y,0),p(10,y,0),p(10,y+7.75,0),p(0,y+7.75,0)],0x69d1b3 if j%2 else 0x74d5b9,10,[1,.85,.84,1])
        for y in (-15.2,-7.6,0,7.6,15.2):
            face([p(0,y-.38,.13),p(10,y-.38,.13),p(10,y+.38,.13),p(0,y+.38,.13)],PALE)
            box(9.72*s,y,1,.61,.65,6,IVORY)
        box(9.69*s,0,6.5,.84,31,.68,IVORY)
        face([p(4.64,-15.5,.075),p(5.14,-15.5,.075),p(5.14,15.5,.075),p(4.64,15.5,.075)],PALE)
    box(0,0,12.88,.95,31,.65,PALE)
    part('Glasshouse',0,68)
    box(0,0,-1,13.55,11.42,7.2,IVORY,.45)
    gable(14,12,6.3,3.32,0xb57846)
    for s in (-1,1):box(0,s*5.8,1,6,.48,4.8,0x457561)
    part('Shed',24,68)
    roundpart(0,0,[(-1,.78,BASE),(6,.6,0x815339)],6)
    ball(0,0,5.95,3.28,0x6aa149)
    ball(.63,.32,7.58,2.52,0x98bb41)
    for x,y,z in [(2.6,1,6),(-1,-2.73,6.23),(-1.38,1.9,8)]:ball(x,y,z,.75,0xffb432,5)
    part('Orchard',44,68)

def export():
    modules=[o for o in bpy.data.objects if o.type=='MESH' and o.get("HarborModule")]
    with (out/"HarborKit.bytes").open('wb') as f:
        f.write(struct.pack('<4sH',b'HBR1',len(modules)))
        for obj in sorted(modules,key=lambda o:o.name):
            m=obj.data
            m.calc_loop_triangles()
            name=obj.name.encode('ascii')
            f.write(struct.pack('<B',len(name))+name)
            f.write(struct.pack('<HH',len(m.vertices),len(m.loop_triangles)))
            for v,col,tag in zip(m.vertices,m.color_attributes['Paint'].data,m.attributes['Surface'].data,strict=True):
                x,y,z=v.co
                f.write(struct.pack('<fffBBBB',x,z,y,*(round(channel*255) for channel in col.color_srgb[:3]),tag.value))
            for tri in m.loop_triangles:f.write(struct.pack('<HHH',*tri.vertices))
if '--export' not in args:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    paint=bpy.data.materials.new("Harbor Paint")
    paint.use_nodes=True
    nodes=paint.node_tree.nodes
    ver=nodes.new("ShaderNodeVertexColor")
    ver.layer_name='Paint';ver.location=(-480,290)
    paint.node_tree.links.new(ver.outputs[0],nodes.get("Principled BSDF").inputs["Base Color"])
    market();industry();garden()
    bpy.context.scene.display.shading.color_type='VERTEX'
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.color_type='VERTEX'
            area.spaces.active.region_3d.view_distance=114
            area.spaces.active.region_3d.view_location=(29,32,6)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/"Harbor.blend"),compress=True)
export()
