"""Join anatomical volumes and drape the collar onto the actual shirt surface."""
import bpy, bmesh, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

def smooth_wrists(ns):
    s=ns['scene'];factor=s['design_to_metres']
    for label,z in [('L',.954),('R',.984)]:
        o=s.objects['Forearm and hand '+label]
        if o.get('wrist_refined',False):continue
        group=o.vertex_groups.new(name='Wrist transition');group_name=group.name
        for v in o.data.vertices:
            distance=abs((o.matrix_world@v.co).z-(z-.025)*factor)
            if distance<.040:group.add([v.index],max(.001,1-distance/.040),'REPLACE')
        modifier=ns['mod'](o,'Continuous wrist transition','SMOOTH')
        modifier.factor=.7;modifier.iterations=20;modifier.vertex_group=group.name;ns['apply'](o,modifier)
        remaining=o.vertex_groups.get(group_name)
        if remaining:o.vertex_groups.remove(remaining)
        ns['normals'](o.data);o['ink_width']=.0032;o['wrist_refined']=True
    s.objects['Shirt and shoulders - continuous']['ink_width']=.0035

def rebuild_ink(ns):
    root=next(o for o in ns['modelcol'].objects if o.type=='EMPTY')
    for o in list(ns['inkcol'].objects):
        data=o.data;bpy.data.objects.remove(o,do_unlink=True)
        if data.users==0:bpy.data.meshes.remove(data)
    ns['OUTLINES'].clear();bpy.context.view_layer.update()
    for o in ns['OBJS']:
        o.parent=root;width=o.get('ink_width',0)
        if not width:continue
        data=o.data.copy();data.name=o.name+' ink mesh';data.update()
        weights=data.color_attributes.get('InkWeight')
        for v in data.vertices:v.co+=v.normal*width*(weights.data[v.index].color[3] if weights else 1)
        bm=bmesh.new();bm.from_mesh(data);bmesh.ops.reverse_faces(bm,faces=bm.faces[:]);bm.to_mesh(data);bm.free()
        data.materials.clear();data.materials.append(ns['M']['Ink'])
        for p in data.polygons:p.material_index=0
        ink=bpy.data.objects.new('Ink - '+o.name,data);ns['inkcol'].objects.link(ink)
        ink.matrix_world=o.matrix_world.copy();ink.parent=root;ns['OUTLINES'].append(ink)

