using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    public sealed class ObjectiveRuntime
    {
        public ObjectiveDefinition def;
        public float current;

        public bool Complete => current >= def.target - 1e-4f;
        public float Fraction => Mathf.Clamp01(current / Mathf.Max(0.0001f, def.target));

        public string ProgressLabel =>
            def.asPercent ? Mathf.RoundToInt(Fraction * 100f) + "%" : Mathf.FloorToInt(Mathf.Min(current, def.target) + 1e-3f) + " / " + Mathf.RoundToInt(def.target);
    }

    public sealed class MissionRuntime
    {
        public MissionDefinition def;
        public ObjectiveRuntime[] objectives;
        public int number;
        public bool started;
        public bool completed;

        public bool AllObjectivesComplete
        {
            get
            {
                foreach (ObjectiveRuntime o in objectives) if (!o.Complete) return false;
                return true;
            }
        }

        public float Fraction
        {
            get
            {
                if (objectives.Length == 0) return 1f;
                float f = 0f;
                foreach (ObjectiveRuntime o in objectives) f += o.Fraction;
                return f / objectives.Length;
            }
        }
    }

    /// <summary>
    /// Runs the six dive chapters. They are not a queue: every chapter is tracked from the first second and is completed the
    /// moment its objectives are met, in whatever order the player does them. The mission card and the guidance arrow follow
    /// the first chapter that is not done yet. Objective progress is read from cumulative session statistics, so nothing the
    /// player did earlier is ever missed.
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        [SerializeField] MissionDefinition[] definitions;
        [SerializeField] ExperienceSettings settings;
        [SerializeField] DiverToolbelt toolbelt;
        [SerializeField] float chapterDelay = 4.5f;

        readonly List<MissionRuntime> missions = new List<MissionRuntime>();
        float evalTimer;
        Coroutine nextRoutine;

        public IReadOnlyList<MissionRuntime> Missions => missions;
        public MissionRuntime Current { get; private set; }
        public bool AllCompleted { get; private set; }
        public bool Running { get; private set; }

        public void Configure(MissionDefinition[] defs, ExperienceSettings s, DiverToolbelt belt)
        {
            definitions = defs;
            settings = s;
            toolbelt = belt;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Begin()
        {
            missions.Clear();
            for (int i = 0; i < definitions.Length; i++)
            {
                MissionDefinition d = definitions[i];
                var rt = new MissionRuntime { def = d, number = i + 1, objectives = new ObjectiveRuntime[d.objectives.Length] };
                for (int k = 0; k < d.objectives.Length; k++) rt.objectives[k] = new ObjectiveRuntime { def = d.objectives[k] };
                missions.Add(rt);
            }
            AllCompleted = false;
            Running = true;
            if (nextRoutine != null) { StopCoroutine(nextRoutine); nextRoutine = null; }
            if (missions.Count > 0) StartMission(0);
        }

        void StartMission(int index)
        {
            Current = missions[index];
            EvaluateAll();
            MarkStarted(Current);
            PollutionEvents.RaiseMissionStarted(Current);
            PollutionEvents.RaiseSfx("mission_start");
        }

        /// <summary>A chapter's Informations topics unlock when it starts, or when it is finished before it ever became the shown chapter.</summary>
        void MarkStarted(MissionRuntime m)
        {
            if (m.started) return;
            m.started = true;
            if (CodexSystem.Instance != null && m.def.codexUnlocksOnStart != null)
                foreach (string id in m.def.codexUnlocksOnStart) CodexSystem.Instance.Unlock(id);
        }

        void Update()
        {
            if (!Running || Current == null) return;
            evalTimer += Time.unscaledDeltaTime;
            if (evalTimer < 0.15f) return;
            evalTimer = 0f;
            bool changed = EvaluateAll();
            if (changed) PollutionEvents.RaiseMissionProgressed(Current);
            for (int i = 0; i < missions.Count; i++)
                if (!missions[i].completed && missions[i].AllObjectivesComplete) CompleteMission(missions[i]);
        }

        /// <summary>Reads the progress of every chapter that is not done yet, whichever one the card is showing.</summary>
        bool EvaluateAll()
        {
            bool changed = false;
            foreach (MissionRuntime m in missions)
            {
                if (m.completed) continue;
                foreach (ObjectiveRuntime o in m.objectives)
                {
                    float v = Evaluate(o.def.type);
                    if (Mathf.Abs(v - o.current) > 1e-3f)
                    {
                        o.current = v;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        int FirstUnfinished()
        {
            for (int i = 0; i < missions.Count; i++) if (!missions[i].completed) return i;
            return -1;
        }

        float Evaluate(ObjectiveType type)
        {
            SessionStats s = ScoreSystem.Instance != null ? ScoreSystem.Instance.Stats : null;
            if (s == null) return 0f;
            switch (type)
            {
                case ObjectiveType.ScanItems: return s.wasteScans;
                case ObjectiveType.SortItems: return s.sortedCorrect;
                case ObjectiveType.SealLeaks: return s.leaksSealed;
                case ObjectiveType.RemoveOil: return s.oilRemoved01;
                case ObjectiveType.CutNetStrands: return s.strandsCut;
                case ObjectiveType.FreeAnimals: return s.animalsFreed;
                case ObjectiveType.OceanHealth: return EcosystemManager.Instance != null ? EcosystemManager.Instance.OceanHealth : 0f;
                case ObjectiveType.CompleteQuiz: return s.quizCompleted ? 1f : 0f;
                default: return 0f;
            }
        }

        void CompleteMission(MissionRuntime done)
        {
            if (done.completed) return;
            done.completed = true;
            MarkStarted(done);
            foreach (ObjectiveRuntime o in done.objectives) o.current = Mathf.Max(o.current, o.def.target);
            if (ScoreSystem.Instance != null) ScoreSystem.Instance.Add(done.def.completionBonus);
            PollutionEvents.RaiseMissionCompleted(done);
            PollutionEvents.RaiseSfx("mission_done");

            // The card moves on after a pause when the chapter it shows is the one that finished, and the dive ends after a pause
            // when that was the last chapter, whichever order they were done in.
            if (done == Current || FirstUnfinished() < 0)
            {
                if (nextRoutine != null) StopCoroutine(nextRoutine);
                nextRoutine = StartCoroutine(AdvanceAfterDelay());
            }
        }

        IEnumerator AdvanceAfterDelay()
        {
            yield return new WaitForSecondsRealtime(chapterDelay);
            while (Time.timeScale == 0f) yield return null; // wait out pauses
            nextRoutine = null;
            int next = FirstUnfinished();
            if (next >= 0)
            {
                if (missions[next] != Current) StartMission(next);
            }
            else
            {
                Running = false;
                AllCompleted = true;
                PollutionEvents.RaiseAllMissionsCompleted();
            }
        }

        /// <summary>World position the HUD should point at for the current chapter (or the station while carrying litter).</summary>
        public bool TryGetGuidance(bool carrying, out Vector3 position, out string label)
        {
            position = default;
            label = null;
            string id = carrying ? "station" : (Current != null ? Current.def.guidanceMarkerId : null);
            if (string.IsNullOrEmpty(id)) return false;
            if (!GuidanceMarker.Registry.TryGetValue(id, out GuidanceMarker m)) return false;
            position = m.Position;
            label = m.DisplayName;
            return true;
        }
    }
}
