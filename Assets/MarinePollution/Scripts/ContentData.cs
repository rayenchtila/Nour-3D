#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution.EditorTools
{
    /// <summary>All educational content and tuning values, authored in one reviewable place.</summary>
    public static class ContentData
    {
        static WasteType W(string id, string name, BinCategory cat, string material, HazardLevel hazard,
            string desc, string impact, string tip, int years, string label,
            float mass, float volL, float air, float ingress, float cd, float area, float upright, bool heavy, float leach, float fouling, float gain, int sortPts = 100)
        {
            var t = ScriptableObject.CreateInstance<WasteType>();
            t.name = id;
            t.id = id; t.displayName = name; t.category = cat; t.materialName = material; t.hazard = hazard;
            t.description = desc; t.impact = impact; t.disposalTip = tip;
            t.persistenceYears = years; t.persistenceLabelOverride = label;
            t.massKg = mass; t.volumeLiters = volL; t.airFraction = air; t.waterIngressPerMinute = ingress;
            t.dragCoefficient = cd; t.dragArea = area; t.uprightTorque = upright; t.heavy = heavy;
            t.leachPerSecond = leach; t.foulingPerMinute = fouling; t.foulingMassGain = gain;
            t.scanPoints = 25; t.sortPoints = sortPts;
            return t;
        }

        public static List<WasteType> WasteTypes()
        {
            var L = new List<WasteType>();
            L.Add(W("pet_bottle", "Plastic bottle", BinCategory.Plastic, "PET plastic", HazardLevel.Low,
                "A single-use drinks bottle.",
                "Breaks into microplastics that animals eat.",
                "Recycle it, or refill it.",
                450, null, 0.036f, 0.55f, 0.95f, 0.10f, 1.0f, 0.012f, 0.25f, false, 0f, 0.08f, 2.0f));
            L.Add(W("plastic_bag", "Plastic bag", BinCategory.Plastic, "Polyethylene film", HazardLevel.Moderate,
                "A thin carrier bag.",
                "Turtles mistake bags for jellyfish.",
                "Refuse, reuse or return it.",
                20, null, 0.009f, 0.0102f, 0f, 0f, 1.2f, 0.06f, 0f, false, 0f, 0.15f, 1.2f));
            L.Add(W("plastic_cup", "Disposable cup", BinCategory.Plastic, "Polystyrene / polypropylene", HazardLevel.Low,
                "A take-away cup.",
                "Cracks into fragments that animals swallow.",
                "Bring a reusable cup.",
                50, null, 0.010f, 0.12f, 0.93f, 0.20f, 1.0f, 0.006f, 0.1f, false, 0f, 0.10f, 2.0f));
            L.Add(W("six_pack_ring", "Six-pack ring", BinCategory.Plastic, "Polyethylene", HazardLevel.Moderate,
                "A plastic can carrier.",
                "Animals get trapped in the loops.",
                "Cut every loop before binning.",
                400, null, 0.012f, 0.013f, 0f, 0f, 1.1f, 0.02f, 0f, false, 0f, 0.10f, 2.0f, 110));
            L.Add(W("plastic_bucket", "Plastic bucket", BinCategory.Plastic, "HDPE", HazardLevel.Low,
                "A rigid household bucket.",
                "Drifts for years and slowly crumbles.",
                "Reuse, repair or recycle it.",
                450, "Hundreds of years", 0.35f, 0.9f, 0.6f, 0.20f, 1.0f, 0.06f, 0.1f, false, 0f, 0.06f, 2.0f));
            L.Add(W("foam_chunk", "Foam fragment", BinCategory.Plastic, "Expanded polystyrene", HazardLevel.Moderate,
                "A lump of foam packaging.",
                "Crumbles into beads that fish eat.",
                "Avoid foam packaging.",
                1000, "Effectively permanent", 0.04f, 2.0f, 0f, 0f, 1.0f, 0.016f, 0f, false, 0f, 0.05f, 0.1f));
            L.Add(W("rubber_duck", "Bath toy", BinCategory.Plastic, "Vinyl / PVC", HazardLevel.Low,
                "A floating toy.",
                "Floats for years and travels far.",
                "Donate or recycle old toys.",
                450, "Hundreds of years", 0.060f, 0.22f, 0.9f, 0.05f, 1.0f, 0.012f, 0.4f, false, 0f, 0.05f, 0.2f));
            L.Add(W("plastic_crate", "Plastic crate", BinCategory.Plastic, "HDPE", HazardLevel.Low,
                "A stackable boat crate.",
                "Breaks into sharp bits and microplastics.",
                "Return or recycle crates.",
                450, "Hundreds of years", 1.2f, 1.4f, 0f, 0f, 1.0f, 0.12f, 0f, false, 0f, 0.05f, 2.0f, 120));
            L.Add(W("refuse_bag", "Refuse bag", BinCategory.Plastic, "Polyethylene film", HazardLevel.Moderate,
                "A bin bag full of rubbish.",
                "Bursts open and spreads its contents.",
                "Use the bin service.",
                20, null, 2.5f, 4.0f, 0.5f, 0.12f, 1.2f, 0.12f, 0f, false, 0.01f, 0.08f, 0.2f, 120));
            L.Add(W("plastic_drum", "Plastic drum", BinCategory.Plastic, "HDPE", HazardLevel.Moderate,
                "A sealed plastic drum.",
                "Floats far, then cracks and leaks.",
                "Return drums to the supplier.",
                450, "Hundreds of years", 3.0f, 120f, 0.975f, 0.02f, 1.1f, 0.30f, 0f, true, 0.005f, 0.05f, 2.0f, 150));
            L.Add(W("cigarette_butts", "Cigarette butts", BinCategory.Plastic, "Cellulose acetate filters", HazardLevel.Moderate,
                "Filters made of plastic fibre.",
                "Releases toxic chemicals into the water.",
                "Use a pocket ashtray.",
                5, "1–5 years", 0.012f, 0.008f, 0f, 0f, 1.0f, 0.004f, 0f, false, 0.02f, 0.10f, 0.3f, 120));

            L.Add(W("spray_cleaner", "Cleaning spray", BinCategory.Hazardous, "Plastic and chemicals", HazardLevel.Moderate,
                "A spray bottle with chemicals left.",
                "Chemicals are toxic to fish and plankton.",
                "Take it to hazardous waste.",
                450, null, 0.35f, 0.45f, 0.7f, 0.10f, 1.0f, 0.012f, 0.1f, false, 0.020f, 0.07f, 0.2f));
            L.Add(W("bleach_bottle", "Bleach bottle", BinCategory.Hazardous, "HDPE and bleach", HazardLevel.High,
                "A bottle that held strong bleach.",
                "Bleach is toxic and damages coral.",
                "Take leftovers to hazardous waste.",
                450, null, 0.12f, 1.9f, 0.93f, 0.10f, 1.1f, 0.03f, 0.1f, false, 0.030f, 0.07f, 2.0f, 120));
            L.Add(W("solvent_tin", "Solvent tin", BinCategory.Hazardous, "Steel and solvent", HazardLevel.High,
                "A tin that held solvent.",
                "Solvents poison water and seabed life.",
                "Never pour solvents away.",
                50, null, 0.40f, 1.2f, 0.95f, 0.05f, 1.0f, 0.02f, 0f, false, 0.040f, 0.06f, 0.2f, 120));
            L.Add(W("oil_tin", "Used-oil tin", BinCategory.Hazardous, "Steel and oil", HazardLevel.High,
                "A tin of used motor oil.",
                "One litre can spoil a million litres.",
                "Take used oil to a recycling point.",
                50, null, 0.40f, 1.0f, 0.95f, 0.05f, 1.0f, 0.02f, 0f, false, 0.050f, 0.06f, 0.2f, 120));
            L.Add(W("fuel_jerrycan", "Fuel can", BinCategory.Hazardous, "HDPE and fuel", HazardLevel.High,
                "A can that carried fuel.",
                "Fuel is toxic and poisons fish larvae.",
                "Take old fuel cans to hazardous waste.",
                450, null, 0.25f, 5.5f, 0.95f, 0.04f, 1.1f, 0.07f, 0.1f, false, 0.030f, 0.05f, 2.0f, 120));
            L.Add(W("leaking_drum", "Corroded drum", BinCategory.Hazardous, "Steel and chemicals", HazardLevel.High,
                "A dumped industrial drum.",
                "Rusting steel leaks chemicals into the sea.",
                "Report drums. Do not move them.",
                50, null, 85f, 110f, 0.5f, 0.5f, 1.1f, 0.30f, 0f, true, 0f, 0.04f, 0.1f, 200));

            L.Add(W("alu_can", "Aluminium can", BinCategory.Metal, "Aluminium", HazardLevel.Low,
                "A drinks can.",
                "Leaches metals and leaves sharp edges.",
                "Empty it and recycle it.",
                200, null, 0.015f, 0.34f, 0.985f, 0.25f, 1.0f, 0.0072f, 0.1f, false, 0f, 0.06f, 0.2f));
            L.Add(W("rusty_can", "Steel can", BinCategory.Metal, "Tin-plated steel", HazardLevel.Low,
                "A rusted food tin.",
                "Rusts, leaches metal and cuts animals.",
                "Rinse and recycle it.",
                50, null, 0.06f, 0.45f, 0.98f, 0.15f, 1.0f, 0.010f, 0.1f, false, 0.004f, 0.05f, 0.2f));
            L.Add(W("scrap_jerrycan", "Steel can", BinCategory.Metal, "Painted steel", HazardLevel.Low,
                "An empty steel can.",
                "Rust and paint add metals to water.",
                "Take scrap steel to a recycler.",
                50, null, 3.5f, 20f, 0.975f, 0.04f, 1.1f, 0.10f, 0f, false, 0f, 0.04f, 0.1f, 110));
            L.Add(W("wheel_rim", "Wheel rim", BinCategory.Metal, "Steel", HazardLevel.Low,
                "A rusted wheel rim.",
                "Heavy metal crushes seabed life.",
                "Take vehicle parts to a scrap yard.",
                100, "Decades to centuries", 8.0f, 1.1f, 0f, 0f, 1.0f, 0.12f, 0f, true, 0f, 0.04f, 0.1f, 150));

            L.Add(W("glass_bottle", "Glass bottle", BinCategory.Glass, "Soda-lime glass", HazardLevel.Low,
                "A glass drinks bottle.",
                "Glass never rots and cuts when broken.",
                "Rinse and recycle glass.",
                1000, "Indefinite", 0.35f, 0.35f, 0.9f, 0.20f, 1.0f, 0.009f, 0.1f, false, 0f, 0.05f, 0.1f));

            L.Add(W("tyre", "Tyre", BinCategory.GearRubber, "Vulcanised rubber", HazardLevel.Moderate,
                "An old car tyre.",
                "Smothers habitat and sheds rubber.",
                "Take tyres to a recycling scheme.",
                100, "Decades to centuries", 7.5f, 6.0f, 0f, 0f, 1.1f, 0.20f, 0f, true, 0.004f, 0.03f, 0.05f, 150));
            L.Add(W("net_remnant", "Fishing net", BinCategory.GearRubber, "Nylon / polyethylene netting", HazardLevel.High,
                "Part of an abandoned net.",
                "Ghost nets keep trapping animals for years.",
                "Report lost nets. Use port collection.",
                600, null, 0.10f, 0.09f, 0f, 0f, 1.3f, 0.08f, 0f, false, 0f, 0.10f, 0.6f, 130));
            L.Add(W("rope_coil", "Rope & line", BinCategory.GearRubber, "Polypropylene / nylon", HazardLevel.Moderate,
                "Tangled rope and fishing line.",
                "Nearly invisible line cuts into animals.",
                "Recover it. Use port collection bins.",
                600, null, 0.25f, 0.25f, 0f, 0f, 1.1f, 0.03f, 0f, false, 0f, 0.08f, 0.4f, 120));
            return L;
        }

        public static CodexTopic[] CodexTopics()
        {
            return new[]
            {
                new CodexTopic { id = "topic_leak", title = "Leaking drums", section = "Hazards",
                    summary = "Dumped drums leak into the sea.",
                    body = "Chemicals spread faster than a diver swims.",
                    keyFact = "Seal the leak first." },
                new CodexTopic { id = "topic_oil", title = "Oil spills", section = "Hazards",
                    summary = "Oil spreads in a thin surface film.",
                    body = "The film blocks light and oxygen.",
                    keyFact = "Sorbent soaks oil off the surface." },
                new CodexTopic { id = "topic_ghostnet", title = "Ghost nets", section = "Hazards",
                    summary = "Lost nets keep catching animals.",
                    body = "They trap fish and turtles for years.",
                    keyFact = "Cut only the lines holding the animal." },
                new CodexTopic { id = "topic_microplastics", title = "Microplastics", section = "Hazards",
                    summary = "Plastic pieces under 5 millimetres.",
                    body = "Plastic breaks down but never disappears.",
                    keyFact = "One piece removed stops thousands." },
                new CodexTopic { id = "topic_bleaching", title = "Coral bleaching", section = "Ecosystem",
                    summary = "Stressed corals lose their algae.",
                    body = "Corals turn pale and can starve.",
                    keyFact = "Less pollution helps reefs survive." },
                new CodexTopic { id = "topic_turtle", title = "Green sea turtle", section = "Wildlife",
                    summary = "A long-lived sea reptile.",
                    body = "Nets stop turtles reaching the air.",
                    keyFact = "Report entangled animals to a rescue." },
                new CodexTopic { id = "topic_bioaccumulation", title = "Bioaccumulation", section = "Ecosystem",
                    summary = "Pollutants build up along the food chain.",
                    body = "Predators end up with the highest doses.",
                    keyFact = "Cut pollution at the source." },
            };
        }

        public static MissionDefinition[] Missions()
        {
            MissionDefinition M(string id, string title, string brief, string done, string lesson, string guide, int bonus, string[] unlocks, ObjectiveDefinition[] objs, bool unlockTool = false, ToolId tool = ToolId.Grabber)
            {
                var m = ScriptableObject.CreateInstance<MissionDefinition>();
                m.name = id; m.id = id; m.title = title; m.briefing = brief; m.completionNote = done; m.lesson = lesson;
                m.guidanceMarkerId = guide; m.completionBonus = bonus; m.codexUnlocksOnStart = unlocks; m.objectives = objs;
                m.unlocksTool = unlockTool; m.toolToUnlock = tool;
                return m;
            }
            ObjectiveDefinition O(string id, ObjectiveType t, string text, float target, bool pct = false) =>
                new ObjectiveDefinition { id = id, type = t, description = text, target = target, asPercent = pct };

            return new[]
            {
                M("m1_orientation", "Orientation dive",
                    "Scan and sort the debris.",
                    "You know the basics.", "Scanning tells you what an item is made of, and that decides how to dispose of it.",
                    "station", 150, new string[0],
                    new[] { O("scan", ObjectiveType.ScanItems, "Scan unidentified debris", 3), O("sort", ObjectiveType.SortItems, "Sort debris into the correct bin", 2) }),
                M("m2_debris", "Clear the dump site",
                    "Clear the dump-site litter.",
                    "The dump site is clearing.", "Litter you remove now cannot become thousands of fragments later.",
                    "dump", 300, new[] { "topic_microplastics" },
                    new[] { O("sort", ObjectiveType.SortItems, "Sort debris (total)", 24) }),
                M("m3_leaks", "Stop the leak",
                    "Press 3: seal the leaks.",
                    "The source is stopped.", "Stop the source first, then clean up.",
                    "leak", 350, new string[0],
                    new[] { O("seal", ObjectiveType.SealLeaks, "Seal the leaking drums", 3) }, true, ToolId.Sealant),
                M("m4_oil", "Contain the oil",
                    "Press 4: skim the oil.",
                    "The slick is contained.", "Oil blocks sunlight: the reef below cannot photosynthesise.",
                    "oil", 400, new[] { "topic_oil" },
                    new[] { O("oil", ObjectiveType.RemoveOil, "Remove oil from the surface", 0.85f, true) }, true, ToolId.Skimmer),
                M("m5_turtle", "Free the turtle",
                    "Press 2: cut the net.",
                    "The turtle is free.", "Lost fishing gear keeps catching animals for years.",
                    "net", 500, new[] { "topic_ghostnet" },
                    new[] { O("cut", ObjectiveType.CutNetStrands, "Cut the tight net lines", 3), O("free", ObjectiveType.FreeAnimals, "Free the sea turtle", 1) }, true, ToolId.Cutter),
                M("m6_recovery", "Reef recovery",
                    "Clean until health reaches 70.",
                    "The reef is recovering.", "Healthy reefs need clean water, clear light and no smothering waste.",
                    "reef", 400, new[] { "topic_bioaccumulation" },
                    new[] { O("health", ObjectiveType.OceanHealth, "Raise Ocean Health", 70) }),
            };
        }

        public static QuizBank Quiz()
        {
            QuizQuestion Q(string prompt, string[] opts, int correct, string why, string codex = null) =>
                new QuizQuestion { prompt = prompt, options = opts, correctIndex = correct, explanation = why, codexId = codex };
            var bank = ScriptableObject.CreateInstance<QuizBank>();
            bank.name = "QuizBank";
            bank.questionsPerRun = 5;
            bank.questions = new[]
            {
                Q("Which litter do sea turtles most often mistake for food?",
                    new[] { "Glass bottles", "Plastic bags that look like jellyfish", "Aluminium cans", "Old tyres" }, 1,
                    "Drifting bags look like jellyfish, a favourite turtle food. Swallowed plastic can block the gut and cause starvation."),
                Q("You find a leaking drum beside a drifting bottle. What do you do first?",
                    new[] { "Pick up the bottle", "Seal the leak", "Take a photo and leave", "Skim the oil" }, 1,
                    "Stop the source first. Otherwise the pollution is replaced as fast as you clean it up."),
                Q("Why is a floating oil slick so harmful to the reef below?",
                    new[] { "It warms the water", "It blocks light and oxygen and is toxic", "It feeds the corals", "It dissolves in minutes" }, 1,
                    "The film cuts sunlight and oxygen exchange and is poisonous if swallowed or absorbed."),
                Q("What are microplastics?",
                    new[] { "Plastic pieces smaller than 5 mm", "Very small plastic bags", "Bottle caps", "Plastic made by fish" }, 0,
                    "Plastic breaks into ever smaller pieces. Microplastics are eaten by plankton and fish and cannot be collected by hand."),
                Q("What happens when stressed corals lose their algae?",
                    new[] { "They grow faster", "They bleach and can starve", "They turn green", "They move to deeper water" }, 1,
                    "The algae give corals colour and most of their energy. Without them the coral turns white and can die if the stress continues."),
                Q("Why are abandoned nets called 'ghost nets'?",
                    new[] { "They glow in the dark", "They keep catching animals after they are lost", "They are made of cloth", "They are invisible to boats" }, 1,
                    "Lost nets keep fishing on their own for years, trapping fish, turtles and seabirds."),
                Q("About how long can a plastic bottle last in the sea, by common estimates?",
                    new[] { "A few weeks", "A year", "Around 450 years", "One day" }, 2,
                    "Plastic does not rot. It breaks into smaller and smaller pieces that stay in the environment for centuries."),
                Q("Which action does the most to stop marine litter?",
                    new[] { "Reduce single-use items and dispose of waste properly", "Throw it in the sea: it will dissolve", "Burn plastic on the beach", "Bury waste at the shoreline" }, 0,
                    "Prevention beats clean-up. Using less and disposing correctly stops litter reaching the water."),
                Q("Why do some pollutants concentrate in top predators?",
                    new[] { "Predators drink more water", "Bioaccumulation: toxins build up along the food chain", "Predators are warmer", "Predators live deeper" }, 1,
                    "Pollutants absorbed by small organisms are passed on and concentrate in the animals that eat them."),
                Q("Where does most marine litter come from?",
                    new[] { "Land: rivers, drains and wind carry it to the sea", "Cruise ships only", "Sea creatures", "Volcanoes" }, 0,
                    "Studies commonly estimate that around 80% of marine litter starts on land, carried by rivers, drains and wind."),
            };
            return bank;
        }
    }
}
#endif
