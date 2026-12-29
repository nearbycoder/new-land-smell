// People ask for things. Every request is checked against the real ground, the real sky or what you really did. Ignoring them is always fine.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        sealed class Facts { public float A, B; public bool Hit; }                        // what a request remembers from when it was asked
        readonly List<Facts> facts = new(); readonly List<string> asked = new(); float askT = 20; int actAsked, asksDone; readonly List<float> puffs = new(); float dirtCell;
        public int RequestsDone => asksDone;
        bool Hushed { get { for (int i = 0; i < Requests.Count; i++) if (Requests[i].Def.Id is "quiet" || Requests[i].Def.Id == "stars" && Night) return Requests[i].Age < 200; return false; } }     // the hum holds its breath by itself

        int RequestSlots => lv[UComp] > 0 ? 2 : 1;
        void Asks()
        {
            for (int i = Requests.Count - 1; i >= 0; i--)
            {
                var r = Requests[i]; r.Age += Dt; if (((folkTick + i * 5) & 7) != 0) continue; r.Progress = Math.Clamp(Check(r, facts[i], 8 * Dt), 0, 1); if (r.Progress < 1) continue;
                double pay = Math.Max(r.Pay, Income(r.Def.Pay * 60)); Requests.RemoveAt(i); facts.RemoveAt(i); asksDone++; actAsked++; askT = Rnd.Range(16, 34);
                float x = r.HasPlace ? r.X : Home(0), z = r.HasPlace ? r.Z : Home(1); Emit(EvKind.RequestDone, x, Math.Max(0, F.Top(x, z)), z, (float)Math.Min(1e30, pay), 0, r.Def.Id); Pay(pay, x, Math.Max(0, F.Top(x, z)), z, "trophy"); for (int k = 0; k < Folk.Count; k++) if (!minds[k].Beast && minds[k].Job is Idle or Watch or Work) { minds[k].Job = Cheer; minds[k].T = 3; Folk[k].Mood = 3; }
            }
            // Nobody waits at the front of the queue for ever: after nearly four minutes with little to show for it they sort it out themselves, and somebody else gets a turn.
            if (Requests.Count >= RequestSlots) for (int i = 0; i < Requests.Count; i++) if (Requests[i].Age > 225 && Requests[i].Progress < .5f && Requests[i].Def.Id != "wall") { Dismiss(i); askT = 6; break; }
            if (Requests.Count >= RequestSlots) return; if (People < 2 && Act < 5) return; if (Act == 5 && !Vents.Exists(v => v.Kind == 3)) return; askT -= Dt; if (askT > 0) return; askT = 9; Ask();
        }
        void Ask()
        {
            // Oldest requests come round again only when everything fitting has been asked.
            int n = 0; ReqDef pick = null; int least = int.MaxValue;
            foreach (var d in Data.Reqs)
            {
                if (d.Act > Act || Act == 5 != (d.Act == 5) || Requests.Exists(r => r.Def == d) || !CanAsk(d)) continue; int times = 0; for (int i = 0; i < asked.Count; i++) if (asked[i] == d.Id) times += 2; if (d.Act == Act) times -= 1;
                if (times < least) { least = times; n = 0; } if (times == least) { n++; if (Rnd.Int(n) == 0) pick = d; }
            }
            if (pick == null) return; var q = new Request { Def = pick, Pay = Math.Round(Income(pick.Pay * 60)) }; var f = new Facts(); asked.Add(pick.Id); if (asked.Count > 90) asked.RemoveAt(0); if (!Prepare(q, f)) { askT = 2; return; } /* no place for it just now: to the back of the queue, or it would block all the others */ Requests.Add(q); facts.Add(f); Emit(EvKind.RequestNew, q.X, 0, q.Z, (float)Math.Min(1e30, q.Pay), Requests.Count - 1, pick.Id);
        }
        public void Dismiss(int i) { if (i < 0 || i >= Requests.Count) return; Emit(EvKind.RequestGone, i: i, s: Data.Waved[Rnd.Int(Data.Waved.Length)]); Requests.RemoveAt(i); facts.RemoveAt(i); askT = 30; }

        int CountFeat(Feat k, int level = 1) { int n = 0; for (int i = 0; i < Features.Count; i++) if (Features[i].Kind == k && Features[i].Level >= level) n++; return n; }
        float SumFeat(Feat k) { float s = 0; for (int i = 0; i < Features.Count; i++) if (Features[i].Kind == k) s += Features[i].Level; return s; }
        bool CanAsk(ReqDef d) => d.Id switch
        {
            "pool" or "kettle" => Data.UpAt("springs") >= 0 && lv[USprings] > 0 && (d.Id == "pool" || lv[UGeyser] > 0), "small" => Erupts > 12, "quiet" => People >= 4, "sunset" => Day > .34f && Day < .72f || Day < .2f, "midnight" => Day > .5f && Day < .8f, "stars" => Day > .45f && Day < .8f,
            "three" => JustRights > 4, "puffs" => lv[UQuick] > 0, "rocks" => lv[URocks] > 0, "pane" => lv[UGlass] > 0, "sand" => lv[UShake] > 0 || Act > 3, "join" => DoorsOpen > 0 || CountFeat(Feat.Islet) > 0, "lighthouse" => CountFeat(Feat.Islet) > 0, "river" => Area > 300, "round" => Area > 500, "show" => People > 6, "forest" => CountFeat(Feat.Forest) == 0 || Green > .3f,
            "roses" => lv[UAsh] > 0, "photo" => lv[ULight] > 0, "wall" => !wallDone, "rain" => Rain <= 0, "goat" => seen.Contains("goat:" + Act), "cliff" => Area > 200, "chimney" or "crab" => Vents.Exists(v => v.Kind == 3 && !v.Open), _ => true
        };
        /// <summary>Chooses the place and writes down how things were.</summary>
        bool Prepare(Request q, Facts f)
        {
            int vi = MainVents(Rnd.Int(97)); float vx = VX(vi), vz = VZ(vi);
            switch (q.Def.Id)
            {
                case "spot": case "river":
                    for (int k = 0; k < 24; k++)
                    {
                        float a = Rnd.Next() * 6.283f, r = 5; while (r < 48 && F.Ground(vx + MathF.Cos(a) * r, vz + MathF.Sin(a) * r) > 0) r += 1; r += q.Def.Id == "river" ? .5f : 2.5f + 2.5f * Rnd.Next(); float x = vx + MathF.Cos(a) * r, z = vz + MathF.Sin(a) * r;
                        if (Math.Abs(x) < 54 && Math.Abs(z) < 54 && r < 44 && F.Ground(x, z) < -.2f && F.Ground(x, z) > -9) { q.X = x; q.Z = z; q.HasPlace = true; return true; }
                    }
                    return false;
                case "wall": q.X = harbX; q.Z = harbZ - 9; q.HasPlace = true; return true;
                case "beach": f.A = SumFeat(Feat.Beach); return true;
                case "flat": f.A = SumFeat(Feat.Flat); return true;
                case "bayeast": f.A = EastBays(); return true;
                case "islet": f.A = CountFeat(Feat.Islet); return true;
                case "pool": f.A = SumFeat(Feat.Pool); return true;
                case "cliff": f.A = SumFeat(Feat.Cliff); return true;
                case "ridge": f.A = SumFeat(Feat.Ridge); return true;
                case "forest": f.A = SumFeat(Feat.Forest); f.B = Green; return true;
                case "tall": f.A = Peak; return true;
                case "goat": f.A = SumFeat(Feat.Cliff) + SumFeat(Feat.Ridge); return true;
                case "round": f.A = Sides(); return f.A < 7.5f;
                case "three": RightRow = 0; return true;
                case "kettle": f.A = geysersN; return true;
                case "pane": f.A = glassN; return true;
                case "sand": f.A = CountMat(Mat.Sand); return true;
                case "rocks": f.A = rocksIn; return true;
                case "photo": f.A = boltsN; return true;
                case "lighthouse": return true;
                case "join": f.A = linkedMost; return true;
                case "chimney": case "crab": for (int i = 0; i < Vents.Count; i++) if (Vents[i].Kind == 3 && !Vents[i].Open) { q.X = Vents[i].X; q.Z = Vents[i].Z; q.HasPlace = true; f.A = i; if (Rnd.Next() < .5f) break; } return q.HasPlace;
                default: return true;
            }
        }
        float EastBays() { float s = 0; for (int i = 0; i < Features.Count; i++) if (Features[i].Kind == Feat.Bay && Features[i].X > VX(0) + 1) s += Features[i].Level; return s; }
        float CountMat(Mat m) { int n = 0; for (int i = 0; i < Field.N * Field.N; i += 3) if (F.M[i] == m && F.H[i] > -.2f) n++; return n * .75f; }
        /// <summary>How many of the eight directions from the vent have dry land all the way out to 9 units.</summary>
        float Sides() { int n = 0; for (int k = 0; k < 8; k++) { bool ok = true; for (float r = 3; r < 10 && ok; r += 1.5f) ok = F.Ground(VX(0) + MathF.Cos(k * .785f) * r, VZ(0) + MathF.Sin(k * .785f) * r) > 0; if (ok) n++; } return n; }

        float Check(Request q, Facts f, float dt)
        {
            switch (q.Def.Id)
            {
                case "spot": { int n = 0; for (int k = 0; k < 6; k++) if (F.Ground(q.X + MathF.Cos(k * 1.047f) * .7f, q.Z + MathF.Sin(k * 1.047f) * .7f) > .05f) n++; return n / 5f; }
                case "river": if (F.HotNear(q.X, q.Z, 3) < 2.2f) f.A += dt; return f.A / 1.2f;
                case "beach": return SumFeat(Feat.Beach) > f.A || q.Age > 60 && CountFeat(Feat.Beach, 3) > 0 ? 1 : 0;
                case "flat": return SumFeat(Feat.Flat) > f.A || q.Age > 60 && CountFeat(Feat.Flat, 3) > 0 ? 1 : 0;
                case "bayeast": return EastBays() > f.A || q.Age > 90 && EastBays() > 2 ? 1 : 0;
                case "islet": return CountFeat(Feat.Islet) > f.A ? 1 : 0;
                case "pool": return SumFeat(Feat.Pool) > f.A || q.Age > 45 && CountFeat(Feat.Pool) > 1 ? 1 : 0;
                case "cliff": return SumFeat(Feat.Cliff) > f.A || q.Age > 60 && CountFeat(Feat.Cliff, 3) > 0 ? 1 : 0;
                case "ridge": return SumFeat(Feat.Ridge) > f.A || q.Age > 60 && CountFeat(Feat.Ridge, 3) > 0 ? 1 : 0;
                case "goat": return SumFeat(Feat.Cliff) + SumFeat(Feat.Ridge) > f.A || q.Age > 60 && CountFeat(Feat.Cliff, 2) > 0 ? 1 : 0;
                case "forest": return SumFeat(Feat.Forest) > f.A || q.Age > 60 && CountFeat(Feat.Forest, 3) > 0 ? 1 : Math.Min(.9f, Math.Max(0, (Green - f.B) * 5));
                case "tall": return (Peak - f.A) / (Act == 1 ? .8f : 1.5f);
                case "quiet": f.A = calmT < q.Age ? calmT : q.Age; return f.A / 90;
                case "stars": f.A = Night ? Math.Min(calmT, f.A + dt) : 0; return f.A / 60;
                case "small": case "sunset": case "midnight": case "show": case "anthem": return f.Hit ? 1 : 0;
                case "three": return RightRow / 3f;
                case "puffs": return puffs.Count >= 2 && puffs[^1] - puffs[^2] < 5 && puffs[^2] > Time - q.Age ? 1 : puffs.Count > 0 && Time - puffs[^1] < 5 ? .5f : 0;
                case "round": return Sides() / 8;
                case "kettle": return geysersN > f.A ? 1 : 0;
                case "rain": return Rain > .5f ? 1 : Rain;
                case "join": return linkedMost > f.A || q.Age > 40 && linkedMost >= 2 ? 1 : 0;
                case "pane": return (glassN - f.A) / 60;
                case "sand": return (CountMat(Mat.Sand) - f.A) / 90;
                case "lighthouse": return Sites.Exists(s => s.Model == "lighthouse" && !s.Away && s.Grow >= .95f) ? 1 : CountFeat(Feat.Islet) > 0 ? .5f : 0;
                case "rocks": return (rocksIn - f.A) / 6;
                case "wall": return wallHave;
                case "roses": { int n = 0, k = 0; foreach (var s in Sites) if (s.Model is "farm_plot" or "hut1" or "hut2") { k++; if (F.Ash[Field.At(Field.CX(s.X), Field.CX(s.Z))] > .12f) n++; } return k == 0 ? (F.Ash[Field.At(Field.CX(VX(0) + 8), Field.CX(VZ(0)))] > .1f ? 1 : 0) : n / (float)Math.Min(3, k); }
                case "photo": return boltsN > f.A ? 1 : 0;
                case "chimney": case "crab": { int i = (int)f.A; return i < Vents.Count && Vents[i].Open ? 1 : Math.Clamp(1 - F.HotNear(q.X, q.Z, 12) / 12, 0, .9f); }
                default: return 0;
            }
        }

        /// <summary>Every eruption passes here: requests, crowd, ash, the counters.</summary>
        void OnErupt(float power, bool right, bool auto)
        {
            if (power < .34f && !auto) { puffs.Add((float)Time); if (puffs.Count > 6) puffs.RemoveAt(0); }
            for (int i = 0; i < Requests.Count; i++)
            {
                bool hit = Requests[i].Def.Id switch { "small" => power < .5f && !auto && Requests[i].Age > 1, "sunset" => Dusk && power > .7f, "midnight" => Night && (Day > .92f || Day < .12f) && power > .5f, "show" => power > .9f && Watching > 1, "anthem" => right, _ => false }; if (hit) facts[i].Hit = true;
            }
            if (power > .45f && Act < 5) Audience(power, right); AshPuff(power);
        }
        void OnBomb(float x, float z) { if (Act == 5) WarmNear(x, z, 4.5f); }

        // ---- facts about this act that goals and requests share -------------------------------------------------
        int linkedMost, chartsN; bool wallDone; float wallHave, harbX, harbZ; readonly int[] mark = new int[64 * 64]; readonly int[] queue = new int[64 * 64]; int markN;
        void ActFacts()
        {
            if (Act == 3) linkedMost = Linked();
            if (Act == 4)
            {
                // The breakwater: how much of an arc seven to eleven units in front of the harbour mouth is dry.
                int n = 0, all = 0; for (float a = -1.05f; a <= 1.051f; a += .15f) { all++; for (float r = 7; r <= 12; r += .7f) if (F.Ground(harbX + MathF.Sin(a) * r, harbZ - MathF.Cos(a) * r) > .05f) { n++; break; } }
                wallHave = Math.Min(1, n / (all * .95f)); if (wallHave >= 1 && !wallDone) { wallDone = true; Pay(Income(60), harbX, 0, harbZ - 9, "trophy"); React("town", 2); }
                int want = (wallDone ? 1 : 0) + (People >= 30 ? 1 : 0) + (Area >= 1700 ? 1 : 0); if (chartsN < want && chartT <= 0) { Emit(EvKind.Say, harbX, 1, harbZ, 2, chartsN, Data.CoastCharts[chartsN]); chartsN++; chartT = 25; } chartT -= .5f;
            }
        }
        float chartT;
        /// <summary>The most volcanoes that share one piece of dry land, on a 64 x 64 copy of the map.</summary>
        int Linked()
        {
            Array.Clear(mark, 0, mark.Length); int best = 0; markN = 0;
            for (int v = 0; v < Vents.Count; v++)
            {
                if (!IsMain(v)) continue; int s = Dry(VX(v), VZ(v)); if (s < 0 || mark[s] != 0) continue; markN++; int a = 0, b = 0; queue[b++] = s; mark[s] = markN;
                while (a < b) { int c = queue[a++], x = c & 63, z = c >> 6; if (x > 0) b = Visit(c - 1, b); if (x < 63) b = Visit(c + 1, b); if (z > 0) b = Visit(c - 64, b); if (z < 63) b = Visit(c + 64, b); }
                int n = 0; for (int w = 0; w < Vents.Count; w++) if (IsMain(w)) { int c = Dry(VX(w), VZ(w)); if (c >= 0 && mark[c] == markN) n++; } best = Math.Max(best, n);
            }
            return best;
        }
        bool DryCell(int c) { int x = (c & 63) * 4, z = (c >> 6) * 4; for (int j = 0; j < 4; j += 2) for (int i = 0; i < 4; i += 2) if (F.H[(z + j) * Field.N + x + i] > 0) return true; return false; }
        int Visit(int c, int b) { if (mark[c] == 0 && DryCell(c)) { mark[c] = markN; queue[b++] = c; } return b; }
        int Dry(float x, float z) { int cx = Field.CX(x) / 4, cz = Field.CX(z) / 4; for (int r = 0; r < 3; r++) for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) { int u = cx + i, w = cz + j; if (u < 0 || w < 0 || u > 63 || w > 63) continue; if (DryCell(w * 64 + u)) return w * 64 + u; } return -1; }
    }
}
