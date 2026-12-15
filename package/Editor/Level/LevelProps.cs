using System;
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
        static string[] LevelPaths(string filter,JObject a) =>
            AssetDatabase.FindAssets(filter, new[]{"Assets"})
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path=>LevelMatch(path,a) && !path.Contains("/Editor/"))
                .OrderBy(path=>path,StringComparer.OrdinalIgnoreCase).ToArray();

        static object LevelCatalog(JObject a)
        {
            var paths=LevelPaths("t:GameObject",a).Where(p=>!p.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)).ToArray();
            int offset=LevelOffset(a);
            return new {total=paths.Length,offset,paths=paths.Skip(offset).Take(LevelLimit(a)).ToArray()};
        }

        static T LevelAsset<T>(string path) where T:UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/",StringComparison.Ordinal) ||
                path.Contains("..") || path.Contains("\\") || path.Contains("/Editor/"))
                throw new ArgumentException("Supply a project asset path under Assets/ outside Editor folders.");
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new ArgumentException($"Expected {typeof(T).Name} at {path}");
            return asset;
        }

        static Transform LevelParent(JObject a)
        {
            if(a["target"]==null)return null;
            GameObject go=Target(a);
            if(go.scene!=SceneManager.GetActiveScene() || EditorUtility.IsPersistent(go))
                throw new ArgumentException("The parent must be in the active scene.");
            return go.transform;
        }

        static object LevelPlaceProp(JObject a)
        {
            var prefab=LevelAsset<GameObject>(a.Value<string>("path"));
            if(!PrefabUtility.IsPartOfPrefabAsset(prefab)) throw new ArgumentException("Expected prefab or model asset.");
            bool isStatic=LevelFlag(a,"staticProp");
            var pos=LevelPosition(a);
            var parent=LevelParent(a);
            var rot=Vec(a,"rotation",prefab.transform.eulerAngles);
            var scale=Vec(a,"scale",prefab.transform.localScale);
            if(Mathf.Abs(scale.x)<.0001f || Mathf.Abs(scale.y)<.0001f || Mathf.Abs(scale.z)<.0001f)
                throw new ArgumentException("Scale must be nonzero.");
            string name=a.Value<string>("name");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,SceneManager.GetActiveScene());
            if(!go)throw new InvalidOperationException("Prefab instantiation failed.");
            const string title="Place RAPTOR prop";
            Undo.RegisterCreatedObjectUndo(go,title);
            if(parent) Undo.SetTransformParent(go.transform,parent,title);
            Undo.RecordObject(go.transform,title);
            if(!string.IsNullOrWhiteSpace(name))
            {
                Undo.RecordObject(go,title);
                go.name=name;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
            go.transform.SetPositionAndRotation(pos,Quaternion.Euler(rot));
            go.transform.localScale=scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            if(isStatic && !go.GetComponent<RaptorStaticProp>())Undo.AddComponent<RaptorStaticProp>(go);
            RaptorPropTool.ApplyMaterialRouting(go,go.GetComponent<RaptorStaticProp>()!=null);
            return LevelIdentity(go);
        }
    }
}
