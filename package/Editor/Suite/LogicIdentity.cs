using System;
using System.Collections.Generic;
using Raptor.Logic;
using RaptorLogic;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // Creating a model, a container and a Logic child in the same update
        // can report the same owner repeatedly to RAPTOR's duplicate watcher.
        // Use its public keep-ID policy only for freshly minted, verified IDs.
        static readonly Dictionary<RaptorLogicObject,string> freshOwners=new();
        static Func<GameObject,bool> previousIdPolicy;
        static double expireIds;
        static void PreserveFreshId(RaptorLogicObject owner)
        {
            LogicRequireObject(owner.LogicId);
            if(freshOwners.Count==0)
            {
                previousIdPolicy=RaptorLogicIdPolicy.KeepIds;
                RaptorLogicIdPolicy.KeepIds=KeepNewLogicIds;
                EditorApplication.update+=ReleaseIdPolicy;
            }
            freshOwners[owner]=owner.LogicId;
            expireIds=EditorApplication.timeSinceStartup+1;
        }
        static bool KeepNewLogicIds(GameObject root)
        {
            if(previousIdPolicy?.Invoke(root)==true)return true;
            if(!root)return false;
            var owners=root.GetComponentsInChildren<RaptorLogicObject>(true);
            foreach(var item in owners)
                if(!freshOwners.TryGetValue(item,out string id)||item.LogicId!=id)return false;
            return owners.Length>0;
        }
        static void ReleaseIdPolicy()
        {
            if(EditorApplication.timeSinceStartup<expireIds)return;
            EditorApplication.update-=ReleaseIdPolicy;
            if(RaptorLogicIdPolicy.KeepIds==KeepNewLogicIds)
                RaptorLogicIdPolicy.KeepIds=previousIdPolicy;
            previousIdPolicy=null;
            freshOwners.Clear();
        }
    }
}
