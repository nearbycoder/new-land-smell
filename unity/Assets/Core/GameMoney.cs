// Offerings: what pays, what it costs, vents you place, goals.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        /// <summary>What one unit of anything is worth in each act. Prices grow with it, so numbers get bigger and the wait does not.</summary>
        static readonly double[] ActUnit = { 1, 1, 7, 60, 700, 9000 };
        public double Unit => ActUnit[Math.Clamp(Act, 1, 5)];
        double owed, lastShow; float rateT, giveT; int giveAt; public double LandRate, PlaceRate, PeopleRate, OldRate, Multiplier = 1; public double DeepRate;

        double Income(double seconds) => Math.Max(Rate, Unit * .4) * seconds;
        void Pay(double v, float x, float y, float z, string gift, bool land = false)
        {
            if (!(v > 0) || !double.IsFinite(v)) return; if (land) v *= RainbowOn ? 2 : 1;
            Offerings = Math.Min(1e300, Offerings + v); Earned = Math.Min(1e300, Earned + v); Emit(EvKind.Offering, x, y, z, (float)Math.Min(v, 1e30), 0, gift);
        }

        void Money()
        {
            rateT -= Dt; if (rateT <= 0) { rateT = .5f; CountRate(); }
            double v = Rate * Dt; Offerings = Math.Min(1e300, Offerings + v); Earned = Math.Min(1e300, Earned + v); owed += v;
            giveT -= Dt; if (giveT > 0) return; giveT = 1.5f; if (owed < Unit * .2) return;
            // Income arrives as gifts left here and there: a place, a house, or somewhere green.
            float x = 0, z = 0; string gift = "fruit_bowl"; int n = Features.Count + Sites.Count; if (n > 0)
            {
                giveAt = (giveAt + 1 + Rnd.Int(3)) % n;
                if (giveAt < Features.Count) { var f = Features[giveAt]; x = f.X; z = f.Z; gift = FeatGift[(int)f.Kind]; } else { var s = Sites[giveAt - Features.Count]; x = s.X; z = s.Z; gift = SiteGift[s.Id % SiteGift.Length]; }
            }
            else { x = VX(0) + Rnd.Range(-6, 6); z = VZ(0) + Rnd.Range(-6, 6); gift = Act == 5 ? "pearl" : "fish_plate"; }
            Emit(EvKind.Offering, x, Math.Max(F.SeaY, F.Top(x, z)), z, (float)Math.Min(owed, 1e30), 1, gift); owed = 0;
        }
        static readonly string[] FeatGift = { "fish_plate", "shell_gift", "garland", "fruit_bowl", "coconut_drink", "painting", "candle", "garland" };
        static readonly string[] SiteGift = { "pie", "mug", "cake", "hat", "letter", "fruit_bowl", "painting", "blanket", "trophy", "coconut_drink" };
        //                                          Bay  Beach Ridge Flat  Pool  Cliff Islet Forest
        static readonly float[] FeatPay = { .9f, .7f, .8f, .5f, 1.1f, .6f, 1.2f, .8f };

        void CountRate()
        {
            if (Act == 5 && Phase != Phase.Free) { CountDeep(); return; }
            double u = Unit; LandRate = Area * (.1 + Green) * .016 * DirtPay[lv[UDirt]] * u;
            double places = 0; int islets = 0;
            for (int i = 0; i < Features.Count; i++)
            {
                var f = Features[i]; double r = FeatPay[(int)f.Kind] * Math.Pow(1.7, f.Level - 1) * u;
                switch (f.Kind)
                {
                    case Feat.Beach: if (lv[UTurtle] > 0) r *= 1.7; break;
                    case Feat.Flat: if (lv[UFarms] > 0) r *= 2.4; break;
                    case Feat.Pool: r *= lv[USpa] > 0 ? 3 : 1; break;
                    case Feat.Islet: islets++; break;
                    case Feat.Cliff: if (Temper == Temper.Steep) r *= 2; break;
                }
                f.Rate = (float)r; places += r;
            }
            PlaceRate = places; double site = 0; for (int i = 0; i < Sites.Count; i++) if (!Sites[i].Away) site += Sites[i].Rate; PeopleRate = People * .16 * u * (1 + .2 * lv[UMat]) + site * u;
            double tide = Has("tide") ? Area * .004 * u : 0; if (lv[UReef] > 0) tide += (Area * .2 + 60) * .02 * u;       // shallows, as good as land
            OldRate = 0; for (int i = 0; i < Chain.Count; i++) OldRate += Chain[i].Rate;
            Multiplier = (lv[ULayer] > 0 ? 1 + Math.Min(1.2, Peak * (Temper == Temper.Steep ? .09 : .06)) : 1) * (lv[UFerry] > 0 ? 1 + .15 * Math.Min(8, islets) : 1) * (RainbowOn ? 2 : 1) * (Temper == Temper.Gentle ? 1.25 : 1) * (glassN > 40 ? 1.08 : 1);
            Rate = (LandRate + PlaceRate + PeopleRate + tide) * Multiplier + OldRate; if (!double.IsFinite(Rate)) Rate = 0;
        }
        static readonly double[] DirtPay = { 1, 1.45, 2.0, 2.7, 3.5, 4.5 };

        // ---- upgrades -------------------------------------------------------------------------------------------
        public int Level(string id) { int i = Data.UpAt(id); return i < 0 ? 0 : lv[i]; }
        public bool Has(Recipe r) => r switch { Recipe.Runny => lv[URunny] > 0, Recipe.Thick => lv[UThick] > 0, Recipe.Foam => lv[UFoam] > 0, Recipe.Glass => lv[UGlass] > 0, _ => true };
        /// <summary>Is this memory with you?</summary>
        public bool Has(string memory) => mems.Contains(memory);
        readonly HashSet<string> mems = new();
        public double CostOf(string id) { int i = Data.UpAt(id); if (i < 0) return 0; var d = Data.Ups[i]; return Round3(Data.Price(d, lv[i])); }
        static double Round3(double v) { if (v < 10) return Math.Ceiling(v); double p = Math.Pow(10, Math.Floor(Math.Log10(v)) - 1); return Math.Round(v / p) * p; }
        /// <summary>Hidden = not in this act yet. Hint = there is something there (NeedText says what wakes it). Locked = on show, too dear just now. Open = yours for the asking.</summary>
        public UpState State(string id)
        {
            int i = Data.UpAt(id); if (i < 0) return UpState.Hidden; var d = Data.Ups[i]; if (lv[i] >= d.Max) return UpState.Maxed; if (Phase == Phase.Free) return Offerings >= CostOf(id) ? UpState.Open : UpState.Locked;
            if (d.Act > Act) return UpState.Hidden; if (!Met(d.Needs)) return UpState.Hint; return Offerings >= CostOf(id) ? UpState.Open : UpState.Locked;
        }
        bool Met(string need)
        {
            if (string.IsNullOrEmpty(need)) return true; int c = need.IndexOf(':'); if (c < 0) return Level(need) > 0; if (seen.Contains(need)) return true; int v = need[0] == 'f' ? 0 : int.Parse(need.AsSpan(c + 1));
            bool ok = need[0] switch { 'f' => false, 'p' => People >= v, 'n' => Erupts >= v, 'a' when need[1] == ':' => BestArea >= v, _ => Act >= v }; if (ok) seen.Add(need); return ok;       // once earned, never taken back
        }
        /// <summary>What would wake a hinted upgrade, in words.</summary>
        public string NeedText(string id)
        {
            string need = Data.Up(id)?.Needs; if (string.IsNullOrEmpty(need) || Met(need)) return ""; int c = need.IndexOf(':'); if (c < 0) return "After " + Data.Up(need).Name; string v = need.Substring(c + 1);
            return need[0] switch { 'f' => "Make a " + v.ToLowerInvariant() + " first", 'p' => "When " + v + " people live here", 'n' => "After " + v + " eruptions", 'a' when need[1] == ':' => "At " + v + " square metres", _ => "Later" };
        }
        public bool Buy(string id)
        {
            int i = Data.UpAt(id); if (i < 0) return false; var s = State(id); if (s != UpState.Open) { if (s == UpState.Locked) Emit(EvKind.CantAfford, a: (float)Math.Min(1e30, CostOf(id) - Offerings), s: id); return false; }
            Offerings -= CostOf(id); if (Offerings < 0) Offerings = 0; lv[i]++; bought++; Emit(EvKind.Bought, a: lv[i], s: id); if (lv[i] == 1 && Data.Ups[i].Verb) Emit(EvKind.Unlocked, a: 1, s: id);
            if (i == URunny || i == UThick || i == UFoam || i == UGlass) SetRecipe(i == URunny ? Recipe.Runny : i == UThick ? Recipe.Thick : i == UFoam ? Recipe.Foam : Recipe.Glass);
            if (i == URain && rainIn > 20) rainIn = 6; if (i == UGift) AddShop(); CountRate(); return true;
        }
        int bought;
        public void SetRecipe(Recipe r) { if (Has(r)) Recipe = r; }
        public void SetTemper(Temper t) { if (t == Temper.None || lv[UTemper] > 0) Temper = t; }

        // ---- doors ----------------------------------------------------------------------------------------------
        int CountVents(int kind) { int n = 0; for (int i = 0; i < Vents.Count; i++) if (Vents[i].Kind == kind) n++; return n; }
        int DoorsOpen { get { int n = 0; for (int i = 0; i < Vents.Count; i++) if (Vents[i].Undersea && Vents[i].Open && Act == 3) n++; return n; } }
        int slotsOpen() => SideSlots + GeyserSlots + DoorSlots;
        public int SideSlots => Act == 5 ? 0 : Math.Max(0, lv[USide1] + lv[USide2] - CountVents(1));
        public int GeyserSlots => Act == 5 ? 0 : Math.Max(0, (lv[UGeyser] > 0 ? 3 : 0) - CountVents(3));
        public int DoorSlots => Act != 3 ? 0 : Math.Max(0, lv[UUnder] - DoorsOpen);
        public bool CanPlaceVent => (Phase == Phase.Play || Phase == Phase.Free) && Climax == 0 && slotsOpen() > 0;
        /// <summary>A tap on the world: wakes a seamount, turns a pool into a geyser, or opens a side door, whichever fits the place.</summary>
        public bool PlaceVent(float x, float z)
        {
            if (!CanPlaceVent || !float.IsFinite(x) || !float.IsFinite(z)) return false; x = Math.Clamp(x, -60, 60); z = Math.Clamp(z, -60, 60); string why = Data.Says[3];
            if (DoorSlots > 0)
            {
                int b = -1; float bd = 9 * 9; for (int i = 0; i < Vents.Count; i++) if (Vents[i].Undersea && !Vents[i].Open) { float d = D2(Vents[i].X - x, Vents[i].Z - z); if (d < bd) { bd = d; b = i; } }
                if (b >= 0) { var v = Vents[b]; v.Open = true; v.Kind = 0; v.Undersea = true; Emit(EvKind.Unlocked, v.X, v.Y, v.Z, 2, b, "undersea"); PullX = v.X; PullZ = v.Z; MainVent = b; Start(b, Flow, FullVolume * .8f, .8f, false, .2f); Emit(EvKind.Erupt, v.X, v.Y, v.Z, .8f, b); return true; }
                why = Data.Says[2];
            }
            float g = F.Ground(x, z);
            if (GeyserSlots > 0 && F.Pool[Field.At(Field.CX(x), Field.CX(z))] > .08f) { Vents.Add(new Vent { X = x, Z = z, Y = g, Open = true, Kind = 3 }); geyserT = 3; Emit(EvKind.Unlocked, x, g, z, 3, Vents.Count - 1, "geyser"); return true; }
            if (SideSlots > 0)
            {
                if (g < F.SeaY + .15f || F.OldArea > 0 && F.M[Field.At(Field.CX(x), Field.CX(z))] == Mat.Old) why = Data.Says[0];
                else
                {
                    for (int i = 0; i < Vents.Count; i++) if (Vents[i].Open && Vents[i].Kind <= 1 && D2(Vents[i].X - x, Vents[i].Z - z) < 25) { Say(Data.Says[1]); return false; }
                    Vents.Add(new Vent { X = x, Z = z, Y = g, Open = true, Kind = 1 }); Emit(EvKind.Unlocked, x, g, z, 1, Vents.Count - 1, "side1"); return true;
                }
            }
            Say(why); return false;
        }
        /// <summary>Close a side door or geyser again (free), so it can go somewhere better.</summary>
        public bool CloseVent(int i) { if (i <= 0 || i >= Vents.Count || Vents[i].Kind != 1 && Vents[i].Kind != 3 || Act == 5 || blasts.Count > 0) return false; DropVent(i); MainVent = 0; return true; }
        float geyserT = 12;
        void GeyserStep()
        {
            geyserT -= Dt; if (geyserT > 0) return; geyserT = 9 + 8 * Rnd.Next(); int n = CountVents(3); if (n == 0) return; n = Rnd.Int(n);
            for (int i = 0; i < Vents.Count; i++) if (Vents[i].Kind == 3 && n-- == 0) { var v = Vents[i]; v.Glow = .6f; Emit(EvKind.Geyser, v.X, F.Top(v.X, v.Z), v.Z, 1, i); F.Seed(v.X, v.Z, 9, .12f); Pay(Income(5), v.X, v.Y, v.Z, "coconut_drink"); geysersN++; React("geyser", 8); }
        }
        int geysersN;

        // ---- goals ----------------------------------------------------------------------------------------------
        readonly List<GoalView> goals = new(); GoalView[] goalArr = Array.Empty<GoalView>(); string[] goalKind = Array.Empty<string>(); float goalT; bool sleepReady, onlyLand;
        public GoalView[] Goals() => Phase == Phase.Free ? Array.Empty<GoalView>() : goalArr;
        public bool CanSleep => Phase == Phase.Play && Act < 5 && goalArr.Length > 0 && Array.TrueForAll(goalArr, g => g.Done);
        void SetGoals()
        {
            goals.Clear(); var src = Data.Acts[Act - 1].Goals; goalKind = new string[src.Length];
            for (int i = 0; i < src.Length; i++) { int b = src[i].IndexOf('|'), s = src[i].IndexOf(' '); goalKind[i] = src[i].Substring(0, s); goals.Add(new GoalView { Text = src[i].Substring(b + 1), Want = double.Parse(src[i].Substring(s + 1, b - s - 1), System.Globalization.CultureInfo.InvariantCulture) }); if (goalKind[i] == "depth") goals[i].Want = DeepMetres - goals[i].Want; }
            goalArr = goals.ToArray(); sleepReady = false;
        }
        double GoalHave(string k)
        {
            switch (k)
            {
                case "area": return Area; case "green": return Green * Area; case "people": return People; case "requests": return actAsked; case "doors": return DoorsOpen; case "charts": return chartsN; case "festival": return festN;
                case "feats": { int n = 0; for (int i = 0; i < 8; i++) if ((actFeats & 1 << i) != 0) n++; return n; }
                case "wall": return wallDone ? 1 : wallHave; case "linked": return linkedMost; case "depth": return DeepMetres - Depth; default: return 0;
            }
        }
        void GoalStep()
        {
            goalT -= Dt; if (goalT > 0 || Phase == Phase.Free) return; goalT = .5f; ActFacts();
            for (int i = 0; i < goalArr.Length; i++)
            {
                var g = goalArr[i]; double have = GoalHave(goalKind[i]); if (g.Done) { g.Have = g.Want; continue; } if (goalKind[i] == "green") have = Math.Max(have, g.Have); g.Have = have;      // the greenest it has been: burning some off does not take it back
                if (have + (goalKind[i] == "depth" ? .5 : 0) < g.Want) continue;
                g.Done = true; g.Have = g.Want; Emit(EvKind.Goal, VX(0), Peak, VZ(0), i, i, g.Text); if (ActTime > 2) Pay(Income(20), VX(0), Peak, VZ(0), "trophy");
            }
            onlyLand = false; int left = 0; for (int i = 0; i < goalArr.Length; i++) if (!goalArr[i].Done) { left++; onlyLand = goalKind[i] == "area"; } onlyLand &= left == 1;      // nothing to wait for but land: then it comes quicker
            if (!sleepReady && CanSleep) { sleepReady = true; Emit(EvKind.DormantReady, s: "You could sleep now. Only if you like."); }
        }
    }
}
