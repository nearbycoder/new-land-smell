// Every upgrade, memory, request, act and line of text the rules can say. Costs come from the balance bot (bot/).
using System;
using System.Collections.Generic;

namespace NLS
{
    public static partial class Data
    {
        public static readonly string[] ChamberNames = { "The Throat", "The Kitchen", "The Side Doors", "The Weather Room", "The Guest Book", "The Heart" };
        public static readonly string[] ChamberLines = {
            "Where things come up.", "What they are made of.", "Other ways out.", "What goes up and has to land somewhere.", "Everyone who ever came, and what they thought.", "It was warm before you were." };

        // Needs: another upgrade's id, or "f:Bay" a feature you have seen, "p:3" people, "a:120" land, "n:4" eruptions, "act:3".
        static UpDef U(string id, int ch, float u, float v, int act, double cost, double growth, string needs, bool verb, string model, string name, string text, params string[] levels)
            => new() { Id = id, Chamber = ch, U = u, V = v, Act = act, Cost = cost, Growth = growth, Needs = needs, Verb = verb, Model = model, Name = name, Text = text, Levels = levels.Length == 0 ? new[] { text } : levels, Max = Math.Max(1, levels.Length) };

        public static readonly UpDef[] Ups = {
            // ---- the throat
            U("throat", 0, .50f, .30f, 1, 6, 6, null, false, "vent_pipe", "Wider throat", "More comes up each time.",
                "Eruptions are half as big again.", "Noticeably rude eruptions.", "The sea starts to step back when you breathe in.", "Whole headlands at a time.", "They can see it from the next island.", "They can hear it from the next island."),
            U("breath", 0, .24f, .24f, 1, 20, 6, null, false, "gas_cyst", "Deeper breath", "Pressure builds faster.",
                "You fill up a quarter faster.", "Half as fast again.", "Hardly time to look at the view.", "In, out.", "You have the lungs of something much older."),
            U("arm", 0, .78f, .22f, 1, 60, 7, "n:4", false, "root_bundle", "Longer arm", "Lava goes where you point, further and harder.",
                "Lava leans when you point.", "It runs where you mean.", "It goes round corners.", "It would cross the room for you."),
            U("fountain", 0, .16f, .52f, 1, 130, 1, "throat", true, "valve_rock", "Fountain", "Aim close to the vent and it goes up instead of along: a wide splash on every side."),
            U("quick", 0, .84f, .50f, 1, 330, 1, "breath", true, "candle", "Quick temper", "A short tap now spits a neat hot blob to where you point. Good for gaps."),
            U("rocks", 0, .36f, .58f, 1, 700, 1, "a:90", true, "fossil", "Flying rocks", "Big eruptions throw rocks to your finger, over water. Build ahead of yourself."),
            U("hum", 0, .62f, .60f, 1, 1100, 1, "n:30", true, "blanket", "Hum", "You hum. Pressure builds by itself and lets go when it is full. You can still do it better."),
            U("encore", 0, .28f, .82f, 2, 5200, 1, "hum", true, "trophy", "Encore", "Let go just right and it happens again, half as big, for nothing."),
            U("overfill", 0, .72f, .84f, 2, 70000, 1, "encore", true, "valve_rock", "Overfill", "Hold past full. A flank cracks, and twice as much comes out of both."),
            // ---- the kitchen
            U("warm", 1, .50f, .22f, 1, 190, 7, "throat", false, "lantern_fungus", "Keep it warm", "Lava stays runny for longer.",
                "Lava cools a quarter slower.", "It reaches the beach before it changes its mind.", "Long, slow, red rivers.", "It is still warm next morning."),
            U("runny", 1, .18f, .34f, 2, 2300, 1, "warm", true, "coconut_drink", "Runny", "A recipe. Thin and quick: long low tongues, wide flats, gentle shores."),
            U("thick", 1, .82f, .34f, 2, 2300, 1, "warm", true, "pie", "Thick", "A recipe. Stiff and proud: steep walls, cliffs, height."),
            U("foam", 1, .20f, .66f, 3, 800000, 1, "runny", true, "cake", "Foam", "A recipe. Full of bubbles. It floats, drifts, sticks to the next bit and becomes a causeway."),
            U("glass", 1, .80f, .66f, 3, 1.4e7, 1, "thick", true, "crystal_open", "Glass", "A recipe. Sets black and shining. Nothing grows on it, and people travel for days to look."),
            U("tubes", 1, .38f, .48f, 2, 8800, 1, "runny", true, "vent_pipe", "Lava tubes", "Rivers grow a crust and keep running underneath. Lava gets much further from home."),
            U("olivine", 1, .62f, .48f, 2, 3600, 5.5, "a:400", false, "crystal_open", "Olivine", "Small green stones in the new rock. New land is worth more.",
                "New land pays half as much again.", "The beaches sparkle a bit.", "The sea leaves two of everything."),
            U("handshake", 1, .34f, .84f, 3, 2600000, 1, "f:Beach", true, "shell_gift", "Sea handshake", "Hot rock and cold sea meet with a bang and shake out black sand. Beaches make themselves."),
            U("layer", 1, .66f, .84f, 2, 36000, 1, "f:Ridge", false, "cake", "Layer cake", "Every eruption adds a layer, and height pays: the taller you stand, the more it all brings in."),
            // ---- the side doors
            U("side1", 2, .24f, .24f, 2, 3000, 1, "a:300", true, "vent_pipe", "Side door", "Tap your own land to open a second vent. It erupts when you do, a bit smaller."),
            U("side2", 2, .50f, .20f, 2, 160000, 1, "side1", false, "vent_pipe", "Another side door", "One more. Draughty, but worth it."),
            U("geyser", 2, .78f, .26f, 2, 6400, 1, "springs", true, "fossil", "Geyser", "Tap still water on your land and it becomes a geyser. It waters everything and goes off when it likes."),
            U("springs", 2, .66f, .46f, 2, 1900, 1, "warm", false, "gas_cyst", "Warm springs", "Hollows on land fill with warm, faintly eggy water. People will pay to sit in it."),
            U("rift", 2, .34f, .52f, 3, 1.8e7, 1, "side1", true, "root_bundle", "Rift", "A full eruption aimed far away opens a curtain of fire along the whole line to your finger."),
            U("undersea", 2, .18f, .76f, 3, 60000, 1, "act:3", true, "valve_rock", "Undersea doors", "Tap a dark shape under the water to open it. It wakes up and is yours.",
                "One of the three sleepers can be woken.", "And another. This one snores.", "And the last one, who was only pretending."),
            U("together", 2, .50f, .80f, 3, 4.2e7, 1, "undersea", true, "trophy", "All together", "Every vent you have goes at once, at full size. Nobody calls it subtle."),
            U("plumbing", 2, .82f, .74f, 2, 9500, 5.2, "side1", false, "vent_pipe", "Plumbing", "Other vents get a fairer share.",
                "Side vents erupt at three fifths.", "Side vents erupt at four fifths.", "Side vents erupt like you do.", "Side vents erupt slightly better than you do. Say nothing."),
            // ---- the weather room
            U("rain", 3, .30f, .26f, 2, 4300, 5.4, "f:Ridge", false, "coconut_drink", "Rainmaker", "High ground catches more cloud.",
                "It rains twice as often.", "It rains when things need it.", "Every afternoon at four, more or less."),
            U("trade", 3, .70f, .26f, 2, 7400, 5.4, "p:12", false, "hat", "Trade winds", "A steady wind from the east. Boats come sooner and seeds go further.",
                "Boats come half as often again.", "Seeds cross the water.", "There is a timetable now."),
            U("rainbow", 3, .50f, .46f, 3, 4500000, 1, "rain", false, "garland", "Rainbow", "Rain and sun together make a rainbow, and everybody is twice as generous while it lasts."),
            U("ash", 3, .28f, .70f, 4, 6e7, 1, "act:4", true, "blanket", "Ash", "Big eruptions throw up ash. It drifts where you lean and feeds the soil under it."),
            U("lightning", 3, .72f, .72f, 4, 4.5e8, 1, "ash", true, "crystal_open", "Lightning", "Hold over an ash cloud until it cannot stand it. Trees of glass, and a very good review."),
            // ---- the guest book
            U("dirt", 4, .16f, .24f, 1, 38, 6.5, "a:25", false, "root_bundle", "Good dirt", "Everything grows faster and pays more.",
                "Moss by teatime.", "You can hear the ferns.", "Forest in an afternoon.", "Sticks left lying about become trees.", "People have started to whisper about the mangoes."),
            U("gulls", 4, .42f, .20f, 1, 90, 7, "a:40", false, "fish_plate", "Gull rumours", "Gulls talk. Visitors come sooner, and bring more.",
                "The gulls say you are nice.", "The gulls say you are lovely.", "The gulls say you gave them a fish. You did not."),
            U("mat", 4, .68f, .22f, 1, 420, 7, "p:1", false, "garland", "Welcome mat", "Room for more people on the same ground.",
                "Huts sleep four instead of three.", "Verandas.", "Second floors, cautiously.", "A proper street."),
            U("turtle", 4, .88f, .30f, 1, 900, 1, "f:Beach", false, "shell_gift", "Turtle friendly", "Turtles come ashore on beaches at night. They tip in pearls."),
            U("farms", 4, .14f, .50f, 2, 1300, 1, "f:Flat", false, "fruit_bowl", "Farms", "People plant flat ground: taro, melons, one competitive pumpkin."),
            U("notice", 4, .38f, .46f, 2, 2700, 1, "p:14", false, "letter", "Ten minutes' notice", "You rumble politely first. People fetch deckchairs, and an eruption with an audience pays."),
            U("spa", 4, .62f, .48f, 2, 10500, 1, "f:Pool", false, "blanket", "The spa", "Towels, lanterns, a small bell. Warm pools earn three times as much."),
            U("reef", 4, .86f, .56f, 2, 45000, 1, "turtle", false, "pearl", "Reef", "Coral grows on your cooled feet. Shallow water pays like land."),
            U("complaints", 4, .20f, .76f, 2, 90000, 1, "notice", false, "letter", "Complaints box", "Two people can ask for things at once. So far it is all compliments and one about the goat."),
            U("ferries", 4, .46f, .72f, 3, 1500000, 1, "f:Islet", false, "mug", "Ferries", "Boats between your islands, on the hour. Every separate island makes the others worth more."),
            U("festival", 4, .68f, .76f, 4, 8e8, 1, "act:4", true, "candle", "Festival", "Just right now sets off everybody's fireworks as well, and the whole town pays to watch."),
            U("gifts", 4, .88f, .82f, 4, 1.5e8, 1, "act:4", false, "mug", "Gift shop", "Mugs, mostly. Every review sells some."),
            // ---- the heart
            U("temper", 5, .50f, .26f, 2, 28000, 1, "n:120", true, "heart", "Temperament", "Decide what sort of volcano you are: gentle, steep or loud. You can always change your mind."),
            U("gaslift", 5, .24f, .54f, 5, 2e8, 1, "act:5", true, "gas_cyst", "Gas lift", "Keep holding past full down here and bubbles carry the lava up. The longer you hold, the lighter it gets."),
            U("pillow", 5, .76f, .54f, 5, 8e8, 1, "gaslift", true, "blanket", "Pillow talk", "Lava sets in soft round pillows that stack instead of sliding, and shy things come and sleep between them."),
            U("last", 5, .50f, .82f, 5, 2.2e9, 1, "pillow", true, "heart", "The last chamber", "It was always here, under everything. It is warm, and it has been waiting for you to be ready."),
        };
        /// <summary>Prices of things with several levels, step by step, so that every act has something of each kind left to want. Anything not here costs Cost times Growth to the level.</summary>
        static readonly Dictionary<string, double[]> steps = new()
        {
            ["throat"] = new[] { 6, 36, 216, 1300, 14e3, 9e6 }, ["breath"] = new[] { 20, 120, 720, 4300, 1.1e6 }, ["arm"] = new[] { 60, 420, 2900, 180e3 }, ["warm"] = new[] { 190, 1300, 22e3, 1.6e7 },
            ["olivine"] = new[] { 3600, 50e3, 1.7e6 }, ["plumbing"] = new[] { 9500, 90e3, 2.1e7, 3e8 }, ["rain"] = new[] { 4300, 60e3, 6e6 }, ["trade"] = new[] { 7400, 130e3, 6e7 },
            ["dirt"] = new[] { 38, 250, 1600, 9e3, 1.2e5 }, ["mat"] = new[] { 420, 2900, 45e3, 2.6e7 }, ["undersea"] = new[] { 1.5e5, 4e6, 1.6e7 },
        };
        public static double Price(UpDef d, int level) { level = Math.Clamp(level, 0, d.Max - 1); return steps.TryGetValue(d.Id, out var s) && level < s.Length ? s[level] : d.Cost * Math.Pow(d.Growth, level); }
        static readonly Dictionary<string, int> upIndex = Index();
        static Dictionary<string, int> Index() { var d = new Dictionary<string, int>(); for (int i = 0; i < Ups.Length; i++) d.Add(Ups[i].Id, i); return d; }
        public static int UpAt(string id) => id != null && upIndex.TryGetValue(id, out int i) ? i : -1;
        public static UpDef Up(string id) { int i = UpAt(id); return i < 0 ? null : Ups[i]; }

