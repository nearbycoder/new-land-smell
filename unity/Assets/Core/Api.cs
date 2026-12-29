// The contract between the rules and everything you can see. No Unity types in this folder: it also compiles as a console program for the balance bot.
// Units: 1 unit = 1 diorama metre. x and z run -64..64, y is up, the sea is at SeaY. Time in seconds.
using System;
using System.Collections.Generic;

namespace NLS
{
    public enum Mat : byte { Basalt = 0, Glass = 1, Pumice = 2, Sand = 3, Old = 4 }            // what the cold ground is made of (Old = seabed or continent that was here before you)
    public enum Recipe : byte { Plain = 0, Runny = 1, Thick = 2, Foam = 3, Glass = 4 }
    public enum Temper : byte { None = 0, Gentle = 1, Steep = 2, Loud = 3 }
    public enum Feat : byte { Bay, Beach, Ridge, Flat, Pool, Cliff, Islet, Forest }
    public enum Phase : byte { Title, Play, Dormant, Choose, Ending, Credits, Free }

    /// <summary>Something happened that the player should see or hear. Drained every frame by the view.</summary>
    public enum EvKind : byte
    {
        PressStart, PressFull, Erupt, EruptEnd, JustRight, Encore,   // A = power 0..1 (may exceed 1), I = vent index
        BombLaunch, BombLand,                                       // P from, Q to, A = flight seconds, B = size
        Steam, Splash, NewLand, FirstRock, Burn,                     // P where, A = amount (cells) since the last event nearby
        Offering,                                                    // P where, A = value, S = gift model name
        Bought, CantAfford, Unlocked,                                // S = upgrade id
        Feature, FeatureUp,                                          // I = index into Game.Features, S = first-time card id or null
        Arrive, Build, Evacuate, Return,                             // P where, I = index into Folk/Sites
        Review, RequestNew, RequestDone, RequestGone,                // S = text id or text, A = stars or pay
        Goal, ActStart, DormantReady, DormantStart, MemoryChosen, Wake,
        Ash, Lightning, Geyser, RainStart, RainEnd, Rainbow, Fireworks, DayPart,   // I = 0 night 1 dawn 2 day 3 dusk
        ElderSpeaks, DepthMark, Breakthrough, LittleOne, TheEnd, Say  // S = line
    }
    public struct Ev { public EvKind K; public float X, Y, Z, QX, QY, QZ, A, B; public int I; public string S; }

    /// <summary>The land. Arrays are N*N, index = z*N + x. The view uploads them as textures.</summary>
    public sealed partial class Field
    {
        public const int N = 256; public const float Cell = 0.5f, Size = N * Cell, Half = Size * 0.5f;
        public readonly float[] H = new float[N * N];       // top of the solid ground, world y
        public readonly float[] L = new float[N * N];       // lava lying on it, thickness
        public readonly float[] E = new float[N * N];       // heat 0..1: 1 white hot, .5 orange, .2 dull red. Cold ground keeps a falling remnant after it sets, so it glows on for a while
        public readonly float[] Life = new float[N * N];    // 0 bare, .15 soil, .3 moss and grass, .5 fern and shrub, .75 forest, 1 old forest. Under water it means reef
        public readonly float[] Wet = new float[N * N];     // 0..1 moisture (rain, tide line, pools)
        public readonly float[] Fresh = new float[N * N];   // 1 just set, fades to 0 in about two minutes: black, shiny, steaming
        public readonly float[] Ash = new float[N * N];     // 0..1
        public readonly float[] Pool = new float[N * N];    // depth of fresh warm water standing in inland hollows
        public readonly Mat[] M = new Mat[N * N];
        public float SeaY = 0f;
        public int Version;                                 // goes up whenever anything changed
        public int DX0, DZ0, DX1, DZ1;                      // rectangle of cells changed since the view last called Clean(); empty if DX1 < DX0
        public static int At(int x, int z) => z * N + x;
        public static float WX(int x) => (x + 0.5f) * Cell - Half;
        public static int CX(float wx) { int c = (int)MathF.Floor((wx + Half) / Cell); return c < 0 ? 0 : c >= N ? N - 1 : c; }
        // Implemented in Field.cs: Clean(), Ground(wx,wz) bilinear H, Top(wx,wz) = ground+lava, Slope(wx,wz) 0..1, Normal(...)
    }

    public sealed class Vent { public float X, Z, Y; public bool Open, Undersea; public float Flow; /* cubic units per second right now */ public float Glow; /* 0..1 */ public int Kind; /* 0 main, 1 side, 2 rift, 3 geyser */ }
    public sealed class Raft { public float X, Z, R, Heat, Age, VX, VZ; }                         // floating pumice
    public sealed class AshCloud { public float X, Y, Z, R, Life, VX, VZ, Charge; }
    public sealed class Bomb { public float X, Y, Z, VX, VY, VZ, R, Heat; public int Vent; }
    public sealed class Feature { public Feat Kind; public float X, Y, Z, Size; public int Level; public float Rate; public float Dir; /* radians, facing the sea */ public int Id; public float Born; }
    /// <summary>A building or a planted thing people put somewhere. Model = resource name.</summary>
    public sealed class Site { public int Id; public string Model; public float X, Z, Y, Rot, Scale = 1; public float Grow; /* 0..1 while going up */ public bool Away; /* carried off for now because lava is near */ public Feat? For; public float Rate; }
    /// <summary>Someone (or something) that walks, swims or flies. The view gives them bodies and animates; the rules say where they are going.</summary>
    public sealed class Folk { public int Id; public string Model; public float X, Z, TX, TZ, Speed; public int Mood; /* 0 calm 1 leaving with luggage 2 watching the show 3 cheering 4 working 5 swimming */ public bool InBoat; public float Phase; public int Home; }

