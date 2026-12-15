using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Sandbox.Primitives;
using UnityEngine;
using Adapter = Raptor.EditorTools.RaptorMeshAdapter;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterExtraPrimitives()
        {
            Add("primitive_create","Create a native editable cylinder, cone, sphere or quad. Required shape, optional target model, position (world centre), rotation (Euler degrees), size (local metres), material and name. sides 3..64 for cylinder/cone (default 16), 3..32 for sphere (default 8). Quad is single-sided with size [width,0,depth], default [1,0,1], no sides. Use rotation for vertical surfaces. Rebuild the model after editing.",true,CreateExtraPrimitive);
        }

        static object CreateExtraPrimitive(JObject args)
        {
            string shape=(string)args["shape"];
            var size=Vec(args,"size",shape=="quad"?new Vector3(1,0,1):Vector3.one);
            var position=Vec(args,"position",Vector3.zero);
            var rotation=Quaternion.Euler(Vec(args,"rotation",Vector3.zero));
            PrimitiveBuilder builder;
            int? sides=null;
            int expected;
            if(shape=="quad")
            {
                if(args["sides"]!=null)throw new ArgumentException("Quad does not accept sides.");
                // PrimitiveBuilder.CreateMesh always flattens source Z (Unity Y).
                if(size.y!=0)throw new ArgumentException("Use quad size [width,0,depth] and rotate the surface.");
                GeoLength(size.x,"width");
                GeoLength(size.z,"depth");
                builder=new QuadPrimitive();
                expected=1;
            }
            else
            {
                // These three native builders are internal. Only resolve known types
                // from the installed MeshCore assembly, never a caller-provided name.
                string typeName=shape switch {
                    "cylinder"=>"CylinderPrimitive", "cone"=>"SpikePrimitive", "sphere"=>"SpherePrimitive",
                    _=>throw new ArgumentException("Choose cylinder, cone, sphere or quad.")
                };
                for(int i=0;i<3;i++)GeoLength(size[i],"size");
                int n=args["sides"]==null ? (shape=="sphere"?8:16)
                    : GeoInteger(args["sides"],"sides",3,shape=="sphere"?32:64);
                sides=n;
                var type=typeof(PrimitiveBuilder).Assembly.GetType("Sandbox.Primitives."+typeName);
                var property=type?.GetProperty("NumberOfSides");
                if(property?.PropertyType!=typeof(int) || !property.CanWrite || !typeof(PrimitiveBuilder).IsAssignableFrom(type))
                    throw new InvalidOperationException("This RAPTOR version lacks the requested native primitive builder.");
                builder=(PrimitiveBuilder)Activator.CreateInstance(type,true);
                property.SetValue(builder,n);
                expected=shape=="sphere"?n*n:shape=="cylinder"?n+2:n+1;
            }
            var material=GeoMaterial(args);
            var model=GeoParent(args,position);
            if(((model.hideFlags|model.gameObject.hideFlags)&HideFlags.NotEditable)!=0)
                throw new ArgumentException("The model is protected.");
            var block=GeoPlace(model,(string)args["name"]??shape,position,rotation,size,material,builder);
            var mesh=Adapter.LoadCopy(block);
            mesh.Rebuild();
            int faceCount=mesh.FaceHandles.Count();
            if(faceCount!=expected || mesh.BadFaces.Count>0)
                throw new InvalidOperationException("Primitive failed geometry checks. Try a larger size or fewer sides.");
            return new {model=Id(model.gameObject),target=Id(block.gameObject),name=block.name,shape,size=V(size),sides,faceCount};
        }
    }
}
