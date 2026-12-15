using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // Probe active scene colliders only. Ignore player capsules and triggers at the spawn.
        static bool LevelGround(Vector3 feet, float drop, out RaycastHit hit)
        {
            Scene scene = SceneManager.GetActiveScene();
            var hits = new RaycastHit[64];
            int count = scene.GetPhysicsScene().Raycast(feet + Vector3.up*.4f,Vector3.down,hits,
                drop+.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            hit=default;
            float best=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                if (h.collider.gameObject.scene!=scene || h.collider is CharacterController ||
                    h.normal.y<.65f || h.distance>=best) continue;
                hit=h;
                best=h.distance;
            }
            return best<float.PositiveInfinity;
        }

        static object LevelSpawnInspect(JObject a)
        {
            Physics.SyncTransforms();
            float drop = LevelNumber(a,"maxDrop",3,.01f,1000);
            var markers = LevelFind<RaptorPlayerReference>().Select(m => {
                bool grounded = LevelGround(m.transform.position,drop,out var hit);
                return new {
                    marker=LevelIdentity(m.gameObject), enabled=m.isActiveAndEnabled,
                    spawn=V(m.SpawnPose.position), yaw=m.SpawnPose.rotation.eulerAngles.y,
                    eyeHeight=m.eyeHeight, editorOnly=m.CompareTag("EditorOnly"),
                    ground=grounded ? new { collider=Id(hit.collider.gameObject),point=V(hit.point),
                        normal=V(hit.normal),deltaY=m.transform.position.y-hit.point.y } : null
                };
            }).ToArray();
            return new { count=markers.Length, markers };
        }

        static object LevelSpawnSet(JObject a)
        {
            var markers = LevelFind<RaptorPlayerReference>();
            // RAPTOR Place merges duplicates and unparents existing markers. Avoid doing either silently.
            if (markers.Length>1) throw new InvalidOperationException("Resolve duplicate Player References before moving one.");
            if (markers.Length==1 && (markers[0].transform.parent || PrefabUtility.IsPartOfPrefabInstance(markers[0])))
                throw new InvalidOperationException("Player Reference must be an independent scene root.");
            var pos = LevelPosition(a);
            float yaw = LevelNumber(a,"yaw",markers.Length==0 ? 0 : markers[0].transform.eulerAngles.y,-36000,36000);
            float drop=LevelNumber(a,"maxDrop",3,.01f,1000);
            if (LevelFlag(a,"snapToGround"))
            {
                Physics.SyncTransforms();
                if(!LevelGround(pos,drop,out var hit))
                    throw new InvalidOperationException("No walkable ground below this position. Check built colliders.");
                pos=hit.point;
            }
            if(!RaptorSuitePlayerReference.Place(pos,Quaternion.Euler(0,yaw,0)))
                throw new InvalidOperationException("RAPTOR could not place the marker. Check the editor console.");
            return LevelSpawnInspect(a);
        }

        static object LevelValidate(JObject a)
        {
            Physics.SyncTransforms();
            int limit=LevelLimit(a), count=0;
            var issues=new List<object>();
            void Report(string code,GameObject go,string message)
            {
                count++;
                if (issues.Count<limit)
                    issues.Add(new {code,id=go ? Id(go) : null,path=go ? LevelPath(go.transform) : null,message});
            }
            var markers=LevelFind<RaptorPlayerReference>();
            int active=markers.Count(m=>m.isActiveAndEnabled);
            if(active==0)Report("no_active_reference",null,"No active RAPTOR player spawn marker.");
            if(markers.Length>1)Report("multiple_references",null,"Several RAPTOR player markers exist.");
            foreach(var m in markers.Where(m=>m.isActiveAndEnabled))
                if(!LevelGround(m.transform.position,3,out _))
                    Report("no_spawn_floor",m.gameObject,"No nearby walkable collider below marker. Check the model build.");
            int controllers=LevelFind<CharacterController>().Count(c=>c.enabled && c.gameObject.activeInHierarchy);
            if(controllers>1)Report("multiple_controllers",null,"Multiple enabled character controllers. Check for unintended players or NPCs.");
            if(LevelFind<AudioListener>().Count(l=>l.isActiveAndEnabled)>1)
                Report("multiple_listeners",null,"Multiple active audio listeners.");
            foreach(var t in LevelFind<Transform>())
            {
                var go=t.gameObject;
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go)>0)
                    Report("missing_script",go,"A script reference is missing.");
                var model=go.GetComponent<RaptorModel>();
                if(model)
                {
                    var mesh=go.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if(!mesh || mesh.vertexCount==0)Report("missing_model_output",go,"Model has no generated root mesh. Check its build state.");
                    if(model.generateCollider && !go.GetComponentsInChildren<MeshCollider>(true).Any(c=>c.enabled && c.sharedMesh && !c.isTrigger))
                        Report("missing_collider",go,"Collider generation requested but no enabled solid mesh collider found.");
                }
                var renderer=go.GetComponent<Renderer>();
                if(renderer && renderer.sharedMaterials.Any(m=>!m))
                    Report("missing_material",go,"Renderer has an empty material slot.");
            }
            return new {scene=SceneManager.GetActiveScene().name,controllers,activeMarkers=active,issueCount=count,truncated=count>limit,issues};
        }
    }
}

