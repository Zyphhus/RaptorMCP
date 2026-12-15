using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterProps14()
        {
            const string hint=" Supply a static mesh prefab or imported model path and position at floor centre. Width across X (4..30), length along Z (3..30), count 1..32. Keeps a 1.4 m Z aisle. Assumes local +Z faces forward. Supports box and mesh colliders.";
            Add("props_plan","Preview inward-facing linked props along a zone's sides. Check floor samples, existing obstacles and fit."+hint,false,a=>RoomProps14(a,false));
            Add("props_build","Repeat props_plan specification with token to place linked instances. Reject changed or insufficient layouts."+hint,true,a=>RoomProps14(a,true));
        }

        // Compute an envelope in the prefab root's parent frame, retaining nested
        // transforms, asset scale, pivot offsets and imported orientation.
        static Bounds Template14(GameObject root)
        {
            if(!PrefabUtility.IsPartOfPrefabAsset(root) || !root.activeSelf ||
                root.GetComponentsInChildren<Rigidbody>(true).Length>0 ||
                root.GetComponentsInChildren<Animator>(true).Length>0 ||
                root.GetComponentsInChildren<LODGroup>(true).Length>0)
                throw new ArgumentException("Use an active, nonanimated static mesh asset without rigidbodies or LOD groups.");
            var renderers=root.GetComponentsInChildren<Renderer>(true);
            var colliders=root.GetComponentsInChildren<Collider>(true);
            if(renderers.Length==0||renderers.Length+colliders.Length>256)
                throw new ArgumentException("Expected visible mesh geometry with up to 256 renderers and colliders.");
            Bounds? envelope=null;
            void Include(Transform child,Bounds box)
            {
                var matrix=child.localToWorldMatrix;
                for(int i=0;i<8;i++){
                    var sign=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    var corner=matrix.MultiplyPoint3x4(box.center+Vector3.Scale(sign,box.extents))-root.transform.position;
                    CheckPatternPoint(corner);
                    var value=envelope??new Bounds(corner,Vector3.zero);
                    value.Encapsulate(corner);
                    envelope=value;
                }
            }
            foreach(var r in renderers)
            {
                if(!(r is MeshRenderer) || !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !r.enabled)
                    throw new ArgumentException("Use enabled mesh renderers.");
                Include(r.transform,filter.sharedMesh.bounds);
            }
            foreach(var c in colliders)
            {
                if(!c.enabled||c.isTrigger)continue;
                if(c is BoxCollider b)Include(c.transform,new Bounds(b.center,b.size));
                else if(c is MeshCollider m && m.sharedMesh)Include(c.transform,m.sharedMesh.bounds);
                else throw new ArgumentException("Expected BoxCollider or MeshCollider.");
            }
            var bounds=envelope.Value;
            if(!(bounds.size.x>=.05f && bounds.size.y>=.05f && bounds.size.z>=.05f && bounds.size.y<=10f))
                throw new ArgumentException("Use three-dimensional props at least 5 cm thick and no taller than 10 m.");
            return bounds;
        }

        static object RoomProps14(JObject a,bool apply)
        {
            var p=LevelPosition(a);
            CheckPatternPoint(p);
            float width=LevelNumber(a,"width",7,4,30),length=LevelNumber(a,"length",8,3,30);
            int count=a["count"]==null?4:GeoInteger(a["count"],"count",1,32);
            string path=(string)a["path"];
            var prefab=LevelAsset<GameObject>(path);
            var bounds=Template14(prefab);
            var size=new Vector3(bounds.size.z,bounds.size.y,bounds.size.x);
            var scene=SceneManager.GetActiveScene();
            Physics.SyncTransforms();
            var visual=LevelFind<Renderer>().Where(r=>r.enabled && r.gameObject.activeInHierarchy &&
                (r is MeshRenderer || r is SkinnedMeshRenderer) && !r.GetComponents<Collider>().Any(c=>c.enabled&&!c.isTrigger))
                .Select(r=>r.bounds).ToArray();
            bool Free(Vector3 foot,Vector3 volume)
            {
                var probe=new Bounds(foot+Vector3.up*(volume.y*.5f+.008f),volume-Vector3.up*.016f);
                return !visual.Any(b=>b.Intersects(probe)) &&
                    !Physics.OverlapBox(probe.center,probe.extents,Quaternion.identity,~0,QueryTriggerInteraction.Ignore)
                       .Any(c=>c.gameObject.scene==scene);
            }
            bool Aisle()
            {
                if(!Free(p,new Vector3(1.4f,1.9f,length-.1f)))return false;
                int samples=Mathf.CeilToInt(length/.3f);
                for(int i=0;i<=samples;i++)for(int s=-1;s<=1;s++)
                    if(!BuildingSupport(p+new Vector3(.55f*s,0,(length-.2f)*(i/(float)samples-.5f))))return false;
                return true;
            }
            bool aisle=Aisle();
            var specification=new {position=V(p),width,length,path,count};
            var placements=new List<(Vector3 foot,Vector3 position,Vector3 rotation)>();
            int unsupported=0,occupied=0;
            float side=(width-size.x)*.5f-.2f;
            if(aisle && side-size.x*.5f>=.85f && length>=size.z+.4f)
            {
                float span=length-.4f-size.z;
                int slots=1+Mathf.FloorToInt(span/(size.z+.25f));
                for(int i=0;i<slots && placements.Count<count;i++)
                for(int sign=-1;sign<=1 && placements.Count<count;sign+=2)
                {
                    // Spread primary slots across the room, then try fallback slots near obstacles.
                    int slot=i%2==0?i/2:slots-1-i/2;
                    var foot=p+new Vector3(sign*side,0,slots==1?0:span*(slot/(float)(slots-1)-.5f));
                    var clearance=size+new Vector3(.2f,.05f,.2f);
                    if(!Free(foot,clearance)){occupied++;continue;}
                    bool supported=BuildingSupport(foot);
                    for(int j=0;j<4 && supported;j++)
                        supported=BuildingSupport(foot+new Vector3(((j&1)==0?-1:1)*size.x*.47f,0,((j&2)==0?-1:1)*size.z*.47f));
                    if(!supported){unsupported++;continue;}
                    var turn=Quaternion.Euler(0,-90*sign,0);
                    var position=foot+Vector3.up*size.y*.5f-turn*bounds.center;
                    CheckPatternPoint(position);
                    placements.Add((foot,position,(turn*prefab.transform.rotation).eulerAngles));
                }
            }
            var items=placements.Select(x=>new{foot=V(x.foot),position=V(x.position),rotation=V(x.rotation)}).ToArray();
            string token=Hash128.Compute(JsonConvert.SerializeObject(new {specification,items,
                asset=AssetDatabase.GetAssetDependencyHash(path).ToString(),scene=SceneKey(scene),handle=scene.handle.ToString()})).ToString();
            bool clear=aisle && items.Length==count;
            if(!apply)return new {specification,clear,token,items,size=V(size),aisle,occupied,unsupported};
            if(!clear || token!=(string)a["token"])throw new InvalidOperationException("Insufficient space, unsupported floor or changed plan. Run props_plan again.");
            var instances=new List<object>();
            foreach(var x in placements)
            {
                var instance=LevelPlaceProp(JObject.FromObject(new{path,position=V(x.position),rotation=V(x.rotation)}));
                var go=Target(new JObject{["target"]=JObject.FromObject(instance)["id"]});
                var expected=new Bounds(x.foot+Vector3.up*size.y*.5f,size+Vector3.one*.01f);
                Physics.SyncTransforms();
                var actual=go.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).Select(r=>r.bounds)
                    .Concat(go.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger).Select(c=>c.bounds)).ToArray();
                if(actual.Length==0 || actual.Any(b=>!expected.Contains(b.min)||!expected.Contains(b.max)))
                    throw new InvalidOperationException("Instance changed outside the preview bounds.");
                instances.Add(instance);
            }
            if(!Aisle())throw new InvalidOperationException("Placement obstructed the aisle.");
            return new {instances,count,aisle=true};
        }
    }
}