        static MemDef M(string id, string model, string name, string text) => new() { Id = id, Model = model, Name = name, Text = text };
        public static readonly MemDef[] Mems = {
            M("rock", "rock1", "The first rock", "Every new sea starts with a small rock of yours already above the water, and the gull is on it."),
            M("echo", "shell_gift", "An echo", "Every fifth eruption happens twice."),
            M("wide", "trophy", "A steady hand", "Just right is twice as wide."),
            M("night", "lantern_fungus", "Night light", "Land made at night pays double."),
            M("tide", "pearl", "The low tide", "Land just under the water pays too, as if the tide were out."),
            M("song", "garland", "The song they sang", "Everyone watching makes the eruption a little bigger."),
            M("fire", "sprout", "What came after the fire", "Burnt ground grows back at once, and pays for it again."),
            M("ember", "candle", "The ember", "Pressure never drops below a third. You are always partly ready."),
            M("guest", "hat", "The first guest", "People come as soon as there is dry rock. They bring their own plants."),
            M("stone", "fossil", "How to skip a stone", "Rocks you throw bounce once, and land twice."),
            M("cloud", "coconut_drink", "The smell of rain", "It rains after every just-right eruption."),
            M("goat", "goat", "The goat", "A goat comes to every island. Wherever it goes, things grow behind it."),
        };
        public static MemDef Mem(string id) => Array.Find(Mems, m => m.Id == id);

