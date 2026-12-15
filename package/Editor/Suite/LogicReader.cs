using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaptorMcp
{
    // The optional Logic module may be absent. Isolate all version-specific reads
    // here. Only the public Logic data, catalog and validator are used.
    internal static class LogicReader
    {
        static Type Resolve(string type) => Type.GetType("RaptorLogic." + type + ", RaptorLogic.Core");
        static Type Require(string type) => Resolve(type) ??
            throw new InvalidOperationException("RAPTOR Logic unavailable or incompatible. Missing " + type + ".");
        internal static bool Available => Resolve("RaptorLogicObject") != null;

        internal static object Read(object owner, string name)
        {
            if (owner == null) return null;
            Type t = owner as Type ?? owner.GetType();
            object instance = owner is Type ? null : owner;
            var field = t.GetField(name);
            if (field != null) return field.GetValue(instance);
            var prop = t.GetProperty(name);
            if (prop != null) return prop.GetValue(instance);
            throw new MissingMemberException(t.FullName, name);
        }

        internal static string Text(object owner, string name) => Read(owner,name)?.ToString();
        internal static IEnumerable<object> Rows(object owner, string name) =>
            Read(owner,name) is IEnumerable list ? list.Cast<object>().Where(x => x != null) : Enumerable.Empty<object>();
        internal static IEnumerable<object> Kinds() => Rows(Require("LogicCatalog"), "All");

        internal static Component[] Owners()
        {
            Type type = Require("RaptorLogicObject");
            return SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren(type, true)).Where(c => c).ToArray();
        }

        internal static IEnumerable<object> Validate(Component owner, HashSet<string> ids)
        {
            object graph = Read(owner, "graph");
            if (graph == null) throw new InvalidOperationException("Missing graph data.");
            Type ctxType = Require("LogicValidationContext");
            object context = Activator.CreateInstance(ctxType);
            ctxType.GetField("ownerLogicId").SetValue(context, Text(owner,"LogicId"));
            ctxType.GetField("ownerIsBrain").SetValue(context, Read(owner,"IsBrain"));
            ctxType.GetField("objectExists").SetValue(context, new Func<string,bool>(ids.Contains));
            var check = owner.GetType().GetMethod("HasCapability", new[] {typeof(string)});
            if (check != null)
                ctxType.GetField("ownerHasCapability").SetValue(context, check.CreateDelegate(typeof(Func<string,bool>), owner));
            var method = Require("LogicGraphValidator").GetMethod("Validate",
                BindingFlags.Public | BindingFlags.Static, null, new[] {graph.GetType(),ctxType}, null);
            if (method == null) throw new MissingMethodException("RAPTOR Logic Validate(graph, context) unavailable.");
            return ((IEnumerable)method.Invoke(null, new[] {graph,context})).Cast<object>();
        }
    }
}
