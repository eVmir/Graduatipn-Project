"""Extend the existing horns into the skull and weld the contact surfaces."""
import bpy
import bmesh
import os
from mathutils import Vector
from mathutils.kdtree import KDTree


def refine_ink(ns):
    # Fade the inverted hull at the concave material junction. A full-width
    # extrusion here can fold across itself and leave black flecks on the skin.
    head=ns['scene'].objects['Head neck and ears - continuous'];data=head.data
    memberships=[set() for _ in data.vertices]
    for p in data.polygons:
        for i in p.vertices:memberships[i].add(p.material_index)
    seam=[i for i,m in enumerate(memberships) if len(m)>1 and
          (head.matrix_world@data.vertices[i].co).z<1.90]
    tree=KDTree(len(seam))
    for i in seam:tree.insert(data.vertices[i].co,i)
    tree.balance()
    attribute=data.color_attributes.get('InkWeight')
    if not attribute:attribute=data.color_attributes.new(name='InkWeight',type='FLOAT_COLOR',domain='POINT')
    for vertex in data.vertices:
        _,_,distance=tree.find(vertex.co)
        t=max(0,min(1,(distance-.009)/.022));weight=t*t*(3-2*t)
        attribute.data[vertex.index].color=(1,1,1,weight)
    data.color_attributes.active_color=attribute
    data.color_attributes.render_color_index=list(data.color_attributes).index(attribute)
    path=os.path.join(ns['SOURCE'],'RefineGoatJunctions.py')
    helper={'__name__':'junction_ink'}
    with open(path,encoding='utf-8') as f:exec(compile(f.read(),path,'exec'),helper)
    helper['rebuild_ink'](ns)
    ns['scene']['horn_junction_revision']=2
    print('Horn root contour fade set on',sum(c.color[3]<.999 for c in attribute.data),'vertices.')


def health(data):
    bm=bmesh.new();bm.from_mesh(data)
    remaining=set(bm.verts);components=0
    while remaining:
        stack=[remaining.pop()];components+=1
        while stack:
            vertex=stack.pop()
            for edge in vertex.link_edges:
                other=edge.other_vert(vertex)
                if other in remaining:
                    remaining.remove(other);stack.append(other)
    result={'components':components,'non_manifold_edges':sum(not e.is_manifold for e in bm.edges)}
    bm.free();return result


def extend_root(ns,source):
    """Keep the complete visible curve; add rings below the former flat base."""
    original=source.data;sides=28
    if len(original.vertices)!=700:raise RuntimeError('Unexpected horn topology: '+source.name)
    vertices=[v.co.copy() for v in original.vertices]
    polygons=[];materials=[]
    for p in original.polygons:
        # Remove only the old bottom cap, preserving all upper surface materials.
        if len(p.vertices)==sides and set(p.vertices)==set(range(sides)):continue
        polygons.append(tuple(p.vertices));materials.append(p.material_index)
    centre=sum(vertices[:sides],Vector())/sides
    next_centre=sum(vertices[sides:2*sides],Vector())/sides
    direction=(next_centre-centre).normalized()
    previous=list(range(sides));factor=ns['scene']['design_to_metres']
    for step in range(1,6):
        t=step/5
        base=centre-direction*(.12*factor*t)
        ring=[]
        for j in range(sides):
            ring.append(len(vertices))
            vertices.append(base+(vertices[j]-centre)*(1+.10*t))
        for j in range(sides):
            k=(j+1)%sides
            polygons.append((previous[k],previous[j],ring[j],ring[k]));materials.append(0)
        previous=ring
    polygons.append(tuple(reversed(previous)));materials.append(0)
    data=bpy.data.meshes.new(source.name+' embedded root')
    data.from_pydata(vertices,[],polygons)
    for m in original.materials:data.materials.append(m)
    for p,index in zip(data.polygons,materials):p.material_index=index
    ns['normals'](data)
    obj=bpy.data.objects.new(source.name+' welding operand',data)
    ns['modelcol'].objects.link(obj);obj.matrix_world=source.matrix_world.copy()
    return obj


def refine(ns):
    scene=ns['scene']
    if scene.get('horn_junction_revision',0)>=2:
        print('Horn roots already welded.');return
    if scene.get('horn_junction_revision',0)==1:
        refine_ink(ns);return
    head=scene.objects['Head neck and ears - continuous']
    horns=[scene.objects['Swept horn '+side] for side in ('L','R')]
    # Work on a copy so failed topology checks cannot damage the live character.
    result=head.copy();result.data=head.data.copy();result.name='Horn weld working mesh'
    ns['modelcol'].objects.link(result)
    operands=[]
    try:
        for horn in horns:
            operand=extend_root(ns,horn);operands.append(operand)
            modifier=ns['mod'](result,'Weld '+horn.name,'BOOLEAN')
            ns['enum'](modifier,'operation','UNION')
            ns['enum'](modifier,'solver','EXACT')
            ns['enum'](modifier,'material_mode','TRANSFER')
            modifier.object=operand;ns['apply'](result,modifier)
        # Relax only the seam vertices and their immediate neighbours.
        # The horn tips and the facial silhouette remain in their original positions.
        data=result.data
        memberships=[set() for _ in data.vertices]
        for p in data.polygons:
            for i in p.vertices:memberships[i].add(p.material_index)
        seam={i for i,m in enumerate(memberships) if len(m)>1 and
              (result.matrix_world@data.vertices[i].co).z<1.90}
        weights={i:1.0 for i in seam};front=set(seam)
        adjacency=[[] for _ in data.vertices]
        for edge in data.edges:
            a,b=edge.vertices;adjacency[a].append(b);adjacency[b].append(a)
        for weight in (.65,.25):
            following={j for i in front for j in adjacency[i]}-set(weights)
            weights.update({i:weight for i in following});front=following
        if seam:
            group=result.vertex_groups.new(name='Horn root transition');group_name=group.name
            for index,weight in weights.items():group.add([index],weight,'REPLACE')
            modifier=ns['mod'](result,'Soften horn roots','SMOOTH')
            modifier.factor=.35;modifier.iterations=4;modifier.vertex_group=group_name
            ns['apply'](result,modifier)
            group=result.vertex_groups.get(group_name)
            if group:result.vertex_groups.remove(group)
        ns['normals'](result.data)
        report=health(result.data)
        if report!={'components':1,'non_manifold_edges':0}:
            raise RuntimeError('Horn union failed topology check: '+str(report))
        old_data=head.data;head.data=result.data
        head.data.name='Head neck ears and welded horns';head['horn_roots_welded']=True
        if old_data.users==0:bpy.data.meshes.remove(old_data)
        for horn in horns:
            ns['OBJS'].remove(horn);data=horn.data
            bpy.data.objects.remove(horn,do_unlink=True)
            if data.users==0:bpy.data.meshes.remove(data)
        scene['horn_junction_revision']=1
        print('Horn roots welded:',report,'seam vertices:',len(seam))
    finally:
        for obj in operands+[result]:
            data=obj.data;bpy.data.objects.remove(obj,do_unlink=True)
            if data.users==0:bpy.data.meshes.remove(data)
    # A unified shell eliminates the old circular black cut at each horn base.
    refine_ink(ns)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=head


if __name__=='__main__':
    ns=bpy.app.driver_namespace.get('storybook_goat')
    if not ns:raise RuntimeError('Load the builder and bind_live() first.')
    refine(ns)
