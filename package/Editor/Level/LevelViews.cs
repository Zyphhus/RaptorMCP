using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        static void RegisterViews()
        {
            Add("level_views", "Render one 2x2 PNG sheet, iso and top above front and side. Optional target frames its rendered subtree in context. Overall width and height must be even, 128..1024 (default 1024x768). studio defaults to true. Requires built meshes and graphics.", false, LevelViews);
        }

        static object LevelViews(JObject a)
        {
            int width = VisualPixels(a,"width",1024), height = VisualPixels(a,"height",768);
            if (width < 128 || height < 128 || width % 2 != 0 || height % 2 != 0)
                throw new ArgumentException("Use even dimensions between 128 and 1024 for the sheet.");
            int w = width / 2, h = height / 2;
            bool studio = a["studio"] == null || LevelFlag(a,"studio");
            var request = new JObject { ["width"]=w, ["height"]=h, ["studio"]=studio };
            if (a["target"] != null) request["target"] = a["target"].DeepClone();
            var views = new[] { "iso", "top", "front", "side" };
            var panels = new JArray();
            Texture2D sheet = null, tile = null;
            try
            {
                sheet = new Texture2D(width,height,TextureFormat.RGBA32,false);
                tile = new Texture2D(w,h,TextureFormat.RGBA32,false);
                var seam = new Color32(10,15,20,255);
                for (int i = 0; i < views.Length; i++)
                {
                    request["view"] = views[i];
                    var panel = JObject.FromObject(LevelPreview(request));
                    byte[] png = Convert.FromBase64String(panel.Value<string>("pngBase64"));
                    panel.Remove("pngBase64");
                    if (!tile.LoadImage(png,false) || tile.width != w || tile.height != h)
                        throw new InvalidOperationException("Could not decode the " + views[i] + " preview.");

                    // Texture rows start at the bottom. Report panel offsets from the upper left.
                    int x = (i % 2) * w, y = (i / 2) * h;
                    var pixels = tile.GetPixels32();
                    int column = x == 0 ? w - 1 : 0, row = y == 0 ? 0 : h - 1;
                    for (int j = 0; j < h; j++) pixels[j*w+column] = seam;
                    for (int j = 0; j < w; j++) pixels[row*w+j] = seam;
                    sheet.SetPixels32(x,h-y,w,h,pixels);
                    panel["left"] = x;
                    panel["top"] = y;
                    panels.Add(panel);
                }
                sheet.Apply(false,false);
                return new { pngBase64=Convert.ToBase64String(sheet.EncodeToPNG()), width,height,studio,panels };
            }
            finally
            {
                if (tile) UnityEngine.Object.DestroyImmediate(tile);
                if (sheet) UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}
