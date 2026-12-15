using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using Sandbox.Primitives;
using UnityEditor;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static PrimitiveBuilder GeoPrimitive(JObject a, string shape, Vector3 size)
        {
            switch (shape)
            {
                case "box": return null;
                case "stairs":
                    int steps = (int?)a["steps"] ?? 12;
                    if (steps < 2 || steps > 64) throw new ArgumentException("steps must be 2..64");
                    return new StairsPrimitive { NumberOfSteps=steps, AlignToCamera=false };
                case "doorway":
                    float width=GeoLength((float?)a["doorWidth"] ?? 1.2f,"doorWidth");
                    float height=GeoLength((float?)a["doorHeight"] ?? 2.1f,"doorHeight");
                    float arch=(float?)a["archHeight"] ?? 0;
                    if (!(width<size.x-.002f && arch>=0 && height+arch<size.y-.001f))
                        throw new ArgumentException("Door opening and arch must fit inside the wall.");
                    return new DoorwayPrimitive { AlignToCamera=false,
                        DoorWidth=width*Adapter.UnitsPerMetre, DoorHeight=height*Adapter.UnitsPerMetre,
                        ArchHeight=arch*Adapter.UnitsPerMetre };
                default: throw new ArgumentException("Unknown shape. Choose box, stairs or doorway.");
            }
        }

        static RaptorMesh GeoPlace(RaptorModel model, string name, Vector3 centre, Quaternion rotation,
                                   Vector3 size, Material material, PrimitiveBuilder builder)
        {
            CheckPatternPoint(centre);
            if (string.IsNullOrWhiteSpace(name) || name.Contains("/")) throw new ArgumentException("Invalid block name.");
            var go = new GameObject(GameObjectUtility.GetUniqueNameForSibling(model.transform,name));
            Undo.RegisterCreatedObjectUndo(go,"Create RAPTOR block");
            Undo.SetTransformParent(go.transform,model.transform,"Parent RAPTOR block");
            Undo.RecordObject(go.transform,"Position RAPTOR block");
            go.transform.SetPositionAndRotation(centre,rotation);
            var block=Undo.AddComponent<RaptorMesh>(go);
            var frame=Adapter.TextureFrameOf(block);
            Sandbox.PolygonMesh mesh;
            if (builder==null)
                mesh=Adapter.MakeBox(size,material,frame);
            else
            {
                var half = new Sandbox.Vector3(size.z,size.x,size.y)*(Adapter.UnitsPerMetre*.5f);
                var paint=Adapter.FaceMaterialFor(material);
                if (paint!=null) builder.Material=paint;
                mesh=builder.CreateMesh(new Sandbox.BBox(-half,half));
                foreach (var f in mesh.FaceHandles.ToArray()) mesh.SetFaceMaterial(f,paint);
                RaptorTexelDensity.ApplyDefault(mesh,mesh.FaceHandles);
                Adapter.AlignTextureToPlacementGrid(mesh,frame);
            }
            Adapter.Store(block,mesh,"Construct RAPTOR block");
            return block;
        }

        static object GeoCreate(JObject a)
        {
            string shape=(string)a["shape"] ?? "box";
            Vector3 pos=Vec(a,"position",Vector3.zero);
            Vector3 size=GeoSize(a,shape=="stairs"?new Vector3(2,2,4):shape=="doorway"?new Vector3(4,3,.2f):Vector3.one);
            var rotation=Quaternion.Euler(Vec(a,"rotation",Vector3.zero));
            var primitive=GeoPrimitive(a,shape,size);
            var material=GeoMaterial(a);
            var model=GeoParent(a,pos);
            var block=GeoPlace(model,(string)a["name"] ?? "Block",pos,rotation,size,material,primitive);
            return new {model=Id(model.gameObject),target=Id(block.gameObject),name=block.name,shape,size=V(size)};
        }

        static object GeoRoom(JObject a)
        {
            var size=GeoSize(a,new Vector3(8,3,8));
            var pos=Vec(a,"position",Vector3.zero);
            var rot=Quaternion.Euler(Vec(a,"rotation",Vector3.zero));
            float t=GeoLength((float?)a["thickness"] ?? .2f,"thickness");
            var w=size.x; var h=size.y; var d=size.z;
            var wall=new Vector3(w,h,t);
            var door=(float?)a["doorWidth"] ?? 0;
            if (!(door>=0)) throw new ArgumentException("Invalid doorWidth.");
            var entry=door>0 ? GeoPrimitive(a,"doorway",wall) : null;
            var material=GeoMaterial(a);
            var model=GeoParent(a,pos);
            var blocks=new List<object>();
            void Part(string name,Vector3 offset,Vector3 dimensions,PrimitiveBuilder builder=null)
            {
                var b=GeoPlace(model,name,pos+rot*offset,rot,dimensions,material,builder);
                blocks.Add(new {target=Id(b.gameObject),name=b.name});
            }
            var slab=new Vector3(w+2*t,t,d+2*t);
            var side=new Vector3(t,h,d+2*t);
            Part("Floor",Vector3.down*(t*.5f),slab);
            if ((bool?)a["ceiling"] ?? true) Part("Ceiling",Vector3.up*(h+t*.5f),slab);
            Part("West",new Vector3(-(w+t)*.5f,h*.5f,0),side);
            Part("East",new Vector3( (w+t)*.5f,h*.5f,0),side);
            Part("North",new Vector3(0,h*.5f, (d+t)*.5f),wall);
            Part("South",new Vector3(0,h*.5f,-(d+t)*.5f),wall,entry);
            return new {model=Id(model.gameObject),blocks,position=V(pos),size=V(size)};
        }
    }
}
