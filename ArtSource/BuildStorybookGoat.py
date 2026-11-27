"""Editable storybook goat, built in the connected Blender. Run build(), then export()."""
import bpy, bmesh, math, os, json
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, 'ArtSource')
MODEL = os.path.join(ROOT, 'Assets', 'Characters', 'GoatFactoryWorker', 'Models')
PALETTE = {
 'Fur':('C6B99C','93836F'), 'Muzzle':('D9CDB1','A79981'),
 'Horn':('C8AD7C','897352'), 'HornTip':('665440','493F34'),
 'Ear':('B57D6A','885B52'), 'EyeWhite':('EEE1BE','C4B18F'),
 'Iris':('A68A4C','776337'), 'Ink':('292B2B','292B2B'),
 'Nose':('665348','493E38'), 'Beard':('D1C3A2','958771'),
 'Shirt':('C3C6B2','919E95'), 'Cuff':('D4D4BE','A1AB9E'),
 'Vest':('B8954F','826B43'), 'VestEdge':('9B7B42','705B38'),
 'Trouser':('657B81','465B63'), 'TrouserPatch':('809093','5C7078'),
 'Leather':('88664F','604B3F'), 'Belt':('665143','493D34'),
 'Shoe':('62534B','453D38'), 'Sole':('3E3E39','2B302E'),
 'Brass':('C1A465','8E794F'), 'Steel':('99A6A0','657775'),
 'Seam':('544F40','544F40'), 'Paper':('E5DEC9','E5DEC9'),
 'GroundShadow':('C6BEA9','C6BEA9')}
OBJS=[]; OUTLINES=[]; M={}; scene=None; modelcol=None; stagecol=None; inkcol=None

def enum(obj, prop, wanted):
    values=[i.identifier for i in obj.bl_rna.properties[prop].enum_items]
    if wanted not in values: raise ValueError((prop,wanted,values))
    setattr(obj,prop,wanted)

def linear(h):
    s=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in s)

def mat(name, pair):
    m=bpy.data.materials.new('SB_'+name); m.use_nodes=True
    a,b=map(linear,pair); m.diffuse_color=(*a,1)
    n=m.node_tree.nodes; n.clear(); l=m.node_tree.links
    out=n.new('ShaderNodeOutputMaterial'); out.location=(620,0)
    em=n.new('ShaderNodeEmission'); em.location=(400,0)
    mix=n.new('ShaderNodeMixRGB'); mix.location=(180,0)
    mix.inputs[1].default_value=(*b,1); mix.inputs[2].default_value=(*a,1)
    compare=n.new('ShaderNodeMath'); enum(compare,'operation','GREATER_THAN')
    compare.inputs[1].default_value=.10; compare.location=(-20,100)
    dot=n.new('ShaderNodeVectorMath'); enum(dot,'operation','DOT_PRODUCT')
    dot.inputs[1].default_value=Vector((-.55,-.70,.85)).normalized(); dot.location=(-220,100)
    geom=n.new('ShaderNodeNewGeometry'); geom.location=(-430,100)
    l.new(geom.outputs['Normal'],dot.inputs[0]); l.new(dot.outputs['Value'],compare.inputs[0])
    l.new(compare.outputs[0],mix.inputs[0]); l.new(mix.outputs[0],em.inputs[0]); l.new(em.outputs[0],out.inputs['Surface'])
    m['BaseHex']=pair[0]; m['ShadowHex']=pair[1]
    m['OutlineWidth']=0 if name in ('Ink','Seam','Paper','GroundShadow') else .0038
    m.use_backface_culling=True
    return m

def collect(obj, material, outline=True, coll=None):
    dest=coll or modelcol
    for c in list(obj.users_collection): c.objects.unlink(obj)
    dest.objects.link(obj)
    if material: obj.data.materials.clear(); obj.data.materials.append(M[material])
    if dest==modelcol:
        OBJS.append(obj); obj['GoatWorkerAsset']=True; obj['ink_width']=.0063 if outline else 0
    return obj

def normals(mesh):
    bm=bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(mesh); bm.free(); mesh.update()
    for p in mesh.polygons:p.use_smooth=True

