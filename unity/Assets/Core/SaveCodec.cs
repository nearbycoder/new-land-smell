// The envelope round a save: magic, version, length, checksum, then the data squeezed by a small LZ and Huffman coder. Also the text form for export.
using System;
using System.Text;

namespace NLS
{
    /// <summary>The save is not one of ours, is damaged, or is from a newer game. Message is fit to show.</summary>
    public sealed class SaveException : Exception { public SaveException(string m, Exception inner = null) : base(m, inner) { } }

    public static class SaveCodec
    {
        public const ushort Version = 1; const uint Magic = 0x31534C4E;                       // "NLS1"
        const int Head = 18, MaxRaw = 8 << 20;

        public static byte[] Pack(byte[] raw)
        {
            var z = Huff(Lz(raw), out int lzLen); var o = new byte[Head + z.Length]; Put(o, 0, Magic); o[4] = (byte)Version; o[5] = Version >> 8; Put(o, 6, (uint)raw.Length); Put(o, 10, (uint)lzLen); Buffer.BlockCopy(z, 0, o, Head, z.Length); Put(o, 14, Crc(o)); return o;
        }
        public static byte[] Unpack(byte[] b) => Unpack(b, out _);
        public static byte[] Unpack(byte[] b, out int version)
        {
            version = 0; if (b == null || b.Length < Head || Get(b, 0) != Magic) throw new SaveException("This is not a New Land Smell save."); version = b[4] | b[5] << 8; if (version > Version || version == 0) throw new SaveException("This save is from a newer version of the game.");
            if (Get(b, 14) != Crc(b)) throw new SaveException("This save is damaged: part of it is missing or changed."); uint raw = Get(b, 6), lz = Get(b, 10); if (raw > MaxRaw || lz > MaxRaw * 2) throw new SaveException("This save is damaged: impossible size.");
            try { return UnLz(UnHuff(b, Head, (int)lz), (int)raw); } catch (Exception e) when (e is not SaveException) { throw new SaveException("This save is damaged.", e); }
        }

        public static string ToText(byte[] save) => "NLS:" + Convert.ToBase64String(save).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ":";
        public static byte[] FromText(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) throw new SaveException("There is nothing here to read."); var q = new StringBuilder(s.Length); foreach (char c in s) if (!char.IsWhiteSpace(c) && c != '\u200b' && c != '\ufeff') q.Append(c == '-' ? '+' : c == '_' ? '/' : c);
            string t = q.ToString(); int a = t.IndexOf("NLS:", StringComparison.Ordinal); if (a < 0) throw new SaveException("This does not look like a New Land Smell save. It should start with NLS:"); int e = t.IndexOf(':', a + 4); if (e < 0) throw new SaveException("The end of the save is missing. Copy all of it, up to the last colon.");
            t = t.Substring(a + 4, e - a - 4); while (t.Length % 4 != 0) t += "="; byte[] b; try { b = Convert.FromBase64String(t); } catch (FormatException x) { throw new SaveException("This save has been changed on the way here.", x); } Unpack(b); return b;
        }

