#!/usr/bin/env python3
"""Import settings for every clip, written next to it, with a guid made from the name so that a new render keeps its references.
Music stays compressed in memory on desktop and phones. On the web everything is decoded once: only decoded clips start exactly on the audio clock there, and the stems must start together. (13 = WebGL, format 3 = AAC.)"""
import hashlib, os
R = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "unity/Assets/Resources/Audio")
def guid(s): return hashlib.md5(("nls-audio-" + s).encode()).hexdigest()
def put(p, s):
    if not os.path.exists(p) or open(p).read() != s: open(p, "w").write(s)
for d in ("", "Music", "Sfx"):
    p = os.path.join(R, d).rstrip("/") + ".meta"
    if not os.path.exists(p): put(p, f"fileFormatVersion: 2\nguid: {guid('dir-' + d)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
for k in ("Music", "Sfx"):
    for n in sorted(os.listdir(os.path.join(R, k))):
        if not n.endswith(".ogg"): continue
        stem = k == "Music" and not n.startswith("sting_"); pre = 0 if stem else 1; sample = lambda load, fmt, q, ind: "".join(f"{ind}{l}\n" for l in ("serializedVersion: 2", f"loadType: {load}", "sampleRateSetting: 0", "sampleRateOverride: 44100", f"compressionFormat: {fmt}", f"quality: {q}", "conversionMode: 0", f"preloadAudioData: {pre}"))
        put(os.path.join(R, k, n + ".meta"), f"fileFormatVersion: 2\nguid: {guid(k + '/' + n)}\nAudioImporter:\n  externalObjects: {{}}\n  serializedVersion: 8\n  defaultSettings:\n{sample(1 if stem else 0, 1, .5, '    ')}  platformSettingOverrides:\n    13:\n{sample(0, 3, .3, '      ')}  forceToMono: 0\n  normalize: 0\n  loadInBackground: 1\n  ambisonic: 0\n  3D: 1\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
