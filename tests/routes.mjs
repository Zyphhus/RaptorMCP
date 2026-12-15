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
  const query=async steps=>(await run('query_batch',{steps})).map(r=>r.result);
  await test('structures',async()=>{
    const [bridge,ramp,wall]=await batch([
      edit('bridge_create',{from:[100,2,0],to:[100,2,8],width:3}),
      edit('ramp_create',{from:[100,0,-6],to:[100,2,0],width:3}),
      edit('wall_path',{points:[[110,0,0],[110,0,5],[115,0,5]]})]);
    assert.equal(bridge.result.blocks.length,3);
    assert.equal(wall.result.blocks.length,2);
    assert(Math.abs(ramp.result.slope-18.435)<.01);
    const [deck,floor,ray]=await query([
      edit('level_walk',{points:[[100,2,1],[100,2,7]]}),
      edit('floor_probe',{position:[100,1,-3]}),
      edit('level_trace',{from:[108,1,2],to:[112,1,2]})]);
    assert(deck.clear,JSON.stringify(deck));assert(floor.ground&&Math.abs(floor.point[1]-1)<.01,JSON.stringify(floor));
    assert.equal(ray.clear,false);
  });
  await test('measurements',async()=>{
    const boxes=await batch([0,5].map(x=>edit('block_create',{position:[x,0,0],size:[2,2,2]})));
    const [target,other]=boxes.map(b=>b.result.target);
    const face=(await run('block_geometry',{target})).faces[0].face;
    const [bounds,gap,metrics]=await query([edit('object_bounds',{target}),edit('object_gap',{target,other}),edit('face_measure',{target,face})]);
    assert.deepEqual(bounds.size,[2,2,2]);assert.equal(gap.distance,3);
    assert.equal(metrics.area,4);assert.equal(metrics.perimeter,8);
  });
  await test('detour and no route',async()=>{
    await batch([edit('block_create',{position:[40,-.5,0],size:[10,1,10]}),
      edit('wall_path',{points:[[40,0,-1],[40,0,1]]})]);
    const path={from:[37,0,0],to:[43,0,0]};
    const [route,blocked]=await query([edit('level_route',path),edit('level_route',{...path,margin:0})]);
    console.log(route.rows.join('\n'));
    assert(route.found&&route.distance>6);assert(!blocked.found);
    assert((await run('level_walk',{points:route.points})).clear);
    await assert.rejects(query([edit('block_create',{})]),/Invalid query_batch/);
    await assert.rejects(query([edit('query_batch',{steps:[]})]),/Invalid query_batch/);
  });
  await test('blueprints',async()=>{
    const assets=await run('blueprint_catalog');
    assert(Array.isArray(assets.items));
    const guid=process.argv[4]||assets.items[0]?.guid;
    if(guid){
      assert(assets.items.some(a=>a.guid===guid));
      assert.equal((await run('blueprint_inspect',{guid})).guid,guid);
      console.log('PASS blueprint asset inspection');
    }
    const {logicId}=await run('logic_owner_create',{name:'Standalone'});
    assert.equal((await run('blueprint_instances',{logicId})).items[0].state,'OneOff');
  });
  await run('level_validate');
}finally{m.close();}
