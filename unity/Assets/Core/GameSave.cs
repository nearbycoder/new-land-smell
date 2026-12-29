// Everything needed to go on exactly where you were.
using System;
using System.Collections.Generic;
using System.IO;

namespace NLS
{
    public sealed partial class Game
    {
        const byte SaveForm = 2;           // 2: an eruption knows which cracks it opened
        public byte[] Save() { using var ms = new MemoryStream(1 << 20); using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) Put(w); return SaveCodec.Pack(ms.ToArray()); }
        public static Game Load(byte[] b)
        {
            var raw = SaveCodec.Unpack(b); try { using var ms = new MemoryStream(raw); using var r = new BinaryReader(ms, System.Text.Encoding.UTF8); var g = new Game(); g.Get(r); return g; } catch (Exception e) when (e is not SaveException) { throw new SaveException("This save could not be read.", e); }
        }

        void Put(BinaryWriter w)
        {
            w.Write(SaveForm); w.Write(Seed); w.Write(Rnd.S); w.Write((byte)Phase); w.Write((byte)Act); w.Write(Time); w.Write(ActTime); w.Write(Day); w.Write(Rain); w.Write(SceneT);
            w.Write(Data.Ups.Length); for (int i = 0; i < lv.Length; i++) { w.Write(Data.Ups[i].Id); w.Write((byte)lv[i]); }          // by name, so the list can change
            w.Write(Offerings); w.Write(Earned); w.Write(Rate); w.Write(owed); w.Write(deepPaid); w.Write((byte)Recipe); w.Write((byte)Temper);
            Fl(w, Pressure, Band0, Band1, EruptPower, PullX, PullZ, BestArea, humX, humZ, sinceHold, humT, calmT, rainIn, rainT, RainbowT, canoeT, buildT, flatFail, fleeSay, reviewT, askT, geyserT, glassN, wallHave, chartT, goalT, rateT, giveT, SleepT, slept, LittleX, LittleZ, LittleOne, littleT, Depth, ElderAwake, climaxT, deepUp, rise, deepBase, beastT, wantIn, homeX, homeZ, (float)(Time - lastShow), heldFor, ashT);
            In_(w, Erupts, JustRights, RightRow, MainVent, bought, echoN, dayPart, People, PeopleRoom, nextId, nextSite, folkTick, siteTick, giveAt, actAsked, asksDone, actFeats, linkedMost, chartsN, festN, evacs, reviewsN, boltsN, rocksIn, raftsN, geysersN, LittleTries, littleLine, Climax, elderN, deepMarks, ridgeNow);
            byte f = 0; void Bit(bool b) { f = (byte)(f << 1 | (b ? 1 : 0)); } Bit(RainbowOn); Bit(wallDone); Bit(sleepReady); Bit(littleDone); Bit(finished); Bit(homeSet); Bit(wasHold); Bit(Holding); w.Write(f); w.Write(pressedFull); w.Write(wantTag ?? "");
            Strs(w, seen); Strs(w, mems); Strs(w, Memories); Strs(w, asked); w.Write(MemoryChoice.Length); foreach (var m in MemoryChoice) w.Write(m.Id); w.Write(lastLines.Count); foreach (int i in lastLines) w.Write((short)i); w.Write(puffs.Count); foreach (float p in puffs) w.Write(p);
            w.Write(Vents.Count); foreach (var v in Vents) { Fl(w, v.X, v.Y, v.Z, v.Flow, v.Glow); w.Write((byte)(v.Kind | (v.Open ? 16 : 0) | (v.Undersea ? 32 : 0))); }
            w.Write(Rafts.Count); foreach (var v in Rafts) Fl(w, v.X, v.Z, v.R, v.Heat, v.Age, v.VX, v.VZ); w.Write(Clouds.Count); foreach (var v in Clouds) Fl(w, v.X, v.Y, v.Z, v.R, v.Life, v.VX, v.VZ, v.Charge);
            w.Write(Bombs.Count); foreach (var v in Bombs) { Fl(w, v.X, v.Y, v.Z, v.VX, v.VY, v.VZ, v.R, v.Heat); w.Write(v.Vent); }
            w.Write(blasts.Count); foreach (var b in blasts) { In_(w, b.V, b.Style, b.Blobs); Fl(w, b.X, b.Z, b.Vol, b.Given, b.T, b.Dur, b.Power, b.AX, b.AZ, b.Delay, b.Blob); w.Write((byte)b.R); w.Write(b.Right); w.Write(b.Extra); w.Write((byte)(b.Own?.Count ?? 0)); if (b.Own != null) foreach (var v in b.Own) w.Write((byte)Vents.IndexOf(v)); }
            w.Write(Features.Count); foreach (var v in Features) { w.Write((byte)v.Kind); In_(w, v.Level, v.Id); Fl(w, v.X, v.Y, v.Z, v.Size, v.Rate, v.Dir, v.Born); }
            w.Write(Sites.Count); foreach (var s in Sites) Put(w, s);
            w.Write(Folk.Count); for (int i = 0; i < Folk.Count; i++) { var k = Folk[i]; var m = minds[i]; w.Write(k.Model); In_(w, k.Id, k.Mood, k.Home, m.Site, m.Party); Fl(w, k.X, k.Z, k.TX, k.TZ, k.Speed, k.Phase, m.T, m.Safe); w.Write(m.Job); w.Write((byte)((k.InBoat ? 1 : 0) | (m.Beast ? 2 : 0) | (m.Water ? 4 : 0))); }
            w.Write(Requests.Count); for (int i = 0; i < Requests.Count; i++) { var q = Requests[i]; w.Write(q.Def.Id); Fl(w, q.Progress, q.X, q.Z, q.Age, facts[i].A, facts[i].B); w.Write(q.HasPlace); w.Write(facts[i].Hit); w.Write(q.Pay); }
            w.Write(Reviews.Count); foreach (var v in Reviews) { w.Write(v.Who); w.Write(v.Text); w.Write((byte)v.Stars); w.Write(v.Time); }
            w.Write(goalArr.Length); foreach (var g in goalArr) w.Write(g.Done); w.Write(Chain.Count); foreach (var o in Chain) Put(w, o); w.Write(Asleep != null); if (Asleep != null) Put(w, Asleep); F.Save(w); w.Write(0x4C414E44);
        }
        void Get(BinaryReader r)
        {
            int form = r.ReadByte(); if (form is < 1 or > SaveForm) throw new SaveException("This save is from a different version."); Seed = r.ReadInt32(); Rnd = new Random01(r.ReadUInt32()); Phase = (Phase)r.ReadByte(); Act = r.ReadByte(); if (Act is < 1 or > 5 || Phase > Phase.Free) throw new SaveException("This save is damaged: no such act.");
            Time = Real(r.ReadDouble()); ActTime = Real(r.ReadDouble()); Day = Real(r.ReadSingle()); Rain = Real(r.ReadSingle()); SceneT = Real(r.ReadSingle()); int n = N_(r, 500); for (int i = 0; i < n; i++) { int at = Data.UpAt(r.ReadString()), l = r.ReadByte(); if (at >= 0) lv[at] = Math.Min(l, Data.Ups[at].Max); }
            Offerings = Math.Max(0, Real(r.ReadDouble())); Earned = Real(r.ReadDouble()); Rate = Real(r.ReadDouble()); owed = Real(r.ReadDouble()); deepPaid = Real(r.ReadDouble()); Recipe = (Recipe)Math.Min((byte)4, r.ReadByte()); Temper = (Temper)Math.Min((byte)3, r.ReadByte());
            float R() => Real(r.ReadSingle()); int I() => r.ReadInt32();
            Pressure = R(); Band0 = R(); Band1 = R(); EruptPower = R(); PullX = R(); PullZ = R(); BestArea = R(); humX = R(); humZ = R(); sinceHold = R(); humT = R(); calmT = R(); rainIn = R(); rainT = R(); RainbowT = R(); canoeT = R(); buildT = R(); flatFail = R(); fleeSay = R(); reviewT = R(); askT = R(); geyserT = R(); glassN = R(); wallHave = R(); chartT = R(); goalT = R(); rateT = R(); giveT = R(); SleepT = R(); slept = R(); LittleX = R(); LittleZ = R(); LittleOne = R(); littleT = R(); Depth = R(); ElderAwake = R(); climaxT = R(); deepUp = R(); rise = R(); deepBase = R(); beastT = R(); wantIn = R(); homeX = R(); homeZ = R(); lastShow = Time - R(); heldFor = R(); ashT = R();
            Erupts = I(); JustRights = I(); RightRow = I(); MainVent = I(); bought = I(); echoN = I(); dayPart = I(); People = I(); PeopleRoom = I(); nextId = I(); nextSite = I(); folkTick = I(); siteTick = I(); giveAt = I(); actAsked = I(); asksDone = I(); actFeats = I(); linkedMost = I(); chartsN = I(); festN = I(); evacs = I(); reviewsN = I(); boltsN = I(); rocksIn = I(); raftsN = I(); geysersN = I(); LittleTries = I(); littleLine = I(); Climax = I(); elderN = I(); deepMarks = I(); ridgeNow = I();
            byte f = r.ReadByte(); int bit = 7; bool Bit() => (f >> bit-- & 1) != 0; RainbowOn = Bit(); wallDone = Bit(); sleepReady = Bit(); littleDone = Bit(); finished = Bit(); homeSet = Bit(); wasHold = Bit(); Holding = Bit(); pressedFull = r.ReadBoolean(); wantTag = r.ReadString(); if (wantTag == "") wantTag = null;
            foreach (var s in Strs(r)) seen.Add(s); foreach (var s in Strs(r)) mems.Add(s); Memories.AddRange(Strs(r)); asked.AddRange(Strs(r)); var mc = new List<MemDef>(); n = N_(r, 9); for (int i = 0; i < n; i++) { var m = Data.Mem(r.ReadString()); if (m != null) mc.Add(m); } MemoryChoice = mc.ToArray(); n = N_(r, 200); for (int i = 0; i < n; i++) lastLines.Enqueue(r.ReadInt16()); n = N_(r, 50); for (int i = 0; i < n; i++) puffs.Add(R());
            n = N_(r, form == 1 ? 20000 : 200); for (int i = 0; i < n; i++) { var v = new Vent { X = R(), Y = R(), Z = R(), Flow = R(), Glow = R() }; int k = r.ReadByte(); v.Kind = k & 15; v.Open = (k & 16) != 0; v.Undersea = (k & 32) != 0; Vents.Add(v); } if (n == 0) throw new SaveException("This save is damaged: no volcano."); MainVent = Math.Clamp(MainVent, 0, n - 1);
            n = N_(r, 400); for (int i = 0; i < n; i++) Rafts.Add(new Raft { X = R(), Z = R(), R = R(), Heat = R(), Age = R(), VX = R(), VZ = R() }); n = N_(r, 100); for (int i = 0; i < n; i++) Clouds.Add(new AshCloud { X = R(), Y = R(), Z = R(), R = R(), Life = R(), VX = R(), VZ = R(), Charge = R() });
            n = N_(r, 1000); for (int i = 0; i < n; i++) Bombs.Add(new Bomb { X = R(), Y = R(), Z = R(), VX = R(), VY = R(), VZ = R(), R = R(), Heat = R(), Vent = I() });
            n = N_(r, 1000); for (int i = 0; i < n; i++) { var b = new Blast { V = I(), Style = I(), Blobs = I(), X = R(), Z = R(), Vol = R(), Given = R(), T = R(), Dur = Math.Max(.05f, R()), Power = R(), AX = R(), AZ = R(), Delay = R(), Blob = R() }; b.R = (Recipe)Math.Min((byte)4, r.ReadByte()); b.Right = r.ReadBoolean(); b.Extra = r.ReadBoolean(); if (form > 1) { int own = r.ReadByte(); for (int j = 0; j < own; j++) { int at = r.ReadByte(); if (at > 0 && at < Vents.Count && Vents[at].Kind == 2) (b.Own ??= new List<Vent>()).Add(Vents[at]); } } if (b.V >= 0 && b.V < Vents.Count) blasts.Add(b); }
            n = N_(r, 500); for (int i = 0; i < n; i++) { var k = (Feat)Math.Min((byte)7, r.ReadByte()); Features.Add(new Feature { Kind = k, Level = I(), Id = I(), X = R(), Y = R(), Z = R(), Size = R(), Rate = R(), Dir = R(), Born = R() }); }
            n = N_(r, 400); for (int i = 0; i < n; i++) Sites.Add(GetSite(r));
            n = N_(r, 1000); for (int i = 0; i < n; i++) { var k = new Folk { Model = r.ReadString(), Id = I(), Mood = I(), Home = I() }; var m = new Mind { Site = I(), Party = I() }; k.X = R(); k.Z = R(); k.TX = R(); k.TZ = R(); k.Speed = R(); k.Phase = R(); m.T = R(); m.Safe = R(); m.Job = r.ReadByte(); int b = r.ReadByte(); k.InBoat = (b & 1) != 0; m.Beast = (b & 2) != 0; m.Water = (b & 4) != 0; Folk.Add(k); minds.Add(m); }
            n = N_(r, 20); for (int i = 0; i < n; i++) { var q = new Request { Def = Data.Req(r.ReadString()), Progress = R(), X = R(), Z = R(), Age = R() }; var c = new Facts { A = R(), B = R() }; q.HasPlace = r.ReadBoolean(); c.Hit = r.ReadBoolean(); q.Pay = Real(r.ReadDouble()); if (q.Def != null) { Requests.Add(q); facts.Add(c); } }
            n = N_(r, 500); for (int i = 0; i < n; i++) Reviews.Add(new ReviewLine { Who = r.ReadString(), Text = r.ReadString(), Stars = r.ReadByte(), Time = R() }); SetGoals(); n = N_(r, 50); bool ready = true; for (int i = 0; i < n; i++) { bool d = r.ReadBoolean(); ready &= d; if (i < goalArr.Length) goalArr[i].Done = d; } if (n == 0) goalArr = Array.Empty<GoalView>(); else sleepReady = ready;
            n = N_(r, 60); for (int i = 0; i < n; i++) Chain.Add(GetOld(r)); if (r.ReadBoolean()) Asleep = GetOld(r); F.Load(r); if (r.ReadInt32() != 0x4C414E44) throw new SaveException("This save is damaged: it ends in the wrong place."); CloseStrays(); foreach (var s in F.Spots) { if (s.K == SpotK.Harbour) { harbX = s.X; harbZ = s.Z; } else if (s.K == SpotK.Elder) { ElderX = s.X; ElderY = s.Y; ElderZ = s.Z; } }
            Area = F.Area; Peak = Act == 5 ? VY(0) : F.Peak; Green = F.Green; F.SetVents(LavaVents()); Erupting = blasts.Count > 0; if (Phase is Phase.Play or Phase.Free) CountRate(); for (int i = 0; i < goalArr.Length; i++) goalArr[i].Have = goalArr[i].Done ? goalArr[i].Want : GoalHave(goalKind[i]);
        }

