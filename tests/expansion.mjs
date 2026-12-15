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
  await test('floor and gap',async()=>{
    const points=[[100,0,-6],[100,0,4],[109,0,4],[109,0,12]];
    await run('hallway_create',{points,width:3,ceiling:false});
    const path=await run('level_walk',{points});
    assert(path.clear,JSON.stringify(path));
    const gap=await run('level_walk',{points:[[130,0,0],[131,0,0]]});
    assert.equal(gap.reason,'missing ground');
    const grid=await run('level_grid',{position:[100,0,0],side:11});
    assert.equal(grid.rows[5][5],'.');
    assert(grid.rows[5].includes('G'));
    console.log(grid.rows.join('\n'));
  });
  await test('block patterns',async()=>{
    const {target}=await run('block_create',{position:[5,0,0],size:[2,2,2]});
    const line=await run('block_array',{target,count:2,delta:[3,0,0]});
    assert.deepEqual(line.items[1].position,[8,0,0]);
    const ring=await run('block_radial',{target,count:4,pivot:[0,0,0]});
    assert(Math.abs(ring.items[2].position[0]+5)<.001);
    const r=await run('block_align',{target,axis:'y',anchor:'min',distance:2});
    assert.deepEqual(r.position,[5,3,0]);
    await run('model_rebuild',{target:r.model});
  });
  await test('lighting',async()=>{
    await batch([edit('light_create',{name:'MCP Test Spot',position:[100,2,0],type:'spot',coneAngle:60}),
      edit('light_settings',{target:'$0.light.id',shadows:'soft',strength:.75,enabled:true,innerAngle:30,bounce:1.25})]);
    const lights=await run('light_inventory',{search:'MCP Test Spot'});
    assert.equal(lights.items[0]?.shadows,'soft',JSON.stringify(lights));
    assert(Math.abs(lights.items[0].innerAngle-30)<.01);
    const bake=await run('light_bake_check');
    assert(bake.activeLights>=1&&!bake.sceneSaved);
  });
  await test('Logic record edits',async()=>{
    const {logicId}=await run('logic_owner_create',{name:'Fixture'});
    const records=await batch([
      edit('logic_variable_add',{logicId,name:'Counter',type:'Number',value:0}),
      edit('logic_timer_add',{logicId,name:'Round',length:5}),
      edit('logic_comment_add',{logicId,text:'Test graph',x:0,y:250}),
      edit('logic_node_add',{logicId,kind:'flow.wait'}),
      edit('logic_variable_edit',{logicId,record:'$0.id',name:'Score',value:25,shown:true}),
      edit('logic_timer_edit',{logicId,record:'$1.id',name:'Duration',length:8,direction:'Up'}),
      edit('logic_comment_edit',{logicId,record:'$2.id',text:'Scoreboard',width:400}),
      edit('logic_node_duplicate',{logicId,node:'$3.id',dx:320,dy:0})]);
    await assert.rejects(run('logic_timer_edit',{logicId,record:records[1].result.id,name:'Invalid',length:-1}));
    const g=await run('logic_inspect',{logicId});
    for(const [i,k] of ['variables','timers','comments'].entries())assert.equal(g[k].items[0].id,records[i].result.id);
    assert.equal(g.nodes.total,2);assert.equal(g.wires.total,0);
    assert.equal(g.variables.items[0].initial.value,25);
    assert.equal(g.timers.items[0].name,'Duration');assert.equal(g.timers.items[0].length,8);
    assert.equal(g.comments.items[0].text,'Scoreboard');
  });
  await run('level_validate');
}finally{m.close();}
