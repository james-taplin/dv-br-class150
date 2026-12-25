"""Audit the actual exported two-car CCL bundle, not only authoring code."""
import collections
import hashlib
import json
import sys
from pathlib import Path
import UnityPy
ROOT=Path(__file__).resolve().parents[1]
bundle,OUTPUT=Path(sys.argv[1]),Path(sys.argv[2])
OUTPUT.mkdir(parents=True,exist_ok=True)
env=UnityPy.load(str(bundle))
objects={o.path_id:o.read_typetree() for o in env.objects}
kinds={o.path_id:o.type.name for o in env.objects}
scripts={i:d for i,d in objects.items() if kinds[i]=='MonoScript'}
classes=collections.defaultdict(list)
for i,d in objects.items():
    if kinds[i]=='MonoBehaviour':
        script=scripts.get(d['m_Script']['m_PathID'])
        classes[script['m_ClassName'] if script else 'MISSING_SCRIPT'].append(d)
errors=[]
def require(condition,message):
    if not condition:errors.append(message)
assemblies=sorted({d['m_AssemblyName'] for d in scripts.values()})
require(all(a in ('CCL.Types','CCL.Types.dll') for a in assemblies),'Bundle contains non-CCL runtime scripts')
require(not classes['MISSING_SCRIPT'],'Bundle contains missing proxy scripts')
expected_types={'dvrt_class150_a','dvrt_class150_b'}
expected_variants=['dvrt_class150_a','dvrt_class150_b']
types={d['id']:d for d in classes['CustomCarType']}
variants={d['id']:d for d in classes['CustomCarVariant']}
require(set(types)==expected_types,'Expected exactly two powered car types')
require(set(variants)==set(expected_variants),'Expected exactly two canonical car variants')
for name,d in types.items():
    require(d['KindSelection']==2,name+' must be locomotive kind')
    require(30000<=d['mass']<=45000,name+' uncalibrated car mass')
    require(abs(d['wheelRadius']-.536)<.002,name+' wheel radius must match stock DH4')
    require(d['CargoSetup']['m_PathID']!=0,name+' missing passenger cargo')
for name,d in variants.items():
    require(d['TrainsetLiveries']==expected_variants,name+' complete trainset identity/order wrong')
    require(d['MaxRepeatedSpawn']==2,name+' native one/two-pair trainset repeat cap missing')
    require(d['HasMUCable'],name+' native MU cable missing')
    require(d['AllowOnRegionalRoutes'],name+' regional eligibility missing')
    require(not d.get('LocoSpawnGroups'),name+' unexpectedly spawns on locomotive yards')
    for field in ['prefab','interiorPrefab','externalInteractablesPrefab']:
        require(d[field]['m_PathID']!=0,name+' missing '+field)
require(len(classes['DieselEngineDirectDefinitionProxy'])==2,'Both cars need independent diesel engines')
require(len(classes['HydraulicTransmissionDefinitionProxy'])==2,'Both cars need independent hydraulic transmissions')
powered=[d for d in classes['ConfigurablePortDefinitionProxy'] if d.get('ID')=='poweredAxles']
require(len(powered)==2 and all(d.get('value')==2 for d in powered),'Two powered axles per car must be deliberate')
doors=[d for d in classes['GenericControlDefinitionProxy'] if d.get('ID','').startswith('door')]
require(len(doors)==18,'Expected nine one-click doorway commands per car')
require(len(classes['OpenableControlProxy'])==18,'All door groups need native openable state')
clicks=[d for d in classes['ButtonProxy'] if objects[d['m_GameObject']['m_PathID']]['m_Name'].startswith('C_DoorClick_')]
require(len(clicks)==18 and all(d.get('isToggle') and not d.get('isTogglingBack') and not d.get('createRigidbody') and not d.get('useJoints') for d in clicks),'Door groups must be latched one-click buttons without drag joints')
# Two crew leaves and four passenger pairs per car, each on one straight native slider.
door_sliders=[d for d in classes['IndicatorSliderProxy'] if not objects[d['m_GameObject']['m_PathID']]['m_Name'].startswith('Audio seal C_DoorClick_')]
require(len(door_sliders)==20,'Expected one native slider for each of 20 sliding leaves')
require(len(classes['CabTeleportDestinationProxy'])==2,'Both cabs need a driving destination')
require(len(classes['LocoControlsReaderProxy'])==2 and len(classes['InteriorControlsManagerProxy'])==2,'Both cabs need native driving controls')
gauge_calibration={
 'I_Speed':(0,120,-226,46),'I_RPM':(0,2400,-225,45),
 'I_Brake pipe':(1,9,-208,26.5),'I_Brake cylinder':(1,9,-208,26.5),
 'I_Reservoir':(1,9,-208,27),'I_Aux coolant':(30,120,-225,44),
 'I_Aux turbine':(0,2400,-225,45),'I_Fuel':(0,1500,-225,45),
 'I_Oil':(0,38.6,-225,45),'I_Sand':(0,250,-225,45)}
