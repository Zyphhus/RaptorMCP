using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterSurfacePaint()
        {
            Add("surface_preview","Find faces of one editable block by world normal. category floor (+Y), ceiling (-Y) or wall (horizontal normal) uses a 5 degree tolerance. slope covers the remaining inclined faces in either direction. Returns count, face IDs, materials, revision and selection token.",false,a=>SurfacePaint(a,false));
            Add("surface_paint","Paint the matching faces of one block. Supply target, category, material asset path and the latest surface_preview revision, selection and count as expectedFaces. Rejects stale selections. Preserves other faces.",true,a=>SurfacePaint(a,true));
        }

        static string SurfaceCategory(Vector3 normal)
        {
            const float tolerance=5f*Mathf.Deg2Rad;
            if(normal.y>=Mathf.Cos(tolerance))return "floor";
            if(normal.y<=-Mathf.Cos(tolerance))return "ceiling";
            if(Mathf.Abs(normal.y)<=Mathf.Sin(tolerance))return "wall";
            return "slope";
        }

        static object SurfacePaint(JObject a,bool apply)
        {
            string category=(string)a["category"];
            if(category!="wall" && category!="floor" && category!="ceiling" && category!="slope")
                throw new ArgumentException("Choose floor, ceiling, wall or slope.");
            if(apply && (a["revision"]?.Type!=JTokenType.Integer || a["expectedFaces"]?.Type!=JTokenType.Integer ||
                         a["selection"]?.Type!=JTokenType.String))
                throw new ArgumentException("Supply revision, expectedFaces and selection from surface_preview.");
            var block=GeoBlock(a,apply);
            if(apply && (((block.hideFlags|block.gameObject.hideFlags)&HideFlags.NotEditable)!=0 ||
                         PrefabUtility.IsPartOfImmutablePrefab(block)))
                throw new InvalidOperationException("The selected block is protected.");
            string target=Id(block.gameObject);
            var mesh=Adapter.LoadCopy(block);
            var matrix=block.transform.localToWorldMatrix.inverse.transpose;
            var selected=mesh.FaceHandles.Select(f=>{
                mesh.ComputeFaceNormal(f,out var source);
                var normal=matrix.MultiplyVector(Adapter.DirectionToUnity(source)).normalized;
                if(normal==Vector3.zero || !float.IsFinite(normal.sqrMagnitude))
                    throw new ArgumentException("Degenerate face or transform.");
                return new {handle=f,normal,material=mesh.GetFaceMaterial(f)?.Name};
            }).Where(x=>SurfaceCategory(x.normal)==category).OrderBy(x=>x.handle.Index).ToArray();
            int count=selected.Length;
            // Rotating the parent can change the selected face IDs without changing
            // the local mesh revision or even the number of matches.
            string selection=Hash128.Compute(target+"|"+block.Revision+"|"+category+"|"+
                string.Join(";",selected.Select(x=>x.handle.Index+"="+x.material))).ToString();
            if(!apply)
                return new {target,category,revision=block.Revision,count,selection,
                    faces=selected.Select(x=>new {face=x.handle.Index,normal=V(x.normal),x.material}).ToArray()};
            if((int)a["expectedFaces"]!=count || (string)a["selection"]!=selection)
                throw new InvalidOperationException("Surface selection changed. Request surface_preview again.");
            if(count==0)throw new ArgumentException("No faces in that category.");
            var asset=GeoMaterial(a);
            if(!asset)throw new ArgumentException("Supply a material asset path.");
            var paint=Adapter.FaceMaterialFor(asset);
            var changes=selected.Where(x=>x.material!=paint.Name).ToArray();
            if(changes.Length>0)
            {
                foreach(var x in changes)mesh.SetFaceMaterial(x.handle,paint);
                GeoCommit(block,mesh,"Paint "+category+" faces");
            }
            return new {target,category,revision=block.Revision,count,changed=changes.Length,
                faces=changes.Select(x=>x.handle.Index).ToArray(),material=paint.Name};
        }
    }
}
