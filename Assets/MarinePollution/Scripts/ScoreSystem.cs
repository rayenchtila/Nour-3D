using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>Cumulative facts about what the player has achieved this dive. Missions and the results screen read these.</summary>
    public sealed class SessionStats
    {
        public int score;
        public int wasteScans;
        public int sortedCorrect;
        public int sortedWrong;
        public int bestStreak;
        public int streak;
        public int leaksSealed;
        public int strandsCut;
        public int animalsFreed;
        public float oilRemoved01;
        public int quizCorrect;
        public int quizTotal;
        public bool quizCompleted;
        public float elapsedSeconds;
        public float startOceanHealth;
        public float endOceanHealth;
        public readonly Dictionary<BinCategory, int> sortedByBin = new Dictionary<BinCategory, int>();
        public readonly HashSet<string> scannedIds = new HashSet<string>();

        public float SortAccuracy => sortedCorrect + sortedWrong == 0 ? 1f : sortedCorrect / (float)(sortedCorrect + sortedWrong);
    }

    /// <summary>Awards points for every meaningful action and keeps <see cref="SessionStats"/> up to date.</summary>
    public sealed class ScoreSystem : MonoBehaviour
    {
        public static ScoreSystem Instance { get; private set; }

        [SerializeField] ExperienceSettings settings;

        int oilMilestone;
        bool oilBonusGiven;

        public SessionStats Stats { get; private set; } = new SessionStats();
        public int Score => Stats.score;
        public bool Counting { get; set; }

        public void Configure(ExperienceSettings s) => settings = s;

        void Awake() => Instance = this;

        void OnEnable()
        {
            PollutionEvents.Scanned += OnScanned;
            PollutionEvents.ItemSorted += OnSorted;
            PollutionEvents.LeakSealed += OnLeakSealed;
            PollutionEvents.OilRemainingChanged += OnOilChanged;
            PollutionEvents.NetStrandCut += OnStrandCut;
            PollutionEvents.AnimalFreed += OnAnimalFreed;
        }

        void OnDisable()
        {
            PollutionEvents.Scanned -= OnScanned;
            PollutionEvents.ItemSorted -= OnSorted;
            PollutionEvents.LeakSealed -= OnLeakSealed;
            PollutionEvents.OilRemainingChanged -= OnOilChanged;
            PollutionEvents.NetStrandCut -= OnStrandCut;
            PollutionEvents.AnimalFreed -= OnAnimalFreed;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Counting) Stats.elapsedSeconds += Time.unscaledDeltaTime;
        }

        public void ResetStats()
        {
            Stats = new SessionStats();
            oilMilestone = 0;
            oilBonusGiven = false;
        }

        public void Add(int points, string reason = null)
        {
            if (points == 0) return;
            Stats.score = Mathf.Max(0, Stats.score + points);
            PollutionEvents.RaiseScoreChanged(Stats.score, points);
        }

        void OnScanned(IScannable target, string codexId)
        {
            bool first = Stats.scannedIds.Add(codexId);
            if (target is WasteItem w)
            {
                Stats.wasteScans++;
                int pts = first ? (w.Type != null && w.Type.scanPoints > 0 ? w.Type.scanPoints : settings.scanPoints) : 5;
                Add(pts);
                PollutionEvents.RaiseToast(first ? $"Identified · +{pts}" : $"Scan logged · +{pts}", ToastKind.Success);
            }
            else if (first)
            {
                Add(settings.scanPoints);
                PollutionEvents.RaiseToast($"Identified · +{settings.scanPoints}", ToastKind.Success);
            }
            PollutionEvents.RaiseSfx("scan_done");
        }

        void OnSorted(WasteItem item, WasteBin bin, bool correct)
        {
            if (correct)
            {
                Stats.sortedCorrect++;
                Stats.streak++;
                Stats.bestStreak = Mathf.Max(Stats.bestStreak, Stats.streak);
                int basePts = item.Type != null && item.Type.sortPoints > 0 ? item.Type.sortPoints : settings.sortCorrectPoints;
                int bonus = Mathf.Min(Stats.streak - 1, 5) * 10;
                Add(basePts + bonus);
                Stats.sortedByBin.TryGetValue(bin.Category, out int n);
                Stats.sortedByBin[bin.Category] = n + 1;
                string name = item.Type != null ? item.Type.displayName : "Item";
                PollutionEvents.RaiseToast(bonus > 0 ? $"{name} recycled · +{basePts + bonus} (streak {Stats.streak})" : $"{name} recycled · +{basePts}", ToastKind.Success);
            }
            else
            {
                int brokenStreak = Stats.streak;
                Stats.sortedWrong++;
                Stats.streak = 0;
                Add(settings.sortWrongPoints);
                // what went wrong and where the item belongs is told by the result card over the bin (HudController); the toast keeps the score
                string cost = settings.sortWrongPoints < 0 ? " · −" + (-settings.sortWrongPoints) : string.Empty;
                PollutionEvents.RaiseToast("Wrong bin" + cost + (brokenStreak > 1 ? " · streak lost" : string.Empty), ToastKind.Warning);
            }
        }

        void OnLeakSealed(LeakSource leak)
        {
            Stats.leaksSealed++;
            Add(settings.leakSealedPoints);
            PollutionEvents.RaiseToast($"Leak sealed · +{settings.leakSealedPoints}", ToastKind.Success);
        }

        void OnOilChanged(float remaining)
        {
            Stats.oilRemoved01 = Mathf.Clamp01(1f - remaining);
            int milestone = Mathf.FloorToInt(Stats.oilRemoved01 * 20f);
            if (milestone > oilMilestone)
            {
                Add((milestone - oilMilestone) * 25);
                oilMilestone = milestone;
            }
            if (!oilBonusGiven && Stats.oilRemoved01 >= 0.88f)
            {
                oilBonusGiven = true;
                Add(settings.oilFullyRemovedPoints);
                PollutionEvents.RaiseToast($"Slick contained · +{settings.oilFullyRemovedPoints}", ToastKind.Success);
            }
        }

        void OnStrandCut(NetStrand s)
        {
            Stats.strandsCut++;
            Add(60);
        }

        void OnAnimalFreed(SeaTurtle t)
        {
            Stats.animalsFreed++;
            Add(settings.animalFreedPoints);
            PollutionEvents.RaiseToast($"Turtle freed · +{settings.animalFreedPoints}", ToastKind.Success);
        }

        public string RankTitle(out float fraction)
        {
            fraction = Mathf.Clamp01(Stats.score / (float)Mathf.Max(1, settings.maxPossibleScore));
            if (fraction >= settings.goldRankFraction) return "Ocean Steward";
            if (fraction >= settings.silverRankFraction) return "Reef Guardian";
            return "Volunteer Diver";
        }
    }
}
