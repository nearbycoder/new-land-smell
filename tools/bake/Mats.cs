using System;
using System.Collections.Generic;
using System.Numerics;

/// What the materials look like in the viewer (the game's shader has its own idea, close to this).
readonly struct Mat
{
    public readonly Vector3 Base; public readonly float Glow, Spec, Gloss, Metal, Clear;
    public Mat(int rgb, float spec = 0.03f, float gloss = 12, float metal = 0, float glow = 0, float clear = 0) { Base = Lin(rgb); Spec = spec; Gloss = gloss; Metal = metal; Glow = glow; Clear = clear; }
    public static float Lin(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    public static Vector3 Lin(int rgb) => new(Lin((rgb >> 16 & 255) / 255f), Lin((rgb >> 8 & 255) / 255f), Lin((rgb & 255) / 255f));

    public static readonly Dictionary<string, Mat> All = new()
    {
        ["bark"] = new(0x7A5C42), ["wood"] = new(0xA97B4E, 0.04f, 20), ["paint"] = new(0xE8E0D0, 0.05f, 40), ["thatch"] = new(0xC9A765), ["leaf"] = new(0x4F8A3A, 0.05f, 24), ["palm"] = new(0x5E9A3C, 0.06f, 28),
        ["grass"] = new(0x7FAE48), ["moss"] = new(0x5F7F35, 0.01f), ["petal"] = new(0xF2A7B8, 0.03f), ["fruit"] = new(0xE07B2C, 0.08f, 60), ["rock"] = new(0x8C8780), ["basalt"] = new(0x4A4A50, 0.05f, 18),
        ["coral"] = new(0xF08A78), ["shell"] = new(0xF1DCC4, 0.12f, 60), ["skin"] = new(0xB97A56, 0.04f, 18), ["cloth"] = new(0xD9CDB8, 0.01f), ["hair"] = new(0x3A2A22, 0.08f, 30), ["feather"] = new(0xE9E4DA),
        ["hide"] = new(0x9A7B60), ["eye"] = new(0x15120F, 0.5f, 220), ["metal"] = new(0x9DA3A8, 0.55f, 60, 0.8f), ["brass"] = new(0xD6A549, 0.6f, 70, 0.8f), ["glass"] = new(0xBFE3E8, 0.6f, 240, 0, 0.05f, 0.6f),
        ["rope"] = new(0xB99C6B), ["paper"] = new(0xF4EAD2), ["ceramic"] = new(0xE6D9C8, 0.12f, 80), ["lantern"] = new(0xFFB454, 0, 1, 0, 1.5f), ["bio"] = new(0x3FF0E0, 0, 1, 0, 1.3f), ["magma"] = new(0xFF5A1E, 0, 1, 0, 1.5f),
        ["crystal"] = new(0xA98CF0, 0.5f, 160, 0, 0.35f, 0.5f), ["olivine"] = new(0x8CC63F, 0.4f, 140, 0, 0.18f, 0.5f), ["obsidian"] = new(0x15131A, 0.5f, 180), ["sand"] = new(0xE8D3A2), ["water"] = new(0x2FA3B5, 0.5f, 200, 0, 0.05f, 0.4f), ["foam"] = new(0xF4FAFA),
    };
    public static readonly Mat Unknown = new(0xFF0000, 0, 1, 0, 0.6f);
}