        static void Put(byte[] b, int i, uint v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); b[i + 2] = (byte)(v >> 16); b[i + 3] = (byte)(v >> 24); }
        static uint Get(byte[] b, int i) => (uint)(b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24);
        static readonly uint[] table = MakeTable();
        static uint[] MakeTable() { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; } return t; }
        static uint Crc(byte[] b) { uint c = ~0u; for (int i = 0; i < b.Length; i++) { if (i >= 14 && i < 18) continue; c = table[(c ^ b[i]) & 255] ^ (c >> 8); } return ~c; }         // everything but the checksum itself

        // ---- LZ: runs of literals and copies, in the manner of LZ4
        static byte[] Lz(byte[] s)
        {
            int n = s.Length, i = 0, from = 0, w = 0; var o = new byte[n + n / 200 + 64]; var tab = new int[1 << 15]; Array.Fill(tab, -1);
            void Len(int v) { while (v >= 255) { o[w++] = 255; v -= 255; } o[w++] = (byte)v; }
            void Out(int lit, int len, int dist) { int a = Math.Min(15, lit), m = len == 0 ? 0 : Math.Min(15, len - 3); o[w++] = (byte)(a << 4 | m); if (a == 15) Len(lit - 15); Buffer.BlockCopy(s, from, o, w, lit); w += lit; if (len == 0) return; o[w++] = (byte)dist; o[w++] = (byte)(dist >> 8); if (m == 15) Len(len - 18); }
            while (i + 4 < n)
            {
                uint v = Get(s, i); int h = (int)(v * 2654435761u >> 17), j = tab[h]; tab[h] = i; if (j < 0 || i - j > 65535 || Get(s, j) != v) { i++; continue; }
                int len = 4; while (i + len < n && s[j + len] == s[i + len]) len++; if (w + (i - from) + (i - from) / 255 + len / 255 + 16 > o.Length) Array.Resize(ref o, o.Length * 2); Out(i - from, len, i - j); i += len; from = i;
            }
            if (w + (n - from) + (n - from) / 255 + 16 > o.Length) Array.Resize(ref o, o.Length + n); Out(n - from, 0, 0); Array.Resize(ref o, w); return o;
        }
        static byte[] UnLz(byte[] s, int n)
        {
            var o = new byte[n]; int i = 0, w = 0; int Len(int v) { int b; do { b = s[i++]; v += b; if (v > n) throw new SaveException("This save is damaged."); } while (b == 255); return v; }
            while (w < n) { int t = s[i++], lit = t >> 4, m = t & 15; if (lit == 15) lit = Len(15); Buffer.BlockCopy(s, i, o, w, lit); i += lit; w += lit; if (w >= n) break; int d = s[i] | s[i + 1] << 8; i += 2; int len = m == 15 ? Len(15) + 3 : m + 3; if (d == 0 || d > w || w + len > n) throw new SaveException("This save is damaged."); for (int k = 0; k < len; k++, w++) o[w] = o[w - d]; }
            return o;
        }

        // ---- Huffman, in blocks of 16 KB with their own tables (heights, life and tokens look nothing like each other)
        const int Block = 16384;
        static byte[] Huff(byte[] s, out int len)
        {
            len = s.Length; var o = new byte[s.Length + (s.Length / Block + 1) * 132 + 16]; int w = 0; var cnt = new int[256]; var ln = new byte[256]; var code = new uint[256];
            for (int a = 0; a < s.Length; a += Block)
            {
                int e = Math.Min(s.Length, a + Block); Array.Clear(cnt, 0, 256); for (int i = a; i < e; i++) cnt[s[i]]++; Lengths(cnt, ln); Codes(ln, code); for (int i = 0; i < 256; i += 2) o[w++] = (byte)(ln[i] | ln[i + 1] << 4);
                ulong acc = 0; int bits = 0; for (int i = a; i < e; i++) { int c = s[i]; acc = acc << ln[c] | code[c]; bits += ln[c]; while (bits >= 8) { bits -= 8; if (w == o.Length) Array.Resize(ref o, w * 2); o[w++] = (byte)(acc >> bits); } } if (bits > 0) { if (w == o.Length) Array.Resize(ref o, w * 2); o[w++] = (byte)(acc << 8 - bits); }
            }
            Array.Resize(ref o, w); return o;
        }
        static byte[] UnHuff(byte[] s, int p, int n)
        {
            var o = new byte[n]; var ln = new byte[256]; var look = new ushort[1 << 15];
            for (int a = 0; a < n; a += Block)
            {
                for (int i = 0; i < 256; i += 2) { byte b = s[p++]; ln[i] = (byte)(b & 15); ln[i + 1] = (byte)(b >> 4); }
                Array.Clear(look, 0, look.Length); uint c = 0; int used = 0; for (int l = 1; l <= 15; l++) { for (int i = 0; i < 256; i++) if (ln[i] == l) { int at = (int)(c << 15 - l), k = 1 << 15 - l; if (at + k > 1 << 15) throw new SaveException("This save is damaged."); for (int q = 0; q < k; q++) look[at + q] = (ushort)(i | l << 8); c++; used++; } c <<= 1; }
                if (used == 0) throw new SaveException("This save is damaged."); int e = Math.Min(n, a + Block); ulong acc = 0; int bits = 0;
                for (int i = a; i < e; i++) { while (bits < 15) { acc = acc << 8 | (p < s.Length ? s[p] : 0u); p++; bits += 8; } int v = look[(acc >> bits - 15) & 0x7FFF], l = v >> 8; if (l == 0) throw new SaveException("This save is damaged."); bits -= l; o[i] = (byte)v; }
                p -= bits / 8;
            }
            return o;
        }
        static void Lengths(int[] cnt, byte[] ln)
        {
            var f = new int[256]; Array.Copy(cnt, f, 256); var w = new long[512]; var up = new int[512]; var alive = new int[512];
            while (true)
            {
                int n = 0, next = 256, last = 0; for (int i = 0; i < 256; i++) if (f[i] > 0) { w[i] = f[i]; alive[n++] = i; last = i; } Array.Clear(ln, 0, 256); if (n == 1) { ln[last] = 1; return; } if (n == 0) return;
                Array.Sort(alive, 0, n, System.Collections.Generic.Comparer<int>.Create((a, b) => w[a] != w[b] ? w[a].CompareTo(w[b]) : a.CompareTo(b))); var leaf = new int[n]; Array.Copy(alive, leaf, n); int li = 0, ni = 256;
                int Least() { if (li < n && (ni >= next || w[leaf[li]] <= w[ni])) return leaf[li++]; return ni++; }
                for (int k = 1; k < n; k++) { int a = Least(), b = Least(); w[next] = w[a] + w[b]; up[a] = up[b] = next++; }
                int root = next - 1, most = 0; for (int i = 0; i < n; i++) { int d = 0, q = leaf[i]; while (q != root) { q = up[q]; d++; } ln[leaf[i]] = (byte)Math.Min(d, 200); most = Math.Max(most, d); } if (most <= 15) return;
                for (int i = 0; i < 256; i++) if (f[i] > 0) f[i] = (f[i] + 3) / 4 + 1;                                                                       // flatten and try again: codes must fit 15 bits
            }
        }
        static void Codes(byte[] ln, uint[] code) { uint c = 0; for (int l = 1; l <= 15; l++) { for (int i = 0; i < 256; i++) if (ln[i] == l) code[i] = c++; c <<= 1; } }
    }
}
