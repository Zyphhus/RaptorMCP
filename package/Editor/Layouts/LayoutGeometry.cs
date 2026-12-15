using System;
using System.Collections.Generic;
using Raptor.Components;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // X/Z grid. Each room owns its four perimeter walls and the slabs
        // underneath and above them. Links fill only the remaining gap.
        static string[] BuildLayoutGeometry(RaptorModel model, Vector3[] centers, int[][] links,
            float roomSize, float corridorLength, float width, float height, float thickness,
            bool ceiling, Material floor, Material wall, Material roof)
        {
            float outer = roomSize + 2 * thickness;
            float span = corridorLength - 2 * thickness;
            if (!(span > .01f && width > 0 && roomSize - width > .02f && thickness > 0 && height > 0))
                throw new ArgumentException("Allow space for both wall thicknesses and a wall on each side of the opening.");

            // Side order is east, west, north, south. A link must open both
            // facing walls, even when the planner visits cells in reverse.
            var openings = new bool[centers.Length, 4];
            foreach (var link in links)
            {
                int a = link[0], b = link[1];
                var delta = centers[b] - centers[a];
                int side = Mathf.Abs(delta.x) > Mathf.Abs(delta.z)
                    ? (delta.x > 0 ? 0 : 1) : (delta.z > 0 ? 2 : 3);
                if (openings[a, side] || openings[b, side ^ 1])
                    throw new ArgumentException("Two corridors share the same doorway.");
                openings[a, side] = openings[b, side ^ 1] = true;
            }

            var ids = new List<string>();
            void Box(string label, Vector3 center, float x, float y, float z, Material material)
            {
                var block = GeoPlace(model, label, center, Quaternion.identity,
                    new Vector3(x, y, z), material, null);
                ids.Add(Id(block.gameObject));
            }

            void Slabs(string label, Vector3 center, float x, float z)
            {
                Box(label + " Floor", center - Vector3.up * (thickness / 2), x, thickness, z, floor);
                if (ceiling)
                    Box(label + " Ceiling", center + Vector3.up * (height + thickness / 2), x, thickness, z, roof);
            }

            string[] names = { " East", " West", " North", " South" };
            for (int i = 0; i < centers.Length; i++)
            {
                string room = $"Room {i:00}";
                Slabs(room, centers[i], outer, outer);
                for (int side = 0; side < 4; side++)
                {
                    // North and south own the corner squares.
                    bool eastWest = side < 2;
                    var normal = eastWest ? Vector3.right : Vector3.forward;
                    var along = eastWest ? Vector3.forward : Vector3.right;
                    float sign = side % 2 == 0 ? 1 : -1;
                    var mid = centers[i] + normal * (sign * (roomSize + thickness) / 2)
                        + Vector3.up * (height / 2);
                    float length = eastWest ? roomSize : outer;
                    void Panel(string suffix, float offset, float size)
                    {
                        Box(room + names[side] + suffix, mid + along * offset,
                            eastWest ? thickness : size, height, eastWest ? size : thickness, wall);
                    }
                    if (!openings[i, side]) Panel("", 0, length);
                    else
                    {
                        float piece = (length - width) / 2;
                        float offset = (length + width) / 4;
                        Panel(" A", -offset, piece);
                        Panel(" B", offset, piece);
                    }
                }
            }

            foreach (var link in links)
            {
                int a = link[0], b = link[1];
                string label = $"Corridor {a:00}-{b:00}";
                var center = (centers[a] + centers[b]) / 2;
                var delta = centers[b] - centers[a];
                bool alongX = Mathf.Abs(delta.x) > Mathf.Abs(delta.z);
                float breadth = width + 2 * thickness;
                Slabs(label, center, alongX ? span : breadth, alongX ? breadth : span);
                var side = (alongX ? Vector3.forward : Vector3.right) * ((width + thickness) / 2);
                var mid = center + Vector3.up * (height / 2);
                float x = alongX ? span : thickness, z = alongX ? thickness : span;
                Box(label + " A", mid - side, x, height, z, wall);
                Box(label + " B", mid + side, x, height, z, wall);
            }
            return ids.ToArray();
        }
    }
}

