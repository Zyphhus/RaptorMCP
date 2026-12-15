// Integration fixture. Requires an explicitly selected empty unsaved scene.
// Leaves the test room visible for inspection. Does not open, close or save scenes.
import assert from 'node:assert/strict';
import {client} from './client.mjs';
const [project,scene]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'),'Pass a project path and unsaved scene key from catalog.');
const mcp=await client();
try {
  const read=async(name,args={})=>{
    const data=await mcp.call(name,{project,args});
    assert.equal(data.context.scene,scene);
    assert.equal(data.context.playing,false);
    return data.result;
  };
  const edit=async(name,args)=> (await mcp.call(name,{project,scene,args})).result;
  assert.equal((await read('level_inspect')).total,0,'Use an empty test scene.');
  const steps=[
    {tool:'room_create',args:{position:[100,0,0],size:[8,3,8],doorWidth:1.3,archHeight:.3}},
    {tool:'block_create',args:{target:'$0.model',position:[102,.5,0]}},
    {tool:'block_transform',args:{target:'$1.target',delta:[.1,0,0]}},
    {tool:'block_duplicate',args:{target:'$1.target',delta:[0,1,0]}},
    {tool:'prism_create',args:{target:'$0.model',position:[97,0,1],points:[[0,0],[1,0],[1,1],[0,1]],height:.6}},
    {tool:'block_create',args:{target:'$0.model',shape:'stairs',steps:8,size:[1,1,2],position:[98,.5,-2]}},
    {tool:'model_rebuild',args:{target:'$0.model'}},
    {tool:'light_create',args:{position:[100,2,0],type:'spot',intensity:4}},
    {tool:'light_edit',args:{target:'$7.light.id',intensity:5}},
  ];
  const result=await edit('batch',{steps});
  assert.equal(result[0].result.blocks.length,6);
  assert.equal(result[6].result.collision,true);
  assert.equal(result[8].result.intensity,5);
  const target=result[1].result.target;
  const g=await read('block_geometry',{target});
  assert.equal(g.faceCount,6);
  const face=g.faces[0].face;
  await edit('face_uv',{target,face,revision:g.revision,fit:true,rotation:15,offset:[.25,0]});
  await assert.rejects(edit('face_extrude',{target,face,revision:g.revision,distance:.15}),/Block changed/);
  const grown=await edit('face_extrude',{target,face,distance:.15});
  assert(grown.faceCount>6);
  const built=await edit('model_rebuild',{target});
  assert(built.collision && built.vertices>0);
  const probe=await read('floor_probe',{position:[100,.1,0]});
  assert(probe.ground && probe.clear);
  const count=(await read('level_inspect',{limit:1})).total;
  await assert.rejects(edit('batch',{steps:[
    {tool:'block_create',args:{position:[110,0,0]}},
    {tool:'block_edit',args:{target:'missingObject',face:0,delta:[1,0,0]}}
  ]}),/Step 1/);
  assert.equal((await read('level_inspect',{limit:1})).total,count);
  console.log('PASS room, linked batch, prism, stairs, light, UV, stale revision, extrusion, collision, rollback',built);
} finally { mcp.close(); }