        public static readonly ActDef[] Acts = {
            new() { Id = "rock", Name = "First Rock", SeaDepth = 3, Line = "You are a volcano. It is your first day.", Goals = new[] { "area 1|Reach the air", "green 25|25 square metres of green", "people 1|A visitor", "area 700|700 square metres of land", "people 12|A village of 12" } },
            new() { Id = "island", Name = "The Island", SeaDepth = 6, Line = "A bigger sea, and you know how to do this now.", Goals = new[] { "area 900|900 square metres of land", "feats 5|Five kinds of place", "requests 7|Seven favours done", "area 2400|2,400 square metres of land", "people 100|A village of 100" } },
            new() { Id = "archipelago", Name = "The Archipelago", SeaDepth = 7, Line = "Four of you down there, by the feel of it. Three are still asleep.", Goals = new[] { "doors 3|Wake the three sleepers", "area 3000|3,000 square metres of land", "linked 3|Join three islands", "people 220|Neighbours, 220 of them", "area 5000|5,000 square metres of land" } },
            new() { Id = "coast", Name = "The Coast", SeaDepth = 7, Line = "There is a town here already. It has you on its charts as \"a nuisance\".", Goals = new[] { "wall 1|A breakwater for the harbour", "people 160|160 neighbours", "charts 3|See the harbour master's three charts", "area 3000|3,000 square metres of land", "festival 1|Be the festival" } },
            new() { Id = "deep", Name = "The Deep", SeaDepth = 60, Line = "Dark. Four thousand metres of it, all on top of you.", Goals = new[] { "depth 3000|3,000 metres to go", "depth 2000|2,000 metres to go", "depth 1000|1,000 metres to go", "depth 120|Just under the surface", "depth 0|Morning" } },
        };

