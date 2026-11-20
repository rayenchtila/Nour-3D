using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace OceanDiscovery.Pollution.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class QuizController : ScreenController
    {
        readonly Button[] options = new Button[4];
        readonly Label[] optionText = new Label[4];
        Label progress, prompt, verdict, explain;
        VisualElement feedback;
        Button next, skip;
        bool answered;

        protected override string ScreenName => "quiz";

        protected override void OnBind()
        {
            progress = screen.Q<Label>("qz-progress");
            prompt = screen.Q<Label>("qz-prompt");
            verdict = screen.Q<Label>("qz-verdict");
            explain = screen.Q<Label>("qz-explain");
            feedback = screen.Q("qz-feedback");
            next = screen.Q<Button>("btn-next");
            skip = screen.Q<Button>("btn-skip");
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                options[i] = screen.Q<Button>("qz-opt-" + i);
                optionText[i] = screen.Q<Label>("qz-opt-" + i + "-text");
                options[i].clicked += () => OnAnswer(idx);
            }
            next.clicked += OnNext;
            skip.clicked += () => director.ShowResults();
        }

        protected override bool ShouldShow(GameState state, OverlayKind overlay) => state == GameState.Quiz;

        protected override void OnShown()
        {
            ShowQuestion();
        }

        void ShowQuestion()
        {
            QuizSystem q = QuizSystem.Instance;
            if (q == null || q.IsFinished) { director.ShowResults(); return; }
            answered = false;
            QuizQuestion cur = q.Current;
            progress.text = "QUESTION " + (q.Index + 1) + " OF " + q.Count;
            prompt.text = cur.prompt;
            for (int i = 0; i < 4; i++)
            {
                bool has = i < cur.options.Length && !string.IsNullOrEmpty(cur.options[i]);
                options[i].style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                optionText[i].text = has ? cur.options[i] : string.Empty;
                options[i].RemoveFromClassList("is-correct");
                options[i].RemoveFromClassList("is-wrong");
                options[i].RemoveFromClassList("is-dim");
                options[i].SetEnabled(true);
            }
            feedback.style.display = DisplayStyle.None;
            next.style.display = DisplayStyle.None;
            skip.style.display = DisplayStyle.Flex;
            UiUtil.FocusLater(options[0]);
        }

        void OnAnswer(int i)
        {
            QuizSystem q = QuizSystem.Instance;
            if (q == null || answered || q.IsFinished) return;
            answered = true;
            QuizQuestion cur = q.Current;
            bool ok = q.Answer(i);
            for (int k = 0; k < 4; k++)
            {
                options[k].SetEnabled(false);
                if (k == cur.correctIndex) options[k].AddToClassList("is-correct");
                else if (k == i) options[k].AddToClassList("is-wrong");
                else options[k].AddToClassList("is-dim");
            }
            verdict.text = ok ? "CORRECT" : "NOT QUITE";
            verdict.style.color = ok ? new Color(0.37f, 0.83f, 0.55f) : new Color(0.95f, 0.7f, 0.3f);
            explain.text = cur.explanation;
            feedback.style.display = DisplayStyle.Flex;
            next.text = q.Index >= q.Count - 1 ? "SEE RESULTS" : "NEXT QUESTION";
            next.style.display = DisplayStyle.Flex;
            skip.style.display = DisplayStyle.None;
            PollutionEvents.RaiseSfx(ok ? "quiz_right" : "quiz_wrong");
            UiUtil.FocusLater(next);
        }

        void OnNext()
        {
            QuizSystem q = QuizSystem.Instance;
            if (q == null) return;
            q.Next();
            if (q.IsFinished) director.ShowResults();
            else ShowQuestion();
        }
    }
}
