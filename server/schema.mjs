// The catalog describes semantics. This table documents shapes and prevents misspelled arguments.
const pages='search offset limit';
const light='position rotation intensity color range coneAngle';
const create='target name position rotation material';
const move='target position rotation scale delta revision';
const graph='target logicId';
const layout='position rooms seed loops style roomSize corridorLength width height thickness ceiling';
const snap='target vertex revision reference referenceVertex referenceRevision axes spacing origin point';
const fields={
  project_backup:'name confirm',project_recover:'name confirm',
  group_create:'members name',group_inspect:'target',group_ungroup:'target',
  block_links:'target',block_linked_copy:'target name position delta revision',block_make_unique:'target revision',
  block_topology:'target revision',edge_dissolve:'target edge revision',block_snap:snap,block_snap_preview:snap,
  suite_shortcuts:pages,
  primitive_create:create+' shape size sides',
  face_grid_cut:'target face cutsX cutsY revision',suite_project:'',suite_api:pages+' kind assembly',
  light_backends:'',entity_inventory:'offset limit',light_bake_start:'confirm',light_bake_cancel:'confirm',
  logic_record_remove:graph+' kind record',logic_node_arity:graph+' node arity',logic_wire_inspect:graph+' wire',
  logic_wire_edit:graph+' wire delay timesToFire',logic_wire_knot:graph+' wire action index x y',
  layout_plan:layout,layout_build:layout+' token material floorMaterial wallMaterial roofMaterial',
  layout_route:layout+' startRoom endRoom',layout_verify:layout+' radius playerHeight',
  play_input:'sequence',play_input_stop:'',play_input_status:'',play_player:'target',play_record:'target seconds',play_report:'',play_stop:'',
  play_logic:'offset limit',play_use:'',play_test:'target sequence settle',play_cancel:'',
  play_check:'minDistance maxDistance minRise maxDrop minJumps minLandings maxBlocked grounded',
  atmosphere_inspect:'',fog_edit:'mode color enabled density start end',ambient_edit:'mode skyColor equatorColor groundColor intensity',
  sun_assign:'target clear',skybox_set:'material clear',
  volume_inventory:pages,volume_create:'name path priority weight enabled',volume_edit:'target path priority weight enabled',volume_profile:'path',
  sun_inventory:pages,sun_create:'name rotation color intensity enabled shadows strength',sun_edit:'target rotation color intensity enabled shadows strength',
  reflection_inventory:pages,reflection_create:'name position size resolution intensity blendDistance boxProjection enabled',reflection_edit:'target size resolution intensity blendDistance boxProjection enabled',
  logic_compile:graph+' ticksPerSecond',logic_references:graph,blueprint_detach:graph+' guid',
  blueprint_create:graph+' path',blueprint_apply:graph+' guid',
  door_setup:'target delta revision',elevator_setup:'target height revision',mover_inspect:'target',mover_edit:'target delta',
  logic_switch_create:'name position size rotation mover seconds prompt range',logic_trigger_create:'name position size rotation mover seconds',
  material_plan:'target mappings',material_apply:'target mappings token',
  material_inspect:'material',material_palette:'target wholeModel offset limit',
  uv_project:'target revision faces axis tileSize origin rotation offset',uv_inspect:'target revision faces resolution',
  surface_preview:'target category revision',surface_paint:'target category revision expectedFaces selection material',
  level_views:'target width height studio',curved_wall:'target position radius thickness height yaw sweep segments material',
  spiral_stairs:'target position radius width height yaw sweep steps material',
  checkpoint_create:'target',checkpoint_list:'',checkpoint_diff:'target checkpoint',checkpoint_restore:'target checkpoint',
  object_bounds:'target',object_gap:'target other',face_measure:'target face revision',
  blueprint_catalog:pages,blueprint_inspect:'guid offset limit',blueprint_instances:'guid logicId target offset limit',
  bridge_create:'target from to width height thickness material wallMaterial',ramp_create:'target from to width material',
  wall_path:'target points height thickness material',
  query_batch:'steps',level_route:'from to spacing margin maxStep maxDrop maxSlope height radius',
  level_walk:'points spacing maxStep maxDrop maxSlope height radius',level_grid:'position side spacing maxStep maxDrop maxSlope height radius',
  block_array:'target revision count delta',block_radial:'target revision count pivot yawStep',block_align:'target revision axis anchor distance',
  light_inventory:pages,light_bake_check:'',light_settings:'target shadows strength enabled innerAngle bounce',
  logic_node_duplicate:graph+' node dx dy',logic_variable_edit:graph+' record name value shown exposed',
  logic_timer_edit:graph+' record name length direction',logic_comment_edit:graph+' record text x y width height',
  hallway_create:'points width height thickness ceiling target material floorMaterial wallMaterial',
  material_usage:'target wholeModel',material_replace:'target wholeModel source material expectedFaces',
  prop_array:'path position step count yawStep scale rotation target staticProp',
  level_preview:'target view position lookAt width height fov studio',
  level_clearance:'points radius height skin includeControllers',level_trace:'from to radius includeControllers',
  block_cut:'target revision point normal keep material',block_detail:'target revision smoothing subdivision',
  edge_split:'target revision edge fraction',face_split:'target revision face vertices',
  face_inset:'target revision face distance steps',edge_bevel:'target revision edge distance segments profile',
  vertex_bevel:'target revision vertex distance',logic_owner_create:'name position displayName target',
  logic_node_add:graph+' kind x y nodeTarget',logic_node_move:graph+' node dx dy',
  logic_node_target:graph+' node nodeTarget',logic_connect:graph+' fromNode fromPin toNode toPin',
  logic_disconnect:graph+' wire',logic_set_input:graph+' node pin type value clear',
  logic_inputs:graph+' node',logic_variable_add:graph+' name type scope value',
  logic_timer_add:graph+' name length direction',logic_comment_add:graph+' text x y width height',
  batch:'steps', block_create:create+' size shape steps doorWidth doorHeight archHeight',
  block_duplicate:move+' name',block_edit:'target revision face vertex delta',
  block_geometry:'target revision offset limit',block_transform:move,
  face_extrude:'target revision face distance',face_material:'target revision face material allFaces',
  face_uv:'target revision face fit scale rotation offset',floor_probe:'position height radius maxDrop',
  level_inspect:'kind '+pages,level_validate:'limit',light_create:light+' target name preset type',
  light_edit:light+' target',light_presets:pages,logic_catalog:'kind ports '+pages,
  logic_inspect:'logicId target offset limit',logic_list:'offset limit',logic_validate:'target logicId offset limit',
  material_catalog:pages,model_rebuild:'target',prism_create:create+' height points',
  prop_catalog:pages,prop_place:'path position rotation target name scale staticProp',
  room_create:'target size position rotation material thickness ceiling doorWidth doorHeight archHeight',
  spawn_inspect:'maxDrop',spawn_set:'position yaw maxDrop snapToGround',
  suite_catalog:pages,suite_frame:'target',suite_free_spot:'size position step tries name',
  suite_model_check:'target',suite_model_load:'path',suite_model_output:'target options',
  suite_modules:'',suite_open:'',suite_pick:'origin direction',suite_reparent:'target parent',
  suite_reparent_check:'target parent',suite_select:'target',suite_state:'',
  suite_view:'pivot rotation size orthographic'
};
const required={
  project_backup:'name confirm',project_recover:'name confirm',
  group_create:'members name',group_inspect:'target',group_ungroup:'target',
  block_links:'target',block_linked_copy:'target',block_make_unique:'target',
  block_topology:'target',edge_dissolve:'target edge',block_snap:'target',block_snap_preview:'target',
  primitive_create:'shape',
  face_grid_cut:'target face cutsX cutsY',light_bake_start:'confirm',light_bake_cancel:'confirm',
  logic_record_remove:'kind record',logic_node_arity:'node arity',logic_wire_inspect:'wire',
  logic_wire_edit:'wire',logic_wire_knot:'wire action index',
  layout_plan:'position',layout_build:'position token',layout_verify:'position',layout_route:'position',
  play_input:'sequence',play_test:'sequence',
  volume_create:'path',volume_edit:'target',volume_profile:'path',sun_edit:'target',reflection_create:'position',reflection_edit:'target',
  blueprint_create:'path',blueprint_apply:'guid',blueprint_detach:'guid',
  door_setup:'target delta',elevator_setup:'target height',mover_inspect:'target',mover_edit:'target delta',
  logic_switch_create:'position mover',logic_trigger_create:'position mover',
  material_plan:'target mappings',material_apply:'target mappings token',
  material_inspect:'material',material_palette:'target',uv_project:'target faces',uv_inspect:'target faces',
  surface_preview:'target category',surface_paint:'target category revision expectedFaces selection material',
  curved_wall:'position',spiral_stairs:'position',checkpoint_create:'target',checkpoint_diff:'target checkpoint',checkpoint_restore:'target checkpoint',
  object_bounds:'target',object_gap:'target other',face_measure:'target face',blueprint_inspect:'guid',
  bridge_create:'from to',ramp_create:'from to',wall_path:'points',query_batch:'steps',level_route:'from to',
  level_walk:'points',level_grid:'position',block_array:'target count delta',block_radial:'target count pivot',block_align:'target axis distance',
  light_settings:'target',logic_node_duplicate:'node',logic_variable_edit:'record',logic_timer_edit:'record',logic_comment_edit:'record',
  hallway_create:'points',material_usage:'target',material_replace:'target source material',
  prop_array:'path position step count',level_clearance:'points',level_trace:'from to',
  block_cut:'target normal',block_detail:'target',edge_split:'target edge',face_split:'target face vertices',
  face_inset:'target face distance',edge_bevel:'target edge distance',vertex_bevel:'target vertex distance',
  logic_node_add:'kind',logic_node_move:'node dx dy',logic_node_target:'node nodeTarget',
  logic_connect:'fromNode fromPin toNode toPin',logic_disconnect:'wire',logic_set_input:'node pin',
  logic_inputs:'node',logic_variable_add:'name type',logic_timer_add:'name length',logic_comment_add:'text',
  batch:'steps',block_duplicate:'target',block_edit:'target delta',block_geometry:'target',
  block_transform:'target',face_extrude:'target face distance',face_material:'target material',
  face_uv:'target face',floor_probe:'position',light_create:'position',light_edit:'target',
  model_rebuild:'target',prism_create:'points',prop_place:'position path',spawn_set:'position',
  suite_frame:'target',suite_free_spot:'size',suite_model_load:'path',suite_model_output:'target options',
  suite_pick:'origin direction',suite_reparent:'target parent',suite_reparent_check:'target parent',suite_select:'target'
};
const vector=n=>({type:'array',items:{type:'number'},minItems:n,maxItems:n});
const expansion={
 "edge_snap": {
  "fields": "target edge revision reference vertices referenceRevision",
  "required": "target edge reference vertices"
 },
 "block_rotate_to": {
  "fields": "target revision reference",
  "required": "target reference"
 },
 "face_plane": {
  "fields": "target revision face",
  "required": "target face"
 },
 "block_align_plane": {
  "fields": "target revision point normal direction",
  "required": "target point normal direction"
 },
 "edge_arch": {
  "fields": "target revision edge segments height direction",
  "required": "target edge height"
 },
 "building_plan": {
  "fields": "position storeys style",
  "required": "position",
  "types": {
   "storeys": "integer"
  }
 },
 "building_build": {
  "fields": "position storeys style token material floorMaterial wallMaterial furnitureMaterial",
  "required": "position token",
  "types": {
   "storeys": "integer"
  }
 },
 "building_verify": {
  "fields": "position storeys style",
  "required": "position",
  "types": {
   "storeys": "integer"
  }
 },
 "furnish_plan": {
  "fields": "position style",
  "required": "position"
 },
 "furnish_build": {
  "fields": "position style token material",
  "required": "position token"
 },
 "face_extract": {
  "fields": "target revision face name detach",
  "required": "target face",
  "types": {
   "detach": "boolean"
  }
 },
 "blueprint_place": {
  "fields": "guid position name",
  "required": "guid position"
 },
 "logic_capability_catalog": {
  "fields": "kind search offset limit",
  "required": ""
 },
 "logic_capabilities": {
  "fields": "logicId target",
  "required": ""
 },
 "logic_capability_create": {
  "fields": "kind position name",
  "required": "kind position"
 },
 "logic_capability_add": {
  "fields": "logicId target kind",
  "required": "kind"
 },
 "logic_capability_edit": {
  "fields": "logicId target kind pin value clear",
  "required": "kind pin"
 },
 "logic_exposed_edit": {
  "fields": "logicId target record value clear",
  "required": "record"
 },
 "face_open": {
  "fields": "target revision face",
  "required": "target face"
 },
 "hole_fill": {
  "fields": "target revision edge",
  "required": "target edge"
 },
 "edge_bridge": {
  "fields": "target revision edge vertices",
  "required": "target edge vertices"
 },
 "edge_collapse": {
  "fields": "target revision edge",
  "required": "target edge"
 },
 "edge_normals": {
  "fields": "target revision edge mode",
  "required": "target edge mode"
 },
 "uv_weld": {
  "fields": "target revision edge face",
  "required": "target edge face"
 },
 "face_hide": {
  "fields": "target revision face",
  "required": "target face"
 },
 "face_unhide_all": {
  "fields": "target revision",
  "required": "target"
 },
 "block_mirror": {
  "fields": "target revision point normal name",
  "required": "target point normal"
 },
 "face_path_extrude": {
  "fields": "target revision face points",
  "required": "target face points"
 },
 "block_origin": {
  "fields": "target revision position vertex reference",
  "required": "target"
 },
 "block_freeze": {
  "fields": "target revision",
  "required": "target"
 },
 "suite_grid": {
  "fields": "",
  "required": ""
 },
 "suite_grid_step": {
  "fields": "action confirm",
  "required": "action confirm"
 },
 "hotspot_catalog": {
  "fields": "guid search offset limit",
  "required": ""
 },
 "hotspot_create": {
  "fields": "name material rows columns confirm",
  "required": "name material rows columns confirm",
  "types": {
   "rows": "integer",
   "columns": "integer"
  }
 },
 "hotspot_fit": {
  "fields": "guid patch target revision face faces",
  "required": "guid patch target",
  "types": {
   "patch": "integer"
  }
 },
 "suite_actions": {
  "fields": "search",
  "required": ""
 },
 "suite_action": {
  "fields": "id confirm acknowledge",
  "required": "id confirm"
 },
 "suite_history": {
  "fields": "action confirm",
  "required": "action confirm"
 },
 "skip_light_volume": {
  "fields": "target enabled",
  "required": "target enabled"
 },
 "entity_box": {
  "fields": "position size name",
  "required": "position"
 },
 "entity_body": {
  "fields": "target body",
  "required": "target body"
 },
 "entity_simulate": {
  "fields": "target steps keep",
  "required": "target"
 },
 "entity_settle": {
  "fields": "target",
  "required": "target"
 },
 "model_export_check": {
  "fields": "target",
  "required": "target"
 },
 "model_export": {
  "fields": "target name confirm",
  "required": "target name confirm"
 },
 "model_save_as": {
  "fields": "target name confirm",
  "required": "target name confirm"
 },
 "scene_snapshot": {
  "fields": "name confirm",
  "required": "name confirm"
 },
 "scene_recover": {
  "fields": "name confirm",
  "required": "name confirm"
 },
 "architecture_plan": {
  "fields": "position storeys footprint basement roofAccess style",
  "required": "position",
  "types": {
   "storeys": "integer",
   "basement": "boolean",
   "roofAccess": "boolean"
  }
 },
 "architecture_build": {
  "fields": "position storeys footprint basement roofAccess style token material floorMaterial wallMaterial furnitureMaterial",
  "required": "position token",
  "types": {
   "storeys": "integer",
   "basement": "boolean",
   "roofAccess": "boolean"
  }
 },
 "architecture_verify": {
  "fields": "position storeys footprint basement roofAccess style",
  "required": "position",
  "types": {
   "storeys": "integer",
   "basement": "boolean",
   "roofAccess": "boolean"
  }
 },
 "play_route": {
  "fields": "target points seconds tolerance stuckSeconds jumpAt autoJump",
  "required": "points",
  "types": {
   "tolerance": "number",
   "stuckSeconds": "number",
   "autoJump": "boolean",
   "jumpAt": "integer"
  }
 },
 "play_route_status": {
  "fields": "",
  "required": ""
 },
 "face_displace": {
  "fields": "target revision face vertex amplitude radius",
  "required": "target revision face vertex amplitude radius",
  "types": {
   "amplitude": "number"
  }
 },
 "face_displace_preview": {
  "fields": "target revision face vertex amplitude radius",
  "required": "target revision face vertex amplitude radius",
  "types": {
   "amplitude": "number"
  }
 },
 "props_plan": {
  "fields": "position path width length count",
  "required": "position path"
 },
 "props_build": {
  "fields": "position path width length count token",
  "required": "position path token"
 },
 "level_cost": {
  "fields": "target limit triangleBudget shadowBudget",
  "required": "",
  "types": {
   "triangleBudget": "integer",
   "shadowBudget": "integer"
  }
 },
 "level_review": {
  "fields": "target width height studio limit triangleBudget shadowBudget",
  "required": "",
  "types": {
   "width": "integer",
   "height": "integer",
   "triangleBudget": "integer",
   "shadowBudget": "integer"
  }
 },
 "level_connections": {
  "fields": "points spacing margin radius height maxDrop maxStep maxSlope",
  "required": "points",
  "types": {}
 },
 "passage_check": {
  "fields": "from to width radius height maxDrop maxStep maxSlope",
  "required": "from to",
  "types": {}
 },
 "history_list": {
  "fields": "offset limit",
  "required": ""
 },
 "history_compare": {
  "fields": "id limit",
  "required": "id"
 },
 "history_capture": {
  "fields": "name",
  "required": "name"
 },
 "history_repeat": {
  "fields": "target action confirm revision",
  "required": "target action confirm"
 },
 "maintenance_plan": {
  "fields": "",
  "required": ""
 },
 "maintenance_run": {
  "fields": "action token confirm acknowledge",
  "required": "action token confirm acknowledge"
 },
 "render_preview_state": {
  "fields": "",
  "required": ""
 },
 "hotspot_tile_plan": {
  "types":{"patch":"integer"},
  "fields": "guid patch name",
  "required": "guid patch name"
 },
 "hotspot_tile_build": {
  "types":{"patch":"integer"},
  "fields": "guid patch name token confirm",
  "required": "guid patch name token confirm"
 }
};
for(const [name,t] of Object.entries(expansion)){ fields[name]=t.fields; if(t.required)required[name]=t.required; }
function shape(name,key) {
  const special=expansion[name]?.types?.[key];
  if(special)return {type:special};
  if(name==='entity_simulate'&&key==='keep')return {type:'boolean'};
  if(key==='members')return {type:'array',minItems:2,maxItems:64,items:{type:'string'}};
  if(['referenceVertex','referenceRevision'].includes(key))return {type:'integer'};
  if(['sides','arity','index','timesToFire','cutsX','cutsY'].includes(key))return {type:'integer'};
  if(key==='delay')return {type:'number'};
  if(key==='confirm')return {type:'boolean'};
  if(['rooms','seed','loops','startRoom','endRoom'].includes(key))return {type:'integer'};
  if(['roomSize','corridorLength','playerHeight'].includes(key))return {type:'number'};
  if(key==='sequence')return {type:'array',minItems:1,maxItems:32,items:{type:'object',required:['seconds','keys'],properties:{seconds:{type:'number'},keys:{type:'array',items:{type:'string'},minItems:0,maxItems:8}},additionalProperties:false}};
  if(['settle','minDistance','maxDistance','minRise','maxBlocked'].includes(key))return {type:'number'};
  if(['minJumps','minLandings'].includes(key))return {type:'integer'};
  if(key==='grounded')return {type:'boolean'};
  if(['density','start','end','blendDistance','priority','weight'].includes(key))return {type:'number'};
  if(key==='boxProjection')return {type:'boolean'};
  if(['ticksPerSecond','seconds'].includes(key))return {type:'number'};
  if(key==='mappings')return {type:'array',minItems:1,maxItems:16,items:{type:'object',required:['source','material'],
    properties:{source:{type:'string'},material:{type:'string'}},additionalProperties:false}};
  if(key==='faces')return {type:'array',items:{type:'integer'},minItems:1,maxItems:128};
  if(key==='tileSize')return {type:'number'};
  if(key==='resolution')return {type:'integer'};
  if(name==='uv_project'&&key==='rotation')return {type:'number'};
  if(name==='uv_project'&&key==='offset')return vector(2);
  if(key==='value')return {type:['string','number','boolean']};
  if(['enabled','shown','exposed'].includes(key))return {type:'boolean'};
  if(key==='side')return {type:'integer'};
  if(['sweep','margin','spacing','maxStep','maxSlope','strength','innerAngle','bounce'].includes(key))return {type:'number'};
  if(key==='direction'&&name.startsWith('logic_timer_'))return {type:'string'};
  if(key==='edge'||key==='vertices')return {type:'array',items:{type:'integer'},minItems:2,maxItems:2};
  if(key==='points'&&name!=='prism_create')return {type:'array',items:vector(3),minItems:2,maxItems:['hallway_create','wall_path'].includes(name)?17:128};
  if(['level_preview','level_views'].includes(name)&&['width','height'].includes(key))return {type:'integer'};
  if(key==='step'&&name==='prop_array')return vector(3);
  if(['from','to','point','normal','lookAt'].includes(key))return vector(3);
  if(['segments','subdivision','expectedFaces','count'].includes(key))return {type:'integer'};
  if(['width','length','fov','yawStep','smoothing','fraction','profile','x','y','dx','dy','skin'].includes(key))return {type:'number'};
  if(['clear','studio','wholeModel','includeControllers'].includes(key))return {type:'boolean'};
  if(name==='face_uv' && ['scale','offset'].includes(key))return vector(2);
  if(name==='face_uv'&&key==='rotation'||name==='suite_view'&&key==='size')return {type:'number'};
  if(key==='target')return {type:'string',description:'Current GameObject ID from level_inspect or unambiguous path in the active scene.'};
  if(key==='parent')return {type:['string','null']};
  if(key==='points')return {type:'array',items:vector(2),minItems:3,maxItems:64};
  if(key==='options')return {type:'object',properties:Object.fromEntries(['generateCollider','mergeCoplanar','optimizeTopology','singleMeshBake'].map(k=>[k,{type:'boolean'}])),additionalProperties:false};
  if(['batch','query_batch'].includes(name)&&key==='steps')return {type:'array',minItems:1,maxItems:name==='batch'?32:12,items:{type:'object',required:['tool'],properties:{tool:{type:'string'},args:{type:'object',additionalProperties:true}},additionalProperties:false}};
  if('position rotation scale size delta origin direction pivot'.split(' ').includes(key))return vector(3);
  if('steps face vertex offset limit revision tries'.split(' ').includes(key))return {type:'integer'};
  if('fit allFaces ports staticProp snapToGround ceiling orthographic'.split(' ').includes(key))return {type:'boolean'};
  if('doorWidth doorHeight archHeight distance height radius maxDrop intensity range coneAngle thickness yaw step'.split(' ').includes(key))return {type:'number'};
  return {type:'string'};
}
export function parameters(name) {
  if(!Object.hasOwn(fields,name))throw Error('Missing parameter list for '+name);
  const keys=fields[name].split(' ').filter(Boolean);
  const schema={type:'object',properties:Object.fromEntries(keys.map(k=>[k,shape(name,k)])),required:required[name]?.split(' ')??[],additionalProperties:false};
  if(keys.includes('logicId') && keys.includes('target')){
    if(['logic_validate','blueprint_instances'].includes(name))schema.not={required:['target','logicId']};
    else schema.oneOf=[{required:['target']},{required:['logicId']}];
  }
  return schema;
}
export function validate(schema,value,path='args') {
  const type=Array.isArray(value)?'array':value===null?'null':typeof value;
  if(type==='number'&&!Number.isFinite(value))throw Error(path+' expects a finite number');
  if(![schema.type].flat().includes(type) && !(schema.type==='integer'&&Number.isSafeInteger(value)))throw Error(path+' expects '+schema.type);
  // Fixed numeric parameters are Unity Single or Int32. Logic's union values may be doubles.
  if(schema.type==='number'&&!Number.isFinite(Math.fround(value)))throw Error(path+' exceeds finite Unity float range');
  if(schema.type==='integer'&&(value< -2147483648||value>2147483647))throw Error(path+' exceeds Unity integer range');
  if(type==='object') {
    for(const k of schema.required??[])if(!Object.hasOwn(value,k))throw Error('Missing '+path+'.'+k);
    const contains=rule=>rule.required.every(key=>Object.hasOwn(value,key));
    if(schema.oneOf && schema.oneOf.filter(contains).length!==1)throw Error(path+' requires exactly one of target and logicId');
    if(schema.not && contains(schema.not))throw Error(path+' cannot combine target and logicId');
    for(const [k,v] of Object.entries(value)){
      if(schema.properties && Object.hasOwn(schema.properties,k))validate(schema.properties[k],v,path+'.'+k);
      else if(!schema.additionalProperties)throw Error('Unknown field '+path+'.'+k);
    }
  }
  if(type==='array'){
    if(value.length<schema.minItems||value.length>schema.maxItems)throw Error('Invalid size for '+path);
    value.forEach((v,i)=>validate(schema.items,v,path+'['+i+']'));
  }
}