        static void Put(BinaryWriter w, Site s) { w.Write(s.Model); w.Write(s.Id); Fl(w, s.X, s.Y, s.Z, s.Rot, s.Scale, s.Grow, s.Rate); w.Write((byte)((s.Away ? 1 : 0) | (s.For.HasValue ? 2 + ((int)s.For.Value << 2) : 0))); }
        static Site GetSite(BinaryReader r) { var s = new Site { Model = r.ReadString(), Id = r.ReadInt32(), X = Real(r.ReadSingle()), Y = Real(r.ReadSingle()), Z = Real(r.ReadSingle()), Rot = Real(r.ReadSingle()), Scale = Real(r.ReadSingle()), Grow = Real(r.ReadSingle()), Rate = Real(r.ReadSingle()) }; int b = r.ReadByte(); s.Away = (b & 1) != 0; if ((b & 2) != 0) s.For = (Feat)(b >> 2 & 7); return s; }
        static void Put(BinaryWriter w, OldIsland o)
        {
            w.Write(o.Name); w.Write(o.Act); w.Write(o.Area); w.Write(o.Rate); var a = new byte[64 * 64 * 3]; int prev = 0; for (int i = 0; i < 4096; i++) { int d = o.H[i] / 4 - prev; prev = o.H[i] / 4; a[i] = (byte)d; a[i + 4096] = (byte)(d >> 8); a[i + 8192] = (byte)(o.Life[i] & 0xF8); } w.Write(a); w.Write(o.Sites.Count); foreach (var s in o.Sites) Put(w, s);
        }
        static OldIsland GetOld(BinaryReader r)
        {
            var o = new OldIsland { Name = r.ReadString(), Act = r.ReadInt32(), Area = Real(r.ReadSingle()), Rate = Math.Max(0, Real(r.ReadDouble())) }; var a = r.ReadBytes(64 * 64 * 3); if (a.Length != 64 * 64 * 3) throw new EndOfStreamException(); int v = 0; for (int i = 0; i < 4096; i++) { v += (short)(a[i] | a[i + 4096] << 8); o.H[i] = (short)(v * 4); o.Life[i] = a[i + 8192]; } int n = N_(r, 200); for (int i = 0; i < n; i++) o.Sites.Add(GetSite(r)); return o;
        }
        static void Fl(BinaryWriter w, params float[] a) { foreach (float v in a) w.Write(v); }
        static void In_(BinaryWriter w, params int[] a) { foreach (int v in a) w.Write(v); }
        static void Strs(BinaryWriter w, ICollection<string> a) { w.Write(a.Count); foreach (var s in a) w.Write(s); }
        static List<string> Strs(BinaryReader r) { int n = N_(r, 5000); var a = new List<string>(n); for (int i = 0; i < n; i++) a.Add(r.ReadString()); return a; }
        static int N_(BinaryReader r, int max) { int n = r.ReadInt32(); if (n < 0 || n > max) throw new SaveException("This save is damaged: impossible count."); return n; }
        static float Real(float v) => float.IsFinite(v) ? v : throw new SaveException("This save is damaged: not a number.");
        static double Real(double v) => double.IsFinite(v) ? v : throw new SaveException("This save is damaged: not a number.");
    }
}
