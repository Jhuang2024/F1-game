"""blender -b -t 8 --python Tools/ArtPipeline/blender/build_apex.py
Bake shared race meshes and render the menu plate. Metres, Y up, Z forward.
"""
import bpy, bmesh, math, struct, os
from pathlib import Path
from mathutils import Vector
from math import sin, cos, pi
out = Path(__file__).resolve().parents[3]/'Assets/Resources/Presentation'
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
def xyz(p): return Vector((p[0],-p[2],p[1]))
def mat(name,c,metal,rough,glow=0):
    m=bpy.data.materials.new(name); m.use_nodes=True
    b=m.node_tree.nodes.get("Principled BSDF").inputs
    b['Base Color'].default_value=(*c,1); b['Metallic'].default_value=metal
    b['Roughness'].default_value=rough
    if glow:
        b['Emission Color'].default_value=(*c,1); b['Emission Strength'].default_value=glow
    return m
paint=mat('Vermilion',(.71,.018,.005),.43,.21)
silver=mat('Ceramic',(.79,.86,.94),.52,.24)
black=mat('Carbon',(.014,.018,.024),.58,.34)
dark=mat('Intake',(.002,.003,.005),.06,.55)
rubber=mat('Slick',(.015,.016,.019),0,.51)
alloy=mat('Graphite',(.084,.1,.13),.78,.27)
amber=mat('Sidewall',(.96,.45,.01),.1,.42)
glass=mat('Iridium',(.028,.13,.2),.86,.12)
parts=[]
def surface(name,verts,faces,m,smooth=True):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([xyz(p) for p in verts],[],faces)
    bm=bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(mesh); bm.free()
    obj=bpy.data.objects.new(name,mesh); scene.collection.objects.link(obj)
    mesh.materials.append(m)
    for f in mesh.polygons: f.use_smooth=smooth
    return obj
def connect(n,k,caps=True):
    f=[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(k-1) for j in range(n)]
    if caps:f.extend([tuple(reversed(range(n))),tuple(range(n*(k-1),n*k))])
    return f
def sp(v,p):return math.copysign(abs(v)**p,v)
def loft(name,rows,m,p=.64,n=24):
    vs=[]
    for z,x,y,w,h in rows:
        for j in range(n):
            t=2*pi*j/n
            vs.append((x+w*sp(cos(t),p),y+h*sp(sin(t),p),z))
    o=surface(name,vs,connect(n,len(rows)),m)
    parts.append(o); return o
def tube(name,ps,r,m,n=10):
    vs=[]
    for i,pos in enumerate(ps):
        a=(Vector(ps[min(i+1,len(ps)-1)])-Vector(ps[max(0,i-1)])).normalized()
        b=a.cross(Vector((0,1,0))).normalized(); c=b.cross(a)
        for j in range(n):
            t=2*pi*j/n; vs.append(Vector(pos)+r*(cos(t)*b+sin(t)*c))
    o=surface(name,vs,connect(n,len(ps)),m);parts.append(o)
def box(p,size,m,r=.012,tilt=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=xyz(p));o=bpy.context.object
    o.dimensions=tuple(map(abs,xyz(size)));bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.rotation_euler.x=tilt; o.data.materials.append(m)
    if r:
        b=o.modifiers.new('fillet','BEVEL');b.width=r;b.segments=3
        o.modifiers.new('normals','WEIGHTED_NORMAL')
    return o
loft('survival cell',[(z,0,y,w,h) for z,y,w,h in [
 (-1.88,.32,.16,.15),(-1.4,.38,.29,.19),(-.76,.42,.4,.26),(-.27,.45,.42,.28),(.28,.44,.39,.265),(.65,.448,.36,.245),(.94,.45,.31,.20),(1.27,.43,.236,.159),(1.5,.415,.19,.126)]],paint)
