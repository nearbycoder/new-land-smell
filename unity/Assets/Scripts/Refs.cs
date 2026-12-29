// The one asset that ties what only code asks for (shaders, packed textures) into the build. Editor/Setup.cs fills it; nobody edits it by hand.
using System.Collections.Generic;
using UnityEngine;

namespace NLS
{
    public sealed class Refs : ScriptableObject
    {
        public Shader[] Shaders = new Shader[0];
        public Texture2DArray LandA, LandN;         // the land's surface sets in the order of Layers: albedo + roughness, normal xy + AO + height
        public static readonly string[] Layers = { "pahoehoe", "aa", "basalt", "blacksand", "soil", "turf", "litter", "coralrock", "bark", "wood", "thatch", "weave" };

        static Refs one; static readonly Dictionary<string, Shader> found = new();
        public static Refs I { get { if (!one) { one = Resources.Load<Refs>("Refs"); if (!one) one = CreateInstance<Refs>(); } return one; } }

        /// <summary>A shader by its full name ("NLS/Land"). Never null: a missing one draws as plain unlit, and says so once.</summary>
        public static Shader Shader(string name)
        {
            if (found.TryGetValue(name, out var s) && s) return s;
            foreach (var x in I.Shaders) if (x && x.name == name) { s = x; break; }
            if (!s) s = UnityEngine.Shader.Find(name);
            if (!s) { Debug.LogWarning("no shader " + name); s = UnityEngine.Shader.Find("Universal Render Pipeline/Unlit"); if (!s) s = UnityEngine.Shader.Find("Hidden/InternalErrorShader"); }
            return found[name] = s;
        }
        public static bool HasShader(string name) { foreach (var x in I.Shaders) if (x && x.name == name) return true; return UnityEngine.Shader.Find(name); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Fresh() { one = null; found.Clear(); }
    }
}
