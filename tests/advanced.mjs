// Use an empty, disposable unsaved scene. No save, close or delete operations.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
import {writeFileSync} from 'node:fs';
const [project,scene,previewPath,material,other,prop]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'),'Pass project and scratch scene key');
const m=await client(), errors=[];
async function run(name,args={}) {
  const change=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(change?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
async function test(label,fn){
  try{const v=await fn();console.log('PASS',label,JSON.stringify(v)?.slice(0,185));return v;}
  catch(e){errors.push(label);console.log('FAIL',label,e.message.slice(0,340));}
}
const edit=(tool,args)=>({tool,args});
const batch=steps=>run('batch',{steps});
try {
  assert.equal((await run('level_inspect')).total,0);
  const path=[[100,0,-6],[100,0,4],[109,0,4],[109,0,12]];
  const corridor=await test('hallway_create',()=>run('hallway_create',{points:path,width:3,ceiling:false,...(material?{material}:{})}));
  if(corridor) {
    const target=corridor.model;
    await test('level_clearance',async()=>{
      const result=await run('level_clearance',{points:path});
      assert(result.clear,JSON.stringify(result));return result;
    });
    await test('level_trace',async()=>{
      const result=await run('level_trace',{from:[100,1,0],to:[105,1,0]});
      assert.equal(result.clear,false);return result;
    });
    const usage=await test('material_usage',()=>run('material_usage',{target}));
    if(material&&other&&usage)await test('material_replace',async()=>{
      const result=await run('material_replace',{target,source:material,material:other,expectedFaces:54});
      assert.equal(result.faces,54);return result;
    });
    if(prop)await test('prop_array',()=>run('prop_array',{path:prop,position:[120,0,-5],step:[0,0,1],count:3}));
    await test('level_preview',async()=>{
      const output=await m.request('tools/call',{name:'level_preview',arguments:{project,args:{target,width:880,height:540}}});
      assert.equal(output.content[1]?.mimeType,'image/png',output.content[0].text);
      const png=Buffer.from(output.content[1].data,'base64');
      assert.equal(png.readUInt32BE(16),880);
      if(previewPath)writeFileSync(previewPath,png);
      return png.length;
    });
  }
  const boxes=await batch(Array.from({length:8},(_,i)=>edit('block_create',{
    position:[120+3*i,1,0],size:[2,2,2],...(i?{target:'$0.model'}:{})})));
  const g=await run('block_geometry',{target:boxes[0].result.target});
  const {face,vertices}=g.faces[0], edge=vertices.slice(0,2);
  for(const [i,[tool,params]] of [
    ['block_cut',{normal:[1,0,0],keep:'split'}],['edge_split',{edge,fraction:.5}],
    ['face_split',{face,vertices:[vertices[0],vertices[2]]}],
    ['face_inset',{face,distance:.1}],['edge_bevel',{edge,distance:.1,segments:2}],
    ['vertex_bevel',{vertex:vertices[0],distance:.1}],['block_detail',{subdivision:1,smoothing:45}],
    ['block_cut',{normal:[1,0,0],keep:'both'}]
  ].entries())await test(tool,()=>run(tool,{target:boxes[i].result.target,...params}));
  await test('rebuild',()=>run('model_rebuild',{target:boxes[0].result.model}));
  const graph=await test('logic chain',()=>batch([
    edit('logic_owner_create',{name:'MCP Test Brain'}),
    edit('logic_node_add',{logicId:'$0.logicId',kind:'event.levelStart'}),
    edit('logic_node_add',{logicId:'$0.logicId',kind:'flow.wait',x:330}),
    edit('logic_connect',{logicId:'$0.logicId',fromNode:'$1.id',fromPin:'out',toNode:'$2.id',toPin:'in'}),
    edit('logic_set_input',{logicId:'$0.logicId',node:'$2.id',pin:'seconds',type:'Number',value:2}),
    edit('logic_node_move',{logicId:'$0.logicId',node:'$2.id',dx:50,dy:0})
  ]));
  if(graph) {
    const logicId=graph[0].result.logicId;
    await test('logic_inputs',async()=>{
      const row=await run('logic_inputs',{logicId,node:graph[2].result.id});
      assert.equal(row.pins.find(p=>p.id==='seconds').currentOverride.value,2);
      return row;
    });
    await test('logic_inspect',async()=>{
      const row=await run('logic_inspect',{logicId});assert.equal(row.wires.total,1);return row;
    });
    await test('logic_validate',async()=>{
      const result=await run('logic_validate',{logicId});
      assert(!result.issues.items.some(i=>i.severity==='Error'),JSON.stringify(result));return result;
    });
    await test('logic objects',()=>batch([
      edit('logic_variable_add',{logicId,name:'Counter',type:'Number',value:0}),
      edit('logic_timer_add',{logicId,name:'Round',length:5}),
      edit('logic_comment_add',{logicId,text:'Test graph',x:0,y:250}),
      edit('logic_node_add',{logicId,kind:'var.get'}),
      edit('logic_node_target',{logicId,node:'$3.id',nodeTarget:'$0.id'})
    ]));
    await test('logic_disconnect',()=>run('logic_disconnect',{logicId,wire:graph[3].result.id}));
  }
} finally {m.close();}
if(errors.length) throw Error(errors.join(', '));

