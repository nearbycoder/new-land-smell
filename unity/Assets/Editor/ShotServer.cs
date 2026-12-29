using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One editor that stays open and takes pictures on request, so nobody waits for an editor to start: tools/server.sh starts it, tools/shot.sh asks.
/// A request is a file in NLS_REQ: one switch per line, the same as for Shot.Take. The project is refreshed first, so changed code, shaders and assets count; one refresh serves all requests that were waiting by then.
/// The answer is a .done file with the exit code in the first line and everything worth reading from the log after it.
/// </summary>
[InitializeOnLoad]
public static class ShotServer
{
    public static bool On => Environment.GetEnvironmentVariable("NLS_SERVER") == "1" && Application.isBatchMode;
    static string Dir => Environment.GetEnvironmentVariable("NLS_REQ");
    static string Now { get => Environment.GetEnvironmentVariable("NLS_NOW") ?? ""; set => Environment.SetEnvironmentVariable("NLS_NOW", value); }
    static string Stage { get => Environment.GetEnvironmentVariable("NLS_STAGE") ?? ""; set => Environment.SetEnvironmentVariable("NLS_STAGE", value); }
    static double wait; static readonly List<string> lines = new();

    static ShotServer()
    {
        if (!On) return; EditorApplication.update += Tick; Application.logMessageReceived += Hear;
        if (Stage == "play" && EditorApplication.isPlayingOrWillChangePlaymode) Shot.Watch();
    }
    /// <summary>For -executeMethod: nothing to do, the editor just stays open.</summary>
    public static void Run() => Debug.Log("NLS shot server ready");

    static void Hear(string m, string stack, LogType t)
    {
        if (lines.Count > 80) return; string a = m.Split('\n')[0];
        if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert || a.StartsWith("SHOT") || a.StartsWith("NLS") || a.StartsWith("DEV") || a.StartsWith("Shader error")) if (!lines.Contains(a)) lines.Add(a.Length > 400 ? a.Substring(0, 400) : a);
    }
    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < wait) return;
        switch (Stage)
        {
            case "":
                if (EditorApplication.isPlayingOrWillChangePlaymode) return; var f = Directory.GetFiles(Dir, "*.req").OrderBy(File.GetCreationTimeUtc).FirstOrDefault(); if (f == null) { wait = EditorApplication.timeSinceStartup + .2; return; }
                Now = Path.ChangeExtension(f, null); bool old = long.TryParse(Environment.GetEnvironmentVariable("NLS_FRESH"), out long t) && File.GetLastWriteTimeUtc(f).Ticks < t; string[] a = File.ReadAllLines(f).Where(x => x.Length > 0).ToArray(); File.Delete(f); Environment.SetEnvironmentVariable("NLS_ARGS", string.Join("\x1f", a)); lines.Clear(); Stage = "fresh"; if (!old) { Environment.SetEnvironmentVariable("NLS_FRESH", DateTime.UtcNow.Ticks.ToString()); AssetDatabase.Refresh(); } wait = EditorApplication.timeSinceStartup + .1; return;
            case "fresh":
                if (EditorUtility.scriptCompilationFailed) { lines.Add("SHOT the scripts do not compile: run tools/check.sh all"); Done(7); return; }
                Stage = "play"; try { if (Shot.Arg("-call") is string call) { U.Method(call).Invoke(null, null); Done(0); } else Shot.Take(); } catch (Exception e) { lines.Add("SHOT failed: " + (e.InnerException ?? e)); Done(5); } return;
            case "play": if (EditorApplication.isPlaying && !Shot.Watching) Shot.Watch(); if (!EditorApplication.isPlayingOrWillChangePlaymode && ++idle > 60) { idle = 0; lines.Add("SHOT play mode did not start, or the game ended it"); Done(8); } return;
            case "leave": if (!EditorApplication.isPlayingOrWillChangePlaymode) { Stage = ""; Now = ""; } return;
        }
    }
    static int idle;
    public static void Done(int code)
    {
        if (Now != "") { File.WriteAllText(Now + ".tmp", code + "\n" + string.Join("\n", lines) + "\n"); File.Move(Now + ".tmp", Now + ".done"); }
        lines.Clear(); Shot.Watching = false; Stage = "leave"; if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }
}