loft('narrow nose',[(z,0,y,w,h) for z,y,w,h in [(1.02,.44,.277,.194),(1.35,.431,.231,.157),(1.69,.39,.183,.127),(2.03,.345,.145,.105),(2.52,.258,.109,.094),(2.69,.23,.096,.074),(2.77,.22,.068,.059),(2.8,.215,.033,.036)]],paint,.76)
loft('nose detail upper',[(z,0,y,w,.007) for z,y,w in [(.93,.65,.025),(1.28,.593,.061),(1.7,.518,.056),(2.04,.45,.044),(2.5,.358,.038),(2.69,.305,.021)]],silver,.6,12)
loft('engine cover',[(z,0,y,w,h) for z,y,w,h in [(-1.96,.44,.07,.072),(-1.59,.5,.123,.139),(-1.2,.58,.16,.235),(-.78,.67,.2,.312),(-.45,.722,.254,.377),(-.21,.74,.272,.381),(-.08,.703,.23,.33),(-.02,.67,.16,.19)]],paint,.93)
loft('shark fin',[(z,0,y,.019,h) for z,y,h in [(-1.76,.621,.08),(-1.55,.776,.202),(-.89,.867,.167),(-.45,.96,.135),(-.2,1.05,.058)]],silver,.28,12)
loft('airbox',[(-.28,0,1.004,.157,.109),(-.104,0,1.003,.161,.121),(-.062,0,1.008,.148,.105),(-.053,0,1.008,.126,.088)],black)
loft('carbon floor',[(z,0,.13,x,h) for z,x,h in [(-2.13,.69,.035),(-1.59,.751,.05),(-1,.833,.028),(.22,.848,.027),(.54,.819,.02),(.77,.498,.015)]],black,.22)
for s,side in [(-1,'left '),(1,'right ')]:
    loft(side+'sidepod',[(z,s*x,y,w,h) for z,x,y,w,h in [
      (-1.56,.292,.29,.147,.079),(-1.24,.37,.31,.259,.118),(-.9,.451,.353,.341,.141),(-.58,.5,.39,.353,.163),(-.17,.565,.443,.327,.189),(.14,.59,.48,.299,.173),(.323,.592,.516,.253,.135),(.393,.568,.541,.201,.094)]],paint,.79)
    loft(side+'sidepod inlet',[(.325,.59*s,.5,.244,.116),(.388,.59*s,.52,.218,.095),(.416,.59*s,.542,.189,.066)],dark,.53)
    loft(side+'livery flash',[(z,s*x,y,w,.022) for z,x,y,w in [(-1.28,.609,.31,.032),(-.87,.77,.361,.05),(-.55,.832,.416,.039),(-.17,.865,.489,.03),(.1,.852,.558,.025),(.274,.79,.611,.018)]],silver,.56,12)
    tube(side+'halo stay',[(s*.31,.65,-.057),(s*.345,.86,.003),(s*.343,.982,.167)],.033,black)
    tube(side+'bargeboard',[(s*.34,.56,.64),(s*.48,.681,.71),(s*.5,.726,.72)],.014,alloy)
tube('halo rim',[(.344*cos(t*pi/30),.982+.033*sin(t*pi/30),.167+.579*sin(t*pi/30)) for t in range(31)],.033,black)
tube('halo center',[(0,.621,.91),(0,.776,.805),(0,1.015,.746)],.025,black)
# Curved, swept aerofoils. Each mesh retains its own local pivot for damage and DRS.
def foil(name,z,y,w,chord,lift,bow,m):
    vs=[];n=16
    for i in range(25):
        u=i/12-1
        for j in range(n):
            t=j*2*pi/n;v=cos(t)
            vs.append((u*w,y+bow*u*u-lift*v+.022*(1-v*v)+.022*sin(t),z+chord*v-.13*(u*u if z>0 else 0)))
    parts.append(surface(name,vs,connect(n,25),m))
foil('front wing base',2.55,.144,1.036,.27,.025,.065,black)
foil('front wing mid flap',2.432,.214,1.031,.15,.036,.068,paint)
foil('front wing upper flap',2.31,.297,1.031,.125,.045,.063,silver)
foil('rear wing main plane',-2.04,.67,.895,.208,.051,.095,black)
foil('rear wing flap',-2.16,.864,.895,.13,.052,.082,paint)
foil('rear beam wing',-2.01,.421,.738,.12,.033,.04,black)
def slick():
    profile=[(.33,-.94),(.397,-1),(.441,-.996),(.483,-.92),(.497,-.78),(.5,-.55),(.5,.55),(.497,.78),(.483,.92),(.441,.996),(.397,1),(.33,.94)]
    v=[(r*cos(i*pi/24),y,r*sin(i*pi/24)) for r,y in profile for i in range(48)]
    f=connect(48,len(profile),False)
    f.extend([(i,(i+1)%48,len(v)-48+(i+1)%48,len(v)-48+i) for i in range(48)])
    return surface('open wheel',v,f,rubber)
wheel=slick();parts.append(wheel);wheel.hide_render=True
# Store indexed, local-space meshes in a single small resource. No importer or Blender install on the client.
with (out/'ApexBody.bytes').open('wb') as fp:
    fp.write(struct.pack('<4sI',b'APX1',len(parts)))
    for obj in parts:
        mesh=obj.data;mesh.calc_loop_triangles();key=obj.name.encode()
        fp.write(struct.pack('<B',len(key))+key+struct.pack('<II',len(mesh.vertices),len(mesh.loop_triangles)))
        for v in mesh.vertices:fp.write(struct.pack('<fff',v.co.x,v.co.z,-v.co.y))
        for tri in mesh.loop_triangles:fp.write(struct.pack('<HHH',*tri.vertices))
