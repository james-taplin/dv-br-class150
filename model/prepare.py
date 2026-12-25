"""Reproducible, non-destructive Class 150 A/B art preparation.
Run installed Blender with --background --disable-autoexec --python this_file.
Needs timblewee's original Blender file at model/original/Class 150 TFW DMU 1.blend (see CREDITS.md).
Writes the FBX files into the Unity project and everything else into build/.
"""
import bpy, bmesh, json, math, hashlib, re
from pathlib import Path
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
ORIGINAL = ROOT / 'model/original/Class 150 TFW DMU 1.blend'
ART = ROOT / 'UnityProject/Assets/Class150/Art'
EVIDENCE = ROOT / 'build/prepared/reports'
PREPARED = ROOT / 'build/prepared'
EXPORT_ORIGINAL_BOGIE_REFERENCE = False  # Final implementation uses supported stock DH4.
for folder in [ART, ART/'Textures', EVIDENCE, PREPARED,PREPARED/'bogie-reference']:
    folder.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.open_mainfile(filepath=str(ORIGINAL), load_ui=False, use_scripts=False)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1.0
RAIL_Z=0.20714354515075684
CENTRE_B=Vector((-0.01737123727798462,21.16456174850464,RAIL_Z))
CENTRE_A=Vector((0,0,RAIL_Z))

def srgb(value):
    return value*12.92 if value<=0.0031308 else 1.055*(value**(1/2.4))-0.055

texture_records=[]
for im in bpy.data.images:
    if im.size[0] and im.packed_file and im.name not in ['crosswalk_1k.hdr','First Logo.png','TFW Logo.png']:
        filename=re.sub(r'[^a-zA-Z0-9_-]','_',Path(im.name).stem)+'.png'
        destination=ART/'Textures'/filename
        im.filepath_raw=str(destination)
        im.file_format='PNG'
        im.save()
        # Use an external image reference: Unity must not depend on the source author's paths.
        try: im.unpack(method='REMOVE')
        except RuntimeError: pass
        im.filepath=str(destination)
        texture_records.append({'image':im.name,'path':'Assets/Class150/Art/Textures/'+filename,'dimensions':list(im.size),'sha256':hashlib.sha256(destination.read_bytes()).hexdigest()})

