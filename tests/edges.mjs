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
async function test(label,f){
  try{await f(); console.log('PASS',label);}
  catch(e){console.error('FAIL',label,e.message.slice(0,450));process.exitCode=1;}
}
try{
  assert.equal((await run('level_inspect')).total,0);

  const [material,source]=process.argv.slice(4);
  const {target}=await run('block_create',{position:[100,-.5,0],size:[30,1,10],material:source});
  await test('package material lookup and replacement',async()=>{
    const args={target,source,material,expectedFaces:6};
    await assert.rejects(run('material_replace',{...args,expectedFaces:5}),/count/i);
    assert.equal((await run('material_replace',args)).faces,6);
    assert.equal((await run('material_palette',{target})).items[0].path,material);
  });
  await test('long flat route round trip',async()=>{
    for(const [a,b] of [[90,110],[110,90],[93.5,106.5],[94,106]]){
      const route=await run('level_route',{from:[a,0,0],to:[b,0,0],spacing:.1,margin:0});
      assert(route.found);assert(Math.abs(route.distance-Math.abs(b-a))<.001);
      assert(route.points.length<=128);
      assert.equal(route.points[0][0],a);assert.equal(route.points.at(-1)[0],b);
      assert((await run('level_walk',{points:route.points})).clear);
    }
  });
}finally{m.close()}