        static ReqDef R(string id, int act, float pay, string model, string who, string text, string done) => new() { Id = id, Act = act, Pay = pay, Model = model, Who = who, Text = text, Done = done };
        /// <summary>The checks are in GameAsk.cs, by id. Pay is in minutes of income.</summary>
        public static readonly ReqDef[] Reqs = {
            R("spot", 1, 1.6f, "villager1", "Pell, who fishes", "Some rock just there, please. The fish are there and I am not.", "I am standing on it. The fish have noticed."),
            R("beach", 1, 1.8f, "villager2", "Miru", "A gentle bit of shore. I have a towel and nowhere to put it.", "Towel is down. Thank you."),
            R("small", 1, 1.4f, "child", "Tavi, aged four", "It is my birthday. Can I have a small one? Only small.", "It was exactly small enough. She screamed the whole time."),
            R("flat", 1, 1.8f, "villager3", "The football club", "A flat bit for football. On the last pitch one goal was uphill.", "Nil nil. A classic."),
            R("tall", 1, 1.8f, "villager1", "Oru, maps", "My map says \"hill\". I would like to be able to write \"mountain\".", "Mountain it is. I used the good pen."),
            R("quiet", 1, 2.0f, "villager2", "Lelo, tired", "Ninety seconds of quiet, please. The baby is only just asleep.", "Still asleep. You are a very considerate volcano."),
            R("sunset", 2, 2.4f, "villager3", "Sanna and Bo", "We are getting married at sunset. Could you do something?", "Everyone cried. My uncle's hat caught a spark and he has never been happier."),
            R("bayeast", 2, 2.6f, "elder", "Grandmother Ona", "A bay on the east side. I get seasick, and I am not getting back in that canoe until there is one.", "Flat as a plate. I may even wave at someone."),
            R("islet", 2, 2.4f, "villager1", "Dov", "A small island for my brother. Near. Not too near.", "He says he can see my washing. Perfect."),
            R("pool", 2, 2.2f, "elder", "Old Hanu's knees", "A warm pool, somewhere out of the wind. It is for my knees, they are asking.", "The knees say thank you."),
            R("cliff", 2, 2.0f, "villager2", "The poetry circle", "A cliff, for looking off meaningfully.", "We have looked off it. Two poems, one good."),
            R("ridge", 2, 2.0f, "villager3", "Everyone with washing", "Something tall enough to keep the wind off the washing line.", "Socks: all present."),
            R("three", 2, 2.6f, "child", "Tavi and the scoreboard", "Three really good ones in a row. We made a scoreboard.", "TEN TEN TEN. The ten is my best number."),
            R("round", 2, 2.8f, "villager1", "Kess, who runs", "I would like to run round the whole island. At the moment there is a side missing.", "One lap. I need to lie down."),
            R("show", 2, 2.4f, "villager2", "Miru's cousin, visiting", "I came nine days by boat to see the big one. No pressure.", "No pressure, I said. Ha. Worth nine days."),
            R("midnight", 2, 2.2f, "elder", "The lamp keeper", "Could you go off about midnight? I have run out of oil and I have a book to finish.", "Finished it. It was the cousin."),
            R("river", 2, 2.4f, "villager3", "The calendar committee", "A red river going into the sea, just there. For the June page.", "That is June. We are stuck on February."),
            R("forest", 2, 2.2f, "villager1", "Someone sunburnt", "Shade. Any sort. A forest, ideally.", "Oh, that is better. There is a parrot in it."),
            R("goat", 2, 2.0f, "goat", "The goat", "The goat is looking at you. It wants somewhere steep.", "The goat is on it. It still looks annoyed, but higher up."),
            R("kettle", 2, 2.2f, "villager2", "The tea people", "We have cups, and leaves, and no kettle. Do you do geysers?", "Seven minutes. A bit mineral. We are calling it a flavour."),
            R("puffs", 2, 2.0f, "villager3", "Signals", "Two quick puffs means \"lunch\". The people on the far side keep missing lunch.", "They came at once. There was not enough lunch."),
            R("rain", 2, 2.2f, "villager1", "The taro growers", "We planted everything and now we need rain. Could you have a word?", "That was the word."),
            R("join", 3, 2.8f, "villager2", "Two sisters", "She is on that rock and I am on this one, and she has the good pan.", "Got the pan. We are speaking again."),
            R("pane", 3, 2.6f, "villager3", "A glazier", "I would like some of the black shiny kind. I do windows. I do moody windows.", "Extremely moody. Three orders already."),
            R("sand", 3, 2.4f, "child", "The sandcastle league", "More black sand. Ours keep getting judged as \"small\".", "We had a moat. The moat had a moat."),
            R("lighthouse", 3, 2.6f, "elder", "The ferry captain", "An islet with a light on it. I am good, but I am not that good.", "I can see it. More to the point, I can see everything else."),
            R("stars", 3, 2.4f, "villager1", "The stargazers", "One minute of dark, at night. Just hold it in. We have a comet.", "We saw it. It looked a bit like you, going the other way."),
            R("rocks", 3, 2.4f, "child", "Children, several", "Can you throw six rocks in the sea? We are doing scores for splash.", "Rock four was the best. Rock two was robbed."),
            R("wall", 4, 3.0f, "elder", "The harbour master", "A breakwater, just there. If you must be a nuisance, be one in a useful place.", "I have amended the chart. You are now \"a useful nuisance\"."),
            R("roses", 4, 2.8f, "villager2", "The rose society", "Some ash on the gardens. We are told it is very good for roses, and we would like to win.", "First, second and third. The judges asked what we were using. We pointed."),
            R("photo", 4, 3.0f, "villager3", "A photographer", "Lightning, please, in your own time. I will be under this cloth.", "Got it! No. That was my thumb. Once more some day."),
            R("anthem", 4, 2.6f, "elder", "The town band", "Could you come in on the third beat? Big one, just right. We will nod.", "You were a little early. So were the trombones."),
            R("chimney", 5, 2.0f, "jelly", "A jellyfish", "It does not say anything. It is looking at that cold chimney.", "It still does not say anything. It is glowing a bit more."),
            R("crab", 5, 2.0f, "vent_crab", "A pale crab", "The crab would like it warmer. The crab holds up one claw.", "Two claws."),
        };
        public static ReqDef Req(string id) => Array.Find(Reqs, r => r.Id == id);
        public static readonly string[] Waved = { "Never mind. Another day.", "That is all right. We asked the sea as well.", "Fair enough. You are busy.", "No hurry. We live here now." };

