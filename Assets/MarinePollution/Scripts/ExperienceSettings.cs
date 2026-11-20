using UnityEngine;

namespace OceanDiscovery.Pollution
{
    /// <summary>
    /// Central tunables for the marine pollution experience. One asset is referenced by every system so the
    /// whole simulation can be rebalanced from a single place.
    /// </summary>
    [CreateAssetMenu(fileName = "ExperienceSettings", menuName = "Ocean Discovery/Experience Settings")]
    public sealed class ExperienceSettings : ScriptableObject
    {
        [Header("Dive area")]
        public Vector2 areaCenter = Vector2.zero;
        [Min(10f)] public float areaRadius = 92f;
        [Min(1f)] public float boundarySoftWidth = 16f;
        public float waterLevel = 0f;

        [Header("Currents")]
        public Vector2 currentDirection = new Vector2(0.82f, 0.57f);
        [Min(0f)] public float currentSpeed = 0.16f;
        [Min(1f)] public float surfaceDriftBoost = 1.8f;
        [Min(0f)] public float eddyStrength = 0.12f;
        [Min(0.001f)] public float eddyScale = 0.014f;
        [Range(0f, 1f)] public float tideStrength = 0.45f;
        [Min(5f)] public float tidePeriod = 80f;

        [Header("Pollution field")]
        [Min(1f)] public float pollutionTimeScale = 6f;
        [Min(0.01f), Tooltip("Surface oil drifts and spreads on a much slower clock than dissolved toxins, so a slick stays where the player can work on it.")]
        public float oilTimeScale = 0.06f;
        [Min(0f)] public float toxinDecayPerSecond = 0.0035f;
        [Min(0f)] public float oilWeatheringPerSecond = 0.0004f;
        [Min(0f)] public float toxinDiffusion = 1.3f;
        [Min(0f)] public float oilDiffusion = 0.8f;

        [Header("Time compression")]
        [Min(1f)] public float foulingTimeScale = 4f;
        [Min(1f)] public float waterlogTimeScale = 3f;

        [Header("Ecosystem")]
        [Range(10f, 100f)] public float oceanHealthTarget = 70f;
        [Min(0.1f)] public float ecosystemRecoveryRate = 0.035f;
        [Min(0.1f)] public float ecosystemDamageRate = 0.02f;

        [Header("Interaction")]
        [Min(0.5f)] public float interactRange = 3.4f;
        [Min(0.1f)] public float scanSeconds = 1.1f;
        [Min(0.1f)] public float cutSeconds = 2.0f;
        [Min(0.1f)] public float sealSeconds = 3.0f;
        [Min(0.1f)] public float skimRadius = 3.2f;
        [Min(0.1f)] public float skimRatePerSecond = 5.5f;

        [Header("Scoring")]
        public int scanPoints = 25;
        public int sortCorrectPoints = 100;
        public int sortWrongPoints = -40;
        public int leakSealedPoints = 250;
        public int animalFreedPoints = 600;
        public int oilFullyRemovedPoints = 500;
        public int quizCorrectPoints = 80;
        [Range(0f, 1f)] public float silverRankFraction = 0.55f;
        [Range(0f, 1f)] public float goldRankFraction = 0.8f;
        public int maxPossibleScore = 6500;
    }
}
