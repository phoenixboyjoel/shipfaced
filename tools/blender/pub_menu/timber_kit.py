# Boards, iron, rope, the knife and the tankard of the pub menu, built from nothing in Blender. Space: the XY plane facing
# +Z, one unit = 100 pixels of a 1920 x 1080 screen (Game/PubUi.cs uses the same unit).
import bpy, math, random, os
from mathutils import Vector
def reset(w=1920,h=1080,samples=48,scale=100,transparent=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s=bpy.context.scene; r=s.render
    r.engine='CYCLES'; s.cycles.device='CPU'; s.cycles.samples=samples; s.cycles.use_denoising=True
    s.cycles.denoiser='OPENIMAGEDENOISE'; s.cycles.max_bounces=4; s.cycles.adaptive_threshold=0.03
    r.resolution_x=w; r.resolution_y=h; r.resolution_percentage=scale; r.film_transparent=transparent
    r.image_settings.file_format='PNG'; r.image_settings.color_mode='RGBA'; s.view_settings.view_transform='Standard'
    r.use_persistent_data=True
    wd=bpy.data.worlds.new('W'); wd.use_nodes=True; s.world=wd
    return s
def world(col,st):
    b=bpy.context.scene.world.node_tree.nodes['Background']; b.inputs[0].default_value=(*col,1); b.inputs[1].default_value=st
def link(o,parent=None):
    bpy.context.scene.collection.objects.link(o)
    if parent: o.parent=parent
    return o
def empty(loc=(0,0,0),rot=(0,0,0),parent=None,scale=1):
    o=bpy.data.objects.new('E',None); o.location=loc; o.rotation_euler=[math.radians(a) for a in rot]; o.scale=(scale,)*3
    return link(o,parent)
def panel_cam(h=10.8,dist=30,shift=(0,0)):
    c=bpy.data.cameras.new('C'); o=link(bpy.data.objects.new('C',c)); o.location=(shift[0],shift[1],dist)
    c.sensor_fit='VERTICAL'; c.angle_y=2*math.atan(h/2/dist); c.clip_end=500; bpy.context.scene.camera=o; return o
def light(kind,loc,energy,col=(1,.8,.6),size=1,target=None,parent=None):
    l=bpy.data.lights.new('L',kind); l.energy=energy; l.color=col
    if kind=='AREA': l.size=size
    elif kind in('POINT','SPOT'): l.shadow_soft_size=size
    o=link(bpy.data.objects.new('L',l),parent); o.location=loc
    if target is not None: o.rotation_euler=(Vector(target)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    return o
# ---------- materials
def nodes(name):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; return m,nt,nt.nodes['Principled BSDF']
def flat(name,col,rough=.7,metal=0,emit=0):
    m,nt,b=nodes(name); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if emit: b.inputs['Emission Color'].default_value=(*col,1); b.inputs['Emission Strength'].default_value=emit
    return m
def wood(name,dark,mid,lite,grain=(1.0,9.0,9.0),scale=1.0,edge=1.0,rough=.75,vary=.35):
    m,nt,b=nodes(name); N=nt.nodes.new; L=nt.links.new
    tc=N('ShaderNodeTexCoord'); oi=N('ShaderNodeObjectInfo'); mp=N('ShaderNodeMapping'); mp.inputs['Scale'].default_value=[g*scale for g in grain]
    add=N('ShaderNodeVectorMath'); add.operation='ADD'; mul=N('ShaderNodeVectorMath'); mul.operation='SCALE'; mul.inputs['Scale'].default_value=57
    cmb=N('ShaderNodeCombineXYZ'); [L(oi.outputs['Random'],cmb.inputs[i]) for i in range(3)]
    L(cmb.outputs[0],mul.inputs[0]); L(tc.outputs['Object'],add.inputs[0]); L(mul.outputs[0],add.inputs[1]); L(add.outputs[0],mp.inputs[0])
    n1=N('ShaderNodeTexNoise'); n1.inputs['Scale'].default_value=1.0; n1.inputs['Detail'].default_value=3; n1.inputs['Distortion'].default_value=1.2; L(mp.outputs[0],n1.inputs['Vector'])
    rp=N('ShaderNodeValToRGB'); e=rp.color_ramp.elements; e[0].position=.34; e[0].color=(*dark,1); e[1].position=.68; e[1].color=(*lite,1); e.new(.52).color=(*mid,1)
    L(n1.outputs[0],rp.inputs[0])
    n2=N('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value=3.2; n2.inputs['Detail'].default_value=2; n2.inputs['Distortion'].default_value=.6; L(mp.outputs[0],n2.inputs['Vector'])
    r2=N('ShaderNodeValToRGB'); r2.color_ramp.elements[0].position=.30; r2.color_ramp.elements[0].color=(.35,.3,.3,1); r2.color_ramp.elements[1].position=.42; r2.color_ramp.elements[1].color=(1,1,1,1); L(n2.outputs[0],r2.inputs[0])
    mx=N('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; L(rp.outputs[0],mx.inputs[6]); L(r2.outputs[0],mx.inputs[7])
    # each board its own brightness
    hsv=N('ShaderNodeHueSaturation'); mr=N('ShaderNodeMapRange'); mr.inputs['To Min'].default_value=1-vary/2; mr.inputs['To Max'].default_value=1+vary/2; L(oi.outputs['Random'],mr.inputs[0]); L(mr.outputs[0],hsv.inputs['Value']); L(mx.outputs[2],hsv.inputs['Color'])
    # worn, lighter edges
    bv=N('ShaderNodeBevel'); bv.samples=4; bv.inputs['Radius'].default_value=.07*edge; ge=N('ShaderNodeNewGeometry'); dt=N('ShaderNodeVectorMath'); dt.operation='DOT_PRODUCT'; L(bv.outputs[0],dt.inputs[0]); L(ge.outputs['Normal'],dt.inputs[1])
    er=N('ShaderNodeMapRange'); er.inputs['From Min'].default_value=.995; er.inputs['From Max'].default_value=.86; er.inputs['To Max'].default_value=.6; L(dt.outputs['Value'],er.inputs[0])
    m2=N('ShaderNodeMix'); m2.data_type='RGBA'; L(er.outputs[0],m2.inputs[0]); L(hsv.outputs[0],m2.inputs[6]); m2.inputs[7].default_value=(min(1,lite[0]*1.9),min(1,lite[1]*1.8),min(1,lite[2]*1.6),1)
    L(m2.outputs[2],b.inputs['Base Color']); b.inputs['Roughness'].default_value=rough
    bp=N('ShaderNodeBump'); bp.inputs['Strength'].default_value=.35; bp.inputs['Distance'].default_value=.05*edge; L(n2.outputs[0],bp.inputs['Height']); L(bp.outputs[0],b.inputs['Normal'])
    return m
def image_mat(name,path,rough=.9,emit=0,alpha=False):
    m,nt,b=nodes(name); t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(path); t.extension='EXTEND'
    uv=nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(uv.outputs['UV'],t.inputs[0]); nt.links.new(t.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=rough; b.inputs['Specular IOR Level'].default_value=.1
    if emit: nt.links.new(t.outputs[0],b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value=emit
    if alpha: nt.links.new(t.outputs[1],b.inputs['Alpha'])
    return m
def std():
    M={}
    M['sign']=wood('sign',(.13,.045,.016),(.25,.095,.032),(.38,.16,.055))
    M['signhot']=wood('signhot',(.30,.105,.028),(.50,.20,.055),(.68,.31,.095))
    M['dark']=wood('dark',(.045,.017,.009),(.085,.033,.016),(.14,.056,.026))
    M['honey']=wood('honey',(.22,.10,.035),(.36,.17,.06),(.48,.25,.10))
    M['iron']=flat('iron',(.07,.065,.07),.45,.6); M['brass']=flat('brass',(.75,.42,.10),.35,.7)
    M['steel']=flat('steel',(.62,.62,.66),.28,.85)
    M['rope']=rope_mat(); M['red']=flat('red',(.62,.05,.03),.45); M['foam']=flat('foam',(1,.93,.76),.6)
    M['line']=flat('line',(.055,.018,.008),1); M['cream']=flat('cream',(1,.86,.55),.6)
    M['drink']=flat('drink',(1,.5,.05),.2)
    return M
def rope_mat():
    m,nt,b=nodes('rope'); w=nt.nodes.new('ShaderNodeTexWave'); w.inputs['Scale'].default_value=2.6; w.bands_direction='DIAGONAL'; tc=nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(tc.outputs['Object'],w.inputs[0])
    r=nt.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color=(.18,.09,.035,1); r.color_ramp.elements[1].color=(.62,.40,.18,1); nt.links.new(w.outputs[0],r.inputs[0]); nt.links.new(r.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.95; return m
# ---------- shapes
def poly(pts,depth,mat,loc=(0,0,0),rot=0,bevel=.035,parent=None,segs=2):
    """A flat shape from outline points, extruded towards +Z from loc.z, with bevelled edges."""
    me=bpy.data.meshes.new('p'); n=len(pts)
    V=[(x,y,0) for x,y in pts]+[(x,y,depth) for x,y in pts]
    F=[list(range(n-1,-1,-1)),list(range(n,2*n))]+[[i,(i+1)%n,n+(i+1)%n,n+i] for i in range(n)]
    me.from_pydata(V,[],F); me.materials.append(mat); o=link(bpy.data.objects.new('p',me),parent); o.location=loc; o.rotation_euler=(0,0,math.radians(rot))
    if bevel:
        b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=segs; b.limit_method='ANGLE'; b.angle_limit=math.radians(50)
    return o
def plank_pts(w,h,rng,end=.10,wave=.025,notch=True):
    """A hewn board: long edges wander, ends are a bit ragged."""
    p=[]; k=max(3,int(w/1.1))
    p+= [(-w/2+w*i/k, -h/2+rng.uniform(-wave,wave)) for i in range(k+1)]
    r=3; p+=[(w/2+rng.uniform(-end,end*.5), -h/2+h*i/r) for i in range(1,r)]
    p+=[(w/2-w*i/k, h/2+rng.uniform(-wave,wave)) for i in range(k+1)]
    p+=[(-w/2+rng.uniform(-end*.5,end), h/2-h*i/r) for i in range(1,r)]
    return p
def plank(w,h,d,mat,loc,rng,rot=0,parent=None,bevel=.045): return poly(plank_pts(w,h,rng),d,mat,loc,rot,bevel,parent)
def curve(points,rad,mat,parent=None,res=4):
    c=bpy.data.curves.new('r','CURVE'); c.dimensions='3D'; c.bevel_depth=rad; c.bevel_resolution=res; s=c.splines.new('NURBS'); s.points.add(len(points)-1); s.use_endpoint_u=True; s.order_u=min(4,len(points))
    for q,p in zip(s.points,points): q.co=(*p,1)
    c.materials.append(mat); return link(bpy.data.objects.new('r',c),parent)
def lathe(profile,mat,loc=(0,0,0),rot=(0,0,0),sides=20,parent=None,smooth=True,scale=1):
    """profile: (radius, height) pairs, turned about local Z."""
    me=bpy.data.meshes.new('l'); V=[];F=[]
    for r,z in profile:
        for i in range(sides): a=2*math.pi*i/sides; V.append((r*math.cos(a),r*math.sin(a),z))
    for j in range(len(profile)-1):
        for i in range(sides): k=(i+1)%sides; F.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
    F.append(tuple(range(sides-1,-1,-1))); F.append(tuple((len(profile)-1)*sides+i for i in range(sides)))
    me.from_pydata(V,[],F); me.materials.append(mat); o=link(bpy.data.objects.new('l',me),parent); o.location=loc; o.rotation_euler=[math.radians(a) for a in rot]; o.scale=(scale,)*3
    if smooth: me.shade_smooth()
    return o
def nail(x,y,z,M,parent=None,r=.06): return lathe([(r,0),(r*.95,.03),(r*.5,.06),(.001,.065)],M['iron'],(x,y,z),sides=12,parent=parent)
def quad(w,h,mat,loc,rot=0,parent=None):
    me=bpy.data.meshes.new('q'); me.from_pydata([(-w/2,-h/2,0),(w/2,-h/2,0),(w/2,h/2,0),(-w/2,h/2,0)],[],[(0,1,2,3)]); u=me.uv_layers.new(); 
    for i,c in enumerate([(0,0),(1,0),(1,1),(0,1)]): u.data[i].uv=c
    me.materials.append(mat); o=link(bpy.data.objects.new('q',me),parent); o.location=loc; o.rotation_euler=(0,0,math.radians(rot)); return o
def knife(M,loc,rot=(0,0,0),scale=1,crew='red',parent=None,sink=.35):
    """A throwing knife stuck point-first into whatever is at loc, handle towards the viewer. rot leans it."""
    e=empty(loc,rot,parent,scale)
    b=poly([(-.0,-.9),(.13,-.55),(.15,0),(-.15,0),(-.13,-.55)],.045,M['steel'],(0,0,0),bevel=.018,parent=None); b.parent=e
    b.rotation_euler=(math.radians(90),0,0); b.location=(0,.022,.9-sink)      # blade along Z, tip down
    g=poly([(-.3,-.05),(.3,-.05),(.3,.05),(-.3,.05)],.12,M['brass'],(0,0,.88-sink),bevel=.03,parent=e)
    lathe([(.085,0),(.115,.15),(.10,.35),(.125,.6),(.11,.78),(.06,.84)],M[crew],(0,0,.98-sink),sides=16,parent=e)
    lathe([(.128,0),(.135,.03),(.128,.06)],M['brass'],(0,0,1.62-sink),sides=16,parent=e)
    return e
def render(path):
    bpy.context.scene.render.filepath=path; bpy.ops.render.render(write_still=True)