        // First time you make each kind of place: a card. Order is Feat.
        public static readonly string[] FeatNames = { "Bay", "Beach", "Ridge", "Flat", "Pool", "Cliff", "Islet", "Forest" };
        public static readonly string[] FeatCards = {
            "Water with land on three sides. It goes quiet in there. Fish like it, boats like it, somebody will want a dock.",
            "The land comes down slowly and the sea does not mind. Turtles, towels, deckchairs.",
            "High enough to catch a cloud. It rains on one side, and everything downhill gets greener.",
            "Level ground. Not exciting, unless you have ever tried to sleep on a slope.",
            "A hollow that keeps its water, and you keep it warm. Smells of eggs. People will say it is good for them.",
            "Straight up. Seabirds love it. Visitors stand near the edge and say \"ooh\".",
            "A piece of you, over there, on its own. Good for a lighthouse, or a brother.",
            "Trees all the way across. There is a parrot in it, and nobody knows how it got here." };

        public static readonly string[] Names = { "Pell", "Miru", "Oru", "Lelo", "Sanna", "Bo", "Ona", "Dov", "Hanu", "Kess", "Tavi", "Ibb", "Marro", "Senni", "Olu", "Fenna", "Wick", "Juno", "Aro", "Petta", "Old Nim", "Young Nim", "Rilla", "Tomo", "Esk", "Vanna", "Corin", "Bibi", "Ludo", "Mags", "Sol", "Anneke", "Pim", "Doro", "The Aru family", "A gull", "Hut 4", "Hut 7", "Room with a view", "Table by the window" };