motion_hinges=[d for d in classes['IndicatorGaugeProxy'] if objects[d['m_GameObject']['m_PathID']]['m_Name'].startswith('Door_')]
hinge_names={'Door_CabCentreEnd':2,'Door_CabPartition':2}
hinge_names['Door_GangwayEnd']=2
require(collections.Counter(objects[d['m_GameObject']['m_PathID']]['m_Name'] for d in motion_hinges)==hinge_names,
        'Door hinge assemblies differ from the selected build contract')
locations={d['m_GameObject']['m_PathID']:d['m_LocalPosition'] for i,d in objects.items() if kinds[i]=='Transform'}
for gauge in motion_hinges:
    target=gauge['m_GameObject']['m_PathID']
    name=objects[target]['m_Name']
    if name not in ('Door_CabCentreEnd','Door_GangwayEnd'):
        continue
    expected_x=.375 if name=='Door_CabCentreEnd' else -.36
    require(abs(locations[target]['x']-expected_x)<.001 and abs(gauge['maxAngle']+90)<.001,
            name+' must hinge opposite the latch and swing inward')
gauges=[d for d in classes['IndicatorGaugeProxy'] if d not in motion_hinges]
require(len(gauges)==20,'Expected ten useful calibrated gauges per cab')
gauge_names=collections.Counter()
for d in gauges:
    name=objects.get(d['m_GameObject']['m_PathID'],{}).get('m_Name')
    gauge_names[name]+=1
    expected=gauge_calibration.get(name)
    require(expected is not None,'Unexpected gauge '+str(name))
    if expected:
        actual=tuple(d.get(k) for k in ('minValue','maxValue','minAngle','maxAngle'))
        require(all(isinstance(a,(int,float)) and abs(a-b)<.001 for a,b in zip(actual,expected)),str(name)+' does not match printed native scale')
        require(d.get('rotationAxis')=={'x':0.0,'y':1.0,'z':0.0},str(name)+' has incorrect needle axis')
require(all(gauge_names[name]==2 for name in gauge_calibration),'Both cabs need every calibrated reading')
native_template=json.loads((ROOT/'UnityProject/Assets/Class150/Art/dh4-cab-template.json').read_text())['controls']
donors={r['mesh']['name']:r for r in native_template if r.get('mesh')}
lever_meshes={'C_Train brake':'dh4_lever_train_brake','C_Aux independent brake':'dh4_lever_ind_brake','C_Throttle':'dh4_lever_throttle','C_Reverser':'dh4_lever_reverser'}
lever_meshes['C_Dynamic brake']='dh4_lever_dynamic_brake'
lever_contract={name:({k:v for k,v in zip(('x','y','z'),donors[mesh]['axis'])},donors[mesh]['grip']) for name,mesh in lever_meshes.items()}
lever_names=collections.Counter()
for d in classes['LeverProxy']:
    name=objects.get(d['m_GameObject']['m_PathID'],{}).get('m_Name')
    require(not (name and name.startswith('Door_')),'Door leaves must not have draggable lever controls')
    lever_names[name]+=1
    if name=='C_Handbrake':
        require(d.get('useSteppedJoint') and d.get('steppedValueUpdate') and d.get('notches')==24,
                'Handbrake must report exact native detent values')
        continue
    expected=lever_contract.get(name)
    require(expected is not None,'Unexpected native lever '+str(name))
    if expected:
        require(d.get('jointAxis')==expected[0],str(name)+' hinge does not match the donor mesh frame')
        point=objects.get(d.get('interactionPoint',{}).get('m_PathID'),{})
        actual=point.get('m_LocalPosition',{})
        require(all(abs(actual.get(k,100)-v)<.0001 for k,v in zip(('x','y','z'),expected[1])),str(name)+' physical grip is not at its verified handle position')
        for ref in d.get('colliderGameObjects',[]):
            go=objects.get(ref.get('m_PathID'),{})
            components=[objects.get(x.get('component',{}).get('m_PathID'),{}) for x in go.get('m_Component',[])]
            require(any('m_Center' in x for x in components),str(name)+' needs its native physical grip collider')
