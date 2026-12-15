using System;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static partial void RegisterVisuals()
        {
            Add("level_preview", "PNG preview of the active scene. Optional target ID/path frames its rendered subtree in context, view iso/top/front/side (orthographic); position [x,y,z] instead uses perspective and optional lookAt [x,y,z] and vertical fov 20–110. Width and height keys width,height 64–1024. studio bool defaults to true for inspection lights. Requires graphics and built meshes.", false, LevelPreview);
            Add("level_trace", "Trace between world from and to [x,y,z] points against active-scene solid colliders. Optional radius 0–100 (default 0 = ray), includeControllers (default false). Returns clear and first hit.", false, LevelTrace);
            Add("level_clearance", "Sweep an upright player capsule along points (2–128 world feet [x,y,z]). Optional radius (0.35), height (1.8), skin (0.02), includeControllers (false). Reports first solid obstacle. Does not check floor support, stepping or navigation.", false, LevelClearance);
        }

        static Vector3 VisualDirection(string view)
        {
            switch(view)
            {
                case "iso": return new Vector3(-1,-.85f,1).normalized;
                case "top": return Vector3.down;
                case "front": return Vector3.forward;
                case "side": return Vector3.left;
                default: throw new ArgumentException("Expected view iso/top/front/side.");
            }
        }

        static int VisualPixels(JObject a,string key,int fallback)
        {
            if(a[key]!=null && a[key].Type!=JTokenType.Integer)
                throw new ArgumentException(key+" must be an integer.");
            return (int)LevelNumber(a,key,fallback,64,1024);
        }

        static object LevelPreview(JObject a)
        {
            // A SceneView camera can stay current between GUI events on the editor update thread.
            bool busy=Camera.current && (Camera.current.cameraType!=CameraType.SceneView || Event.current!=null || RenderTexture.active);
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || busy ||
                SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("A graphics device and idle editor render loop are required.");

            int width=VisualPixels(a,"width",768), height=VisualPixels(a,"height",432);
            bool studio=a["studio"]==null || LevelFlag(a,"studio");
            float aspect=(float)width/height;
            float fov=LevelNumber(a,"fov",60,20,110);
            bool perspective=a["position"]!=null;
            string view=(a.Value<string>("view")??"iso").ToLowerInvariant();
            Vector3 forward=VisualDirection(view);
            var target=a["target"]==null ? null : Target(a);
            var renderers=target ? target.GetComponentsInChildren<Renderer>(false) : LevelFind<Renderer>();
            bool found=false;
            Bounds bounds=default;
            foreach(var r in renderers)
            {
                if(!r || !r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff ||
                   !(r is MeshRenderer || r is SkinnedMeshRenderer || r is SpriteRenderer))continue;
                var box=r.bounds;
                if(!float.IsFinite(box.size.sqrMagnitude) || !float.IsFinite(box.center.sqrMagnitude))continue;
                if(!found)bounds=box;
                else bounds.Encapsulate(box);
                found=true;
            }
            if(!found && (!perspective || a["lookAt"]==null))
                throw new ArgumentException("No visible mesh bounds. Build the model first, or specify position and lookAt.");

            var focus=Vec(a,"lookAt",bounds.center);
            float radius=Mathf.Max(.3f,bounds.extents.magnitude);
            Vector3 pos=Vec(a,"position",focus-forward*(radius*2.5f));
            if(!float.IsFinite((focus-pos).sqrMagnitude) || (focus-pos).sqrMagnitude<.0001f)
                throw new ArgumentException("Choose distinct finite camera position and lookAt.");
            forward=(focus-pos).normalized;
            Quaternion rot=Quaternion.LookRotation(forward,Mathf.Abs(forward.y)>.999f ? Vector3.forward : Vector3.up);
            Vector3 right=rot*Vector3.right, up=rot*Vector3.up;
            Vector3 e=bounds.extents;
            float Extent(Vector3 axis) => Mathf.Abs(axis.x)*e.x + Mathf.Abs(axis.y)*e.y + Mathf.Abs(axis.z)*e.z;
            float size=Mathf.Max(.25f,Mathf.Max(Extent(up),Extent(right)/aspect)*1.10f);
            string pngBase64=VisualRender(SceneManager.GetActiveScene(),pos,rot,perspective,size,fov,
                Mathf.Max(100,(bounds.center-pos).magnitude + radius*2),width,height,studio);
            return new { pngBase64, width,height,studio,view=perspective ? "perspective" : view,
                position=V(pos),lookAt=V(focus),target=target ? Id(target) : null };
        }

        // The utility owns the camera in a private preview scene. Redirect only
        // its culling source, never the user's cameras, renderer flags or selection.
        static string VisualRender(Scene scene, Vector3 position, Quaternion rotation, bool perspective,
            float size, float fov, float far, int w, int h,bool studio)
        {
            var previous=RenderTexture.active;
            PreviewRenderUtility utility=null;
            RenderTexture rt=null;
            Texture2D texture=null;
            try
            {
                utility=new PreviewRenderUtility();
                var camera=utility.camera;
                camera.enabled=false;
                var previewMask=UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(camera.gameObject.scene);
                if(studio)
                {
                    // Private preview lights give unbaked geometry a readable silhouette.
                    var lights=utility.lights;
                    lights[0].transform.rotation=rotation*Quaternion.Euler(8,24,0);
                    lights[0].intensity=2.4f;
                    lights[1].transform.rotation=rotation*Quaternion.Euler(-12,-36,0);
                    lights[1].intensity=1.3f;
                    foreach(var light in lights) {light.enabled=true; light.shadows=LightShadows.None;}
                }
                camera.scene=scene;
                camera.transform.SetPositionAndRotation(position,rotation);
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.12f,.15f,.18f,1);
                camera.nearClipPlane=.02f;
                camera.farClipPlane=far;
                camera.orthographic=!perspective;
                camera.orthographicSize=size;
                camera.fieldOfView=fov;
                camera.aspect=(float)w/h;
                camera.overrideSceneCullingMask=UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(scene) | (studio ? previewMask : 0UL);
                camera.allowHDR=false;
                camera.allowMSAA=false;
                camera.cullingMask=~0;
                rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                texture=new Texture2D(w,h,TextureFormat.RGB24,false);
                texture.ReadPixels(new Rect(0,0,w,h),0,0,false);
                texture.Apply(false,false);
                return Convert.ToBase64String(texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;
                try
                {
                    if(utility!=null)
                    {
                        if(utility.camera) utility.camera.targetTexture=null;
                        utility.Cleanup();
                    }
                }
                finally
                {
                    if(texture)UnityEngine.Object.DestroyImmediate(texture);
                    if(rt)RenderTexture.ReleaseTemporary(rt);
                }
            }
        }
    }
}




