using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using RaptorLogic;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static T LogicEnum<T>(JObject a, string key) where T : struct, Enum
        {
            string name = LogicString(a,key);
            foreach (string item in Enum.GetNames(typeof(T)))
                if (item.Equals(name,StringComparison.OrdinalIgnoreCase)) return Enum.Parse<T>(item);
            throw new ArgumentException("Unknown " + key + ": " + name);
        }

        static LogicValue LogicValueFrom(JObject a, LogicType type)
        {
            var raw = a["value"] ?? throw new ArgumentException("Supply value.");
            switch (type)
            {
                case LogicType.Number when raw.Type == JTokenType.Integer || raw.Type == JTokenType.Float:
                    double n = (double)raw;
                    if (!double.IsFinite(n)) throw new ArgumentException("Expected a finite number.");
                    return LogicValue.Number(n);
                case LogicType.Truth when raw.Type == JTokenType.Boolean:
                    return LogicValue.Truth((bool)raw);
                case LogicType.Text when raw.Type == JTokenType.String && ((string)raw).Length <= 4096:
                    return LogicValue.Text((string)raw);
                case LogicType.Chip: return LogicValue.Chip(LogicString(a,"value"));
                case LogicType.Item: return LogicValue.Item(LogicString(a,"value"));
                case LogicType.Team when raw.Type == JTokenType.Integer: return LogicValue.Team((int)raw);
                case LogicType.Object:
                    string id = LogicString(a,"value");
                    if (id == LogicValue.ThisToken) return LogicValue.This;
                    if (id == LogicValue.NobodyToken) return LogicValue.Nobody(type);
                    LogicRequireObject(id);
                    return LogicValue.Object(id);
                case LogicType.Player:
                    string player = LogicString(a,"value");
                    if (player == LogicValue.PlayerToken) return LogicValue.ThePlayer;
                    if (player == LogicValue.NobodyToken) return LogicValue.Nobody(type);
                    throw new ArgumentException("Expected @player or @nobody.");
                default: throw new ArgumentException("Invalid or unsupported value for " + type);
            }
        }

        static object LogicValueInfo(LogicValue v)
        {
            if (v.IsNone) return null;
            object value = v.type switch
            {
                LogicType.Number or LogicType.Team => v.number,
                LogicType.Truth => v.number != 0,
                _ => v.text
            };
            return new {type = v.type.ToString(),value};
        }

        static object LogicInputs(JObject a)
        {
            var graph = LogicResolveGraph(a).graph;
            string node = LogicString(a,"node");
            var record = graph.FindNode(node);
            if (record == null || !LogicCatalog.TryGet(record.kind,out var kind))
                throw new ArgumentException("Cannot resolve node.");
            var pins = new List<LogicPin>();
            LogicPins.Build(kind,LogicPins.Arity(kind,record.arity),pins);
            return new {node, record.kind, nodeTarget = record.target, targetType = kind.target.ToString(),
                position = new[] {record.pos.x, record.pos.y},
                pins = pins.Select(pin =>
                {
                    var p = pin.port;
                    bool ok = LogicGraphValidator.TryResolvePin(graph,node,pin.Id,out var resolved);
                    return new {
                        id = pin.Id, p.label, direction = p.dir.ToString(), type = (ok ? resolved.type : p.type).ToString(),
                        wired = graph.wires.Any(w => w.toNode == node && w.toPin == pin.Id || w.fromNode == node && w.fromPin == pin.Id),
                        defaultValue = LogicValueInfo(p.def),
                        currentOverride = record.TryGetInline(pin.Id, out var current) ? LogicValueInfo(current) : null,
                        p.unit, p.choices,
                        min = double.IsFinite(p.min) ? (double?)p.min : null,
                        max = double.IsFinite(p.max) ? (double?)p.max : null
                    };
                }).ToArray() };
        }

        static object LogicSetInput(JObject a) => LogicWrite(a,"Set Logic input",g =>
        {
            string node = LogicString(a,"node"), pin = LogicString(a,"pin");
            if (!LogicGraphValidator.TryResolvePin(g,node,pin,out var info))
                throw new ArgumentException("No such pin. Inspect the node with logic_inputs.");
            if (info.pin.Dir != PortDir.DataIn && info.pin.Dir != PortDir.Property)
                throw new ArgumentException("Only data inputs and properties take values.");
            if (g.wires.Any(w=>w.toNode == node && w.toPin == pin))
                throw new InvalidOperationException("This pin has an incoming wire.");
            if (a["clear"] != null && a["clear"].Type != JTokenType.Boolean)
                throw new ArgumentException("clear must be a Boolean.");
            if (a.Value<bool?>("clear") == true)
            {
                if (a["value"] != null) throw new ArgumentException("Pass either clear or value.");
                return LogicGraphEdits.ClearInline(g,node,pin);
            }
            var value = LogicValueFrom(a,LogicEnum<LogicType>(a,"type"));
            if (value.type == LogicType.Number &&
                (value.number < info.pin.port.min || value.number > info.pin.port.max))
                throw new ArgumentException("Numeric value is outside the port limits. See logic_inputs.");
            return LogicGraphEdits.SetInline(g,node,pin,value);
        });

        static object LogicVariable(JObject a) => LogicWrite(a,"Declare Logic variable",g =>
        {
            var type = LogicEnum<LogicType>(a,"type");
            var scope = a["scope"] == null ? VarScope.Graph : LogicEnum<VarScope>(a,"scope");
            var initial = a["value"] == null ? LogicValue.None : LogicValueFrom(a,type);
            return LogicGraphEdits.DeclareVariable(g,LogicString(a,"name"),type,scope,initial);
        });

        static object LogicTimer(JObject a) => LogicWrite(a,"Declare Logic timer",g =>
        {
            float seconds = LogicNumber(a,"length");
            if (seconds < 0) throw new ArgumentException("Expected a nonnegative timer length.");
            var direction = a["direction"] == null ? TimerDirection.Down : LogicEnum<TimerDirection>(a,"direction");
            return LogicGraphEdits.DeclareTimer(g,LogicString(a,"name"),seconds,direction);
        });
    }
}