def mesh(name, verts, faces, material, outline=True):
    data=bpy.data.meshes.new(name); data.from_pydata(verts,[],faces); normals(data)
    obj=bpy.data.objects.new(name,data); modelcol.objects.link(obj)
    return collect(obj,material,outline)

def apply(obj, modifier):
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.modifier_apply(modifier=modifier.name)

def mod(obj, name, kind):
    valid=[i.identifier for i in obj.modifiers.bl_rna.functions['new'].parameters['type'].enum_items]
    if kind not in valid:raise ValueError(kind)
    return obj.modifiers.new(name,kind)

def sphere(name,loc,scale,material,outline=True,seg=32,rings=20):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rings,location=loc)
    obj=bpy.context.object; obj.name=name; obj.scale=scale
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    collect(obj,material,outline)
    for p in obj.data.polygons:p.use_smooth=True
    return obj

def catmull(vals, steps=4):
    vals=[tuple(v) for v in vals]; result=[]
    for i in range(len(vals)-1):
        p0,p1,p2,p3=vals[max(0,i-1)],vals[i],vals[i+1],vals[min(len(vals)-1,i+2)]
        for j in range(steps):
            t=j/steps
            result.append(tuple(.5*(2*p1[d]+(-p0[d]+p2[d])*t+(2*p0[d]-5*p1[d]+4*p2[d]-p3[d])*t*t+(-p0[d]+3*p1[d]-3*p2[d]+p3[d])*t*t*t) for d in range(len(p1))))
    result.append(vals[-1]); return result

def tube(name, points, radii, material, sides=16, steps=4, outline=True):
    rs=[(r,r) if isinstance(r,(int,float)) else r for r in radii]
    pts=[Vector(p) for p in catmull(points,steps)]; radii=catmull(rs,steps); verts=[]; faces=[]; previous=None
    for i,(p,r) in enumerate(zip(pts,radii)):
        t=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        if previous is None:
            ref=Vector((0,1,0)) if abs(t.y)<.93 else Vector((0,0,1))
            u=t.cross(ref).normalized()
        else:u=(previous-t*previous.dot(t)).normalized()
        v=t.cross(u).normalized();previous=u
        for j in range(sides):
            a=2*math.pi*j/sides; verts.append(p+u*max(.0003,r[0])*math.cos(a)+v*max(.0003,r[1])*math.sin(a))
    for i in range(len(pts)-1):
        for j in range(sides):
            a=i*sides+j;b=i*sides+(j+1)%sides;faces.append((a,b,b+sides,a+sides))
    faces.append(tuple(reversed(range(sides))));faces.append(tuple((len(pts)-1)*sides+j for j in range(sides)))
    return mesh(name,verts,faces,material,outline)

def stroke(name, pts, r=.003, material='Ink'):
    return tube(name,pts,[r]*len(pts),material,sides=8,steps=3,outline=False)

def loft(name, rings, material, sides=32, steps=3, outline=True):
    # x, y, z, radius x, radius y
    data=catmull(rings,steps); verts=[];faces=[]
    for x,y,z,rx,ry in data:
        for j in range(sides):
            a=2*math.pi*j/sides;verts.append((x+rx*math.sin(a),y-ry*math.cos(a),z))
    for k in range(len(data)-1):
        for j in range(sides):
            a=k*sides+j;b=k*sides+(j+1)%sides;faces.append((a,b,b+sides,a+sides))
    faces.extend([tuple(reversed(range(sides))),tuple((len(data)-1)*sides+j for j in range(sides))])
    return mesh(name,verts,faces,material,outline)

def box(name,loc,size,material,bevel=.012,outline=True):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc); obj=bpy.context.object;obj.name=name
    obj.scale=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    collect(obj,material,outline)
    if bevel:
        m=mod(obj,'Rounded sewn edges','BEVEL');m.width=bevel;m.segments=3;apply(obj,m)
    normals(obj.data);return obj