    public sealed class UpDef { public string Id, Name, Text, Model; public int Chamber; /* 0 throat 1 kitchen 2 side doors 3 weather 4 guest book 5 heart */ public float U, V; /* place inside the chamber 0..1 */ public int Max = 1, Act = 1; public double Cost; public double Growth = 2.2; public string Needs; public bool Verb; /* changes how you play */ public string[] Levels; /* what each level says it does */ }
    public enum UpState : byte { Hidden, Hint, Locked, Open, Maxed }       // Hint = you can see there is something there
    public sealed class MemDef { public string Id, Name, Text, Model; }
    public sealed class ReqDef { public string Id, Who, Text, Done, Model; public float Pay; /* in minutes of income */ public int Act; }
    public sealed class Request { public ReqDef Def; public float Progress; public float X, Z; public bool HasPlace; public double Pay; public float Age; }
    public sealed class ActDef { public string Id, Name, Line; public float SeaDepth; public string[] Goals; }
    public sealed class GoalView { public string Text; public double Have, Want; public bool Done; }
    public sealed class ReviewLine { public string Who, Text; public int Stars; public float Time; }
    /// <summary>An island you made earlier, small: 64 x 64 heights and life, for the horizon and the credits.</summary>
    public sealed class OldIsland { public string Name; public int Act; public float Area; public double Rate; public short[] H = new short[64 * 64]; /* centimetres */ public byte[] Life = new byte[64 * 64]; public List<Site> Sites = new(); }

    /// <summary>What the player is doing this moment. The view fills it before every Tick.</summary>
    public struct PlayerHand { public bool Hold; public bool Aim; /* there is a pointer over the world */ public float X, Z; /* where it points on the sea or land */ }

    public sealed partial class Game
    {
        public const float Dt = 1f / 30f;
        public Field F = new(); public Random01 Rnd = new(1);
        public Phase Phase; public int Act = 1; public double Time, ActTime; public float Day; /* 0..1, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset */ public float Rain; /* 0..1 */
        public PlayerHand In;
        // the verb
        public float Pressure;          // 0..1, above 1 when overfilled
        public float Band0 = .9f, Band1 = 1f;  // where "just right" is
        public bool Holding, Erupting; public float EruptPower; /* of the current one */ public Recipe Recipe; public Temper Temper;
        public List<Vent> Vents = new(); public List<Raft> Rafts = new(); public List<AshCloud> Clouds = new(); public List<Bomb> Bombs = new();
        // the land in numbers
        public float Area /* m2 above the sea */, BestArea, Peak /* highest point */, Green /* 0..1 share of land with life */;
        public List<Feature> Features = new(); public List<Site> Sites = new(); public List<Folk> Folk = new(); public int People, PeopleRoom;
        // money
        public double Offerings, Rate /* per second */, Earned;
        public List<Request> Requests = new(); public List<ReviewLine> Reviews = new();
        public List<OldIsland> Chain = new(); public List<string> Memories = new(); public MemDef[] MemoryChoice = Array.Empty<MemDef>();
        // the last act
        public float Depth; /* metres of water over the summit, 4000..0 */ public float ElderAwake; /* 0..1 eyes */ public float LittleOne; /* 0..1 progress of the small volcano in the ending */
        public readonly List<Ev> Events = new();

        // Implemented in Game*.cs:
        //   static Game New(int seed)                 a new game at Phase.Title (the sea is already alive; any Hold starts Play)
        //   void Tick()                               one step of Dt. Never throws, never allocates much
        //   int Level(string id); UpState State(string id); double CostOf(string id); bool Buy(string id); 
        //   void SetRecipe(Recipe r); void SetTemper(Temper t); bool Has(Recipe r)
        //   bool CanPlaceVent; bool PlaceVent(float x, float z) (side doors and undersea doors; false with a Say event when it cannot)
        //   void Dismiss(int request)
        //   GoalView[] Goals(); bool CanSleep; void Sleep(); void ChooseMemory(int i); void SkipScene() (dormancy or credits); void StayAwake(int act)
        //   OfflineReport Offline(double seconds)     what happened while you were away, credited in full up to 12 h
        //   byte[] Save(); static Game Load(byte[] b) (throws on anything wrong; SaveCodec has the checksum, version and text forms)
    }
    public sealed class OfflineReport { public double Seconds, Offerings; public string[] Lines; public int NewPeople; }
    /// <summary>Small deterministic random numbers that save as one number.</summary>
    public sealed class Random01 { public uint S; public Random01(uint s) { S = s == 0 ? 1u : s; } public float Next() { S ^= S << 13; S ^= S >> 17; S ^= S << 5; return (S & 0xFFFFFF) / 16777216f; } public float Range(float a, float b) => a + (b - a) * Next(); public int Int(int n) => (int)(Next() * n) % n; }

    public static partial class Data { /* Data.cs: public static readonly UpDef[] Ups; MemDef[] Mems; ReqDef[] Reqs; ActDef[] Acts; string[] ChamberNames; Data.cs also holds every line of text the rules can say */ }
}
