using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static partial void RegisterMoreGeometry()
        {
            Add("prism_create", "Create an editable solid convex polygon prism. points ordered [[x,z],...] 3..64 local metres without closing duplicate, height metres upward from position (world base anchor), optional Euler rotation, material, name, target model.", true, GeoPrism);
            Add("block_transform", "Move/rotate/scale target block. Supply position (world) or delta (world), rotation (world Euler), or scale (absolute positive local xyz). Each vector is [x,y,z]. Rebuilds the model.", true, GeoTransform);
            Add("block_duplicate", "Copy a standalone target block within its model, optionally name, position or delta (world, default 1m along X), rotation (world Euler), scale (local absolute). Rebuilds the model.", true, GeoDuplicate);
            Add("face_uv", "Edit target block face UVs. Supply scale [u,v] multiplier, rotation degrees CCW about face UV centroid, offset [u,v] texture repeats. Optional fit:true normalizes bounds first. Optional revision guard.", true, GeoUV);
        }

        static object GeoTransform(JObject a) => GeoChangeTransform(a,false);
        static object GeoDuplicate(JObject a) => GeoChangeTransform(a,true);

        static object GeoChangeTransform(JObject a,bool duplicate)
        {
            var block=GeoBlock(a,true);
            var model=block.GetComponentInParent<RaptorModel>();
            var t=block.transform;
            if(a["position"]!=null && a["delta"]!=null)
                throw new ArgumentException("Use position or delta, not both.");
            if(!duplicate && !new[]{"position","delta","rotation","scale"}.Any(key=>a[key]!=null))
                throw new ArgumentException("Supply position, delta, rotation or scale.");
            var position=Vec(a,"position",t.position+Vec(a,"delta",duplicate?Vector3.right:Vector3.zero));
            CheckPatternPoint(position);
            var rotation=a["rotation"]==null?t.rotation:Quaternion.Euler(Vec(a,"rotation",Vector3.zero));
            var scale=Vec(a,"scale",t.localScale);
            if(a["scale"]!=null)for(int i=0;i<3;i++)GeoLength(scale[i],"scale");
            if(duplicate)
            {
                if(t.childCount!=0 || block.GetComponents<Component>().Any(c=>!(c is Transform) && !(c is RaptorMesh)))
                    throw new ArgumentException("Only standalone blocks without extra components or children can be copied.");
                string name=(string)a["name"] ?? block.name;
                if(string.IsNullOrWhiteSpace(name)||name.Contains("/"))throw new ArgumentException("Invalid block name.");
                name=GameObjectUtility.GetUniqueNameForSibling(t.parent,name);
                var copy=UnityEngine.Object.Instantiate(block.gameObject,t.parent,false);
                copy.name=name;
                Undo.RegisterCreatedObjectUndo(copy,"Duplicate RAPTOR block");
                t=copy.transform;
            }
            Undo.RecordObject(t,"Transform RAPTOR block");
            t.SetPositionAndRotation(position,rotation);
            t.localScale=scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            RaptorModelEditor.Rebuild(model);
            return new {target=Id(t.gameObject),name=t.name,model=Id(model.gameObject),
                position=V(t.position),rotation=V(t.eulerAngles),scale=V(t.localScale)};
        }

        static Vector2 GeoPair(JToken token,string name)
        {
            if(token is not JArray pair || pair.Count!=2 ||
                pair.Any(x=>(x.Type!=JTokenType.Integer && x.Type!=JTokenType.Float) ||
                    !float.IsFinite((float)x) || Mathf.Abs((float)x)>10000))
                throw new ArgumentException(name+" must be a pair of numbers between -10000 and 10000.");
            return new Vector2((float)pair[0],(float)pair[1]);
        }

        static object GeoUV(JObject a)
        {
            var block=GeoBlock(a,true);
            var mesh=Adapter.LoadCopy(block);
            var face=GeoFace(mesh,a);
            var scale=a["scale"]==null?Vector2.one:GeoPair(a["scale"],"scale");
            var offset=a["offset"]==null?Vector2.zero:GeoPair(a["offset"],"offset");
            float degrees=(float?)a["rotation"]??0;
            bool fit=(bool?)a["fit"]??false;
            if(!float.IsFinite(degrees)||Mathf.Abs(scale.x)<.0001f||Mathf.Abs(scale.y)<.0001f)
                throw new ArgumentException("Use finite degrees and nonzero UV scale.");
            if(!fit && degrees==0 && scale==Vector2.one && offset==Vector2.zero)
                throw new ArgumentException("Supply a UV adjustment or fit:true.");
            var uv=mesh.GetFaceTextureCoords(face).Select(Adapter.ToUnityUV).ToArray();
            if(uv.Length<3) throw new ArgumentException("Face has no UV polygon.");
            if(fit)
            {
                var min=uv.Aggregate(Vector2.Min);
                var size=uv.Aggregate(Vector2.Max)-min;
                if(size.x<1e-7f || size.y<1e-7f) throw new ArgumentException("Face UV bounds are degenerate.");
                for(int i=0;i<uv.Length;i++) uv[i]=(uv[i]-min)/size;
            }
            var pivot=uv.Aggregate(Vector2.zero,(p,q)=>p+q)/uv.Length;
            float s=Mathf.Sin(degrees*Mathf.Deg2Rad), c=Mathf.Cos(degrees*Mathf.Deg2Rad);
            for(int i=0;i<uv.Length;i++)
            {
                var p=Vector2.Scale(uv[i]-pivot,scale);
                uv[i]=pivot+offset+new Vector2(c*p.x-s*p.y,s*p.x+c*p.y);
            }
            mesh.SetFaceTextureCoords(face,uv.Select(p=>new Sandbox.Vector2(p.x,-p.y)).ToArray());
            return GeoCommit(block,mesh,"Edit face UVs");
        }
    }
}