materials=[]
for material in bpy.data.materials:
    if not material.use_nodes: continue
    principled=next((n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if principled:
        col=list(principled.inputs['Base Color'].default_value)
        metallic=max(0,min(1,float(principled.inputs['Metallic'].default_value)))
        roughness=max(.08,min(1,float(principled.inputs['Roughness'].default_value)))
    else:
        col=list(material.diffuse_color); metallic=0; roughness=.6
    image_nodes=[n for n in material.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
    # Texture nodes occur only on Caution and TFW text logo among used materials.
    image=image_nodes[0].image if image_nodes else None
    glass=material.name in ['Glass','Faded Glass','Frosted Glass']
    alpha=0.22 if material.name=='Glass' else (.35 if material.name=='Faded Glass' else (.6 if material.name=='Frosted Glass' else 1))
    material.diffuse_color=(*col[:3],alpha)
    nodes=material.node_tree.nodes
    nodes.clear()
    shader=nodes.new('ShaderNodeBsdfPrincipled'); output=nodes.new('ShaderNodeOutputMaterial')
    shader.inputs['Base Color'].default_value=(*col[:3],1)
    shader.inputs['Metallic'].default_value=metallic
    shader.inputs['Roughness'].default_value=roughness
    shader.inputs['Alpha'].default_value=alpha
    if glass:
        # Preview physical transmission. Unity uses the manifest's transparent Standard mode.
        shader.inputs['Transmission Weight'].default_value=.7
        shader.inputs['IOR'].default_value=1.45
    material.node_tree.links.new(shader.outputs['BSDF'],output.inputs['Surface'])
    if image:
        texture=nodes.new('ShaderNodeTexImage'); texture.image=image
        material.node_tree.links.new(texture.outputs['Color'],shader.inputs['Base Color'])
        if material.name=='TFW Text Logo':
            material.node_tree.links.new(texture.outputs['Alpha'],shader.inputs['Alpha'])
    materials.append({'name':material.name,'color_linear':col[:3]+[alpha],
                      'color_srgb':[srgb(c) for c in col[:3]]+[alpha],
                      'metallic':metallic,'smoothness':1-roughness,'transparent':glass,
                      'cutout':material.name=='TFW Text Logo',
                      'texture':('Assets/Class150/Art/Textures/'+Path(image.filepath).name) if image else None})

# Exact generated typography replaces the source operator wordmark geometry
# and texture in the visible model. The authoring source remains preserved.
brand_image=bpy.data.images.load(str(ART/'Textures/DVRT_Brand.png'),check_existing=True)
texture_records.append({'image':'DVRT Brand','path':'Assets/Class150/Art/Textures/DVRT_Brand.png',
                        'dimensions':list(brand_image.size),'sha256':hashlib.sha256((ART/'Textures/DVRT_Brand.png').read_bytes()).hexdigest()})
brand=bpy.data.materials.new('DVRT Brand');brand.use_nodes=True
brand_shader=brand.node_tree.nodes.get('Principled BSDF')
brand_shader.inputs['Roughness'].default_value=.65
brand_texture=brand.node_tree.nodes.new('ShaderNodeTexImage');brand_texture.image=brand_image
brand.node_tree.links.new(brand_texture.outputs['Color'],brand_shader.inputs['Base Color'])
brand.node_tree.links.new(brand_texture.outputs['Alpha'],brand_shader.inputs['Alpha'])
materials.append({'name':'DVRT Brand','color_linear':[1,1,1,1],'color_srgb':[1,1,1,1],
                  'metallic':0,'smoothness':.35,'transparent':False,'cutout':True,
                  'texture':'Assets/Class150/Art/Textures/DVRT_Brand.png'})

removed=[]
# Bake source modifiers before changing coordinates: shrinkwrap targets belong to
# the original two-car scene, and the source includes auto-smooth Geometry Nodes.
deps=bpy.context.evaluated_depsgraph_get()
for obj in list(scene.objects):
    if obj.type=='MESH':
        evaluated=obj.evaluated_get(deps)
        baked=bpy.data.meshes.new_from_object(evaluated,preserve_all_data_layers=True,depsgraph=deps)
        obj.data=baked
        obj.modifiers.clear()
source_bogie=bpy.data.objects['Bogies']
frame_mesh=source_bogie.data.copy()
frame_mesh.transform(source_bogie.matrix_world)
# Connected tyre islands are unmistakable full discs: 1.102m diameter and
# only .165m lateral thickness. Keep suspension, brake gear and the frame.
keys={};vertex_groups=[];parent=[]
for vertex in frame_mesh.vertices:
    key=tuple(round(float(c)*10000) for c in vertex.co)
    if key not in keys:keys[key]=len(parent);parent.append(len(parent))
    vertex_groups.append(keys[key])
def find(i):
    while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
    return i
for edge in frame_mesh.edges:
    a,b=(find(vertex_groups[i]) for i in edge.vertices);parent[a]=b
islands={}
for vertex,group in zip(frame_mesh.vertices,vertex_groups):islands.setdefault(find(group),[]).append(vertex)
tyres=set();tyre_records=[]
for vertices in islands.values():
    minimum=[min(v.co[a] for v in vertices) for a in range(3)]
    maximum=[max(v.co[a] for v in vertices) for a in range(3)]
    if minimum[2]<RAIL_Z+.001 and maximum[2]-minimum[2]>1 and maximum[0]-minimum[0]<.3:
        tyres.update(v.index for v in vertices)
        tyre_records.append({'min':minimum,'max':maximum,'vertices':len(vertices)})
assert len(tyre_records)==8, 'Expected exactly eight original tyre islands for two bogies.'
frame_objects=[]
for label,sign in ([('Front',-1),('Rear',1)] if EXPORT_ORIGINAL_BOGIE_REFERENCE else []):
    mesh=frame_mesh.copy()
    bm=bmesh.new();bm.from_mesh(mesh);bm.verts.ensure_lookup_table()
    to_remove=[]
    for face in bm.faces:
        if any(v.index in tyres for v in face.verts) or face.calc_center_median().y*sign<0:to_remove.append(face)
    bmesh.ops.delete(bm,geom=to_remove,context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(mesh);bm.free()
    mesh.transform(Matrix.Translation(Vector((0,-sign*7.437983513,-.758269429))))
    obj=bpy.data.objects.new('BogieFrame'+label,mesh);scene.collection.objects.link(obj)
    frame_objects.append(obj)
    bpy.context.view_layer.objects.active=obj
    modifier=obj.modifiers.new('FrameArtReduction','DECIMATE');modifier.ratio=.3;modifier.use_collapse_triangulate=True
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(PREPARED/'bogie-reference'/f'Class150_BogieFrame{label}.fbx'),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True,bake_space_transform=False,use_mesh_modifiers=True,mesh_smooth_type='FACE',
        use_triangles=True,path_mode='RELATIVE',embed_textures=False,bake_anim=False)
    bpy.data.objects.remove(obj,do_unlink=True)
for obj in list(scene.objects):
    if obj.type!='MESH' or obj.name in ['Bogies','Bogies.001'] or obj.name.startswith(('Text','TFW Logo','My Name')):
        removed.append(obj.name)
        bpy.data.objects.remove(obj,do_unlink=True)

mapping=[]
cars={'A':[],'B':[]}
source_triangles={'A':0,'B':0}
for obj in list(scene.objects):
    # Assign using body coordinates instead of suffix assumptions (several source objects are misnumbered).
    points=[obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    middle_y=sum(p.y for p in points)/8
    car='A' if middle_y<10.55 else 'B'
    original_name=obj.name
    obj.data=obj.data.copy()
    obj.data.transform(obj.matrix_world)
    obj.matrix_world=Matrix.Identity(4)
    shift=Matrix.Translation(-(CENTRE_A if car=='A' else CENTRE_B))
    rotate=Matrix.Identity(4) if car=='A' else Matrix.Rotation(math.pi,4,'Z')
    obj.data.transform(rotate@shift)
    obj.data.calc_loop_triangles()
    source_triangles[car]+=len(obj.data.loop_triangles)
    category=re.sub(r'\.\d+$','',original_name).replace(' ','')
    obj.name=f'{car}_{category}'
    obj['source_object']=original_name
    obj['car']=car
    cars[car].append(obj)
    mapping.append({'source':original_name,'car':car,'node':obj.name,'source_triangles':len(obj.data.loop_triangles)})

for car in ['A','B']:
    for source_side,sign in [('Right',1),('Left',-1)]:
        # Unity's FBX importer changes handedness by mirroring source X. Name
        # and describe the decal in its measured imported Unity side.
        side='Left' if sign==1 else 'Right'
        # Original principal operator wordmark occupied this side-panel region.
        x=sign*1.451;y_min=-7.65130615;y_max=-4.80139971
        z_min=1.65823042-RAIL_Z;z_max=2.03077984-RAIL_Z
        y_left,y_right=(y_min,y_max) if sign>0 else (y_max,y_min)
        vertices=[(x,y_left,z_min),(x,y_right,z_min),(x,y_right,z_max),(x,y_left,z_max)]
        mesh=bpy.data.meshes.new(f'{car}_DVRTBrand{side}')
        mesh.from_pydata(vertices,[],[(0,1,2,3)]);mesh.materials.append(brand)
        uv=mesh.uv_layers.new(name='UVMap')
        coords=[(0,0),(1,0),(1,1),(0,1)]
        for loop,pair in zip(uv.data,coords):loop.uv=pair
        obj=bpy.data.objects.new(f'{car}_DVRTBrand{side}',mesh);scene.collection.objects.link(obj)
        obj['car']=car;obj['source_object']='Replacement for operator Text / TFW Logo meshes'
        cars[car].append(obj)

door_records=[]
def slice_mesh(source_object,bounds,name,keep_floor=False):
    """Split at exact doorway planes, then move its enclosed faces to a leaf."""
    bm=bmesh.new();bm.from_mesh(source_object.data)
    for axis in range(3):
        for offset in [bounds[0][axis],bounds[1][axis]]:
            if abs(offset)>100:continue
            normal=Vector();normal[axis]=1
            point=Vector();point[axis]=offset
            bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.000001,
                                  plane_co=point,plane_no=normal,clear_outer=False,clear_inner=False)
    selected=[]
    for face in bm.faces:
        centre=face.calc_center_median()
        if keep_floor and centre.z<1.55-RAIL_Z:continue
        if all(bounds[0][a]-.00001<=centre[a]<=bounds[1][a]+.00001 for a in range(3)):
            selected.append(face)
    if not selected:bm.free();return None
    bm.verts.ensure_lookup_table()
    face_indices=[];uvs=[];mat_indices=[];verts={}
    uv_layer=bm.loops.layers.uv.active
    for face in selected:
        indices=[];faceuv=[]
        for loop in face.loops:
            if loop.vert.index not in verts:verts[loop.vert.index]=(len(verts),list(loop.vert.co))
            indices.append(verts[loop.vert.index][0]);faceuv.append(list(loop[uv_layer].uv) if uv_layer else [0,0])
        face_indices.append(indices);uvs.append(faceuv);mat_indices.append(face.material_index)
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([entry[1] for entry in verts.values()],[],face_indices)
    for mat in source_object.data.materials:mesh.materials.append(mat)
    layer=mesh.uv_layers.new(name='UVMap')
    for face,mat,uv in zip(mesh.polygons,mat_indices,uvs):
        face.material_index=mat;face.use_smooth=True
        for loopidx,pair in zip(face.loop_indices,uv):layer.data[loopidx].uv=pair
    bmesh.ops.delete(bm,geom=selected,context='FACES')
    bm.to_mesh(source_object.data);bm.free()
    # Remove loose edges / points left by bisect+separate to avoid gratuitous import data.
    clean=bmesh.new();clean.from_mesh(source_object.data)
    bmesh.ops.delete(clean,geom=[v for v in clean.verts if not v.link_faces],context='VERTS')
    clean.to_mesh(source_object.data);clean.free()
    obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    obj['source_object']=source_object['source_object'];obj['car']=source_object['car']
    return obj

for car in ['A','B']:
    # Front cab access leaves are parts of the source shell and details, not
    # independent objects. Split by modelled door frame coordinates.
    for source_side,sign in [('Right',1),('Left',-1)]:
        side='Left' if sign==1 else 'Right'
        bounds=((.9 if sign==1 else -1000,-8.73,1.5035-RAIL_Z),
                (1000 if sign==1 else -.9,-8.05,3.451-RAIL_Z))
        parts=[]
        for obj in list(cars[car]):
            if any(k in obj.name for k in ['MainBody','Interior','ExternalBits','WindowSurrounds','DoorSurrounds']):
                part=slice_mesh(obj,bounds,f'{car}_CabDoor{side}_Part',keep_floor=True)
                if part:parts.append(part)
        if parts:
            bpy.ops.object.select_all(action='DESELECT')
            for part in parts:part.select_set(True)
            bpy.context.view_layer.objects.active=parts[0]
            bpy.ops.object.join()
            leaf=parts[0];leaf.name=f'{car}_CabDoor{side}'
            # Source hinges are at the cab-facing edge (local +z=8.73).
            pivot=Vector((sign*1.34,-8.73,1.5035-RAIL_Z))
            # Model data is already lowered, so use the same rail-based z coordinate.
            leaf.data.transform(Matrix.Translation(-pivot));leaf.location=pivot
            cars[car].append(leaf)
            door_records.append({'car':car,'kind':'cab-exterior','side':side,'source_blender_side':source_side,'node':f'LOD0_{leaf.name}',
                                 'pivot_unity':[-pivot.x,pivot.z,-pivot.y],
                                 'bounds_unity_min':[-sign*1.34-.16,1.296356455,8.05],
                                 'bounds_unity_max':[-sign*1.34+.16,3.451-RAIL_Z,8.73],
                                 'closed_yaw':0,'open_yaw':105 if sign==1 else -105,
                                 'source':'Source Main Body / Interior / External Bits faces clipped to door frame.'})
    # The source rear partition is a single wall. Create a supported hinged leaf
    # from exactly the wall region required for a walkable driver access opening.
    interior=next(o for o in cars[car] if o.name==f'{car}_Interior')
    partition=slice_mesh(interior,((.455,-8.85,1.5035-RAIL_Z),(1.225,-8.81,3.42-RAIL_Z)),f'{car}_CabPartitionDoor')
    if partition:
        pivot=Vector((1.225,-8.82985,1.5035-RAIL_Z))
        partition.data.transform(Matrix.Translation(-pivot));partition.location=pivot
        cars[car].append(partition)
        door_records.append({'car':car,'kind':'cab-partition','node':f'LOD0_{partition.name}',
                             'pivot_unity':[-pivot.x,pivot.z,-pivot.y],
                             'bounds_unity_min':[-1.225,1.5035-RAIL_Z,8.81],
                             'bounds_unity_max':[-.455,3.42-RAIL_Z,8.85],
                             'closed_yaw':0,'open_yaw':80,
                             'source':'Source rear Wall cut to make explicit usable partition door.'})

# Deterministic per-category reduction keeps the body shell/decals intact and reduces
# densely modelled interior and mechanical details. Original source remains untouched.
def reduction(name,lod):
    if 'CabDoor' in name or 'CabPartitionDoor' in name:return 1
    if lod==0:
        if 'Undercarriage' in name:return .26
        if 'Interior' in name:return .52
        if 'CorridorDoors' in name:return .42
        if 'ExternalBits' in name:return .4
        if 'WindowSurrounds' in name:return .65
        if 'Spoiler' in name:return .55
        return 1
    if lod==1:
        if 'MainBody' in name:return .55
        if 'Interior' in name:return .18
        if 'Undercarriage' in name:return .09
        if 'ExternalBits' in name:return .15
        if 'CorridorDoors' in name:return .18
        return .35
    if 'MainBody' in name:return .25
    if 'WindowSurrounds' in name:return .22
    if 'DoorSurrounds' in name:return .2
    if 'CorridorDoors' in name:return .09
    if 'Spoiler' in name:return .12
    if 'Undercarriage' in name:return .045
    return .12

def stats(objects):
    coords=[]; triangles=0; vertices=0
    for obj in objects:
        obj.data.calc_loop_triangles()
        triangles+=len(obj.data.loop_triangles);vertices+=len(obj.data.vertices)
        coords.extend([obj.matrix_world @ v.co for v in obj.data.vertices])
    # Blender prepared (-Y forward/Z up) to Unity (+Z forward/Y up).
    unity=[Vector((-p.x,p.z,-p.y)) for p in coords]
    return {'triangles':triangles,'vertices':vertices,'bounds_min':[min(p[i] for p in unity) for i in range(3)],
            'bounds_max':[max(p[i] for p in unity) for i in range(3)]}

exports=[]
lod0={}
for car,source_objects in cars.items():
    for lod in range(3):
        output=[]
        for source_object in source_objects:
            if lod==2 and any(k in source_object.name for k in ['Interior','Text','Caution','Placename','MyName','WindscreenWipers','C1','Plane','TFWLogo']):
                continue
            obj=source_object.copy();obj.data=source_object.data.copy()
            scene.collection.objects.link(obj)
            obj.name=f'LOD{lod}_{source_object.name}'
            ratio=reduction(source_object.name,lod)
            if ratio<1 and len(obj.data.polygons)>20:
                decimator=obj.modifiers.new('ArtLODReduction','DECIMATE')
                decimator.ratio=ratio
                decimator.use_collapse_triangulate=True
                bpy.context.view_layer.objects.active=obj
                bpy.ops.object.modifier_apply(modifier=decimator.name)
            output.append(obj)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in output:obj.select_set(True)
        filename=f'Class150_{car}'+('' if lod==0 else f'_LOD{lod}')+'.fbx'
        bpy.ops.export_scene.fbx(filepath=str(ART/filename),use_selection=True,object_types={'MESH'},
            axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_ALL',use_space_transform=True,bake_space_transform=False,
            use_mesh_modifiers=True,mesh_smooth_type='FACE',use_triangles=True,
            path_mode='RELATIVE',embed_textures=False,bake_anim=False,add_leaf_bones=False)
        report=stats(output)
        report.update(car=car,lod=lod,path='Assets/Class150/Art/'+filename,
                      sha256=hashlib.sha256((ART/filename).read_bytes()).hexdigest(),
                      nodes=[o.name for o in output])
        exports.append(report)
        if lod==0:lod0[car]=output
        else:
            for obj in output:bpy.data.objects.remove(obj,do_unlink=True)
        print('EXPORT',car,lod,report['triangles'],flush=True)

for obj in list(cars['A']+cars['B']):bpy.data.objects.remove(obj,do_unlink=True)
# Keep two separately normalized car collections in a prepared editable file.
for car in ['A','B']:
    collection=bpy.data.collections.new('Class150_'+car)
    scene.collection.children.link(collection)
    for obj in lod0[car]:
        for prior in list(obj.users_collection):prior.objects.unlink(obj)
        collection.objects.link(obj)
        obj.hide_render=(car=='B')
bpy.ops.wm.save_as_mainfile(filepath=str(PREPARED/'Class150_AB_Prepared.blend'))

used_materials={slot.material.name for objects in lod0.values() for obj in objects for slot in obj.material_slots if slot.material}
materials=[record for record in materials if record['name'] in used_materials]
manifest={'art_revision':'2026-10-12-rearward-partition-80','branding':'Derail Valley Railway Transport exact Arial Narrow typography; source maker/operator marks removed from visible artwork.',
 'prepared_from':str(ORIGINAL),'source_sha256':hashlib.sha256(ORIGINAL.read_bytes()).hexdigest(),
 'source_preserved':True,'units':'metres','unity_axes':{'x':'lateral right','y':'up','z':'cab forward'},
 'source_rail_plane_z':RAIL_Z,'rail_plane_reason':'Lowest source tyre geometry; chosen source contact baseline, not a surveyed real rail surface.',
 'source_transform':{'A':'Unity (-x, z-0.207143545, -y)',
                     'B':'Unity (x+0.017371237, z-0.207143545, y-21.164561749)'},
 'unity_import_evidence':'Actual Unity 2019 FBX import mirrors X. Old mismatched pivots produced leaf local offsets +/-2.68m; corrected records agree with imported leaf object origins.',
 'recommended_bogie_longitudinal_centres':[-7.437983513,7.437983513],
 'bogie_frames':{'implementation':'Supported stock DH4 bogies; original frames are reference only outside Unity Art.',
                 'front_reference':'build/prepared/bogie-reference/Class150_BogieFrameFront.fbx',
                 'rear_reference':'build/prepared/bogie-reference/Class150_BogieFrameRear.fbx',
                 'source_wheel_radius':.551125884,'recommended_axle_y':.551125884,
                 'source_axle_local_z':[-1.346718788,1.346718788],
                 'native_DH4_axle_y':.535982788,'native_DH4_axle_local_z':[-1.1,1.1],
                 'native_marker_y':0,
                 'frame_asset_origin':'Bogie pivot at axle plane; z=0 at source bogie longitudinal centre.',
                 'removed_tyres':tyre_records},
 'bogie_centres_basis':'Midpoints of source Bogies connected frame geometry longitudinal bounds; native DE2 anchor y must be verified separately.',
 'source_triangles_without_bogies':source_triangles,'removed':removed,'objects':mapping,
 'doors':door_records,
 'cab':{'floor_y':1.503575563-RAIL_Z,'driver_compartment_min':[-1.315,1.503575563-RAIL_Z,8.82985],
        'driver_compartment_max':[-.407,4.021108627-RAIL_Z,10.18270],
        'driver_stance':[-.85,1.503575563-RAIL_Z,9.1],'console_centre':[-.85,2.2,9.82],
        'central_gangway_x':[-.4,.4],'cab_rear_wall_z':8.82985},
 'exports':exports,'materials':materials,'textures':texture_records,
 'differences':['Both source cars retained, with independently mapped geometry.',
                'Car A source Interior 63822 triangles; B 49632, preserving distinct seating/interior details.',
                'Car A External Bits 31030 triangles; B has 17782 plus two separate Light White fixtures.',
                'Car B includes an additional TFW Logo mesh, different glazing detail and source front-end minor mesh differences.'],
 'limitations':['Procedural Blender grunge shader mixtures simplified to their principal color/metallic/roughness for supported Unity Standard materials.',
                'No original static bogies exported. Runtime uses supported animated native bogies.',
                'Source cabins are visual shells without a complete driveable control desk; native controls require separate supported implementation.']}
(ART/'class150-art-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
(EVIDENCE/'geometry-export-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('PREPARATION_COMPLETE',flush=True)
