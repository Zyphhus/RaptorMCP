using System;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Raptor.EditorTools;
using Raptor.Components;
using Object=UnityEngine.Object;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterExports()
        {
            Add("model_export_check","Validate target model for native conforming mesh export. Returns sealing, T-junction and material diagnostics.",false,a=>{
                var check=RaptorExporter.Validate(GeoModel(a));
                return new{check.CanExport,check.watertight,check.noTJunctions,check.errors,check.warnings};
            });
            Add("model_export","Write a static Unity prefab with generated mesh assets and colliders in Assets/RaptorExports. Requires target, fresh name and confirm=true. Outside Undo.",false,a=>WriteModel(a,false));
            Add("model_save_as","Write editable prefab copy to a new local RAPTOR Models folder. Requires target, fresh name and confirm=true. Outside Undo. Check external asset dependencies separately.",false,a=>WriteModel(a,true));
            Add("scene_snapshot","Explicitly write current scene as a new copy under Assets/RaptorSnapshots. Supply fresh name and confirm=true. Does not change active scene path. Shared assets remain shared.",false,a=>SceneCopy(a,false));
            Add("scene_recover","Copy named snapshot to a new scene under Assets/RaptorRecovered. Supply name and confirm=true. Does not open or overwrite scenes or restore external assets.",false,a=>SceneCopy(a,true));
        }

        static string FreshName(JObject a)
        {
            if(a["confirm"]?.Type!=JTokenType.Boolean||!(bool)a["confirm"])throw new ArgumentException("Explicit confirm=true required.");
            string name=(string)a["name"]??"";
            if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"\A[A-Za-z][A-Za-z0-9_-]{0,54}\z")||
                System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new ArgumentException("Use a letter, followed by up to 54 letters, digits, underscores or hyphens.");
            return name;
        }

        static void RequireNewAsset(string path)
        {
            if(File.Exists(path)||Directory.Exists(path)||File.Exists(path+".meta")||AssetDatabase.AssetPathToGUID(path)!="")
                throw new InvalidOperationException("Destination occupied: "+path);
        }

        static void AssetFolder(string path)
        {
            string parent="Assets";
            if(!path.StartsWith("Assets/",StringComparison.Ordinal))throw new ArgumentException("Expected local Assets folder.");
            foreach(var part in path.Split('/').Skip(1))
            {
                if(part==""||part=="."||part==".."||part.Contains("\\"))throw new ArgumentException("Invalid folder.");
                string next=parent+"/"+part;
                if(!AssetDatabase.IsValidFolder(next))
                {
                    RequireNewAsset(next);
                    if(AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(parent,part))!=next)
                        throw new IOException("Could not create "+next);
                }
                if((File.GetAttributes(next)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folder.");
                parent=next;
            }
        }

        static object SceneCopy(JObject a,bool recover)
        {
            var name=FreshName(a);
            var scene=SceneManager.GetActiveScene();
            var folder=recover?"Assets/RaptorRecovered":"Assets/RaptorSnapshots";
            var path=folder+"/"+name+".unity";
            string source="Assets/RaptorSnapshots/"+name+".unity";
            if(recover && !AssetDatabase.LoadAssetAtPath<SceneAsset>(source))throw new ArgumentException("Unknown snapshot.");
            RequireNewAsset(path);
            AssetFolder(folder);
            if(!(recover?AssetDatabase.CopyAsset(source,path):EditorSceneManager.SaveScene(scene,path,true)))
                throw new IOException("Cannot create "+path);
            AssetDatabase.ImportAsset(path);
            return new{path,guid=AssetDatabase.AssetPathToGUID(path),active=SceneKey(scene),dirty=scene.isDirty};
        }

        static object WriteModel(JObject a,bool editable)
        {
            var name=FreshName(a);
            var model=GeoModel(a);
            string root=editable?RaptorModelStore.ModelsRoot:"Assets/RaptorExports";
            if(editable && RaptorModelStore.ProviderOnly)throw new InvalidOperationException("Local model storage disabled.");
            string folder=root+"/"+name,path=folder+"/"+name+".prefab";
            RequireNewAsset(folder);
            if(!editable && !RaptorExporter.Validate(model).CanExport)throw new InvalidOperationException("Run model_export_check and resolve export errors.");
            GameObject copy=null;
            try
            {
                copy=editable?Object.Instantiate(model.gameObject):RaptorExporter.BakeConformingHierarchy(model);
                if(!copy)throw new InvalidOperationException("No export geometry.");
                copy.name=name;
                var filters=copy.GetComponentsInChildren<MeshFilter>(true);
                var colliders=copy.GetComponentsInChildren<MeshCollider>(true);
                var meshes=filters.Select(f=>f.sharedMesh).Concat(colliders.Select(c=>c.sharedMesh)).Where(m=>m).Distinct().ToArray();
                if(!editable&&meshes.Length==0)throw new InvalidOperationException("Empty export.");
                AssetFolder(folder);
                int count=0;
                foreach(var m in meshes.Where(m=>!EditorUtility.IsPersistent(m)))
                {
                    var asset=Object.Instantiate(m);
                    asset.hideFlags=HideFlags.None;
                    string file=folder+"/Mesh"+count++ +".asset";
                    RequireNewAsset(file);
                    AssetDatabase.CreateAsset(asset,file);
                    if(!EditorUtility.IsPersistent(asset))throw new IOException("Mesh write failed.");
                    foreach(var f in filters.Where(f=>f.sharedMesh==m))f.sharedMesh=asset;
                    foreach(var c in colliders.Where(c=>c.sharedMesh==m))c.sharedMesh=asset;
                }
                RequireNewAsset(path);
                var prefab=PrefabUtility.SaveAsPrefabAsset(copy,path,out bool written);
                if(!written||!prefab||editable&&!prefab.GetComponent<RaptorModel>())throw new IOException("Prefab verification failed.");
                return new{path,guid=AssetDatabase.AssetPathToGUID(path),editable,meshAssets=count,colliders=colliders.Length};
            }
            finally{if(copy)Object.DestroyImmediate(copy);}
        }
    }
}