require(all(lever_names[name]==2 for name in lever_contract),'Both cabs need the correctly fitted DH4 handles')
require(lever_names['C_Handbrake']==2,'Both cars need the stepped handbrake')
for proxy,handle,action in [
    ('MouseScrollKeyboardInputProxy','C_Dynamic brake','DynamicBrakeIncremental'),
    ('AnalogSetValueJoystickInputProxy','C_Dynamic brake','DynamicBrakeAbsolute'),
    ('MouseScrollKeyboardInputProxy','C_Handbrake','HandbrakeIncremental'),
    ('ToggleValueKeyboardInputProxy','C_Handbrake','HandbrakeToggle'),
]:
    bindings=[d for d in classes[proxy] if objects[d['m_GameObject']['m_PathID']]['m_Name']==handle]
    require(len(bindings)==2 and all(action in d.get('_json','') for d in bindings),handle+' requires '+action)
for script in ('InteractablePortFeederProxy','OverridableControlProxy'):
    connected=[d for d in classes[script] if d.get('portId')=='hydroDynamicBrake.EXT_IN']
    require(len(connected)==2,'Both cars need the native dynamic brake '+script)
transmissions=classes['HydraulicTransmissionDefinitionProxy']
require(all(d.get('hydroDynamicBrakeTorqueCapacity',0)>0 for d in transmissions),'Retarder torque is disabled')
for d in classes['LocoFuseBoxReferenceProxy']:
    require(all(d.get(k,{}).get('m_PathID') for k in ('starterFuse','electricsFuse','starterControl')),'DH4 HUD needs all three native fuse/starter references')
require(len(classes['LocoFuseBoxReferenceProxy'])==2,'Both cabs need native fuse references')
for name in ('C_Horn','C_Engine start'):
    require(sum(objects[d['m_GameObject']['m_PathID']]['m_Name']==name for d in classes['ButtonProxy'])==2,name+' must use DH4 pushbutton equipment')
for d in classes['ButtonProxy']:
    name=objects[d['m_GameObject']['m_PathID']]['m_Name']
    if name in ('C_Horn','C_Engine start'):
        require(d['isToggle'] and d['isTogglingBack'] and d['createRigidbody'] and d['useJoints'],name+' must retain installed DH4 button behavior')
horn_inputs=[d for d in classes['ButtonUseKeyboardInputProxy'] if objects[d['m_GameObject']['m_PathID']]['m_Name']=='C_Horn']
require(len(horn_inputs)==2 and all('HornIncremental' in d.get('_json','') for d in horn_inputs),'DH4 horn keyboard mapping is required independently of the incomplete CCL wizard')
require(all(d.get('bell',{}).get('m_PathID') for d in classes['LocoControlsReaderProxy']),'Both DH4 cab readers need a bell control')
# The stock cab lamp is saved switched off and only its controller lights it. An
# ItemLight, or a lamp saved active, comes on by itself when the car loads.
def on(ref):return objects.get(ref.get('m_PathID'),{}).get('m_IsActive')
require(not classes['ItemLightProxy'],'Cab lamp must not carry an ItemLight')
require(len(classes['CabLightsControllerProxy'])==2,'Both cabs need their lamp controller')
for d in classes['CabLightsControllerProxy']:
    require(len(d.get('lights',[]))==1 and all(on(l) is not None and not on(l) for l in d['lights']),'Cab lamp must be saved switched off')
    require(on(d['m_GameObject']),'Cab lamp controller must be active, or it can never switch the lamp')
    require(d.get('controlId')=='cabLight.EXT_IN' and d.get('powerFuseId')=='fusebox.ELECTRONICS_MAIN','Cab lamp must follow its switch and the electrics breaker')
    require(all(l['m_PathID']!=d['m_GameObject']['m_PathID'] for l in d['lights']),'Cab lamp must not be its own controller')
