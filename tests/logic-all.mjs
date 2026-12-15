// Empty disposable scene. Pass a new Assets/*.asset path to exercise export and placement.
import assert from 'node:assert/strict';
import {client} from './client.mjs';
const [project,scene,path]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const kind='raptor.cap.marker';
  const catalog=await run('logic_capability_catalog',{kind});
  assert.equal(catalog.total,1);
  assert(catalog.items[0].properties.some(p=>p.pin==='priority'&&p.max===100));
  const owner=await run('logic_capability_create',{kind,position:[20,1,0]});
  const {logicId}=owner;
  assert(logicId && !owner.brain);
  const property=(o,pin)=>o.capabilities.find(c=>c.kind===kind).properties.find(p=>p.pin===pin);
  const edit=(pin,value)=>run('logic_capability_edit',{logicId,kind,pin,value});
  assert.equal(property(await edit('priority',30),'priority').current.value,30);
  assert.equal(property(await edit('role','point'),'role').current.value,'point');
  assert.equal(property(await edit('path',true),'path').current.value,true);
  await assert.rejects(edit('priority',101));
  await assert.rejects(edit('path',1));
  await assert.rejects(edit('role','nonsense'));
  assert.equal(property(await run('logic_capabilities',{logicId}),'priority').current.value,30);
  assert.equal(property(await run('logic_capability_edit',{logicId,kind,pin:'path',clear:true}),'path').overridden,false);
  console.log('PASS capability catalog, creation, scalar types, choices and limits');
  const add={logicId,kind:'raptor.cap.use'};
  assert((await run('logic_capability_add',add)).capabilities.some(c=>c.kind===add.kind));
  await assert.rejects(run('logic_capability_add',add));
  const {id:record}=await run('logic_variable_add',{logicId,name:'Score',type:'Number',scope:'Object',value:4});
  await run('logic_variable_edit',{logicId,record,exposed:true});
  const override=(id,value)=>run('logic_exposed_edit',{logicId:id,record,value});
  assert.equal((await override(logicId,8)).exposed[0].current.value,8);
  await assert.rejects(override(logicId,'wrong'));
  console.log('PASS native capability add and exposed variable override');
  if(path){
    const {guid}=await run('blueprint_create',{logicId,path});
    const place={guid,position:[30,2,0]};
    const placed=await run('blueprint_place',place);
    assert.notEqual(placed.logicId,logicId);
    const inspect=()=>run('logic_capabilities',{logicId:placed.logicId});
    assert.equal((await inspect()).blueprint,guid);
    assert.equal((await inspect()).exposed[0].current.value,4);
    assert.equal(property(await inspect(),'priority').current.value,30);
    await assert.rejects(run('logic_capability_edit',{logicId:placed.logicId,kind,pin:'priority',value:45}));
    assert.equal((await override(placed.logicId,10)).exposed[0].current.value,10);
    assert.equal((await run('logic_capabilities',{logicId})).exposed[0].current.value,8);
    const before=await run('level_inspect');
    await assert.rejects(run('batch',{steps:[
      {tool:'blueprint_place',args:place},
      {tool:'logic_capability_add',args:{logicId:'$0.logicId',kind}}
    ]}));
    assert.deepEqual(await run('level_inspect'),before);
    console.log('PASS portable blueprint placement, instance isolation and rollback');
  }
}finally{m.close()}
