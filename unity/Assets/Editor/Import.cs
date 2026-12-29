using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Import settings by folder and name, so a texture or sound dropped in is right the first time, on every machine.</summary>
public sealed class Import : AssetPostprocessor
{
    public override uint GetVersion() => 7;
    static bool Has(string n, params string[] parts) { foreach (var p in parts) if (n.Contains(p)) return true; return false; }

    void OnPreprocessTexture()
    {
        var t = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        if (assetPath.StartsWith("Assets/Resources/Tex/") || assetPath.StartsWith("Assets/Tex/")) World(t, n);
        else if (assetPath.StartsWith("Assets/Resources/Ui/"))
        {
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true; t.alphaIsTransparency = true; t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = true; t.wrapMode = Has(n, "tile", "paper", "grain") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear; t.textureCompression = TextureImporterCompression.CompressedHQ; Formats(t, 2048, 2048, true, true);
        }
    }

    static void World(TextureImporter t, string n)
    {
        bool array = n is "landa" or "landn", normal = n.EndsWith("_n") || n == "landn", raw = n.StartsWith("noise"), data = normal || raw || Has(n, "crack", "wave", "caustic", "blue", "mask", "height"), sprite = Has(n, "puff", "ember", "splash", "spark", "smoke");
        var s = new TextureImporterSettings(); t.ReadTextureSettings(s);
        s.textureShape = array ? TextureImporterShape.Texture2DArray : TextureImporterShape.Texture2D; if (array) { s.flipbookColumns = 4; s.flipbookRows = 3; }
        s.sRGBTexture = !data; s.mipmapEnabled = true; s.wrapMode = sprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; s.filterMode = FilterMode.Trilinear; s.aniso = sprite ? 1 : normal ? 4 : 8;
        s.alphaSource = TextureImporterAlphaSource.FromInput; s.alphaIsTransparency = sprite; s.readable = false; s.npotScale = array ? TextureImporterNPOTScale.None : TextureImporterNPOTScale.ToNearest; t.SetTextureSettings(s);
        if (raw)
        {   // Noise is added up over and over in shaders: block compression would show as squares.
            t.textureCompression = TextureImporterCompression.Uncompressed; foreach (var p in new[] { "Standalone", "WebGL", "Android" }) t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = p, overridden = true, maxTextureSize = 512, format = TextureImporterFormat.RGBA32 }); return;
        }
        t.textureCompression = TextureImporterCompression.CompressedHQ; int desk = array ? 4096 : 1024, web = array ? 2048 : n.StartsWith("waves") || n.StartsWith("caustic") ? 512 : 512; Formats(t, desk, web, true, normal || data);
    }

    /// <summary>BC7 keeps normals and four independent channels clean; graphics chips without it get the texture unpacked by Unity. Phones read ASTC (Build.Web switches the web half over).</summary>
    static void Formats(TextureImporter t, int desk, int web, bool alpha, bool fine)
    {
        t.maxTextureSize = desk;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = desk, format = TextureImporterFormat.BC7, compressionQuality = 50 });
        bool phone = t.GetPlatformTextureSettings("WebGL").format.ToString().StartsWith("ASTC");      // Build.Textures asks for the phone half by name
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "WebGL", overridden = true, maxTextureSize = web, format = phone ? (fine ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6) : fine ? TextureImporterFormat.BC7 : TextureImporterFormat.DXT5, compressionQuality = 50 });
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = web, format = fine ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
    }
}

/// <summary>Sounds have a version of their own, so that a change here does not read every texture again.</summary>
public sealed class ImportSound : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/")) return; var a = (AudioImporter)assetImporter; bool music = assetPath.Contains("/Music/") && !assetPath.Contains("/sting_");
        a.loadInBackground = music; a.forceToMono = false; a.ambisonic = false;
        var d = a.defaultSampleSettings; d.preloadAudioData = !music; d.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; d.compressionFormat = AudioCompressionFormat.Vorbis; d.quality = music ? .5f : .62f; d.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; a.defaultSampleSettings = d;
        // The browser plays AAC. Everything is unpacked: packed clips go through a media element there, which cannot start on the audio clock, and the layers of a piece have to start together.
        var w = d; w.compressionFormat = AudioCompressionFormat.AAC; w.quality = music ? .35f : .2f; w.loadType = AudioClipLoadType.DecompressOnLoad; a.SetOverrideSampleSettings("WebGL", w);
    }
}
