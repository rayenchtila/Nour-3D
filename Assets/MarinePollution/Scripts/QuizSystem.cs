using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>A short, randomised multiple-choice knowledge check shown after the clean-up.</summary>
    public sealed class QuizSystem : MonoBehaviour
    {
        public static QuizSystem Instance { get; private set; }

        [SerializeField] QuizBank bank;
        [SerializeField] ExperienceSettings settings;

        readonly List<QuizQuestion> run = new List<QuizQuestion>();
        int index;
        bool answered;

        public int Count => run.Count;
        public int Index => index;
        public int CorrectCount { get; private set; }
        public bool IsFinished => index >= run.Count;
        public QuizQuestion Current => index < run.Count ? run[index] : null;
        public bool HasQuestions => bank != null && bank.questions != null && bank.questions.Length > 0;

        public void Configure(QuizBank b, ExperienceSettings s)
        {
            bank = b;
            settings = s;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Begin()
        {
            run.Clear();
            index = 0;
            CorrectCount = 0;
            answered = false;
            if (!HasQuestions) return;
            var pool = new List<QuizQuestion>(bank.questions);
            int take = Mathf.Min(bank.questionsPerRun, pool.Count);
            for (int i = 0; i < take; i++)
            {
                int k = Random.Range(0, pool.Count);
                run.Add(pool[k]);
                pool.RemoveAt(k);
            }
        }

        /// <summary>Submits an answer for the current question. Returns true if correct.</summary>
        public bool Answer(int option)
        {
            if (IsFinished || answered) return false;
            answered = true;
            QuizQuestion q = Current;
            bool ok = option == q.correctIndex;
            if (ok)
            {
                CorrectCount++;
                if (ScoreSystem.Instance != null) ScoreSystem.Instance.Add(settings.quizCorrectPoints);
            }
            return ok;
        }

        public void Next()
        {
            if (IsFinished) return;
            index++;
            answered = false;
        }

        public void Finish()
        {
            if (ScoreSystem.Instance != null)
            {
                ScoreSystem.Instance.Stats.quizCorrect = CorrectCount;
                ScoreSystem.Instance.Stats.quizTotal = run.Count;
                ScoreSystem.Instance.Stats.quizCompleted = true;
            }
        }
    }
}
