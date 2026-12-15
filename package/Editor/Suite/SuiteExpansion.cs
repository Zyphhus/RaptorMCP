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
        static void RegisterSuiteExpansion()
        {
            Add("suite_project","Inspect RAPTOR install and storage paths, player profile dimensions and playtest providers. Does not create folders.",false,SuiteProject);
            Add("light_backends","Inspect registered RAPTOR light and bake providers, capabilities, active provider and bake status. Does not start a bake.",false,LightBackends);
            Add("entity_inventory","List active-scene RAPTOR entities including inactive objects, body types and colliders. Includes provider options and editor simulation status. Optional offset and limit (1..100).",false,EntityInventory);
        }

        static object SuiteProject(JObject args)
        {
            var names=new[]{"Models","Baked","Exported","Palettes","Components","Hotspots",
                "EmitterPresets","EmitterCategories","GlassTwins","LightPresets","LightLibraries"};
            return new {
                installRoot=RaptorPaths.Root,packageInstall=RaptorPaths.IsPackageInstall,
                legacyDataPresent=RaptorPaths.LegacyDataPresent,providerOnly=RaptorModelStore.ProviderOnly,
                player=new {
                    customProfile=RaptorPlayerProfiles.HasProvider,eyeHeight=RaptorPlayerProfiles.CurrentEyeHeight,
                    bodyRadius=RaptorPlayerProfiles.CurrentBodyRadius
                },
                playtest=new {
                    providers=RaptorPlaytest.Providers.Count,enabled=RaptorPlaytest.AnyEnabled,
                    hub=RaptorPlaytest.HubScene,designScenes=RaptorPlaytest.DesignScenes()
                },
                folders=names.Select(name=>{
                    var path=RaptorPaths.Data(name);
                    return new {name,path,exists=AssetDatabase.IsValidFolder(path)};
                }).ToArray()
            };
        }

        static object LightBackends(JObject args)
        {
            var light=RaptorLightBackends.Active;
            var bake=RaptorBakeBackends.Active;
            bool running=bake.Running;
            return new {
                activeLight=light.Id,activeBake=bake.Id,unityBakeRunning=Lightmapping.isRunning,
                running,progress=running?bake.Progress:0f,blockReason=running?null:bake.BlockReason(),
                summary=bake.Summary(running?null:bake.BlockReason()),
                lights=RaptorLightBackends.All.Select(b=>new {
                    id=b.Id,label=b.Label,available=b.IsAvailable,capabilities=b.Caps.ToString()
                }).ToArray(),
                bakers=RaptorBakeBackends.All.Select(b=>new {
                    id=b.Id,label=b.Label,available=b.IsAvailable,capabilities=b.Caps.ToString()
                }).ToArray()
            };
        }

        static object EntityInventory(JObject args)
        {
            int offset=args.Value<int?>("offset")??0,limit=args.Value<int?>("limit")??100;
            if(offset<0 || limit<1 || limit>100)throw new ArgumentException("Use a nonnegative offset and limit 1..100.");
            var entities=SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g=>g.GetComponentsInChildren<RaptorEntity>(true)).ToArray();
            return new {
                total=entities.Length,offset,
                bodyOptions=RaptorEntityBodies.Options.Select(o=>new {
                    body=o.Body.ToString(),label=o.Label,offered=RaptorEntityBodies.IsOffered(o.Body),reason=o.Unavailable
                }).ToArray(),
                simulation=new {running=RaptorEntitySimulate.Running,moving=RaptorEntitySimulate.Moving},
                items=entities.Skip(offset).Take(limit).Select(e=>{
                    var go=e.gameObject;
                    var colliders=go.GetComponentsInChildren<Collider>(true)
                        .Where(c=>c.GetComponentInParent<RaptorEntity>(true)==e).ToArray();
                    return new {
                        target=Id(go),path="/"+AnimationUtility.CalculateTransformPath(go.transform,null),
                        active=go.activeInHierarchy,body=e.body.ToString(),position=V(go.transform.position),
                        rigidbody=go.GetComponent<Rigidbody>()!=null,colliders=colliders.Length,
                        activeSolid=colliders.Count(c=>c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger)
                    };
                }).ToArray()
            };
        }
    }
}