require(all(not f['initialState'] for d in classes['IndependentFusesDefinitionProxy'] for f in d['fuses']),'Breakers must load switched off')
# An input component with no action name only logs an error at each cab entry.
for script,field in (('MouseScrollKeyboardInputProxy','scrollAction'),('AnalogSetValueJoystickInputProxy','action'),
                     ('ButtonUseKeyboardInputProxy','useAction'),('ToggleValueKeyboardInputProxy','useAction')):
    for d in classes[script]:
        name=json.loads(d.get('_json') or '{}').get('name')
        require(bool(name) and name==d[field]['name'],script+' has no action on '+objects[d['m_GameObject']['m_PathID']]['m_Name'])
# Headlight keys must work the same end of the car as the port their switch feeds.
for d in classes['InteractablePortFeederProxy']:
    end={'headlightsControlFront.EXT_IN':'Front','headlightsControlRear.EXT_IN':'Rear'}.get(d.get('portId'))
    if not end:continue
    keys=[json.loads(k['_json'])['name'] for script in ('MouseScrollKeyboardInputProxy','AnalogSetValueJoystickInputProxy')
          for k in classes[script] if k['m_GameObject']==d['m_GameObject']]
    require(sorted(keys)==[f'Headlight{end}Absolute',f'Headlight{end}Incremental'],'Headlight keys and port disagree: '+', '.join(keys))
def ancestor_names(go_id):
    transform=next((i for i,d in objects.items() if kinds[i]=='Transform' and d['m_GameObject']['m_PathID']==go_id),None)
    names=[]
    while transform:
        t=objects[transform];names.append(objects[t['m_GameObject']['m_PathID']]['m_Name']);transform=t['m_Father']['m_PathID']
    return names
for d in clicks:
    names=ancestor_names(d['m_GameObject']['m_PathID'])
    require('[persistent interior]' in names,'Door controls must remain in native persistent interior')
for d in classes['ControlSpecProxy']+classes['LeverProxy']+classes['ButtonProxy']+classes['RotaryProxy']+classes['ToggleSwitchProxy']+classes['WheelProxy']:
    require(objects[d['m_GameObject']['m_PathID']]['m_Layer']==13,'Control root must use the interaction layer for its non-VR area')
audio_contract={1100:('de.RPM_NORMALIZED',''),1101:('de.FUEL_CONSUMPTION_NORMALIZED','de.RPM_NORMALIZED'),1102:('de.IGNITION_IN_PROGRESS',''),1103:('fluidCoupler.PUMP_TORQUE_NORMALIZED','fluidCoupler.TURBINE_RPM_NORMALIZED'),1107:('horn.HORN',''),1108:('bell.BELL_NORMALIZED',''),1109:('compressor.PRODUCTION_RATE_NORMALIZED',''),0:('sander.SAND_FLOW','')}
for system,ports in audio_contract.items():
    copies=[d for d in classes['CopyVanillaAudioSystem'] if d['AudioSystem']==system]
    require(len(copies)==2 and all((d.get('PortId1'),d.get('PortId2'))==ports for d in copies),'Both cars need native DH4 audio binding '+str(system))