def fuse(name, objects, material, voxel=.012):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    for o in objects[1:]:OBJS.remove(o)
    bpy.ops.object.join();o=bpy.context.object;o.name=name
    m=mod(o,'Unified sculpted volume','REMESH');enum(m,'mode','VOXEL');m.voxel_size=voxel;m.use_smooth_shade=True;apply(o,m)
    m=mod(o,'Sculpt smoothing','SMOOTH');m.factor=.65;m.iterations=5;apply(o,m)
    m=mod(o,'Game surface','DECIMATE');m.ratio=.42;apply(o,m)
    normals(o.data);o.data.materials.clear();o.data.materials.append(M[material]);return o

def patch(name, points, material, thickness=.006):
    obj=mesh(name,points,[tuple(range(len(points)))],material)
    m=mod(obj,'Fabric thickness','SOLIDIFY');m.thickness=thickness;apply(obj,m)
    m=mod(obj,'Soft cut edges','BEVEL');m.width=.006;m.segments=3;apply(obj,m);normals(obj.data)
    return obj

def build():
    global scene,modelcol,stagecol,inkcol,OBJS,OUTLINES,M
    OBJS=[];OUTLINES=[];M={}
    old=bpy.context.scene
    archive=os.path.join(SOURCE,'Archive');os.makedirs(archive,exist_ok=True)
    backup=os.path.join(archive,'GoatFactoryWorker_BeforeStorybook.blend')
    if not os.path.exists(backup):bpy.ops.wm.save_as_mainfile(filepath=backup,copy=True)
    scene=bpy.data.scenes.new('Goat Worker - Storybook');bpy.context.window.scene=scene
    scene.render.engine=old.render.engine
    scene.view_settings.view_transform=old.view_settings.view_transform
    enum(scene.unit_settings,'system','METRIC');scene.unit_settings.scale_length=1
    scene.render.resolution_x=1200;scene.render.resolution_y=1500;scene.render.resolution_percentage=100
    scene.render.film_transparent=False
    def col(name):
        c=bpy.data.collections.new(name);scene.collection.children.link(c);return c
    modelcol=col('CHARACTER - export');inkcol=col('INK - Blender preview');stagecol=col('STAGE - not exported')
    for name,pair in PALETTE.items():M[name]=mat(name,pair)

    # Tailored, softly bent trousers, rolled hems and rounded leather shoes.
    loft('Trousers - seat',[(0,.035,.91,.23,.135),(0,.035,1.05,.265,.16),(0,.03,1.11,.25,.15)],'Trouser')
    for s,label in [(-1,'L'),(1,'R')]:
        lean=.025 if s==1 else -.012
        loft('Trousers '+label,[(s*.14,.025,1.045,.133,.14),(s*.16,.025,.88,.12,.13),
            (s*.175,-.018+lean,.61,.097,.105),(s*.18,.01+lean,.48,.095,.095),
            (s*.18,.035,.28,.077,.085),(s*.185,.025,.19,.083,.086)],'Trouser')
        loft('Turned trouser hem '+label,[(s*.185,.025,.235,.084,.09),(s*.185,.025,.205,.088,.093),
            (s*.185,.025,.18,.082,.087)],'TrouserPatch',steps=2)
        # Small drawn folds, deliberately unequal.
        stroke('Knee crease '+label,[(s*.11,-.087+lean,.61),(s*.17,-.123+lean,.59),(s*.225,-.083+lean,.585)],.003,'Seam')
        stroke('Ankle fold '+label,[(s*.12,-.049,.30),(s*.17,-.057,.28),(s*.22,-.04,.29)],.0025,'TrouserPatch')
        shoe=sphere('Leather work shoe '+label,(s*.185,-.095,.105),(.115,.235,.103),'Shoe')
        for v in shoe.data.vertices:
            v.co.z=max(v.co.z,-.065)
            v.co.x*=1+.10*max(0,-v.co.y/.235)
        sole=loft('Stitched sole '+label,[(s*.185,-.095,.025,.122,.238),(s*.185,-.095,.04,.124,.240),
            (s*.185,-.095,.055,.12,.234)],'Sole',sides=40,steps=1)
        for j in range(3):
            y=-.075+j*.033;z=.213-j*.003
            stroke('Boot lace '+label+str(j),[(s*.185-.042,y,z-.008),(s*.185,y-.005,z),(s*.185+.042,y,z-.008)],.0045,'Belt')
        stroke('Toe cap seam '+label,[(s*.185-.094,-.195,.148),(s*.185-.06,-.217,.18),(s*.185,-.222,.195),
            (s*.185+.06,-.217,.18),(s*.185+.094,-.195,.148)],.003,'Belt')

    patch('Mended left knee',[(-.24,-.105,.57),(-.14,-.128,.58),(-.12,-.123,.48),(-.22,-.106,.47)],'TrouserPatch',.003)
    for z in (.49,.515,.54,.563):stroke('Knee hand stitching',[(-.231,-.111,z),(-.218,-.118,z+.003)],.0018,'Cuff')

    # Slouched shirt and a genuinely open V-neck waistcoat.
    loft('Shirt body',[(0,.03,1.09,.24,.15),(0,.025,1.30,.275,.17),(0,.035,1.49,.277,.154),
        (0,.06,1.60,.225,.132),(0,.05,1.66,.125,.095)],'Shirt')
    profiles=[(1.075,.245,.159,.028,.018),(1.16,.282,.186,.025,.022),
        (1.34,.285,.18,.024,.025),(1.43,.285,.167,.03,.27),
        (1.54,.28,.159,.045,.51),(1.63,.210,.140,.056,.73)]
    rings=catmull(profiles,4);verts=[];faces=[];edges=[[],[]];N=56
    for z,rx,ry,cy,gap in rings:
        for j in range(N+1):
            a=gap+(2*math.pi-2*gap)*j/N
            hem=-.035*math.exp(-(a/.5)**2)-.035*math.exp(-((a-2*math.pi)/.5)**2) if z<1.10 else 0
            p=(rx*math.sin(a),cy-ry*math.cos(a),z+hem);verts.append(p)
            if j==0:edges[0].append(p)
            if j==N:edges[1].append(p)
    for k in range(len(rings)-1):
        for j in range(N):a=k*(N+1)+j;faces.append((a,a+1,a+N+2,a+N+1))
    vest=mesh('Mustard waistcoat - open V neck',verts,faces,'Vest')
    m=mod(vest,'Turned fabric edge','SOLIDIFY');m.thickness=.009;apply(vest,m)
    for i,e in enumerate(edges):stroke('Waistcoat bound edge '+str(i),[(x,y-.003,z) for x,y,z in e],.004,'VestEdge')
    for z in (1.14,1.24,1.34):
        b=sphere('Horn waistcoat button',(0,-.164,z),(.016,.009,.016),'Belt',False,20,12)
        for dx in (-.004,.004):sphere('Button stitch',(dx,-.174,z),(.0016,.0018,.004),'Brass',False,12,8)
    for s in (-1,1):
        # Shaped welt pockets follow the belly.
        pocket=box('Slanted welt pocket '+str(s),(s*.172,-.128,1.20),(.13,.025,.032),'VestEdge',.009)
        pocket.rotation_euler[1]=s*.10;pocket.rotation_euler[2]=-s*.28
        stroke('Pocket opening '+str(s),[(s*.105,-.154,1.215),(s*.17,-.152,1.21),(s*.23,-.117,1.215)],.003,'Seam')
        stroke('Side tailoring seam '+str(s),[(s*.25,-.067,1.51),(s*.26,-.085,1.37),(s*.25,-.09,1.11)],.0025,'VestEdge')

    # Leather utility belt and brass fittings.
    loft('Utility belt',[(0,.027,1.032,.258,.168),(0,.027,1.084,.265,.172)],'Belt',steps=1)
    stroke('Brass buckle',[(-.043,-.153,1.036),(-.047,-.159,1.082),(.043,-.159,1.084),(.047,-.153,1.036),(-.043,-.153,1.036)],.007,'Brass')
    stroke('Buckle tongue',[(0,-.163,1.058),(.039,-.164,1.058)],.004,'Brass')
    pouch=box('Soft leather tool pouch',(.278,-.038,.985),(.128,.115,.184),'Leather',.028)
    pouch.rotation_euler[2]=.18
    flap=box('Folded pouch flap',(.278,-.10,1.038),(.135,.026,.075),'Belt',.018);flap.rotation_euler[2]=.18
    sphere('Pouch brass rivet',(.28,-.116,1.025),(.009,.005,.009),'Brass',False,16,10)
    stroke('Pouch stitched edge',[(.233,-.098,.998),(.233,-.098,.921),(.31,-.10,.921),(.327,-.097,.998)],.0023,'Brass')
    # Recognisable open spanner peeking from the pouch.
    tool=box('Spanner handle',(.28,-.015,1.15),(.025,.022,.23),'Steel',.007)
    stroke('Spanner jaw',[(.246,-.015,1.285),(.245,-.015,1.25),(.268,-.015,1.23),(.293,-.015,1.24),(.311,-.015,1.275)],.013,'Steel')
    # A quiet enamel factory badge.
    badge=box('Enamel worker badge',(-.155,-.134,1.465),(.062,.015,.045),'Trouser',.009)
    stroke('Badge numeral 1',[(-.172,-.144,1.47),(-.165,-.144,1.477),(-.165,-.144,1.452)],.002,'Cuff')
    stroke('Badge numeral 7',[(-.154,-.144,1.477),(-.139,-.144,1.477),(-.149,-.144,1.452)],.002,'Cuff')

    # Narrow, relaxed arms; the cuffs have a folded cross section.
    for s,label in [(-1,'L'),(1,'R')]:
        pts=[(s*.205,.046,1.57),(s*.275,.043,1.535),(s*.345,.03,1.45),(s*.405,-.004,1.29),(s*.42,-.025,1.20)]
        tube('Shirt sleeve '+label,pts,[.055,.094,.089,.078,.071],'Shirt',24)
        tube('Rolled sleeve '+label,[(s*.417,-.02,1.245),(s*.428,-.035,1.208),(s*.428,-.038,1.176)],
             [.083,.086,.075],'Cuff',24,steps=3)
        stroke('Sleeve fold '+label,[(s*.365,-.054,1.33),(s*.399,-.077,1.29),(s*.438,-.051,1.28)],.0026,'Seam')
        wrist=(s*.449,-.115 if s<0 else -.145,.954 if s<0 else .984)
        tube('Forearm '+label,[(s*.427,-.039,1.18),(s*.439,-.075,1.09),wrist],[.056,.052,.043],'Fur',24)
        x,y,z=wrist
        pieces=[sphere('Palm '+label,(x,y-.008,z-.045),(.052,.043,.067),'Fur')]
        for i in range(3):
            dx=(i-1)*.029
            pieces.append(tube('Finger '+label+str(i),[(x+dx,y-.009,z-.059),(x+dx,y-.021,z-.107),(x+dx,y-.046,z-.114)],
                [.019,.017,.010],'Fur',12,3))
        pieces.append(tube('Thumb '+label,[(x-s*.035,y-.01,z-.018),(x-s*.066,y-.043,z-.047),(x-s*.058,y-.061,z-.071)],
            [.026,.021,.014],'Fur',14,3))
        fuse('Relaxed hand '+label,pieces,'Fur',.008)
        for i in (-.014,.014):stroke('Finger separation '+label,[(x+i,y-.049,z-.071),(x+i,y-.06,z-.097)],.002,'Seam')

    tube('Slender forward neck',[(0,.05,1.58),(0,.025,1.77),(0,-.025,1.94)],[.117,.105,.129],'Fur',28)
    # Soft pointed shirt collar with two actual layered leaves.
    patch('Collar L',[(-.105,-.019,1.713),(-.015,-.091,1.69),(-.071,-.162,1.552),(-.151,-.113,1.646)],'Cuff')
    patch('Collar R',[(.105,-.019,1.713),(.151,-.113,1.646),(.071,-.162,1.552),(.015,-.091,1.69)],'Cuff')

    # Unified long skull, nasal bridge, cheeks and jaw: no disconnected ball muzzle.
    pieces=[sphere('Cranium',(0,.015,2.17),(.247,.205,.335),'Fur'),
        sphere('Nasal bridge',(0,-.139,2.19),(.142,.178,.267),'Fur'),
        sphere('Elongated muzzle',(0,-.322,1.993),(.166,.295,.153),'Fur'),
        sphere('Lower jaw',(0,-.265,1.886),(.142,.235,.086),'Fur')]
    for s in (-1,1):pieces.append(sphere('Cheek',(s*.133,-.067,2.017),(.106,.156,.172),'Fur'))
    head=fuse('Sculpted goat head',pieces,'Fur',.010)
    # One continuous pigment keeps the sculpted muzzle's color boundary clean.
    sphere('Soft triangular nose',(0,-.596,2.008),(.112,.045,.061),'Nose',True,32,20)
    for s in (-1,1):sphere('Nostril '+str(s),(s*.061,-.632,2.018),(.019,.009,.009),'Ink',False,20,12)
    stroke('Philtrum',[(0,-.636,1.989),(0,-.618,1.952)],.003,'Nose')
    stroke('Quiet crooked mouth',[(-.126,-.418,1.878),(-.093,-.508,1.868),(0,-.552,1.858),(.086,-.51,1.862),(.129,-.41,1.884)],.004,'Ink')
    # Small sculpted goatee gives a goat silhouette from every angle.
    tube('Chin goatee',[(0,-.295,1.862),(0,-.325,1.77),(.015,-.30,1.666)],[(.077,.055),(.052,.04),(.002,.002)],'Beard',24,5)
    tube('Beard side tuft',[(-.035,-.29,1.83),(-.052,-.315,1.753),(-.032,-.288,1.703)],[.033,.024,.001],'Beard',16)
    stroke('Beard ink',[(-.015,-.363,1.81),(-.012,-.363,1.77),(.01,-.327,1.708)],.0023,'Seam')

    # Hooded, almond-shaped eyes, with distinctly horizontal goat pupils.
    for s,label in [(-1,'L'),(1,'R')]:
        cen=Vector((s*.166,-.174,2.249)); rot=Matrix.Rotation(s*.48,4,'Z')
        def world(p):return cen+rot.to_3x3()@Vector(p)
        def eyeobj(name,local,scale,material):
            o=sphere(name,world(local),scale,material,False,32,20);o.rotation_euler[2]=s*.48;return o
        eyeobj('Eye ivory '+label,(0,0,0),(.072,.039,.052),'EyeWhite')
        eyeobj('Amber iris '+label,(-s*.003,-.034,-.003),(.034,.012,.031),'Iris')
        eyeobj('Horizontal goat pupil '+label,(-s*.003,-.046,-.004),(.028,.006,.009),'Ink')
        eyeobj('Small eye catchlight '+label,(-.011,-.052,.008),(.004,.0025,.004),'EyeWhite')
        v=[];f=[];segments=32;levels=8
        for k in range(levels):
            t=.40+(1-.40)*k/(levels-1);r=math.sqrt(max(0,1-t*t))
            for j in range(segments):
                a=2*math.pi*j/segments;v.append(world((.075*r*math.cos(a),.042*r*math.sin(a),.054*t)))
        for k in range(levels-1):
            for j in range(segments):a=k*segments+j;b=k*segments+(j+1)%segments;f.append((a,b,b+segments,a+segments))
        mesh('Heavy upper eyelid '+label,v,f,'Fur',False)
        upper=[];lower=[]
        for j in range(13):
            t=-1+2*j/12;x=.070*t;y=-.041*math.sqrt(max(0,1-t*t))
            upper.append(world((x,y-.003,.021+(.002*t if s<0 else -.002*t))))
            lower.append(world((x,y*.82,-.039*math.sqrt(max(0,1-t*t)))))
        stroke('Upper eyelid ink '+label,upper,.0045,'Ink')
        stroke('Lower eyelid '+label,lower,.0028,'Seam')
        brow=[world((-.075,-.008,.068)),world((-.025,-.026,.084 if s<0 else .071)),world((.05,-.023,.072))]
        tube('Expressive eyebrow '+label,brow,[.006,.009,.003],'Seam',12,4,False)

    # Leaf-shaped ears with a soft fold, and long sweeping horns.
    for s,label in [(-1,'L'),(1,'R')]:
        pts=[(s*.19,.006,2.279),(s*.33,.013,2.271),(s*.47,.015,2.215),(s*.565,.008,2.225)]
        tube('Drooping leaf ear '+label,pts,[(.043,.065),(.065,.095),(.04,.06),(.001,.003)],'Fur',24,5)
        tube('Ear inset '+label,[(s*.255,-.048,2.275),(s*.35,-.061,2.262),(s*.46,-.039,2.227),(s*.525,-.015,2.226)],
            [(.018,.031),(.034,.050),(.018,.030),(.001,.001)],'Ear',20,4,False)
        # Lean back in depth as well as curving in silhouette.
        pts=[(s*.151,.061,2.43),(s*.202,.11,2.55),(s*.255,.22,2.70),(s*.225,.32,2.84),(s*.12,.28,2.92)]
        horn=tube('Swept horn '+label,pts,[.071,.062,.049,.026,.001],'Horn',28,6)
        horn.data.materials.append(M['HornTip'])
        for p in horn.data.polygons:
            if p.center.z>2.83:p.material_index=1
        # Four quiet partial horn rings, not noisy fur or realistic surface texture.
        for k,(x,y,z,r) in enumerate([(s*.178,.079,2.49,.066),(s*.204,.11,2.57,.059),(s*.222,.147,2.65,.052)]):
            stroke('Horn ring '+label+str(k),[(x-r*.74,y-r*.42,z+.013),(x,y-r,z),(x+r*.74,y-r*.42,z-.013)],.0025,'HornTip')
    tube('Swept forehead lock',[(-.06,-.009,2.445),(-.048,-.066,2.493),(.045,-.086,2.472),(.081,-.113,2.42)],
        [(.06,.035),(.046,.028),(.028,.02),(.001,.001)],'Beard',20,4)
    tube('Short pointed tail',[(0,.178,1.10),(0,.30,1.14),(.035,.39,1.22)],[.05,.068,.002],'Fur',20,5)

    # Consistent metres, grounded origin; preserve mesh parts for later rigging.
    bpy.context.view_layer.update()
    bounds=[o.matrix_world@Vector(c) for o in OBJS for c in o.bound_box]
    low=min(p.z for p in bounds); high=max(p.z for p in bounds);factor=2.15/(high-low)
    for obj in OBJS:
        obj.location.z-=low;obj.location*=factor
        obj.data.transform(Matrix.Scale(factor,4));obj['ink_width']*=factor
    bpy.context.view_layer.update()

    # Inverted-hull ink is real geometry, excluded from FBX (Unity has its own ink pass).
    for o in OBJS:
        width=o.get('ink_width',0)
        if not width:continue
        data=o.data.copy();data.name=o.name+' ink mesh'
        data.update()
        for v in data.vertices:v.co+=v.normal*width
        bm=bmesh.new();bm.from_mesh(data);bmesh.ops.reverse_faces(bm,faces=bm.faces[:]);bm.to_mesh(data);bm.free()
        data.materials.clear();data.materials.append(M['Ink'])
        for p in data.polygons:p.material_index=0
        ink=bpy.data.objects.new('Ink - '+o.name,data);inkcol.objects.link(ink);ink.matrix_world=o.matrix_world.copy();OUTLINES.append(ink)
    root=bpy.data.objects.new('GoatFactoryWorker_Storybook',None);modelcol.objects.link(root)
    for o in OBJS+OUTLINES:o.parent=root
    scene['design_to_metres']=factor
    # Flat paper stage with a drawn contact shadow.
    floor=mesh('Paper ground',[(-200,-200,-.012),(200,-200,-.012),(200,200,-.012),(-200,200,-.012)],[(0,1,2,3)],'Paper',False)
    OBJS.remove(floor);collect(floor,'Paper',False,stagecol)
    shadow=sphere('Graphic contact shadow',(.07,.06,-.007),(.49,.27,.008),'GroundShadow',False,64,12)
    OBJS.remove(shadow);collect(shadow,'GroundShadow',False,stagecol)
    world=bpy.data.worlds.new('Storybook paper');world.use_nodes=True;scene.world=world
    background=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
    background.inputs[0].default_value=(*linear('E5DEC9'),1);background.inputs[1].default_value=.8
    camdata=bpy.data.cameras.new('Portrait orthographic');cam=bpy.data.objects.new('Storybook camera',camdata);stagecol.objects.link(cam)
    cam.location=(3.35,-6.8,3.10);target=Vector((0,-.035,1.10));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    enum(camdata,'type','ORTHO');camdata.ortho_scale=2.65;scene.camera=cam
    scene.render.use_freestyle=False
    for window in bpy.context.window_manager.windows:
        if window.scene==scene:
            for area in window.screen.areas:
                if area.type=='VIEW_3D':
                    space=area.spaces.active;enum(space.shading,'type','RENDERED');space.overlay.show_overlays=False
                    space.region_3d.view_perspective='CAMERA'
    scene['asset_description']='Fully 3D storybook goat worker. Static mesh; separate parts for later rigging. Unity URP two-tone materials supplied.'
    scene['palette']=json.dumps(PALETTE)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=head
    refinement=os.path.join(SOURCE,'RefineGoatJunctions.py')
    if os.path.isfile(refinement):
        refinement_ns={'__name__':'junction_refinement'}
        with open(refinement,encoding='utf-8') as f:exec(compile(f.read(),refinement,'exec'),refinement_ns)
        refinement_ns['refine'](globals())
    horn_refinement=os.path.join(SOURCE,'RefineGoatHorns.py')
    if os.path.isfile(horn_refinement):
        horn_ns={'__name__':'horn_refinement'}
        with open(horn_refinement,encoding='utf-8') as f:exec(compile(f.read(),horn_refinement,'exec'),horn_ns)
        horn_ns['refine'](globals())
    print('Built storybook goat:',len(OBJS),'parts,',sum(len(o.data.polygons) for o in OBJS),'faces; height 2.15 m')

