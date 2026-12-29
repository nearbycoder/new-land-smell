using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;

/// One material on one moving node, as the workshop writes it: right-handed, +Y up, +Z front, one dye word 0xAARRGGBB per corner.
sealed class Part
{
    public string Node, Mat;
    public Vector3[] P, N;
    public uint[] Dye;
    public int[] I;
    public float[] Ao;      // only in what was baked
}

sealed class Model
{
    public string Name;
    public List<Part> Parts = new();
    public Vector3 Min = new(float.MaxValue), Max = new(float.MinValue);
    public int Tris, Verts;
    public Vector3 Size => Max - Min;

    /// Reads a .bsm; a file that is being written right now is tried again for a moment.
    public static Model Load(string path)
    {
        for (int k = 0; ; k++)
            try { return Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllBytes(path)); }
            catch (Exception e) when (k < 4 && (e is InvalidDataException || e is IOException && e is not FileNotFoundException)) { Thread.Sleep(150); }
    }

    /// A baked file, turned back into the workshop's right-handed space.
    public static Model Of(string path)
    {
        var m = new Model { Name = Path.GetFileNameWithoutExtension(path) + " (baked)" };
        foreach (var b in Bake.Read(path))
        {
            for (int i = 0; i < b.P.Length; i++) { b.P[i].X = -b.P[i].X; b.N[i].X = -b.N[i].X; m.Min = Vector3.Min(m.Min, b.P[i]); m.Max = Vector3.Max(m.Max, b.P[i]); }
            for (int i = 0; i < b.I.Length; i += 3) (b.I[i + 1], b.I[i + 2]) = (b.I[i + 2], b.I[i + 1]);
            m.Parts.Add(new Part { Node = b.Node, Mat = b.Mat, P = b.P, N = b.N, Dye = b.Dye, I = b.I, Ao = b.Ao }); m.Tris += b.I.Length / 3; m.Verts += b.P.Length;
        }
        return m;
    }

    static Model Parse(string name, byte[] b)
    {
        int at = 0;
        void Need(long n) { if (n < 0 || at + n > b.Length) throw new InvalidDataException($"{name}: the file ends early"); }
        int Int() { Need(4); int v = BitConverter.ToInt32(b, at); at += 4; return v; }
        float Flt() { float v = BitConverter.ToSingle(b, at); at += 4; return v; }
        string Str() { int n = Int(); if (n > 4096) throw new InvalidDataException($"{name}: not a BSM2 file"); Need(n); var s = Encoding.ASCII.GetString(b, at, n); at += n; return s; }
        if (Str() != "BSM2") throw new InvalidDataException($"{name}: not a BSM2 file");
        var m = new Model { Name = name };
        int parts = Int();
        for (int q = 0; q < parts; q++)
        {
            var p = new Part { Node = Str(), Mat = Str() };
            int n = Int(); Need(n * 28L);
            p.P = new Vector3[n]; p.N = new Vector3[n]; p.Dye = new uint[n];
            for (int i = 0; i < n; i++)
            {
                p.P[i] = new Vector3(Flt(), Flt(), Flt());
                var v = new Vector3(Flt(), Flt(), Flt()); float l = v.Length();
                p.N[i] = l > 1e-6f && float.IsFinite(l) ? v / l : Vector3.Zero;
                p.Dye[i] = BitConverter.ToUInt32(b, at); at += 4;
                if (!float.IsFinite(p.P[i].X + p.P[i].Y + p.P[i].Z)) throw new InvalidDataException($"{name}: a corner of {p.Node}/{p.Mat} is not a number");
            }
            int c = Int(); Need(c * 4L); p.I = new int[c];
            for (int i = 0; i < c; i++) { p.I[i] = BitConverter.ToInt32(b, at); at += 4; if ((uint)p.I[i] >= (uint)n) throw new InvalidDataException($"{name}: an index of {p.Node}/{p.Mat} is out of range"); }
            if (c % 3 != 0) throw new InvalidDataException($"{name}: {p.Node}/{p.Mat} has a broken triangle");
            foreach (var i in p.I) { m.Min = Vector3.Min(m.Min, p.P[i]); m.Max = Vector3.Max(m.Max, p.P[i]); }
            m.Tris += c / 3; m.Verts += n;
            if (c > 0) m.Parts.Add(p);
        }
        if (m.Tris == 0) throw new InvalidDataException($"{name}: no triangles");
        return m;
    }

    /// A thing that stands has only its roots below the ground.
    public bool Stands => Max.Y > 0.02f && Min.Y >= -0.75f && -Min.Y < Max.Y * 0.75f;
}
