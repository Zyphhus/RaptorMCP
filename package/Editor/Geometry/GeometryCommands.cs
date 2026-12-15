using System;
using Newtonsoft.Json.Linq;
using Raptor.Components;
using Raptor.EditorTools;
using UnityEditor;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static partial void RegisterGeometry()
        {
            Add("block_create", "Create an editable RAPTOR block. Optional target model (else new), name, position world centre [x,y,z], rotation world Euler degrees, size [width,height,depth] metres, material asset path. shape box (default), stairs (+Z ascent, steps 2..64), or doorway (opening along Z, doorWidth, doorHeight, archHeight).", true, GeoCreate);
            Add("room_create", "Create an editable room of RAPTOR blocks. position world floor centre, size interior [width,height,depth] metres, rotation Euler, thickness, ceiling bool, material asset path, target model optional. doorWidth > 0 adds a centred opening on -Z, optional doorHeight and archHeight.", true, GeoRoom);
            Add("block_geometry", "Read local metre vertices, face handles, centres, normals and materials of target RAPTOR block. Optional offset (default 0) and limit (default 128, max 512) page both lists.", false, GeoRead);
            Add("block_edit", "Move one vertex or all vertices of a face of a target block. Pass vertex or face index from block_geometry and local delta [x,y,z] metres. Optional revision guard.", true, GeoEdit);
            Add("face_material", "Set material asset path on target block face index or allFaces:true. Optional revision guard.", true, GeoPaint);
            Add("face_extrude", "Extrude target block face index by positive distance metres along local outward normal. Optional revision guard. Requery handles after editing.", true, GeoExtrude);
            Add("model_rebuild", "Rebuild a RAPTOR mesh model from target model or child. Returns mesh and collider stats.", true, GeoRebuild);
        }

        static float GeoLength(float n, string name)
        {
            if (!float.IsFinite(n) || n < .001f || n > 10000f)
                throw new ArgumentException(name+" must be between 0.001 and 10000 metres.");
            return n;
        }

        static Vector3 GeoSize(JObject a, Vector3 fallback)
        {
            Vector3 size = Vec(a,"size",fallback);
            for(int i=0;i<3;i++) GeoLength(size[i],"size");
            return size;
        }

        static Material GeoMaterial(JObject a)
        {
            if (a["material"] == null) return null;
            string path = (string)a["material"];
            if (string.IsNullOrWhiteSpace(path) || (!path.StartsWith("Assets/") && !path.StartsWith("Packages/")))
                throw new ArgumentException("Use a material asset path under Assets/ or Packages/.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) throw new ArgumentException("Material not found: "+path);
            return mat;
        }

        static RaptorModel GeoModel(JObject a)
        {
            var model = Target(a).GetComponentInParent<RaptorModel>(true);
            if (!model || model.geometryKind != RaptorGeometryKind.Mesh || !model.gameObject.activeInHierarchy)
                throw new ArgumentException("Target must be in an active RAPTOR mesh model.");
            return model;
        }

        static RaptorModel GeoParent(JObject a, Vector3 position)
        {
            CheckPatternPoint(position);
            if (a["target"] != null)
            {
                var existing = GeoModel(a);
                if(((existing.hideFlags|existing.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                    throw new InvalidOperationException("The model is protected.");
                if ((existing.transform.lossyScale - Vector3.one).sqrMagnitude > .00001f)
                    throw new ArgumentException("Choose a unit-scale model for metre-based construction.");
                return existing;
            }
            var model = RaptorModelEditor.ResolveOrCreateModel(null,out _);
            Undo.RecordObject(model.transform,"Position RAPTOR model");
            model.transform.position=position;
            return model;
        }

        static object GeoRebuild(JObject a)
        {
            var model = GeoModel(a);
            Undo.RegisterFullObjectHierarchyUndo(model.gameObject,"Rebuild RAPTOR model");
            RaptorModelEditor.Rebuild(model);
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            var collider = model.GetComponent<MeshCollider>();
            return new {model=Id(model.gameObject), vertices=mesh?mesh.vertexCount:0,
                submeshes=mesh?mesh.subMeshCount:0, collision=collider && collider.enabled && collider.sharedMesh};
        }
    }
}
