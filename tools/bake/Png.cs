using System;
using System.IO;
using System.IO.Compression;
using System.Text;

/// An RGB picture, a PNG writer and a 5 x 7 font.
sealed class Pic
{
    public readonly int W, H; public readonly byte[] D;
    public Pic(int w, int h) { W = w; H = h; D = new byte[w * h * 3]; }
    public void Set(int x, int y, int rgb) { if ((uint)x >= (uint)W || (uint)y >= (uint)H) return; int i = (y * W + x) * 3; D[i] = (byte)(rgb >> 16); D[i + 1] = (byte)(rgb >> 8); D[i + 2] = (byte)rgb; }
    public void Fill(int x, int y, int w, int h, int rgb) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Set(i, j, rgb); }

    const string Font = "000000000000005F00000007000700147F147F14242A7F2A12231308646236495522500005030000001C2241000041221C00082A1C2A0808083E08080050300000080808080800606000002010080402"
        + "3E5149453E00427F400042615149462141454B311814127F1027454545393C4A49493001710905033649494936064949291E0036360000005636000000081422411414141414412214080002015109063249794 13E"
        + "7E1111117E7F494949363E414141227F4141221C7F494949417F090901013E414151327F0808087F00417F41002040413F017F081422417F404040407F0204027F7F0408107F3E4141413E7F090909063E4151215E7F09192946"
        + "464949493101017F01013F4040403F1F2040201F7F2018207F63140814630304780403615149454300007F4141020408102041417F000004020102044040404040";
    static readonly byte[] F = Convert.FromHexString(Font.Replace(" ", ""));
    public int Text(int x, int y, string s, int size, int rgb)
    {
        foreach (var c in s.ToUpperInvariant())
        {
            int k = c - 32; if (k >= 0 && k * 5 + 5 <= F.Length) for (int i = 0; i < 5; i++) for (int j = 0; j < 7; j++) if ((F[k * 5 + i] >> j & 1) != 0) Fill(x + i * size, y + j * size, size, size, rgb);
            x += 6 * size;
        }
        return x;
    }

    static readonly uint[] Crc = MakeCrc();
    static uint[] MakeCrc() { var t = new uint[256]; for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1; t[n] = c; } return t; }
    static void Chunk(Stream o, string id, byte[] d)
    {
        void Be(uint v) { o.WriteByte((byte)(v >> 24)); o.WriteByte((byte)(v >> 16)); o.WriteByte((byte)(v >> 8)); o.WriteByte((byte)v); }
        var t = Encoding.ASCII.GetBytes(id); Be((uint)d.Length); o.Write(t); o.Write(d); uint c = ~0u;
        foreach (var b in t) c = Crc[(c ^ b) & 255] ^ c >> 8; foreach (var b in d) c = Crc[(c ^ b) & 255] ^ c >> 8; Be(~c);
    }
    public void Save(string path)
    {
        var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Fastest, true))
        {
            var row = new byte[1 + W * 3]; row[0] = 1;                       // filter: difference to the pixel on the left
            for (int y = 0; y < H; y++) { int o = y * W * 3; for (int i = 0; i < W * 3; i++) row[i + 1] = (byte)(D[o + i] - (i >= 3 ? D[o + i - 3] : 0)); z.Write(row); }
        }
        var tmp = path + "." + Environment.ProcessId + ".tmp";
        using (var f = File.Create(tmp))
        {
            f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var h = new byte[13]; for (int i = 0; i < 4; i++) { h[i] = (byte)(W >> 24 - i * 8); h[4 + i] = (byte)(H >> 24 - i * 8); } h[8] = 8; h[9] = 2;
            Chunk(f, "IHDR", h); Chunk(f, "IDAT", raw.ToArray()); Chunk(f, "IEND", Array.Empty<byte>());
        }
        File.Move(tmp, path, true);
    }
}