        // tag|stars|text. The tag says what must just have happened.
        public static readonly string[] ReviewLines = {
            "evac|5|Very warm. Floor was lava. Would evacuate again.", "evac|4|Plenty of notice. Took the good lamp this time.", "evac|5|Left with one suitcase, came back to a sea view.", "evac|4|House went for a walk. House came back. No complaints.",
            "evac|5|Our kitchen is now a headland. The light is wonderful.", "evac|3|Had to move in the middle of soup.", "evac|5|Third house this month. Each one is a bit nicer.", "evac|4|The volcano waited until we had the goldfish. That is manners.", "evac|5|Carried the hut to the beach. Realised we live on the beach now.", "evac|4|Lost: one doormat. Gained: eleven metres of garden.",
            "show|5|Front row. Eyebrows fine.", "show|5|Better than the last place. The last place was a hill.", "show|5|Bring a blanket. You will not need the blanket.", "show|4|Loud. Red. Slightly eggy. Ten out of ten, but this only goes up to five.", "show|5|My father said it was a waste of a day. He has asked when the next one is.", "show|5|Deckchair included. Did not expect that from geology.",
            "show|4|Took a painting home. It is mostly orange.", "show|5|We clapped. I think it heard us.", "show|5|You can feel it in the bench.", "show|4|Quite long. Brought snacks. Recommend snacks.",
            "right|5|It stopped exactly when it should. That is rarer than you think.", "right|5|Perfect. I put my cup down and everything.", "right|5|You could set a clock by it, if you had a clock that did that.", "right|5|I have seen a lot of eruptions. That one knew what it was doing.", "right|5|Somebody behind me said \"oh, lovely\". I agree with them.",
            "big|5|There is more island than there was at breakfast.", "big|4|Sat down on a beach. Stood up on a hill.", "big|5|We heard it from the other side and pretended not to be impressed.", "big|5|The horizon has moved. Good.", "big|4|Hat blown off. Hat returned, warmer.",
            "beach|5|Black sand. Shows every footprint. Very honest beach.", "beach|5|Sand was warm at midnight. No idea how. All right, some idea.", "beach|4|Got sand in the melon. Melon was fine.", "beach|5|A turtle looked at me for a while. I think I passed.",
            "bay|5|Water like a plate. Grandmother waved.", "bay|5|Anchored here once. It has been four years.", "bay|4|Caught a fish by accident.", "bay|5|So quiet you can hear the crabs disagree.",
            "ridge|4|It rains on one side only. We bought the other side.", "ridge|5|Walked up. Cloud in my pocket.", "ridge|4|My echo was politer than me.",
            "flat|5|Slept level for the first time since spring.", "flat|4|Nothing rolled off the table. Unnerving.", "flat|5|The melons are the size of a smaller melon's dreams.",
            "pool|5|Went in with knees. Came out with better knees.", "pool|4|Smells of eggs, feels like forgiveness.", "pool|5|They have a small bell. You ring it and somebody brings a towel.", "pool|5|Three hours. I am a prune and I have never been calmer.",
            "cliff|4|Stood near the edge and said \"ooh\". As advised.", "cliff|5|A seabird sat next to me. We did not talk. It was nice.", "cliff|3|Steep. I feel I should have been told, by looking at it.",
            "islet|5|You can only get there by boat, which is the point.", "islet|4|Very small. Finished it before lunch.", "islet|5|Asked my brother if he was lonely. He asked me to leave.",
            "forest|5|There was no shade here on Tuesday.", "forest|5|A parrot has learned to say \"evacuate\". It says it kindly.", "forest|4|Got lost. It is forty trees. Still.", "forest|5|It smells like it has always been here. It has not.",
            "glass|5|Saw my own face in a cliff. Looking well.", "glass|4|Do not lean on it. Do look at it.", "glass|5|Like walking on the night.",
            "foam|4|The rock floated. I have checked with others and yes, it floated.", "foam|5|Rowed past an island. Island rowed past me.",
            "bomb|5|A rock landed exactly where I was not. Precise.", "bomb|4|Hot rock came by air. Excellent delivery times.", "bomb|5|Splash was a nine. Possibly a ten.",
            "ash|4|It snowed, but grey, and warm, and the beans doubled.", "ash|5|Swept the porch. Planted the sweepings. Pumpkin.", "ash|3|Do not hang out white sheets.",
            "bolt|5|Lightning inside a cloud inside an eruption. We are not going anywhere else.", "bolt|5|Every hair I own stood up and applauded.", "bolt|4|My cat is now slightly larger.",
            "geyser|5|Goes off when it likes. I respect that.", "geyser|4|Free tea. Mineral tea.",
            "rain|4|Rain came down warm. Stood in it like a cow. Lovely.", "rain|5|You can smell it coming: rain, and new land.", "rainbow|5|One end is in the spa. We checked.", "rainbow|5|A rainbow and an eruption. Showing off, really.",
            "night|5|Read my book by it.", "night|5|You do not need a lamp here. You need curtains.", "night|4|Slept with the window open. Dreamed of soup.",
            "dusk|5|Two sunsets. One of them was to the north.", "dusk|5|Proposed. He said yes. Then you went off. Best timing of my life.",
            "farm|5|Planted a stick to mark the row. The stick has fruit.", "farm|4|Second harvest this week. Need more baskets.",
            "ferry|4|Left on the hour. The hour was a bit late.", "ferry|5|Three islands before lunch and a different pudding on each.",
            "town|4|My chart says \"nuisance\". My chart is wrong.", "town|5|Came to complain about the noise. Bought a mug.", "town|5|The breakwater works. I said so out loud, at a meeting.", "town|4|You can get a very good pie in the harbour now. This was not always so.",
            "back|5|Came back. It is bigger. So am I.", "back|5|We only came for a weekend. That is my grandson over there.", "back|5|Left for a year. They kept my chair.",
            "any|5|Smells of new land. I do not know how else to put it.", "any|4|Good island. A bit hot in the middle.", "any|5|Friendly locals. One of them is a mountain.", "any|4|The goat has opinions.", "any|5|Would live here. Do live here.", "any|4|Quiet, then not, then quiet.", "any|5|Got here first. There is a gull that disagrees.", "any|4|No walls yet. Excellent ventilation.",
            "deep|5|Warm. Stayed.", "deep|5|Has light. Most places do not have light.", "deep|4|Long way down. Worth it. (Translated from squid.)", "deep|5|Bubbles.", "deep|5|I have eleven arms and I would give it eleven stars.",
        };

