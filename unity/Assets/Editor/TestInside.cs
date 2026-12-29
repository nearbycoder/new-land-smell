// Test only: a timetable for the Inside.   tools/shot.sh build/shots/inside/a.png -act 2 -each TestInside.Each -in "0.2:own 6;0.3:open;4:room 2;6:buy warm;9:close" -t 3,5,7
// own N: buy the first N upgrades that can be had. money X. set X: purse without buying. open [id], close, room i, buy id, sel id, press 0..1, erupt, state: write what is seen
using System; using System.Collections.Generic; using System.Globalization; using UnityEngine; using NLS;
public static class TestInside
{
    static List<(float t, string c)> todo; static float press = -1;
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public static void Each(float t)
    {
        if (Main.G == null || Inside.I == null) return;
        if (todo == null) { todo = new(); foreach (var s in Shot.Arg("-in", "0.2:open").Split(';')) { var p = s.Trim(); int i = p.IndexOf(':'); if (i > 0) todo.Add((F(p.Substring(0, i)), p.Substring(i + 1).Trim())); } }
        if (press >= 0) Main.G.Pressure = press;
        while (todo.Count > 0 && t >= todo[0].t) { var c = todo[0].c; todo.RemoveAt(0); try { Do(c); } catch (Exception e) { Debug.Log("NLS inside " + c + ": " + e); } }
    }
    static void Do(string c)
    {
        var w = c.Split(' '); string a = w.Length > 1 ? w[1] : ""; var g = Main.G; var x = Inside.I;
        switch (w[0])
        {
            case "own": { int k = 0, n = int.Parse(a); double was = g.Offerings; for (int r = 0; r < 4 && k < n; r++) foreach (var d in Data.Ups) { if (k >= n) break; if (g.State(d.Id) is UpState.Hidden or UpState.Hint or UpState.Maxed) continue; g.Offerings = 1e15; if (g.Buy(d.Id)) k++; } g.Offerings = was; break; }
            case "set": g.Offerings = double.Parse(a, CultureInfo.InvariantCulture); break;
            case "open": if (Ui.I) Ui.I.OpenInside(a == "" ? null : a); else x.Open(); break;
            case "close": if (Ui.I && Ui.I.InsideIsOpen) Ui.I.CloseInside(); else x.Close(); break;
            case "room": x.Focus(int.Parse(a)); break;
            case "sel": x.Hover(a == "" ? null : a); break;
            case "buy": { double was = g.Offerings; g.Offerings = Math.Max(was, g.CostOf(a) * 1.01); Debug.Log("NLS buy " + a + " " + g.State(a) + " " + g.Buy(a)); g.Offerings = Math.Max(was, g.Offerings); break; }
            case "press": press = F(a); break;
            case "state": { var s = "NLS buds act " + g.Act + " money " + g.Offerings.ToString("0") + ":"; foreach (var d in Data.Ups) s += " " + d.Id + "=" + g.State(d.Id) + "/" + g.Level(d.Id); Debug.Log(s); break; }
        }
    }
}
