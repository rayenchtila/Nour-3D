using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanDiscovery.Pollution
{
    public enum OverlayKind
    {
        None,
        Pause,
        Codex,
    }

    /// <summary>
    /// Top-level orchestrator: game state machine (briefing → dive → quiz → results), pause / overlay handling,
    /// cursor and time-scale control, dive start and restart. Gameplay systems stay independent of it.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class ExperienceDirector : MonoBehaviour
    {
        public static ExperienceDirector Instance { get; private set; }

        [Header("Data")]
        [SerializeField] ExperienceSettings settings;

        [Header("Systems")]
        [SerializeField] DiverController diver;
        [SerializeField] DiverToolbelt toolbelt;
        [SerializeField] DiverInput input;
        [SerializeField] MissionManager missions;
        [SerializeField] ScoreSystem score;
        [SerializeField] EcosystemManager ecosystem;
        [SerializeField] QuizSystem quiz;
        [SerializeField] BoatPlatform boat;

        [Header("Placement")]
        [SerializeField] Transform diveStart;
        [SerializeField] Transform briefingVantage;
        [SerializeField, Min(0f)] float briefingPanDegreesPerSecond = 2.2f;

        float briefingYaw;
        OverlayKind overlay;
        GameState state = GameState.Boot;
        bool pendingFinish;

        public event Action<OverlayKind> OverlayChanged;

        public ExperienceSettings Settings => settings;
        public GameState State => state;
        public OverlayKind Overlay => overlay;
        public DiverController Diver => diver;
        public DiverToolbelt Toolbelt => toolbelt;
        public DiverInput Input => input;
        public bool IsPlaying => state == GameState.Diving;
        public BoatPlatform Boat => boat;
        public bool HasBoat => boat != null;

        public void Configure(ExperienceSettings s, DiverController d, DiverToolbelt t, DiverInput i, MissionManager m, ScoreSystem sc, EcosystemManager e, QuizSystem q, Transform start, Transform vantage)
        {
            settings = s; diver = d; toolbelt = t; input = i; missions = m; score = sc; ecosystem = e; quiz = q; diveStart = start; briefingVantage = vantage;
        }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void OnEnable() => PollutionEvents.AllMissionsCompleted += OnAllMissionsCompleted;
        void OnDisable() => PollutionEvents.AllMissionsCompleted -= OnAllMissionsCompleted;

        void Start()
        {
            WasteItem.ResetInitialCount();
            if (PollutionField.Instance != null) PollutionField.Instance.Prewarm(48f);
            if (ecosystem != null) ecosystem.InitializeWorld();
            EnterBriefing();
        }

        // ------------------------------------------------------------------ state changes

        void SetState(GameState s)
        {
            if (state == s) return;
            state = s;
            PollutionEvents.RaiseStateChanged(s);
        }

        void ApplyMode(bool gameplay, bool timeRuns, bool cursorLocked)
        {
            if (input != null) input.GameplayEnabled = gameplay;
            if (diver != null) diver.ControlEnabled = gameplay;
            if (toolbelt != null) toolbelt.ControlEnabled = gameplay;
            Time.timeScale = timeRuns ? 1f : 0f;
            Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !cursorLocked;
        }

        void EnterBriefing()
        {
            overlay = OverlayKind.None;
            if (diver != null && briefingVantage != null)
            {
                diver.Teleport(briefingVantage.position, briefingVantage.eulerAngles.y, 8f);
                briefingYaw = briefingVantage.eulerAngles.y;
            }
            ApplyMode(false, true, false);
            SetState(GameState.Briefing);
        }

        public void BeginDive()
        {
            if (state != GameState.Briefing) return;
            if (score != null) { score.ResetStats(); score.Counting = true; score.Stats.startOceanHealth = ecosystem != null ? ecosystem.OceanHealth : 0f; }
            if (diver != null && diveStart != null) diver.Teleport(diveStart.position, diveStart.eulerAngles.y);
            ApplyMode(true, true, true);
            SetState(GameState.Diving);
            if (missions != null) missions.Begin();
            PollutionEvents.RaiseSfx("dive_start");
        }

        /// <summary>The Begin button: starts on the dive boat when the scene has one (walk, jump or dive in), otherwise underwater as before.</summary>
        public void BeginExperience()
        {
            if (boat != null) BeginOnBoat(); else BeginDive();
        }

        /// <summary>Starts the experience standing on the dive boat; the diver reaches the water by jumping in (Space at the stern is a dive).</summary>
        public void BeginOnBoat()
        {
            if (state != GameState.Briefing) return;
            if (boat == null) { BeginDive(); return; }
            if (score != null) { score.ResetStats(); score.Counting = true; score.Stats.startOceanHealth = ecosystem != null ? ecosystem.OceanHealth : 0f; }
            if (diver != null) diver.EnterDeck(boat.DeckSpawnPoint, boat.DeckSpawnYaw, boat);
            ApplyMode(true, true, true);
            SetState(GameState.Diving);
            if (missions != null) missions.Begin();
            PollutionEvents.RaiseSfx("dive_start");
            PollutionEvents.RaiseToast("Walk to the back of the boat and jump in. Space at the stern is a dive.", ToastKind.Info);
        }

        public void Pause()
        {
            if (state != GameState.Diving) return;
            SetOverlay(OverlayKind.Pause);
        }

        public void Resume()
        {
            if (state != GameState.Paused) return;
            SetOverlay(OverlayKind.None);
        }

        public void OpenCodex()
        {
            if (state == GameState.Diving || (state == GameState.Paused && overlay == OverlayKind.Pause)) SetOverlay(OverlayKind.Codex);
        }

        public void ToggleCodex()
        {
            if (state == GameState.Diving) SetOverlay(OverlayKind.Codex);
            else if (state == GameState.Paused && overlay == OverlayKind.Codex) SetOverlay(OverlayKind.None);
        }

        void SetOverlay(OverlayKind kind)
        {
            overlay = kind;
            if (kind == OverlayKind.None)
            {
                ApplyMode(true, true, true);
                SetState(GameState.Diving);
            }
            else
            {
                ApplyMode(false, false, false);
                SetState(GameState.Paused);
            }
            OverlayChanged?.Invoke(kind);
        }

        void OnAllMissionsCompleted()
        {
            pendingFinish = true;
        }

        /// <summary>Starts the knowledge check (or goes straight to the results if there are no questions).</summary>
        public void BeginQuiz()
        {
            if (state != GameState.Diving) return;
            if (quiz == null || !quiz.HasQuestions) { ShowResults(); return; }
            quiz.Begin();
            ApplyMode(false, false, false);
            SetState(GameState.Quiz);
        }

        public void ShowResults()
        {
            if (state == GameState.Results) return;
            if (quiz != null) quiz.Finish();
            if (score != null)
            {
                score.Counting = false;
                score.Stats.endOceanHealth = ecosystem != null ? ecosystem.OceanHealth : 0f;
            }
            ApplyMode(false, false, false);
            SetState(GameState.Results);
        }

        public bool FinishReady => pendingFinish;

        public void Restart()
        {
            Time.timeScale = 1f;
            Scene s = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(s.path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(s.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(s.buildIndex >= 0 ? s.buildIndex : 0);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ per-frame

        void Update()
        {
            if (input == null) return;

            if (state == GameState.Briefing && diver != null)
            {
                briefingYaw += briefingPanDegreesPerSecond * Time.deltaTime;
                diver.SetLook(briefingYaw, 8f);
                // a headset cannot click the flat Begin button: the A button on the right controller starts the dive
                if (XRPlayerRig.Active && input.ConfirmPressed) BeginExperience();
            }

            if (input.PausePressed)
            {
                if (state == GameState.Diving) Pause();
                else if (state == GameState.Paused) Resume();
            }
            if (input.CodexPressed)
            {
                if (state == GameState.Diving || (state == GameState.Paused && overlay == OverlayKind.Codex)) ToggleCodex();
            }

            if (pendingFinish && state == GameState.Diving && input.ConfirmPressed) { pendingFinish = false; BeginQuiz(); }

            // Camera must never be locked while a menu is on screen.
            if (state != GameState.Diving && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
