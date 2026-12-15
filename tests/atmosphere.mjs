import {writeFileSync} from 'node:fs';
import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
const edit=(tool,args)=>({tool,args});
const batch=steps=>run('batch',{steps});
async function test(label,f){
  try{await f(); console.log('PASS',label);}
  catch(e){console.error('FAIL',label,e.message.slice(0,450));process.exitCode=1;}
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const query=async steps=>(await run('query_batch',{steps})).map(x=>x.result);
  const [path,sky]=process.argv.slice(4);
  assert(path&&sky,'Supply a VolumeProfile asset and a Skybox material');
  await test('fog rollback',async()=>{
    const original=await run('atmosphere_inspect');
    await assert.rejects(batch([edit('fog_edit',{mode:'linear',enabled:true,start:2,end:50,color:'#ABCDEF'}),
      edit('ambient_edit',{mode:'invalid'})]),/trilight/);
    assert.deepEqual(await run('atmosphere_inspect'),original);
  });
  await test('atmosphere and sun',async()=>{
    const [sun]=(await batch([
      edit('sun_create',{name:'QA Sun',rotation:[45,90,0],color:'#FFEEDD',intensity:1.5}),
      edit('sun_edit',{target:'$0.light.id',intensity:2,shadows:'hard',strength:.625}),
      edit('sun_assign',{target:'$0.light.id'}),
      edit('fog_edit',{enabled:true,mode:'linear',start:3,end:47,color:'#ABCDEF'}),
      edit('ambient_edit',{mode:'trilight',skyColor:'#AABBCC',equatorColor:'#809090',groundColor:'#303030'}),
      edit('skybox_set',{material:sky})
    ])).map(x=>x.result);
    const [state,lights]=await query([edit('atmosphere_inspect',{}),edit('sun_inventory',{search:'QA Sun'})]);
    console.log('atmosphere',JSON.stringify(state).slice(0,460));
    assert.equal(state.sun,sun.light.id);assert.equal(state.skybox.path,sky);
    assert.equal(state.fog.end,47);assert.equal(state.fog.enabled,true);assert.equal(state.fog.color,'#ABCDEF');
    assert.equal(state.ambient.mode,'trilight');assert.equal(state.ambient.skyColor,'#AABBCC');
    const item=lights.items[0];assert.equal(item.light.id,sun.light.id);
    assert.equal(item.intensity,2);assert.equal(item.shadows,'hard');assert.equal(item.strength,.625);
    assert(Math.abs(item.direction[1]+.7071)<.001);
    await assert.rejects(run('fog_edit',{mode:'linear',start:55,end:2}));
    await assert.rejects(run('skybox_set',{clear:true,material:sky}));
    const clear=await batch([edit('skybox_set',{clear:true}),edit('sun_assign',{clear:true})]);
    console.log("sun after clearing",clear[1].result.sun,"effective",clear[1].result.effectiveSun);
    assert.equal(clear[1].result.skybox,null);assert.equal(clear[1].result.sun,null);
    const verify=await run('sun_inventory',{search:'QA Sun'});
    assert.equal(verify.items[0].assignedSun,false);assert.equal(verify.items[0].enabled,true);
  });
  await test('reflections and volumes',async()=>{
    const actions=await batch([
      edit('reflection_create',{name:'Fixture Probe',position:[120,2,0],size:[8,4,8],resolution:128,blendDistance:1}),
      edit('reflection_edit',{target:'$0.target',boxProjection:true,intensity:1.5,resolution:256}),
      edit('volume_create',{name:'Test Volume',path,priority:5,weight:.8}),
      edit('volume_edit',{target:'$2.target',weight:.5,enabled:false,priority:-2})]);
    const [probes,volumes,profile]=await query([edit('reflection_inventory',{search:'Fixture Probe'}),
      edit('volume_inventory',{search:'Test Volume'}),edit('volume_profile',{path})]);
    const p=probes.items[0],v=volumes.items[0];
    assert.equal(p.mode,'Baked');assert.equal(p.resolution,256);assert.equal(p.intensity,1.5);assert(p.boxProjection);
    assert.equal(v.weight,.5);assert.equal(v.enabled,false);assert.equal(v.priority,-2);assert(profile.items.length);
    await assert.rejects(run('reflection_edit',{target:actions[0].result.target,resolution:123}));
    await assert.rejects(run('volume_edit',{target:v.target,weight:1.1}));
  });
}finally{m.close();}
