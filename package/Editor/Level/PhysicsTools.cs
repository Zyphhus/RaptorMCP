using System;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEngine;
using UnityEditor;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterPhysicsTools()
        {
            Add("entity_box","Create a static RAPTOR entity with a box collider at position. Optional size and name.",true,EntityBox);
            Add("entity_body","Switch target RAPTOR entity to an offered body type via native providers. Use entity_inventory first.",true,EntityBody);
            Add("entity_settle","Drop a target entity onto nearby collision with RAPTOR settle physics and keep its final pose.",true,EntitySettle);
            Add("entity_simulate","Run bounded editor physics on target entity for 1..400 fixed steps, default 60. keep defaults false and restores the original pose.",true,EntitySim);
        }

        static GameObject EntityTarget(JObject a)
        {
            var go=Target(a);
            if(!go.activeInHierarchy || !go.GetComponent<RaptorEntity>() ||
                (go.hideFlags&HideFlags.NotEditable)!=0 || PrefabUtility.IsPartOfPrefabInstance(go))
                throw new ArgumentException("Choose an editable active entity root outside prefab instances.");
            if(RaptorEntitySimulate.Running || RaptorEntityDropReplay.Playing)
                throw new InvalidOperationException("Finish active simulation and replay first.");
            return go;
        }

        static object EntityBox(JObject a)
        {
            var pos=LevelPosition(a);
            var size=Vec(a,"size",Vector3.one);
            for(int i=0;i<3;i++)GeoLength(size[i],"size");
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go,"New RAPTOR box");
            go.name=(string)a["name"]??"Box Entity";
            go.transform.position=pos;
            go.transform.localScale=size;
            var entity=Undo.AddComponent<RaptorEntity>(go);
            entity.colliderMode=RaptorEntityColliderMode.Box;
            return new{target=Id(go),body=entity.body.ToString()};
        }

        static object EntityBody(JObject a)
        {
            var go=EntityTarget(a);
            string body=(string)a["body"];
            if(!Enum.TryParse<RaptorEntityBody>(body,true,out var to) ||
                !string.Equals(body,to.ToString(),StringComparison.OrdinalIgnoreCase) || !RaptorEntityBodies.IsOffered(to))
                throw new ArgumentException("Choose a body from entity_inventory.");
            if(!RaptorEntityBodies.Switch(new[]{go},to,out var message) || go.GetComponent<RaptorEntity>().body!=to)
                throw new InvalidOperationException(message);
            return new{target=Id(go),body=to.ToString(),message};
        }

        static object EntitySettle(JObject a)
        {
            var go=EntityTarget(a);
            Physics.SyncTransforms();
            var result=RaptorEntitySettle.Drop(new[]{go});
            RaptorEntityDropReplay.Finish();
            if(result.Dropped+result.AtRest==0)throw new InvalidOperationException(result.Message);
            return new{target=Id(go),position=V(go.transform.position),result};
        }

        static object EntitySim(JObject a)
        {
            var go=EntityTarget(a);
            int steps=a["steps"]==null?60:GeoInteger(a["steps"],"steps",1,400);
            bool keep=LevelFlag(a,"keep");
            Physics.SyncTransforms();
            var before=go.transform.position;
            try
            {
                string message=RaptorEntitySimulate.Start(new[]{go},null);
                if(!RaptorEntitySimulate.Running)throw new InvalidOperationException(message);
                for(int i=0;i<steps;i++)
                    if(RaptorEntitySimulate.Advance(RaptorEntityPhysicsSession.StepSeconds)!=1)
                        throw new InvalidOperationException(RaptorEntitySimulate.LastMessage??"Physics stopped early.");
                var predicted=go.transform.position;
                if(keep)RaptorEntitySimulate.Stop();
                else RaptorEntitySimulate.Revert();
                return new{target=Id(go),before=V(before),predicted=V(predicted),position=V(go.transform.position),steps,keep};
            }
            finally{if(RaptorEntitySimulate.Running)RaptorEntitySimulate.Revert();}
        }
    }
}
