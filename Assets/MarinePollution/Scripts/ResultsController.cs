using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultsController : ScreenController
    {
        [SerializeField] ExperienceSettings settings;
        [SerializeField] ScoreSystem score;
        [SerializeField] EcosystemManager ecosystem;

        public void Configure(ExperienceDirector d, ExperienceSettings s, ScoreSystem sc, EcosystemManager e)
        {
            director = d; settings = s; score = sc; ecosystem = e;
        }

        protected override string ScreenName => "results";

        protected override void OnBind()
        {
            screen.Q<Button>("btn-again").clicked += () => director.Restart();
            screen.Q<Button>("btn-quit").clicked += () => director.Quit();
        }

        protected override bool ShouldShow(GameState state, OverlayKind overlay) => state == GameState.Results;

        protected override void OnShown()
        {
            Populate();
            UiUtil.FocusLater(screen.Q<Button>("btn-again"));
        }

        void Populate()
        {
            SessionStats s = score.Stats;
            string rank = score.RankTitle(out float frac);
            screen.Q<Label>("rs-rank").text = rank;
            screen.Q<Label>("rs-rank-note").text = frac >= settings.goldRankFraction
                ? "Outstanding. You stopped the sources, cleared the debris and gave the reef a real chance to recover."
                : frac >= settings.silverRankFraction
                    ? "Well done. The cove is recovering. A few pieces of debris and some oil are still out there."
                    : "A good start. Every piece you remove helps. Try again to stop the leaks sooner and sort more accurately.";
            screen.Q<Label>("rs-score").text = s.score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

            int total = WasteItem.InitialCount;
            int removed = s.sortedCorrect;
            int leaks = Mathf.Max(LeakSource.Total, s.leaksSealed);
            var rows = screen.Q("rs-rows");
            rows.Clear();
            AddRow(rows, "Debris sorted correctly", removed + (total > 0 ? " of " + Mathf.Max(total, removed) : string.Empty));
            AddRow(rows, "Sorting accuracy", Mathf.RoundToInt(s.SortAccuracy * 100f) + "%");
            AddRow(rows, "Leaks sealed", s.leaksSealed + " of " + leaks);
            AddRow(rows, "Oil removed", Mathf.RoundToInt(s.oilRemoved01 * 100f) + "%");
            AddRow(rows, "Turtle freed", s.animalsFreed > 0 ? "Yes" : "No");
            AddRow(rows, "Knowledge check", s.quizCompleted && s.quizTotal > 0 ? s.quizCorrect + " of " + s.quizTotal : "Skipped");
            CodexSystem cs = CodexSystem.Instance;
            if (cs != null) AddRow(rows, "Informations found", cs.UnlockedCount + " of " + cs.TotalCount);
            int secs = Mathf.RoundToInt(s.elapsedSeconds);
            AddRow(rows, "Dive time", (secs / 60) + ":" + (secs % 60).ToString("00"));

            float h0 = s.startOceanHealth;
            float h1 = ecosystem != null ? ecosystem.OceanHealth : s.endOceanHealth;
            screen.Q<Label>("rs-health-start").text = Mathf.RoundToInt(h0).ToString();
            screen.Q<Label>("rs-health-end").text = Mathf.RoundToInt(h1).ToString();
            screen.Q("rs-bar-start").style.width = Length.Percent(Mathf.Clamp01(h0 / 100f) * 100f);
            screen.Q("rs-bar-end").style.width = Length.Percent(Mathf.Clamp01(h1 / 100f) * 100f);

            var sb = new StringBuilder();
            if (cs != null)
            {
                int shown = 0, more = 0;
                foreach (CodexEntryView e in cs.Entries)
                {
                    if (!e.unlocked) continue;
                    if (shown < 8) { if (shown > 0) sb.Append("  ·  "); sb.Append(e.title); shown++; }
                    else more++;
                }
                if (more > 0) sb.Append("  ·  +").Append(more).Append(" more");
                if (shown == 0) sb.Append("Scan debris with the scanner next time to fill in your Informations.");
            }
            screen.Q<Label>("rs-learned").text = sb.ToString();
        }

        static void AddRow(VisualElement parent, string label, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("rs-row");
            var l = new Label(label);
            l.AddToClassList("rs-row__label");
            var v = new Label(value);
            v.AddToClassList("rs-row__value");
            row.Add(l);
            row.Add(v);
            parent.Add(row);
        }
    }
}
