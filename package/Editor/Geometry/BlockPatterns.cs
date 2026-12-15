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
        static void RegisterPatterns()
        {
            Add("block_array", "Repeat a standalone editable target block along world delta [x,y,z] metres per step. count 2..64 includes the source. Returns items in order, each with target. Rebuilds once.", true, a=>GeoPattern(a,false));
            Add("block_radial", "Repeat a standalone editable target block around the world Y axis through pivot [x,y,z]. count 2..64 includes source. Optional signed yawStep in degrees per copy, default 360/count. Rotates each copy with the pattern. Rebuilds once.", true, a=>GeoPattern(a,true));
            Add("block_align", "Move target along world axis x, y or z until its editable mesh bounds anchor (min, center or max, default min) lies at signed world coordinate distance in metres. Rebuilds the model.", true, GeoAlignBounds);
        }

        static void CheckPatternPoint(Vector3 p)
        {
            if(!float.IsFinite(p.sqrMagnitude) || p.sqrMagnitude>1e12f)
                throw new ArgumentException("Keep positions within one million metres of the world origin.");
        }

        static object GeoPattern(JObject a,bool radial)
        {
            var block=GeoBlock(a,true);
            var t=block.transform;
            if(t.childCount!=0 || block.GetComponents<Component>().Any(c=>!(c is Transform) && !(c is RaptorMesh)))
                throw new ArgumentException("Only standalone blocks without extra components or children can be copied.");
            int count=GeoInteger(a["count"],"count",2,64);
            var model=block.GetComponentInParent<RaptorModel>();
            var delta=Vector3.zero;
            var pivot=Vector3.zero;
            float step=0;
            if(radial)
            {
                if(a["pivot"]==null)throw new ArgumentException("Supply a world pivot.");
                pivot=Vec(a,"pivot",Vector3.zero);
                CheckPatternPoint(pivot);
                step=(float?)a["yawStep"]??360f/count;
                if(!float.IsFinite(step) || Mathf.Abs(step)>=360 || Mathf.Abs(step)<.001f)
                    throw new ArgumentException("Use an absolute yawStep from 0.001 to under 360 degrees.");
            }
            else
            {
                delta=Vec(a,"delta",Vector3.zero);
                GeoLength(delta.magnitude,"delta magnitude");
            }

            // Validate the entire pattern before registering any objects with Unity.
            var positions=new Vector3[count];
            var rotations=new Quaternion[count];
            positions[0]=t.position;
            rotations[0]=t.rotation;
            for(int i=1;i<count;i++)
            {
                // Normalize in degrees first. At large radii the sine of a
                // nominal 360-degree turn leaves a measurable position error.
                float angle=(step*i)%360f;
                if(radial && angle==0f)
                    throw new ArgumentException("The radial pattern repeats the original. Reduce count or change yawStep.");
                var turn=Quaternion.AngleAxis(angle,Vector3.up);
                positions[i]=radial?pivot+turn*(t.position-pivot):t.position+delta*i;
                rotations[i]=turn*t.rotation;
                CheckPatternPoint(positions[i]);
                for(int j=0;j<i;j++)
                    if((positions[i]-positions[j]).sqrMagnitude<1e-8f)
                        throw new ArgumentException("Coincident block origins. Check pivot, step and count.");
            }

            var items=new object[count];
            for(int i=0;i<count;i++)
            {
                var go=block.gameObject;
                if(i>0)
                {
                    var name=GameObjectUtility.GetUniqueNameForSibling(t.parent,block.name);
                    go=UnityEngine.Object.Instantiate(go,t.parent,false);
                    Undo.RegisterCreatedObjectUndo(go,"Create RAPTOR block pattern");
                    go.name=name;
                    go.transform.SetPositionAndRotation(positions[i],rotations[i]);
                }
                items[i]=new {target=Id(go),position=V(go.transform.position),rotation=V(go.transform.eulerAngles)};
            }
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),count,items};
        }

        static object GeoAlignBounds(JObject a)
        {
            var block=GeoBlock(a,true);
            var t=block.transform;
            int axis=(string)a["axis"] switch
            {
                "x"=>0,"y"=>1,"z"=>2,
                _=>throw new ArgumentException("axis must be x, y or z.")
            };
            float distance=(float?)a["distance"]??float.NaN;
            if(!float.IsFinite(distance))throw new ArgumentException("Supply a finite signed world distance.");
            var mesh=Adapter.LoadCopy(block);
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(var v in mesh.VertexHandles)
            {
                float x=t.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(v)))[axis];
                min=Mathf.Min(min,x);
                max=Mathf.Max(max,x);
            }
            string anchor=(string)a["anchor"]??"min";
            float current=anchor switch
            {
                "min"=>min,"center"=>(min+max)*.5f,"max"=>max,
                _=>throw new ArgumentException("anchor must be min, center or max.")
            };
            var position=t.position;
            position[axis]+=distance-current;
            CheckPatternPoint(position);
            Undo.RecordObject(t,"Align RAPTOR block bounds");
            t.position=position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            var model=block.GetComponentInParent<RaptorModel>();
            RaptorModelEditor.Rebuild(model);
            return new {model=Id(model.gameObject),target=Id(block.gameObject),position=V(t.position),anchor,previous=current,distance};
        }
    }
}
