using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanDiscovery.Pollution
{
    [Serializable]
    public sealed class QuizQuestion
    {
        [TextArea(2, 4)] public string prompt;
        public string[] options = new string[4];
        [Range(0, 3)] public int correctIndex;
        [TextArea(2, 4)] public string explanation;
        public string codexId;
    }

    [CreateAssetMenu(fileName = "QuizBank", menuName = "Ocean Discovery/Quiz Bank")]
    public sealed class QuizBank : ScriptableObject
    {
        public QuizQuestion[] questions = Array.Empty<QuizQuestion>();
        [Min(1)] public int questionsPerRun = 5;
    }
}
