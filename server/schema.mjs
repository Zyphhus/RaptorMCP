// The catalog describes semantics. This table documents shapes and prevents misspelled arguments.
const pages='search offset limit';
const light='position rotation intensity color range coneAngle';
const create='target name position rotation material';
const move='target position rotation scale delta revision';
const fields={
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
  batch:'steps',block_duplicate:'target',block_edit:'target delta',block_geometry:'target',
  block_transform:'target',face_extrude:'target face distance',face_material:'target material',
  face_uv:'target face',floor_probe:'position',light_create:'position',light_edit:'target',
  model_rebuild:'target',prism_create:'points',prop_place:'position path',spawn_set:'position',
  suite_frame:'target',suite_free_spot:'size',suite_model_load:'path',suite_model_output:'target options',
  suite_pick:'origin direction',suite_reparent:'target parent',suite_reparent_check:'target parent',suite_select:'target'
};
const vector=n=>({type:'array',items:{type:'number'},minItems:n,maxItems:n});
function shape(name,key) {
  if(name==='face_uv' && ['scale','offset'].includes(key))return vector(2);
  if(name==='face_uv'&&key==='rotation'||name==='suite_view'&&key==='size')return {type:'number'};
  if(key==='target')return {type:'string',description:'Current GameObject ID from level_inspect or unambiguous path in the active scene.'};
  if(key==='parent')return {type:['string','null']};
  if(key==='points')return {type:'array',items:vector(2),minItems:3,maxItems:64};
  if(key==='options')return {type:'object',properties:Object.fromEntries(['generateCollider','mergeCoplanar','optimizeTopology','singleMeshBake'].map(k=>[k,{type:'boolean'}])),additionalProperties:false};
  if(name==='batch'&&key==='steps')return {type:'array',minItems:1,maxItems:32,items:{type:'object',required:['tool'],properties:{tool:{type:'string'},args:{type:'object',additionalProperties:true}},additionalProperties:false}};
  if('position rotation scale size delta origin direction pivot'.split(' ').includes(key))return vector(3);
  if('steps face vertex offset limit revision tries'.split(' ').includes(key))return {type:'integer'};
  if('fit allFaces ports staticProp snapToGround ceiling orthographic'.split(' ').includes(key))return {type:'boolean'};
  if('doorWidth doorHeight archHeight distance height radius maxDrop intensity range coneAngle thickness yaw step'.split(' ').includes(key))return {type:'number'};
  return {type:'string'};
}
export function parameters(name) {
  if(!Object.hasOwn(fields,name))throw Error('Missing parameter list for '+name);
  const keys=fields[name].split(' ').filter(Boolean);
  return {type:'object',properties:Object.fromEntries(keys.map(k=>[k,shape(name,k)])),required:required[name]?.split(' ')??[],additionalProperties:false};
}
export function validate(schema,value,path='args') {
  const type=Array.isArray(value)?'array':value===null?'null':typeof value;
  if(![schema.type].flat().includes(type) && !(schema.type==='integer'&&Number.isInteger(value)))throw Error(path+' expects '+schema.type);
  if(type==='object') {
    for(const k of schema.required??[])if(!Object.hasOwn(value,k))throw Error('Missing '+path+'.'+k);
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