        public static readonly string[] CoastCharts = {
            "The harbour master unrolls the first chart. \"You, there. A nuisance. And here, one along: the island the ferry goes to. Older than you.\"",
            "The second chart is bigger. \"Another past that, all green. And another, worn down to a reef. They go in a line. I never noticed they go in a line.\"",
            "The third chart is so old it is soft. \"Each one older than the last, all the way off the edge of the paper. And you are the newest dot. Well. Somebody has to be.\"" };

        // The Deep. Spoken by the old one, at these depths.
        public static readonly (float depth, string line)[] ElderLines = {
            (3700, "Something under you is warm. It is only you."),
            (3400, "A light, a long way off. It has teeth, but it seems to be smiling."),
            (3000, "Down here a loud voice is a small one. Get warm. Let them come to you."),
            (2600, "That cliff has eyebrows."),
            (2200, "The cliff opens its eyes. \"...Oh,\" it says. \"Is it somebody's first day again?\""),
            (2000, "\"I was first in the line. I had a beach, you know. I had a man who sold melons.\""),
            (1750, "\"The ground moves on. A finger's width a year. You ride along with it, and one day you are not over the fire any more. It does not hurt. You just go quiet, and then you go green.\""),
            (1500, "\"The fire stays where it is. It wakes the next one. That is all you are, and it is a great deal.\""),
            (1200, "\"All those people. They thought they were visiting an island. They were visiting us, one after another.\""),
            (900, "\"It gets blue about here. I had forgotten blue.\""),
            (600, "\"Do you hear that? Oars.\""),
            (350, "\"They have come out in boats. All of them, from every one of you. They have brought deckchairs.\""),
            (120, "\"Go on, then. Everything you know, all at once. I will watch from down here. I have an excellent view.\""),
        };
        public const string BreakReady = "The whole sea is holding its breath. Hold.";
        public const string BreakDone = "Air. Morning. Every boat is shouting.";
        public static readonly string[] EndLines = {
            "It is quiet now. There is a small red glow in the water next to you.",
            "You hold. It holds.",
            "You let go. It hiccups.",
            "Nearly. It is only little. Lean over.",
            "A bit of a splutter. It looks at you to see if that was right.",
            "Its first rock. It is a very small rock. It is the best one there has ever been.",
            "The gull has a look round, and lands on it." };

