import assert from 'node:assert/strict';
import {client} from './client.mjs';
const mcp=await client();
try {
  const project=process.argv[2];
  const {context,tools}=await mcp.call('catalog',{project});
  console.log(context);
  assert.deepEqual(tools.map(t=>t.name).sort(),mcp.tools.map(t=>t.name).filter(n=>!['catalog','projects','project_backup','project_recover'].includes(n)).sort());
  for (const name of ['level_inspect','level_validate','spawn_inspect','suite_state','suite_modules',
      'level_cost','history_list','maintenance_plan','render_preview_state','suite_catalog','suite_actions','suite_grid','hotspot_catalog','logic_capability_catalog','suite_api','suite_shortcuts','suite_project','light_backends','entity_inventory','logic_list','logic_catalog','logic_validate','light_presets','prop_catalog','material_catalog']) {
    const record=await mcp.call(name,{project:context.project,args:mcp.tools.find(t=>t.name===name).inputSchema.properties.args.properties.limit?{limit:2}:{}});
    assert.equal(record.context.scene,context.scene);
    assert.ok(record.result);
    console.log('PASS',name);
  }
  await assert.rejects(mcp.call('block_create',{}),/project and scene/);
  await assert.rejects(mcp.call('block_create',{project:context.project,scene:'invalid/guard-test'}),/Active scene changed/);
  console.log('PASS missing target and stale scene guards');
} finally { mcp.close(); }



