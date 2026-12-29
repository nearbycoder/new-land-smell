// The save. A side file first, then swapped in, with the last good one kept as a backup; every read is checked and the newest good copy wins.
// A damaged file is kept beside the save (.bad), never deleted. In a browser the same files live in IndexedDB, with an instant copy in localStorage for a tab that closes.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace NLS
{
    public static class Store
    {
        const uint Magic = 0x31534C4E;      // "NLS1"
        const int Version = 1;              // of this envelope; the rules version their own part
        const string Open_ = "[island]", Close_ = "[/island]", Key = "nls.save";
        static string dir; static long seq;
        public static string Problem = "";          // what went wrong last, for the settings page
        public static bool Recovered;               // the last Load had to use a backup or start again
        public static bool Rescue;                  // set while the page is closing: also write the instant copy
        public static DateTime SavedAt;             // UTC
        public static string Dir { get => dir ??= Path.Combine(Application.persistentDataPath, Dev.SaveSlot); set => dir = value; }
        static string P(string ext) => Path.Combine(Dir, "island" + ext);
        public static bool Any { get { try { return File.Exists(P(".sav")) || File.Exists(P(".bak")); } catch { return false; } } }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void NlsFlush();
        [DllImport("__Internal")] static extern int NlsPut(string k, string v);
        [DllImport("__Internal")] static extern string NlsGet(string k);
        [DllImport("__Internal")] static extern void NlsHook();
        static string WebKey => Key + ":" + new Uri(Application.absoluteURL).AbsolutePath + Dev.SaveSlot;
        static void Flush() => NlsFlush();
        static void MirrorPut(byte[] b) { NlsPut(WebKey, b == null ? "" : Convert.ToBase64String(b)); }
        static byte[] MirrorGet() { var s = NlsGet(WebKey); return string.IsNullOrEmpty(s) ? null : Convert.FromBase64String(s); }
        public static void Hook() => NlsHook();
        [DllImport("__Internal")] static extern void NlsShown();
        public static void Shown() => NlsShown();
#else
        static void Flush() { } static void MirrorPut(byte[] b) { } static byte[] MirrorGet() => null; public static void Hook() { } public static void Shown() { }
#endif

        // ---- envelope: magic, version, sequence, time saved, flags (1 = deflated), length, CRC of everything after it
        static byte[] Pack(byte[] body, long q, DateTime at)
        {
            byte[] small = Squeeze(body); bool z = small.Length < body.Length * .95f; if (!z) small = body;
            var m = new MemoryStream(small.Length + 40); var w = new BinaryWriter(m); w.Write(Magic); w.Write(0u); w.Write(Version); w.Write(q); w.Write(at.Ticks); w.Write((byte)(z ? 1 : 0)); w.Write(small.Length); w.Write(small); w.Flush();
            var b = m.ToArray(); uint c = Crc(b, 8); b[4] = (byte)c; b[5] = (byte)(c >> 8); b[6] = (byte)(c >> 16); b[7] = (byte)(c >> 24); return b;
        }
        static byte[] Unpack(byte[] b, out long q, out DateTime at)
        {
            if (b == null || b.Length < 33) throw new FormatException("too short"); var r = new BinaryReader(new MemoryStream(b)); if (r.ReadUInt32() != Magic) throw new FormatException("not a save");
            if (r.ReadUInt32() != Crc(b, 8)) throw new FormatException("damaged"); int v = r.ReadInt32(); if (v > Version) throw new NotSupportedException("from a newer version of the game");
            q = r.ReadInt64(); long t = r.ReadInt64(); at = t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t, DateTimeKind.Utc) : DateTime.UtcNow; bool z = (r.ReadByte() & 1) != 0; int n = r.ReadInt32(); if (n < 0 || n > b.Length) throw new FormatException("damaged"); var body = r.ReadBytes(n); return z ? Swell(body) : body;
        }
        static byte[] Squeeze(byte[] b) { var m = new MemoryStream(b.Length / 3 + 64); using (var d = new DeflateStream(m, System.IO.Compression.CompressionLevel.Fastest, true)) d.Write(b, 0, b.Length); return m.ToArray(); }
        static byte[] Swell(byte[] b) { var m = new MemoryStream(b.Length * 4); using (var d = new DeflateStream(new MemoryStream(b), CompressionMode.Decompress)) d.CopyTo(m); return m.ToArray(); }
        static uint[] table;
        static uint Crc(byte[] b, int from)
        {
            if (table == null) { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1; t[i] = c; } table = t; }
            uint r = 0xFFFFFFFF; for (int i = from; i < b.Length; i++) r = table[(r ^ b[i]) & 255] ^ r >> 8; return ~r;
        }

        /// <summary>True when it is safely down. Never throws: a full disk must not stop the game.</summary>
        public static bool Save(Game g)
        {
            byte[] b; try { SavedAt = DateTime.UtcNow; b = Pack(g.Save(), ++seq, SavedAt); } catch (Exception e) { Problem = "could not write the save: " + e.Message; Main.Oops("Store.Save", e); return false; }
            bool ok = false; try { Put(b); ok = true; Problem = ""; } catch (Exception e) { Problem = "could not write the save: " + e.Message; Debug.LogWarning("STORE " + Problem); }
            try { if (Rescue) MirrorPut(b); if (ok) Flush(); } catch (Exception e) { Debug.LogWarning("STORE " + e.Message); }
            return ok || Rescue;
        }
        static void Put(byte[] b)
        {
            Directory.CreateDirectory(Dir); string f = P(".sav"), tmp = P(".tmp"), bak = P(".bak");
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(b, 0, b.Length); s.Flush(Application.platform != RuntimePlatform.WebGLPlayer); }
            if (File.Exists(f)) { if (File.Exists(bak)) File.Delete(bak); File.Move(f, bak); }     // whatever moment the power goes, one of the three files is whole
            File.Move(tmp, f);
        }

        /// <summary>The newest good copy, or null for a new game. `gone` = seconds since it was written.</summary>
        public static Game Load(out double gone)
        {
            gone = 0; Problem = ""; Recovered = false; var found = new List<(long q, DateTime at, byte[] body, string from)>(); bool bad = false;
            void Look(string from, Func<byte[]> get)
            {
                byte[] b; try { b = get(); } catch (Exception e) { bad = true; Problem += from + ": " + e.Message + ". "; return; }
                if (b == null || b.Length == 0) return;
                try { var body = Unpack(b, out long q, out var at); found.Add((q, at, body, from)); seq = Math.Max(seq, q); } catch (Exception e) { bad = true; Problem += from + ": " + e.Message + ". "; if (from != "tmp") Aside(b, from); }
            }
            byte[] F(string x) { var p = P(x); return File.Exists(p) ? File.ReadAllBytes(p) : null; }
            Look("sav", () => F(".sav")); Look("bak", () => F(".bak")); Look("tmp", () => F(".tmp")); Look("page", MirrorGet);
            found.Sort((a, b) => b.q.CompareTo(a.q));
            foreach (var f in found) try
                {
                    var g = Game.Load(f.body); SavedAt = f.at; gone = Math.Max(0, (DateTime.UtcNow - f.at).TotalSeconds); Recovered = bad; if (bad) Debug.LogWarning("STORE used " + f.from + ". " + Problem); return g;
                }
                catch (Exception e) { bad = true; Problem += f.from + ": " + e.Message + ". "; Aside(f.body, f.from); }
            if (bad) { Recovered = true; Debug.LogWarning("STORE no good copy left, starting new. " + Problem); }
            return null;
        }
        static void Aside(byte[] b, string from) { try { Directory.CreateDirectory(Dir); File.WriteAllBytes(P("." + from + ".bad"), b); } catch { } }

        /// <summary>Clears the slot. The old save stays beside it as .old.</summary>
        public static void Forget()
        {
            try { if (File.Exists(P(".sav"))) File.Copy(P(".sav"), P(".old"), true); foreach (var x in new[] { ".sav", ".bak", ".tmp" }) if (File.Exists(P(x))) File.Delete(P(x)); } catch (Exception e) { Problem = e.Message; Debug.LogWarning("STORE " + e.Message); }
            try { MirrorPut(null); Flush(); } catch { }
        }
        /// <summary>For tests: damages the save the way a dying disk would.</summary>
        public static void Spoil(string what) { try { var p = P(what == "bak" ? ".bak" : ".sav"); if (what == "cut") { var b = File.ReadAllBytes(p); Array.Resize(ref b, b.Length / 2); File.WriteAllBytes(p, b); } else { var b = File.ReadAllBytes(p); for (int i = b.Length / 2; i < b.Length / 2 + 40; i++) b[i] ^= 0x5A; File.WriteAllBytes(p, b); } Flush(); } catch (Exception e) { Debug.LogWarning("STORE " + e.Message); } }

        // ---- as text, to copy somewhere safe
        public static string ToText(Game g) { try { return Open_ + Convert.ToBase64String(Pack(g.Save(), seq, DateTime.UtcNow)) + Close_; } catch (Exception e) { Main.Oops("Store.ToText", e); return ""; } }
        /// <summary>Reads exported text however a chat wrapped or quoted it. Null and one short line when it cannot.</summary>
        public static Game FromText(string text, out string why)
        {
            why = null; try
            {
                text ??= ""; int a = text.IndexOf(Open_, StringComparison.Ordinal), z = text.IndexOf(Close_, StringComparison.Ordinal); if (a >= 0) text = text.Substring(a + Open_.Length, Math.Max(0, (z > a ? z : text.Length) - a - Open_.Length)); else if (z >= 0) text = text.Substring(0, z);
                var b = new StringBuilder(text.Length); foreach (char c in text) if (c < 128 && (char.IsLetterOrDigit(c) || c is '+' or '/' or '=')) b.Append(c);
                if (b.Length == 0) { why = "There is no island in that text."; return null; }
                return Game.Load(Unpack(Convert.FromBase64String(b.ToString()), out _, out _));
            }
            catch (NotSupportedException) { why = "That island is from a newer version of the game."; }
            catch (FormatException e) when (e.Message == "damaged") { why = "Part of that text is missing or changed."; }
            catch (Exception) { why = "That does not look like a whole island. Copy all of it, brackets included."; }
            return null;
        }
        public static byte[] Bytes(Game g) => Pack(g.Save(), seq, DateTime.UtcNow);
        public static Game Parse(byte[] b) { try { return Game.Load(Unpack(b, out _, out _)); } catch { return FromText(Encoding.UTF8.GetString(b), out _); } }
    }
}
