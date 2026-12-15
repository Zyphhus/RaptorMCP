using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEngine;
using Adapter=Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterSnapping()
        {
            const string desc="Translate target using its pivot or vertex from block_geometry. Destination is world grid (optional spacing and origin, default RAPTOR draw step), world point, or another block reference with optional referenceVertex. axes is a subset of xyz. Optional revision and referenceRevision.";
            Add("block_snap_preview","Preview only. "+desc,false,a=>SnapBlock(a,false));
            Add("block_snap",desc+" Rebuilds the model when moved.",true,a=>SnapBlock(a,true));
        }

        static Vector3 SnapAnchor(RaptorMesh block,JToken index)
        {
            if(index==null)return block.transform.position;
            if(index.Type!=JTokenType.Integer)throw new ArgumentException("Expected vertex index.");
            if(block.Modifiers.Count!=0)throw new ArgumentException("Use a pivot anchor for modified geometry.");
            var mesh=Adapter.LoadCopy(block);
            foreach(var v in mesh.VertexHandles)
                if(v.Index==(int)index)
                    return block.transform.TransformPoint(Adapter.SourceToUnity(mesh.GetVertexPosition(v)));
            throw new ArgumentException("Unknown vertex. Query block_geometry.");
        }

        static object SnapBlock(JObject a,bool apply)
        {
            var block=GeoBlock(a,true);
            var start=SnapAnchor(block,a["vertex"]);
            string axes=(string)a["axes"]??"xyz";
            if(axes.Length==0 || axes.Any(c=>!"xyz".Contains(c)) || axes.Distinct().Count()!=axes.Length)
                throw new ArgumentException("Choose distinct axes from xyz.");
            bool reference=a["reference"]!=null, point=a["point"]!=null;
            if((reference && point)||((reference||point)&&(a["origin"]!=null||a["spacing"]!=null)))
                throw new ArgumentException("Choose only one destination mode.");
            if(!reference && (a["referenceVertex"]!=null || a["referenceRevision"]!=null))
                throw new ArgumentException("Supply reference for reference-specific fields.");
            Vector3 end;
            float? spacing=null;
            if(reference)
            {
                var otherArgs=new JObject{["target"]=a["reference"]};
                if(a["referenceRevision"]!=null)otherArgs["revision"]=a["referenceRevision"];
                var other=GeoBlock(otherArgs,false);
                if(other==block || other.transform.IsChildOf(block.transform))
                    throw new ArgumentException("Choose an independent reference.");
                end=SnapAnchor(other,a["referenceVertex"]);
            }
            else if(point)end=Vec(a,"point",Vector3.zero);
            else
            {
                float step=LevelNumber(a,"spacing",RaptorSuiteBoxDraw.GridStep,.0001f,10000f);
                if(!(step>=.0001f && step<=10000f))throw new ArgumentException("Specify a positive grid spacing.");
                spacing=step;
                var origin=Vec(a,"origin",Vector3.zero);
                CheckPatternPoint(origin);
                end=start;
                for(int i=0;i<3;i++)
                    end[i]=(float)(origin[i]+Math.Round(((double)start[i]-origin[i])/step,MidpointRounding.AwayFromZero)*step);
            }
            CheckPatternPoint(start);
            CheckPatternPoint(end);
            for(int i=0;i<3;i++)if(!axes.Contains("xyz"[i]))end[i]=start[i];
            var delta=end-start;
            var position=block.transform.position+delta;
            CheckPatternPoint(position);
            bool moved=apply && delta.sqrMagnitude>1e-12f;
            if(moved)
            {
                GeoTransform(new JObject{["target"]=Id(block.gameObject),["position"]=JToken.FromObject(V(position))});
                if(Vector3.Distance(SnapAnchor(block,a["vertex"]),end)>.0001f)
                    throw new InvalidOperationException("Could not place anchor accurately.");
            }
            return new {target=Id(block.gameObject),start=V(start),end=V(end),delta=V(delta),position=V(position),axes,spacing,moved};
        }
    }
}
