// Everyone who lives on you: canoes, houses, walks, getting out in good time, deckchairs, reviews. Nobody is ever hurt.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        /// <summary>What somebody is up to. Kept beside Folk, one for one.</summary>
        sealed class Mind { public byte Job; public float T, Safe; public int Site, Party; public bool Beast, Water; }
        const byte Idle = 0, Coming = 1, Fleeing = 2, Watch = 3, Cheer = 4, Work = 5, Swim = 6, Guest = 7, Leaving = 8;
        readonly List<Mind> minds = new(); int nextId = 1, nextSite = 1, folkTick, siteTick; float canoeT = 4, buildT = 3, flatFail, fleeSay, reviewT = 6, cheerT; readonly Queue<int> lastLines = new();
        uint Seed32() => (uint)(Rnd.Next() * 16777215f) | 1;

        Folk AddFolk(string model, float x, float z, byte job, float speed, bool beast = false, bool water = false)
        {
            var f = new Folk { Id = nextId++, Model = model, X = x, Z = z, TX = x, TZ = z, Speed = speed, Phase = Rnd.Next(), Home = -1, InBoat = false }; Folk.Add(f); minds.Add(new Mind { Job = job, Site = -1, Beast = beast, Water = water }); return f;
        }
        void AddBeast(string model, float x, float z) => AddFolk(model, x, z, Idle, model == "gull" ? 3f : model == "goat" ? .8f : .45f, true, model is "turtle" or "jelly" or "squid" or "manta" or "anglerfish" or "lamp_shrimp");
        void DropFolk(int i) { Folk.RemoveAt(i); minds.RemoveAt(i); }
        static readonly string[] Bodies = { "villager1", "villager2", "villager3", "villager2", "villager1", "child", "elder", "villager3", "child" };
        const int FolkMax = 70, SiteMax = 84;

        Site AddSite(string model, float x, float z, Feat? kind, float scale, float rot, float rate = 0)
        {
            if (Sites.Count >= SiteMax) { if (model != "shards") return null; int old = Sites.FindIndex(q => q.Model == "shards"); if (old >= 0) Sites.RemoveAt(old); else return null; }
            var s = new Site { Id = nextSite++, Model = model, X = x, Z = z, Y = F.Ground(x, z), Rot = rot, Scale = scale, For = kind, Rate = rate }; Sites.Add(s); Emit(EvKind.Build, x, s.Y, z, 0, Sites.Count - 1, model); return s;
        }

        void People_()
        {
            if (Act == 5) { FolkStep(); ReviewTick(); return; }
            double green = Area * Green; float per = 20f / (1 + .35f * lv[UMat]) / (lv[UFarms] > 0 ? 1.15f : 1); PeopleRoom = Area < 60 ? 0 : (int)Math.Min(400, (Has("guest") ? Math.Max(green, Area * .4) : green) / per + (Area > 120 && (green > 40 || Has("guest")) ? 3 : 0));
            canoeT -= Dt * (1 + .4f * lv[UGulls] + .5f * lv[UTrade] + (Has("guest") ? .7f : 0)); int aboard = 0; for (int i = 0; i < minds.Count; i++) if (minds[i].Job == Coming && !minds[i].Beast) aboard += minds[i].Party;
            if (canoeT <= 0) { canoeT = 13 + 6 * Rnd.Next(); if (People + aboard < PeopleRoom) Canoe(); }
            FolkStep(); SiteStep(); ReviewTick();
        }

        void Canoe()
        {
            int vi = MainVents(Rnd.Int(97)); if (!Shape.ShoreSpot(F, VX(vi) + Rnd.Range(-14, 14), VZ(vi) + Rnd.Range(-14, 14), Seed32(), out float x, out float z, out float dir, true) && !Shape.ShoreSpot(F, VX(vi), VZ(vi), Seed32(), out x, out z, out dir)) return;
            if (F.HotNear(x, z, 5) < 4.5f) return; float cx = MathF.Cos(dir), cz = MathF.Sin(dir), r = 0; while (r < 46 && Math.Abs(x + cx * (r + 3)) < 62 && Math.Abs(z + cz * (r + 3)) < 62 && F.Ground(x + cx * (r + 3), z + cz * (r + 3)) < F.SeaY - .3f) r += 1.5f;
            int party = 1 + Rnd.Int(2 + lv[UGulls]); party = Math.Min(party + (Act - 1), Math.Max(1, PeopleRoom - People));
            var f = AddFolk(Bodies[Rnd.Int(Bodies.Length)], x + cx * r, z + cz * r, Coming, 2.6f); f.InBoat = true; f.TX = x + cx * .8f; f.TZ = z + cz * .8f; minds[^1].Party = party; minds[^1].T = 60; Emit(EvKind.Arrive, f.X, F.SeaY, f.Z, party, Folk.Count - 1);
        }
        void Ashore(int i)
        {
            var f = Folk[i]; var m = minds[i]; People += m.Party; f.InBoat = false; m.Job = Idle; m.T = 0; f.Speed = 1.05f; Pay(m.Party * Unit * 3, f.X, F.SeaY, f.Z, "garland");
            for (int k = 1; k < m.Party && Folk.Count < FolkMax; k++) { var g = AddFolk(Bodies[Rnd.Int(Bodies.Length)], f.X + Rnd.Range(-.8f, .8f), f.Z + Rnd.Range(-.8f, .8f), Idle, .9f + .3f * Rnd.Next()); minds[^1].T = .5f * k; g.Mood = 0; }
            if (Has("guest")) F.Seed(f.X, f.Z, 5, .3f); if (People >= 5 && Once("goat:" + Act) || Has("goat") && Once("goat:" + Act)) AddBeast("goat", f.X, f.Z);
        }

        // ---- houses ---------------------------------------------------------------------------------------------
        static readonly (int at, string model, float scale)[] Civic = { (4, "longhouse", 1), (8, "bench_lava", 1), (12, "market", 1), (16, "flagpole", 1), (20, "school", 1), (28, "bandstand", 1), (36, "windmill", 1), (48, "shrine", 1), (60, "school", 1), (75, "market", 1), (90, "longhouse", 1) };
        void SiteStep()
        {
            siteTick++; for (int k = 0; k < 3 && Sites.Count > (k == 0 ? 0 : 2); k++) CareFor((siteTick * 3 + k) % Sites.Count);          // looking after a house can take it off the list
            for (int i = 0; i < Sites.Count; i++) { var s = Sites[i]; if (s.Grow < 1 && !s.Away) s.Grow = Math.Min(1, s.Grow + Dt * .14f); }
            buildT -= Dt; if (buildT > 0) return; buildT = 2.4f; if (People == 0 || flatFail > Time) return;
            int huts = 0, civic = 0; for (int i = 0; i < Sites.Count; i++) { if (Sites[i].Model.StartsWith("hut") || Sites[i].Model == "stilt_house") huts++; else if (Sites[i].For == null) civic++; }
            if (huts < (People + 2) / 3 && huts < 34) { PlaceHut(huts); return; }
            for (int i = 0; i < Civic.Length; i++) if (People >= Civic[i].at && seen.Add("civic:" + Act + ":" + i)) { var c = Civic[i]; if (Shape.FlatSpot(F, Home(0), Home(1), 2.2f, Seed32(), out float x, out float z, 3) && Free_(x, z, 2.6f)) AddSite(c.model, x, z, null, c.scale, FaceRot(x, z), .5f + i * .15f); else { seen.Remove("civic:" + Act + ":" + i); flatFail = (float)Time + 6; } return; }
            for (int i = 0; i < Features.Count; i++) { var f = Features[i]; if (seen.Add("dress:" + Act + ":" + f.Id)) { if (!Dress(f)) seen.Remove("dress:" + Act + ":" + f.Id); else return; } }
        }
        float homeX, homeZ; bool homeSet;
        float Home(int axis) { if (!homeSet) { homeX = VX(0); homeZ = VZ(0); for (int i = 0; i < Sites.Count; i++) if (Sites[i].Model.StartsWith("hut")) { homeX = Sites[i].X; homeZ = Sites[i].Z; homeSet = true; break; } } return (axis == 0 ? homeX : homeZ) + Rnd.Range(-8, 8); }
        bool Free_(float x, float z, float r) { for (int i = 0; i < Sites.Count; i++) { var s = Sites[i]; float q = r + Wide(s.Model); if (D2(s.X - x, s.Z - z) < q * q) return false; } for (int i = 0; i < Vents.Count; i++) if (Vents[i].Open && D2(Vents[i].X - x, Vents[i].Z - z) < 30) return false; return F.HotNear(x, z, 5) > 4.6f; }
        static float Wide(string m) => m is "longhouse" or "market" or "school" or "spa" ? 2 : m is "farm_plot" or "windmill" or "bandstand" or "lighthouse" or "shrine" or "giftshop" or "observatory" ? 1.6f : m is "shards" or "deckchair" or "umbrella" or "signpost" or "bench_lava" or "flagpole" ? .6f : 1.15f;
        float FaceRot(float x, float z) { F.Downhill(x, z, out float dx, out float dz); return MathF.Atan2(dx, dz) + Rnd.Range(-.25f, .25f); }        // front (+Z) looks downhill, to the sea
        void PlaceHut(int n)
        {
            bool stilt = n % 5 == 4; float x, z, dir; int vi = MainVents(Rnd.Int(97));
            if (stilt && Shape.ShoreSpot(F, VX(vi) + Rnd.Range(-20, 20), VZ(vi) + Rnd.Range(-20, 20), Seed32(), out x, out z, out dir, true) && Free_(x, z, 1.3f)) { AddSite("stilt_house", x, z, null, 1, MathF.PI / 2 - dir, .25f); return; }
            float nx = n < 3 ? VX(vi) + Rnd.Range(-12, 12) : Rnd.Next() < .7f ? Home(0) : VX(vi) + Rnd.Range(-22, 22), nz = n < 3 ? VZ(vi) + Rnd.Range(-12, 12) : Rnd.Next() < .7f ? Home(1) : VZ(vi) + Rnd.Range(-22, 22);
            for (int k = 0; k < 3; k++) if (Shape.FlatSpot(F, nx + Rnd.Range(-4, 4) * k, nz + Rnd.Range(-4, 4) * k, 1.1f, Seed32(), out x, out z, 2) && Free_(x, z, 1.25f)) { AddSite(Rnd.Next() < .5f ? "hut1" : "hut2", x, z, null, .92f + .16f * Rnd.Next(), FaceRot(x, z), .25f); return; }
            flatFail = (float)Time + 3;
        }
        /// <summary>Every kind of place gets the thing people would put there.</summary>
        bool Dress(Feature f)
        {
            float x = f.X, z = f.Z, dir; if (People < 3 || F.HotNear(x, z, 6) < 5.5f) return false;
            switch (f.Kind)
            {
                case Feat.Bay: if (!Shape.ShoreSpot(F, x, z, Seed32(), out x, out z, out dir, true) || !Free_(x, z, 1.5f)) return false; AddSite("dock", x + MathF.Cos(dir) * 1.2f, z + MathF.Sin(dir) * 1.2f, f.Kind, 1, MathF.PI / 2 - dir, .5f); return true;
                case Feat.Beach: if (!Shape.ShoreSpot(F, x, z, Seed32(), out x, out z, out dir)) return false; AddSite("deckchair", x - MathF.Cos(dir) * .5f, z - MathF.Sin(dir) * .5f, f.Kind, 1, MathF.PI / 2 - dir); AddSite("umbrella", x - MathF.Cos(dir) * .6f - MathF.Sin(dir) * .9f, z - MathF.Sin(dir) * .6f + MathF.Cos(dir) * .9f, f.Kind, 1, Rnd.Next() * 6.28f, .3f); if (lv[UTurtle] > 0) AddBeast("turtle", x, z); return true;
                case Feat.Flat: if (!Shape.FlatSpot(F, x, z, 1.8f, Seed32(), out x, out z, 2.6f) || !Free_(x, z, 1.7f)) return false; AddSite(lv[UFarms] > 0 ? "farm_plot" : f.Id % 2 == 0 ? "football_goal" : "farm_plot", x, z, f.Kind, 1, FaceRot(x, z), lv[UFarms] > 0 ? 1.2f : .3f); return true;
                case Feat.Pool: if (!Shape.FlatSpot(F, x, z, 1.5f, Seed32(), out x, out z, 1.5f) || !Free_(x, z, 1.5f)) return false; AddSite(lv[USpa] > 0 ? "spa" : "towel_rack", x, z, f.Kind, 1, MathF.Atan2(f.X - x, f.Z - z), lv[USpa] > 0 ? 2 : .3f); return true;
                case Feat.Ridge: AddSite(f.Id % 2 == 0 ? "observatory" : "signpost", x, z, f.Kind, 1, FaceRot(x, z), .5f); return true;
                case Feat.Cliff: AddSite("bench_lava", x - MathF.Cos(f.Dir) * 1.2f, z - MathF.Sin(f.Dir) * 1.2f, f.Kind, 1, MathF.PI / 2 - f.Dir, .4f); return true;
                case Feat.Islet: AddSite("lighthouse", x, z, f.Kind, 1, FaceRot(x, z), 1.2f); return true;
                default: AddSite("shrine", x, z, f.Kind, .8f, FaceRot(x, z), .4f); AddBeast("parrot", x, z); return true;
            }
        }
        void AddShop() { for (int k = 0; k < 6; k++) if (Shape.FlatSpot(F, Home(0), Home(1), 1.6f, Seed32(), out float x, out float z, 2.4f) && Free_(x, z, 1.7f)) { AddSite("giftshop", x, z, null, 1, FaceRot(x, z), 3); return; } }

        /// <summary>One house, looked at a few times a second: carried off when lava comes near, put back when the ground is cool.</summary>
        void CareFor(int i)
        {
            var s = Sites[i]; bool shard = s.Model == "shards"; float hot = F.HotNear(s.X, s.Z, 5), lava = F.L[Field.At(Field.CX(s.X), Field.CX(s.Z))];
            if (!s.Away)
            {
                s.Y = F.Ground(s.X, s.Z); bool near = hot < 2.9f + Wide(s.Model) * .5f || lava > .03f; if (!near) return; if (shard) { if (lava > .03f) Sites.RemoveAt(i); return; }
                s.Away = true; s.Grow = 0; s.Y = (float)Time + 9; Emit(EvKind.Evacuate, s.X, F.Ground(s.X, s.Z), s.Z, 1, i, s.Model); evacs++; if (Time > fleeSay) { fleeSay = (float)Time + 12; React("evac", 2.5f); }
                return;
            }
            // While away, Y keeps the time it may come back at.
            if (hot < 4.6f) { s.Y = (float)Time + 7; return; } if (Time < s.Y) return; float x = s.X, z = s.Z; bool dock = s.Model is "dock" or "stilt_house", ok = F.Slope(x, z) < .34f && F.Ground(x, z) > F.SeaY + (dock ? -.6f : .25f) && F.Ground(x, z) < (dock ? .8f : 99);
            if (!ok) { ok = dock ? Shape.ShoreSpot(F, x, z, Seed32(), out x, out z, out float d, true) && Free_(x, z, 1.2f) : Shape.FlatSpot(F, x, z, Wide(s.Model), Seed32(), out x, out z, 1.4f) && Free_(x, z, Wide(s.Model)); if (!ok) { s.Y = (float)Time + 4; if (s.For != null || F.Area < 20) { Sites.RemoveAt(i); } return; } if (!dock) s.Rot = FaceRot(x, z); }
            s.X = x; s.Z = z; s.Away = false; s.Grow = .05f; s.Y = F.Ground(x, z); Emit(EvKind.Return, x, s.Y, z, 1, i, s.Model); if (Rnd.Next() < .3f) React("back", 9);
        }
        int evacs;

        // ---- people on foot -------------------------------------------------------------------------------------
        void FolkStep()
        {
            folkTick++; Watching = 0; cheerT -= Dt;
            for (int i = Folk.Count - 1; i >= 0; i--)
            {
                var f = Folk[i]; var m = minds[i]; m.T -= Dt; float dx = f.TX - f.X, dz = f.TZ - f.Z, d = MathF.Sqrt(dx * dx + dz * dz); bool there = d < .25f;
                if (m.Beast) { BeastStep(i, f, m, there); if (i >= Folk.Count) continue; }
                else if (f.InBoat) { if (m.Job == Coming && (there || m.T < 0)) Ashore(i); }
                else
                {
                    if (((folkTick + f.Id) & 7) == 0 && m.Job != Leaving) Look(i, f, m);
                    if (m.Job == Watch) Watching++;
                    if (m.T <= 0 && (there || m.Job != Fleeing)) Next(f, m);
                }
                if (d > .02f && (m.T <= 0 || m.Job != Watch && m.Job != Cheer || !there)) Step_(f, m, dx, dz, d);
            }
        }
        void Step_(Folk f, Mind m, float dx, float dz, float d)
        {
            float v = f.Speed * (m.Job == Fleeing ? 2.6f : 1) * Dt; if (v > d) v = d; float x = f.X + dx / d * v, z = f.Z + dz / d * v;
            if (!m.Beast && !f.InBoat && !m.Water && m.Job != Swim && F.Ground(x, z) < F.SeaY - .12f)      // the sea is in the way: walk along it, or think again
            {
                float s = (f.Id & 1) == 0 ? 1 : -1, ax = f.X - dz / d * v * s, az = f.Z + dx / d * v * s; if (F.Ground(ax, az) > F.SeaY) { x = ax; z = az; m.Safe += Dt; if (m.Safe > 3) { f.TX = f.X; f.TZ = f.Z; m.Safe = 0; } } else { f.TX = f.X; f.TZ = f.Z; m.T = 0; return; }
            }
            f.X = x; f.Z = z;
        }
        /// <summary>Is there lava coming? Off we go, luggage first.</summary>
        void Look(int i, Folk f, Mind m)
        {
            float hot = F.HotNear(f.X, f.Z, 7); bool rock = false; for (int k = 0; k < Bombs.Count && !rock; k++) { var b = Bombs[k]; if (b.VY < 2 && D2(b.X + b.VX * .5f - f.X, b.Z + b.VZ * .5f - f.Z) < 9) rock = true; }
            if (hot > 4.2f && !rock) { if (m.Job == Fleeing && hot > 6) { m.T = Math.Min(m.T, .5f); } return; }
            if (m.Job == Fleeing && hot > 2) return; float a = MathF.Atan2(f.Z - VZ(MainVent), f.X - VX(MainVent)); bool found = false;
            for (int k = 0; k < 6 && !found; k++) { float r = 7 + 3 * k, b = a + (k % 2 == 0 ? .5f : -.5f) * k, x = f.X + MathF.Cos(b) * r, z = f.Z + MathF.Sin(b) * r; if (F.Ground(x, z) > .15f && F.HotNear(x, z, 7) > 6.5f) { f.TX = x; f.TZ = z; found = true; } }
            if (!found && Shape.ShoreSpot(F, f.X + MathF.Cos(a) * 6, f.Z + MathF.Sin(a) * 6, Seed32(), out float sx, out float sz, out _)) { f.TX = sx; f.TZ = sz; found = F.HotNear(sx, sz, 4) > 3.5f; }
            if (!found && hot < 2.5f) { f.TX = f.X + MathF.Cos(a) * 5; f.TZ = f.Z + MathF.Sin(a) * 5; m.Job = Swim; f.Mood = 5; m.T = 7; return; }    // straight into the sea with the suitcase on their head
            m.Job = Fleeing; f.Mood = 1; m.T = 7; if (rock) OnDodge(f);
        }
        void OnDodge(Folk f) { if (Rnd.Next() < .2f) React("bomb", 3); }
        void Next(Folk f, Mind m)
        {
            if (m.Job == Swim && F.Ground(f.X, f.Z) < F.SeaY) { if (Shape.ShoreSpot(F, f.X, f.Z, Seed32(), out float sx, out float sz, out _)) { f.TX = sx; f.TZ = sz; } m.T = 6; m.Job = F.Ground(f.TX, f.TZ) > 0 ? Swim : Idle; if (D2(f.X - f.TX, f.Z - f.TZ) < 1) m.Job = Idle; else { m.Job = Swim; return; } }
            if (m.Job == Fleeing) { m.Job = Watch; f.Mood = 2; m.T = 6 + 5 * Rnd.Next(); return; }
            if ((m.Job == Watch || m.Job == Cheer) && Erupting) { m.T = 2; return; }
            m.Job = Idle; f.Mood = 0; m.T = 2 + 5 * Rnd.Next(); float k = Rnd.Next();
            if (k < .4f && Sites.Count > 0) { var s = Sites[Rnd.Int(Sites.Count)]; if (!s.Away) { f.TX = s.X + Rnd.Range(-1.6f, 1.6f); f.TZ = s.Z + Rnd.Range(-1.6f, 1.6f); if (s.Model == "farm_plot") { m.Job = Work; f.Mood = 4; m.T = 9; } } }
            else if (k < .5f && Features.Count > 0) { var q = Features[Rnd.Int(Features.Count)]; f.TX = q.X + Rnd.Range(-1.5f, 1.5f); f.TZ = q.Z + Rnd.Range(-1.5f, 1.5f); if (q.Kind is Feat.Bay or Feat.Pool || q.Kind == Feat.Beach && !Night) { m.Job = Swim; f.Mood = 5; m.T = 9; } }
            else { float a = Rnd.Next() * 6.283f, r = 2 + 5 * Rnd.Next(); f.TX = f.X + MathF.Cos(a) * r; f.TZ = f.Z + MathF.Sin(a) * r; }
            float dx = f.TX - f.X, dz = f.TZ - f.Z, d = MathF.Sqrt(D2(dx, dz)); if (d > 16) { f.TX = f.X + dx / d * 12; f.TZ = f.Z + dz / d * 12; } if (m.Job != Swim && F.Ground(f.TX, f.TZ) < .05f || F.HotNear(f.TX, f.TZ, 5) < 4.5f) { f.TX = f.X; f.TZ = f.Z; }
        }
        void BeastStep(int i, Folk f, Mind m, bool there)
        {
            if (Act == 5) { DeepBeast(i, f, m, there); return; } if (((folkTick + f.Id) & 15) == 0 && F.HotNear(f.X, f.Z, 5) < 4 && f.Model != "gull") { float a = MathF.Atan2(f.Z - VZ(MainVent), f.X - VX(MainVent)); f.TX = f.X + MathF.Cos(a) * 6; f.TZ = f.Z + MathF.Sin(a) * 6; m.T = 4; f.Mood = 1; }
            if (m.T > 0 && !there) return; if (m.T > 0) return; f.Mood = 0; m.T = 4 + 7 * Rnd.Next(); float b = Rnd.Next() * 6.283f, r = f.Model == "gull" ? 14 : f.Model == "parrot" ? 6 : 5; float x = f.X + MathF.Cos(b) * r, z = f.Z + MathF.Sin(b) * r;
            if (f.Model is "gull" or "parrot") { x = x * .85f + VX(0) * .15f; z = z * .85f + VZ(0) * .15f; f.TX = x; f.TZ = z; return; }
            if (f.Model == "turtle") { if (Night || f.Id % 3 == 0 ? Shape.ShoreSpot(F, x, z, Seed32(), out x, out z, out _) : Shape.SeaSpot(F, x, z, Seed32(), out x, out z)) { f.TX = x; f.TZ = z; } if (Night) Pay(Income(2), f.X, F.SeaY, f.Z, "pearl"); return; }
            if (F.Ground(x, z) > .2f) { f.TX = x; f.TZ = z; } if (f.Model == "goat" && Has("goat")) F.Seed(f.X, f.Z, 3.5f, .3f);
        }

        // ---- the show -------------------------------------------------------------------------------------------
        /// <summary>Everybody near enough turns round to look. Called at the start of each eruption worth looking at.</summary>
        void Audience(float power, bool right)
        {
            int n = 0; float x = 0, z = 0; for (int i = 0; i < Folk.Count; i++) { var f = Folk[i]; var m = minds[i]; if (m.Beast || f.InBoat || m.Job is Fleeing or Coming or Swim) continue; if (D2(f.X - VX(MainVent), f.Z - VZ(MainVent)) > 55 * 55) continue; m.Job = right ? Cheer : Watch; f.Mood = right ? 3 : 2; m.T = 3.5f + 2 * power; f.TX = f.X; f.TZ = f.Z; n++; x = f.X; z = f.Z; }
            Watching = n; if (n == 0) return; int crowd = Math.Max(n, (int)(People * .8f)); double tip = crowd * Unit * .5 * Math.Min(1.6, power) * (lv[UNotice] > 0 ? 3 : 1) * (Temper == Temper.Loud ? 2 : 1) * (right ? 1.5 : 1);
            if (Time - lastShow > 2.5) { lastShow = Time; Pay(tip * Math.Min(1.5, Multiplier), x, F.Ground(x, z), z, right ? "trophy" : "hat"); React(right ? "right" : power > 1.2f ? "big" : Night ? "night" : Dusk ? "dusk" : "show", 10); }
        }
        void Festival() { if (Act == 5 || People < 5) return; festN++; for (int k = 0; k < 6; k++) { float a = Rnd.Next() * 6.283f, r = 9 + 14 * Rnd.Next(), x = VX(MainVent) + MathF.Cos(a) * r, z = VZ(MainVent) + MathF.Sin(a) * r; Emit(EvKind.Fireworks, x, Math.Max(0, F.Ground(x, z)), z, 1, k); } Pay(Income(3), VX(MainVent), Peak, VZ(MainVent), "candle"); }
        int festN;

        // ---- reviews --------------------------------------------------------------------------------------------
        string wantTag; float wantIn;
        /// <summary>Something worth writing about. The line comes a moment later, and never more often than people can read.</summary>
        void React(string tag, float delay) { if (Act == 5 && tag != "deep") return; if (wantTag != null && Rnd.Next() < .6f) return; wantTag = tag; wantIn = delay * .4f; }
        void ReviewTick()
        {
            reviewT -= Dt; wantIn -= Dt; if (reviewT > 0 || People < 1 && Act < 5) return; if (wantTag == null) { if (reviewT < -26) { wantTag = Idly(); wantIn = 0; } else return; } if (wantIn > 0) return;
            string tag = wantTag; wantTag = null; int n = 0, pick = -1; for (int i = 0; i < Data.ReviewLines.Length; i++) if (Data.ReviewLines[i].StartsWith(tag) && Data.ReviewLines[i][tag.Length] == '|' && !lastLines.Contains(i)) { n++; if (Rnd.Int(n) == 0) pick = i; }
            if (pick < 0) { reviewT = 5; return; } var p = Data.ReviewLines[pick].Split('|'); int stars = p[1][0] - '0'; lastLines.Enqueue(pick); while (lastLines.Count > 70) lastLines.Dequeue();
            string who = tag == "deep" ? DeepNames[Rnd.Int(DeepNames.Length)] : Data.Names[Rnd.Int(Data.Names.Length)]; Reviews.Add(new ReviewLine { Who = who, Text = p[2], Stars = stars, Time = (float)Time }); if (Reviews.Count > 60) Reviews.RemoveAt(0); reviewsN++;
            Emit(EvKind.Review, a: stars, i: Reviews.Count - 1, s: p[2]); reviewT = 17 + 9 * Rnd.Next(); if (lv[UGift] > 0) Pay(Income(9), Home(0), 1, Home(1), "mug");
        }
        int reviewsN; static readonly string[] DeepNames = { "A squid", "Something with lights", "A pale crab", "The shrimp", "A jellyfish", "It did not give a name" };
        string Idly()
        {
            if (Act == 5) return "deep"; float k = Rnd.Next(); if (Act == 4 && k < .3f) return "town"; if (lv[UFerry] > 0 && k < .4f) return "ferry"; if (lv[UFarms] > 0 && k < .5f) return "farm"; if (Night && k < .7f) return "night"; if (lv[USide1] > 0 && k < .55f) return "back";
            if (Features.Count > 0 && k < .85f) return FeatTag[(int)Features[Rnd.Int(Features.Count)].Kind]; return "any";
        }
        static readonly string[] FeatTag = { "bay", "beach", "ridge", "flat", "pool", "cliff", "islet", "forest" };

        // ---- new places -----------------------------------------------------------------------------------------
        int actFeats, ridgeNow;
        void ReadNews()
        {
            var news = F.Shape.News; for (int i = 0; i < news.Count; i++)
            {
                var n = news[i]; var f = n.F; int k = (int)f.Kind, at = Features.IndexOf(f); actFeats |= 1 << k; string card = null; if (seen.Add("f:" + f.Kind)) card = f.Kind.ToString();
                Emit(n.New ? EvKind.Feature : EvKind.FeatureUp, f.X, f.Y, f.Z, f.Level, at, card); if (Phase == Phase.Play || Phase == Phase.Free) { Pay(Unit * FeatPay[k] * (n.New ? 14 : 9) * (1 + f.Level), f.X, f.Y, f.Z, FeatGift[k]); if (n.New) React(FeatTag[k], 5); }
            }
            news.Clear(); if (((int)(Time * 30) & 31) == 0) { ridgeNow = 0; for (int i = 0; i < Features.Count; i++) if (Features[i].Kind == Feat.Ridge) ridgeNow = Math.Max(ridgeNow, Features[i].Level); }
        }
    }
}