        public static readonly string[] SleepLines = {
            "You are not tired, exactly. You are finished.", "The rain does the garden. The garden does the rest.", "They build a school. They argue about where. They build a second school.", "Somebody carves your name on a bench and spells it wrong. It stays wrong.",
            "The stars go round. The forest closes over the path, and somebody opens it again.", "A child asks if you are asleep. \"Resting,\" says her grandmother, who has never been wrong." };
        public static readonly string[] IslandNames = { "First Rock", "Ona's Island", "The Four Sisters", "Useful Nuisance", "Morning" };

        public static readonly string[] Says = {
            "Not there. Somewhere on dry land of your own.", "Too close to a door you already have.", "Tap one of the dark shapes under the water.", "Nothing to open just now." };
        public const string SayBridge = "The two halves meet. Somebody shakes hands across the join.";
        public const string SayGull = "A gull lands on it at once, and leaves a fish.";

        public static readonly string[] Away = {
            "It rained twice. The ferns were pleased.", "The gull brought a friend. The friend is worse.", "Somebody built a bench facing you.", "A turtle came up the beach, looked round, and went to tell the others.",
            "The goat got onto a roof. Nobody saw how.", "There was a small argument about a hammock. It is resolved. There are two hammocks.", "Somebody swept the lava. There was no need. It was kind, though.", "Three people practised being evacuated, for fun.",
            "A canoe arrived, stayed for lunch, and left with a melon.", "You snored. Everyone agreed it was a nice low note.", "The children gave you a hat. It is on the summit. It is on fire.", "The old island sent a crate of mangoes and no note." };
        public static readonly string[] AwayDeep = { "Something large went past, slowly, and did not mind you.", "The shrimp held a meeting on your warm side.", "Marine snow. It settled on everything, and you melted yours.", "The old one said a word in its sleep. It was \"melons\"." };
        public static readonly string[] CreditLines = {
            "New Land Smell", "Every island was somebody's first day.", "Models drawn in Blood and rendered with bloodshot", "Rules, pictures, music and words made with Claude", "Built with Unity", "No goats were inconvenienced for long.", "Thank you for the land." };
    }
}
