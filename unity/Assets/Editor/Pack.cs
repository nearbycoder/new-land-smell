using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>The twelve surface sets as two 4 x 3 sheets, which the importer cuts into texture arrays with the right compression for every platform.</summary>
public static class Pack
{
    public const string Dir = "Assets/Resources/Tex/", Out = "Assets/Tex/", A = Out + "LandA.png", N = Out + "LandN.png";

    /// <summary>True when something was written. Needs at least the seven ground sets; a missing one is filled with a grey stand-in so the order never shifts.</summary>
    public static bool Land(bool force = false)
    {
        bool did = false; foreach (var (sheet, tail, blank) in new[] { (A, "_a", new Color32(120, 115, 108, 190)), (N, "_n", new Color32(128, 128, 255, 128)) })
        {
            var files = NLS.Refs.Layers.Select(n => new[] { Dir + n + tail + ".png", Out + n + tail + ".png" }.FirstOrDefault(File.Exists)).ToArray(); if (files.Count(f => f != null) < 7) continue;
            if (!force && File.Exists(sheet) && files.All(f => f == null || File.GetLastWriteTimeUtc(f) <= File.GetLastWriteTimeUtc(sheet))) continue;
            var pics = files.Select(f => { if (f == null) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); t.LoadImage(File.ReadAllBytes(f)); return t; }).ToArray(); int s = Mathf.Min(1024, pics.Where(p => p).Max(p => p.width));
            var all = new Color32[s * 4 * s * 3];
            for (int i = 0; i < 12; i++)
            {
                int cx = i % 4 * s, cy = (2 - i / 4) * s; var p = i < pics.Length ? pics[i] : null; var px = p ? p.GetPixels32() : null; int k = p ? p.width : 0;      // the importer counts from the top left
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) all[(cy + y) * s * 4 + cx + x] = p ? px[y * p.height / s * k + x * k / s] : blank;
                if (p) Object.DestroyImmediate(p);
            }
            var o = new Texture2D(s * 4, s * 3, TextureFormat.RGBA32, false, true); o.SetPixels32(all); Directory.CreateDirectory(Out); File.WriteAllBytes(sheet, o.EncodeToPNG()); Object.DestroyImmediate(o); did = true; Debug.Log($"SETUP packed {sheet} from {files.Count(f => f != null)} sets at {s}");
        }
        return did;
    }
}