for d in variants.values():require(d['BufferType']==10000 and d['HideHookPlates'],'Model buffers must use supported custom-buffer mode')
lod_groups=[d for i,d in objects.items() if kinds[i]=='LODGroup' and objects[d['m_GameObject']['m_PathID']]['m_Name']=='Class150Body']
require(len(lod_groups)==2,'Both car bodies need their prepared detail levels')
require(all(len(d.get('m_LODs',[]))==3 and all(x.get('renderers') for x in d.get('m_LODs',[])) for d in lod_groups),'Prepared detail level renderer references are incomplete')
# AO assets have generated names. Resolve their unchanged renderer identities;
# exact reversed winding/normals are checked by the independent geometry audit.
mesh_filter_names={objects[d['m_GameObject']['m_PathID']]['m_Name'] for i,d in objects.items() if kinds[i]=='MeshFilter' and d['m_Mesh']['m_PathID'] in objects}
# The rebuilt leaves are solid all round. A reversed copy of one would flicker.
rebuilt={f'LOD{lod}_{car}_{leaf}' for lod in range(3) for car in 'AB' for leaf in ('CabDoorLeft','CabDoorRight','CabPartitionDoor','CabCentreEnd','GangwayEnd')}
require(rebuilt.issubset(mesh_filter_names),'Every door needs all three detail levels: '+', '.join(sorted(rebuilt-mesh_filter_names)))
require(not {n+'_inside' for n in rebuilt}&mesh_filter_names,'Solid door leaves must not have reversed copies')
required_shells={f'LOD{lod}_{car}_MainBody_inside' for lod in range(3) for car in ['A','B']}
require(required_shells.issubset(mesh_filter_names),'The body windows need inward-facing glass')
gameobject_names=[d.get('m_Name','') for i,d in objects.items() if kinds[i]=='GameObject']
require(gameobject_names.count('Visible passenger floor')==2,'Both cars need visible floor surfaces')
for name in ('Driver desk','Driver console','Cab wall equipment','Driver seat','Distant cab'):
    require(gameobject_names.count(name)==2,'Both cabs need their '+name.lower())
fitted={f'LOD{lod}_{car}_{part}' for car in 'AB' for lod in range(3) for part in ('DoorFrames','FrontDoorway','RearDoorway')}
fitted|={f'LOD{lod}_{car}_{part}' for car in 'AB' for lod in range(2) for part in ('Vestibules','VestibuleGlazing','RackEnds','CabRoom','CabRoomGlazing')}
fitted|={f'LOD{lod}_B_ToiletDoor' for lod in range(2)}
require(fitted.issubset(gameobject_names),'Missing fitted parts: '+', '.join(sorted(fitted-set(gameobject_names))))
require(gameobject_names.count('ClimbingTrigger')==4,'Both cab ends need two invisible native side ladders')
for d in classes['CabTeleportDestinationProxy']:
    require(d.get('hoverGlow',{}).get('m_PathID',0)!=0,'Driving teleport needs native hover glow')
    require(d.get('roomscaleTeleportPosition',{}).get('m_PathID',0)!=0,'Driving teleport needs roomscale position')
for d in classes['CargoSetup']:
    entries=d.get('Entries') or json.loads(d.get('_json') or '[]')
    if isinstance(entries,dict):entries=entries.get('Entries',[])
    require(any(e.get('CargoId')=='Passengers' for e in entries),'Passenger-compatible cargo entry missing')
audio=[objects[i].get('m_Name') for i in objects if kinds[i]=='AudioClip']
require(not audio,'Proprietary runtime donor audio must not be bundled')
for d in classes['MeshGrabberFilter']:
    name=d.get('MeshName') or d.get('ReplacementName') or d.get('ResourceName')
    require(bool(name),'Mesh grabber has no native resource name')
report={'bundle':str(bundle),'sha256':hashlib.sha256(bundle.read_bytes()).hexdigest(),
 'validation':'PASS' if not errors else 'FAIL','errors':errors,'assemblies':assemblies,
 'types':sorted(types),'variants':sorted(variants),'class_counts':{k:len(v) for k,v in sorted(classes.items())},
 'embedded_audio':audio,'runtimeValidated':False}
(OUTPUT/'bundle-audit.json').write_text(json.dumps(report,indent=2))
(OUTPUT/'bundle-components.json').write_text(json.dumps(classes,indent=2))
print(json.dumps({'validation':report['validation'],'errors':errors,'classes':len(classes),'sha256':report['sha256']},indent=2))
raise SystemExit(bool(errors))
