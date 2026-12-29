// Small pictures of real models for postcards and choices: drawn once into a texture, off to the side, in studio light. Also the bridge to parts other people own.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NLS
{
    public sealed class Snap
    {
        readonly Dictionary<string, RenderTexture> kept = new(); readonly Queue<string> old = new(); static readonly int IA = Shader.PropertyToID("_IA"), IB = Shader.PropertyToID("_IB");
        /// <summary>A transparent picture of a model, or null when there is no such model.</summary>
        public Texture Of(string name, int w = 420, int h = 300, float yaw = 28)
        {
            if (string.IsNullOrEmpty(name)) return null; if (kept.TryGetValue(name, out var rt) && rt && rt.IsCreated()) return rt;
            var m = Models.Get(name); if (m == null || !m.Ok || m.Nodes.Length == 0) return null;
            if (!rt) { rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "Snap " + name }; kept[name] = rt; old.Enqueue(name); while (old.Count > 10) { var o = old.Dequeue(); if (kept.Remove(o, out var x) && x) { x.Release(); Object.Destroy(x); } } }
            var b = m.Bounds; float size = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z) * .85f, .05f), k = 2f / size; Vector3 c = b.center; var turn = Quaternion.Euler(0, yaw, 0);
            var view = Matrix4x4.TRS(new Vector3(0, .62f, -5.2f), Quaternion.Euler(6.5f, 0, 0), new Vector3(1, 1, -1)).inverse; var proj = Matrix4x4.Perspective(28, w / (float)h, .5f, 20);
            var cb = new CommandBuffer { name = "Snap" }; cb.SetRenderTarget(rt); cb.ClearRenderTarget(true, true, Color.clear); cb.SetViewProjectionMatrices(view, proj); var mp = new MaterialPropertyBlock(); mp.SetVectorArray(IA, new[] { Vector4.zero }); mp.SetVectorArray(IB, new[] { Vector4.zero }); var root = Matrix4x4.TRS(Vector3.zero, turn, Vector3.one * k) * Matrix4x4.Translate(-c);
            foreach (var n in m.Nodes) if (n.Mesh) { var mat = m.Thin || n.Thin ? Models.MatThin : Models.Mat; if (!mat) continue; int pass = Mathf.Max(0, mat.FindPass("UniversalForward")); cb.DrawMeshInstanced(n.Mesh, 0, mat, pass, new[] { root * Matrix4x4.Translate(n.Pivot) }, 1, mp); }
            Graphics.ExecuteCommandBuffer(cb); cb.Release(); return rt;
        }
    }

    /// <summary>Calls into parts that may still be missing or asleep. Nothing here may ever throw at the player.</summary>
    public static class Link
    {
        public static void Snd(string id, float vol = 1) { if (Sound.I) try { Sound.I.Play(id, null, vol, 1); } catch { } }
        public static bool InsideReady => Inside.I && Inside.I.isActiveAndEnabled;
        public static bool Spot(string id, out Vector3 at) { at = default; if (!InsideReady) return false; at = Inside.I.Spot(id); return at != Vector3.zero; }
        public static void InsideShow(bool on) { if (!InsideReady) return; if (on) Inside.I.Open(); else Inside.I.Close(); }
        public static void Hover(string id) { if (InsideReady) Inside.I.Hover(id); }
    }
}