def export():
    os.makedirs(MODEL,exist_ok=True)
    bpy.context.window.scene=scene
    bpy.ops.object.select_all(action='DESELECT')
    for o in OBJS:o.select_set(True)
    root=next(o for o in modelcol.objects if o.type=='EMPTY');root.select_set(True)
    bpy.context.view_layer.objects.active=OBJS[0]
    filepath=os.path.join(MODEL,'GoatFactoryWorker.fbx')
    bpy.ops.export_scene.fbx(filepath=filepath,use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,bake_space_transform=False,mesh_smooth_type='FACE',use_custom_props=False,add_leaf_bones=False,bake_anim=False)
    bpy.ops.object.select_all(action='DESELECT')
    scene.render.filepath=os.path.join(MODEL,'GoatFactoryWorker_Preview.png')
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE,'GoatFactoryWorker_Storybook.blend'))
    with open(os.path.join(SOURCE,'StorybookPalette.json'),'w',encoding='utf-8') as f:
        json.dump({'SB_'+k:{'base':v[0],'shadow':v[1],'outline':M[k]['OutlineWidth']} for k,v in PALETTE.items()},f,indent=2)
    definition={'materials':[{'name':M[k].name,'baseHex':v[0],'shadowHex':v[1]} for k,v in PALETTE.items()],
        'parts':[{'name':o.name,'outlineWidth':o.get('ink_width',0)} for o in OBJS]}
    with open(os.path.join(os.path.dirname(MODEL),'StorybookDefinition.json'),'w',encoding='utf-8') as f:json.dump(definition,f,indent=2)
    print('Saved editable Blender source and character-only FBX')

def bind_live():
    global scene,modelcol,stagecol,inkcol,OBJS,OUTLINES,M
    scene=bpy.context.scene
    modelcol=next(c for c in scene.collection.children if c.name.startswith('CHARACTER'))
    inkcol=next(c for c in scene.collection.children if c.name.startswith('INK'))
    stagecol=next(c for c in scene.collection.children if c.name.startswith('STAGE'))
    OBJS=[o for o in modelcol.objects if o.type=='MESH'];OUTLINES=list(inkcol.objects)
    # Blender drops unused materials on reload; recreate palette-only entries.
    M={k:(bpy.data.materials.get('SB_'+k) or mat(k,PALETTE[k])) for k in PALETTE}

if __name__=='__main__':build()