# Studio only. Running gear, mirrors and endplates remain dynamic in Unity.
def cylinder(p,r,d,m):
    bpy.ops.mesh.primitive_cylinder_add(vertices=64,radius=r,depth=d,location=xyz(p),rotation=(0,pi/2,0))
    o=bpy.context.object;o.data.materials.append(m)
    b=o.modifiers.new('edge','BEVEL');b.width=.006;b.segments=3
    o.modifiers.new('normals','WEIGHTED_NORMAL')
for s in [-1,1]:
    for z in [-1.35,1.35]:
        x=1.06*s
        o=wheel.copy();o.hide_render=False;scene.collection.objects.link(o);o.location=xyz((x,.24,z))
        o.scale=(.62,.62,.24);o.rotation_euler.y=pi/2
        cylinder((x,.24,z),.213,.49,alloy)
        cylinder((x+s*.244,.24,z),.185,.011,black)
        cylinder((x+s*.25,.24,z),.07,.025,alloy)
        cylinder((x+s*.261,.24,z),.036,.032,paint)
        for i in range(18):
            a=i*2*pi/18
            box((x+s*.25,.24+.155*cos(a),z+.155*sin(a)),(.008,.045,.012),alloy,.002,-a)
        for r,matl in [(.258,amber),(.218,silver)]:
            bpy.ops.mesh.primitive_torus_add(major_segments=72,minor_segments=8,major_radius=r,minor_radius=.004,location=xyz((x+s*.239,.24,z)),rotation=(0,pi/2,0))
            bpy.context.object.data.materials.append(matl)
        for y in [.24,.39]:
            for k in [-1,1]:tube('arm',[(.19*s,y,z+k*.26),(x,y*.85,z)],.02,black)
    box((s*1.035,.293,2.386),(.04,.353,.732),paint,.018)
    box((s*.9,.724,-2.06),(.05,.652,.53),paint,.02)
    box((s*.5,.72,.72),(.16,.071,.085),silver,.028)
    box((s*.195,.53,-1.947),(.051,.47,.103),black,.01,-.18)
box((0,.15,-1.957),(1.419,.16,.68),black)
box((0,.671,.213),(.529,.143,.724),dark,.069)
box((0,1.16,-.24),(.275,.06,.11),black)
box((0,1.132,-.24),(.03,.09,.06),black)
# Race number and swept paint on the studio wing endplates.
def marking(p,word,size):
    bpy.ops.object.text_add(location=xyz(p),rotation=(pi/2,0,-pi/2))
    o=bpy.context.object
    o.data.body=word;o.data.align_x='CENTER';o.data.align_y='CENTER'
    o.data.font=bpy.data.fonts.load(str(out.parent/'Fonts/Rajdhani-Bold.ttf'))
    o.data.size=size;o.data.shear=.18;o.data.materials.append(black if word=='27' else silver)
marking((-.928,.797,-2.07),'27',.389)
marking((-1.057,.304,2.42),'APEX',.168)
for i in range(6):
    box((-.928,.504,-2.24+.067*i),(.008,.12,.022),black,.002,-.4)
for s in [-1,1]:
    for i in range(9):
        box((s*.559,.617-.016*i,.015-.055*i),(.13,.024,.022),black,.007)
    box((s*.826,.164,-.24),(.018,.034,1.58),paint,.008)
box((0,-.136,0),(900,.131,900),mat('Studio floor',(.019,.025,.042),.37,.31))
def aim(obj,point):obj.rotation_euler=(xyz(point)-obj.location).to_track_quat('-Z','Y').to_euler()
def area(p,c,w,h,power):
    bpy.ops.object.light_add(type='AREA',location=xyz(p));o=bpy.context.object
    aim(o,(0,.32,0));d=o.data;d.shape='RECTANGLE';d.size=w;d.size_y=h;d.color=c;d.energy=power
area((.5,4.5,.8),(.91,.963,1),6,1,610)
area((2.2,1.95,-3),(.42,.62,1),4,.48,610)
area((-4,1.6,-2.5),(1,.045,.009),4,.23,800)
area((1,1.2,5),(.68,.79,1),4,.27,230)
area((-2,1,3),(.81,.85,1),2,.15,63)
scene.world=bpy.data.worlds.new('Stage');scene.world.color=(.045,.06,.095)
bpy.ops.object.camera_add(location=xyz((-7.45,1.79,5.82)))
cam=bpy.context.object;aim(cam,(0,.424,.384));cam.data.lens=51;scene.camera=cam
scene.view_settings.exposure=-.68
scene.render.engine='CYCLES';scene.cycles.samples=int(os.getenv('SAMPLES','96'))
scene.cycles.use_denoising=False;scene.cycles.max_bounces=5;scene.cycles.sample_clamp_indirect=2
scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=int(os.getenv('SIZE','100'))
scene.render.image_settings.file_format='JPEG';scene.render.image_settings.quality=95
scene.view_settings.look='AgX - Medium High Contrast'
scene.render.filepath=str(out/'GridStudio.jpg')
bpy.ops.render.render(write_still=True)