def refine(ns):
    s=ns['scene']
    if s.get('junction_revision',0)>=2:
        print('Junction refinement already applied.');return
    if s.get('junction_revision',0)==1:
        smooth_wrists(ns);rebuild_ink(ns);s['junction_revision']=2
        print('Wrist transitions smoothed and ink width adjusted.');return
    objs=ns['OBJS'];inkcol=ns['inkcol'];root=next(o for o in ns['modelcol'].objects if o.type=='EMPTY')
    factor=s['design_to_metres']
    def obj(name):return s.objects[name]
    def remove(o):
        if o in objs:objs.remove(o)
        data=o.data;bpy.data.objects.remove(o,do_unlink=True)
        if data and data.users==0:bpy.data.meshes.remove(data)
    # Retire the individual shells; new continuous surfaces get a single outline.
    for o in list(inkcol.objects):remove(o)
    ns['OUTLINES'].clear()
    if 'Head neck and ears - continuous' not in s.objects:
        # Bring the relaxed arms closer without collapsing the underarm clearance.
        for label,sign in [('L',-1),('R',1)]:
            names=['Shirt sleeve '+label,'Rolled sleeve '+label,'Forearm '+label,'Relaxed hand '+label]
            names.extend(o.name for o in objs if o.name.startswith(('Sleeve fold '+label,'Finger separation '+label)))
            for name in names:obj(name).location.x-=sign*.018
        # Weld skin to skin and fabric to matching fabric, retaining clothing boundaries.
        head=ns['fuse']('Head neck and ears - continuous',
            [obj('Sculpted goat head'),obj('Slender forward neck'),obj('Drooping leaf ear L'),obj('Drooping leaf ear R')],'Fur',.0055)
        shirt=ns['fuse']('Shirt and shoulders - continuous',
            [obj('Shirt body'),obj('Shirt sleeve L'),obj('Shirt sleeve R')],'Shirt',.0055)
        for label in ('L','R'):
            ns['fuse']('Forearm and hand '+label,[obj('Forearm '+label),obj('Relaxed hand '+label)],'Fur',.0034)
        ns['fuse']('Trousers - continuous hips and legs',
            [obj('Trousers - seat'),obj('Trousers L'),obj('Trousers R')],'Trouser',.005)
        # The belt should sit outside the waist, not coincide with the trouser surface.
        belt=obj('Utility belt')
        for v in belt.data.vertices:
            v.co.x*=1.055
            cy=.027*factor;v.co.y=cy+(v.co.y-cy)*1.09
        ns['normals'](belt.data)
        for name in ('Brass buckle','Buckle tongue'):obj(name).location.y-=.012*factor
    else:
        head=obj('Head neck and ears - continuous');shirt=obj('Shirt and shoulders - continuous')
    # Intersect front-facing rays with the real neck/shirt, then drape collar leaves.
    bpy.context.view_layer.update()
    verts=[];faces=[]
    for source in (head,shirt):
        start=len(verts);verts.extend(source.matrix_world@v.co for v in source.data.vertices)
        faces.extend(tuple(start+i for i in p.vertices) for p in source.data.polygons)
    bvh=BVHTree.FromPolygons(verts,faces)
    for label,sign in [('L',-1),('R',1)]:
        if 'Collar '+label in s.objects:remove(obj('Collar '+label))
        corners=[(.012,1.689),(.085,1.708),(.140,1.620),(.075,1.56)]
        # u: inner to outer edge; v: neck to chest.
        vtx=[];polys=[];nu=8;nv=9
        for j in range(nv+1):
            v=j/nv
            for i in range(nu+1):
                u=i/nu
                a,b,c,d=[Vector(p) for p in corners]
                p=a*(1-u)*(1-v)+b*u*(1-v)+c*u*v+d*(1-u)*v
                x=sign*p.x*factor;z=(p.y-.025)*factor
                hit,normal,_,_=bvh.ray_cast(Vector((x,-2,z)),Vector((0,1,0)),4)
                if hit is None:
                    hit,normal,_,_=bvh.find_nearest(Vector((x,-.04*factor,z)))
                    x,z=hit.x,hit.z
                y=hit.y-.0035-.002*math.sin(math.pi*u)*math.sin(math.pi*v)
                vtx.append((x,y,z))
        for j in range(nv):
            for i in range(nu):
                a=j*(nu+1)+i;polys.append((a,a+1,a+nu+2,a+nu+1))
        collar=ns['mesh']('Collar '+label,vtx,polys,'Cuff')
        modifier=ns['mod'](collar,'Folded collar thickness','SOLIDIFY');modifier.thickness=.0025;ns['apply'](collar,modifier)
        ns['normals'](collar.data);collar['ink_width']=.0028;collar.parent=root
    smooth_wrists(ns)
    # Rebuild outlines from the final joined mesh normals.
    bpy.context.view_layer.update()
    for o in objs:
        o.parent=root
        width=o.get('ink_width',0)
        if not width:continue
        data=o.data.copy();data.name=o.name+' ink mesh';data.update()
        for v in data.vertices:v.co+=v.normal*width
        bm=bmesh.new();bm.from_mesh(data);bmesh.ops.reverse_faces(bm,faces=bm.faces[:]);bm.to_mesh(data);bm.free()
        data.materials.clear();data.materials.append(ns['M']['Ink'])
        for p in data.polygons:p.material_index=0
        ink=bpy.data.objects.new('Ink - '+o.name,data);inkcol.objects.link(ink);ink.matrix_world=o.matrix_world.copy();ink.parent=root
        ns['OUTLINES'].append(ink)
    # Confirm that each anatomical union is actually a single connected component.
    report={}
    for name in ['Head neck and ears - continuous','Shirt and shoulders - continuous',
                 'Forearm and hand L','Forearm and hand R','Trousers - continuous hips and legs']:
        data=obj(name).data;neighbours=[[] for _ in data.vertices]
        for e in data.edges:
            a,b=e.vertices;neighbours[a].append(b);neighbours[b].append(a)
        unseen=set(range(len(data.vertices)));components=0
        while unseen:
            stack=[unseen.pop()];components+=1
            while stack:
                for i in neighbours[stack.pop()]:
                    if i in unseen:unseen.remove(i);stack.append(i)
        report[name]=components
        if components!=1:raise RuntimeError(name+' is still disconnected: '+str(components))
    s['junction_revision']=2
    print('Connected components per joined region:',report)
    bpy.ops.object.select_all(action='DESELECT')

if __name__=='__main__':
    ns=bpy.app.driver_namespace.get('storybook_goat')
    if not ns:raise RuntimeError('Load the storybook builder and bind_live() first.')
    refine(ns)
