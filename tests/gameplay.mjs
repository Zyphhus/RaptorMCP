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
  await test('native movers and controls',async()=>{
    const steps=[
      edit('block_create',{position:[125,1,0],size:[2,2,.3]}),
      edit('door_setup',{target:'$0.target',delta:[2,0,0]}),
      edit('block_create',{position:[140,.25,0],size:[3,.5,3]}),
      edit('elevator_setup',{target:'$2.target',height:4}),
      edit('logic_switch_create',{mover:'$1.logicId',position:[123,1,0],prompt:'Open',seconds:1.2}),
      edit('logic_trigger_create',{mover:'$3.logicId',position:[140,1.5,0],size:[3,2,3],seconds:2})
    ];
    const [,door,,lift,button,trigger]=(await batch(steps)).map(x=>x.result);
    const owners=(await run('logic_list')).graphs.items;
    for(const x of [door,lift,button,trigger])assert.equal(owners.find(o=>o.target===x.target)?.logicId,x.logicId);
    console.log('PASS persistent mover and control IDs');
    assert(door.hulls>=1&&lift.hulls>=1);
    assert.deepEqual(door.delta,[2,0,0]);assert.deepEqual(lift.delta,[0,4,0]);
    await run('mover_edit',{target:lift.target,delta:[0,3,0]});
    const [read,check,...controls]=await query([
      edit('mover_inspect',{target:lift.target}),edit('logic_validate',{}),
      ...[button,trigger].flatMap(({logicId})=>['logic_inspect','logic_compile','logic_references'].map(n=>edit(n,{logicId})))]);
    assert.deepEqual(read.delta,[0,3,0]);
    console.log('issues',JSON.stringify(check.issues).slice(0,300));
    for(const i of [0,3]){
      const [graph,program,refs]=controls.slice(i,i+3);
      console.log('compiler',JSON.stringify(program).slice(0,280),'refs',refs.links.length);
      assert.equal(graph.wires.total,2);assert.equal(program.nodes,4);
      assert.equal(program.problems.length,0);assert.equal(program.disabled.length,0);
      assert.equal(refs.unresolved,0);assert.equal(refs.links.length,2);
      assert(refs.links.every(l=>l.logicId===(i===0?door:lift).logicId));
    }
    assert(!check.issues.items.some(x=>x.severity==='Error'));
    await assert.rejects(run('mover_edit',{target:lift.target,delta:[0,0,0]}));
    await assert.rejects(run('logic_trigger_create',{mover:button.logicId,position:[0,0,0]}));
  });
  const path=process.argv[4];
  if(path)await test('blueprint round trip',async()=>{
    const [source,,, ,dest]=(await batch([
      edit('logic_owner_create',{name:'Source'}),
      edit('logic_node_add',{logicId:'$0.logicId',kind:'event.levelStart'}),
      edit('logic_node_add',{logicId:'$0.logicId',kind:'flow.wait'}),
      edit('logic_connect',{logicId:'$0.logicId',fromNode:'$1.id',fromPin:'out',toNode:'$2.id',toPin:'in'}),
      edit('logic_owner_create',{name:'Copy'})
    ])).map(x=>x.result);
    const args={logicId:source.logicId,path};
    await assert.rejects(batch([edit('blueprint_create',args)]),/Invalid batch/);
    const {guid}=await run('blueprint_create',args);
    console.log('new asset',path,guid);
    if(process.argv[5])writeFileSync(process.argv[5],guid,{flag:'wx'});
    await assert.rejects(run('blueprint_create',args),/occupied/);
    await assert.rejects(run('blueprint_apply',{logicId:source.logicId,guid}));
    const ref={logicId:dest.logicId};
    await run('blueprint_apply',{...ref,guid});
    const [link,original,asset,compiled]=await query([edit('blueprint_instances',ref),edit('blueprint_instances',{logicId:source.logicId}),
      edit('blueprint_inspect',{guid}),edit('logic_compile',ref)]);
    assert.equal(link.items[0].state,'Linked');assert.equal(original.items[0].state,'OneOff');
    assert.equal(asset.nodes.total,2);assert.equal(compiled.problems.length,0);
    await assert.rejects(run('logic_comment_add',{...ref,text:'Protected'}));
    await run('blueprint_detach',{...ref,guid});
    await run('logic_comment_add',{...ref,text:'Independent'});
    const [copy,template]=await query([edit('logic_inspect',ref),edit('blueprint_inspect',{guid})]);
    assert.equal(copy.comments.total,1);assert.equal(template.comments.total,0);
  });
}finally{m.close();}


