using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

/// <summary>
/// Leaves out shader variants the game never switches on. URP keeps every combination of post-processing because a volume may be made at run time: over a thousand variants of one shader, minutes per build and
/// megabytes per download. Add a feature that needs one of these keywords and it must come off this list.
/// </summary>
sealed class StripShaders : IPreprocessShaders
{
    static readonly HashSet<string> Never = new()
    {
        "_DISTORTION", "_BLOOM_LQ_DIRT", "_BLOOM_HQ_DIRT", "_TONEMAP_NEUTRAL", "_TONEMAP_AGX", "_ENABLE_ALPHA_OUTPUT", "HDR_COLORSPACE_CONVERSION", "HDR_ENCODING", "HDR_COLORSPACE_CONVERSION_AND_ENCODING", "HDR_INPUT", "_EASU_RCAS_AND_HDR_INPUT", "_RCAS", "_POINT_SAMPLING",
        "DEBUG_DISPLAY", "LOD_FADE_CROSSFADE", "_DBUFFER_MRT1", "_DBUFFER_MRT2", "_DBUFFER_MRT3", "_WRITE_RENDERING_LAYERS", "_LIGHT_LAYERS", "_FOVEATED_RENDERING_NON_UNIFORM_RASTER", "APPLICATION_SPACE_WARP_MOTION_TRANSPARENT", "DOTS_INSTANCING_ON",
        "LIGHTMAP_ON", "DIRLIGHTMAP_COMBINED", "DYNAMICLIGHTMAP_ON", "LIGHTMAP_SHADOW_MIXING", "SHADOWS_SHADOWMASK", "PROBE_VOLUMES_L1", "PROBE_VOLUMES_L2",
    };
    public int callbackOrder => 50;
    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        bool own = shader.name.StartsWith("NLS/");
        for (int i = data.Count - 1; i >= 0; i--) foreach (var k in data[i].shaderKeywordSet.GetShaderKeywords()) if (Never.Contains(k.name) || k.name == "INSTANCING_ON" && !own) { data.RemoveAt(i); break; }
    }
}
