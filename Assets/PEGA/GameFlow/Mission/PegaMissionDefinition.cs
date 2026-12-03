using Immersive.Framework.Authoring;
using UnityEngine;

namespace PEGA.GameFlow.Mission
{
    [CreateAssetMenu(
        fileName = "Pega Mission Definition",
        menuName = "PEGA/Game Flow/Mission Definition",
        order = 10)]
    public sealed class PegaMissionDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField]
        private string missionId = string.Empty;

        [SerializeField]
        private string displayName = string.Empty;

        [Header("Phase Durations")]
        [SerializeField, Min(0.1f), Tooltip("Preparation phase duration in seconds.")]
        private float preparationDurationSeconds = 60f;

        [SerializeField, Min(0.1f), Tooltip("Assault phase duration in seconds.")]
        private float assaultDurationSeconds = 60f;

        [SerializeField, Min(0.1f), Tooltip("Escape phase duration in seconds.")]
        private float escapeDurationSeconds = 60f;

        [Header("Activity Destinations")]
        [SerializeField]
        private ActivityAsset preparationActivity;

        [SerializeField]
        private ActivityAsset assaultActivity;

        [SerializeField]
        private ActivityAsset escapeActivity;

        [SerializeField]
        private ActivityAsset resultsActivity;

        public string MissionId => missionId;

        public string DisplayName => displayName;

        public float PreparationDurationSeconds => preparationDurationSeconds;

        public float AssaultDurationSeconds => assaultDurationSeconds;

        public float EscapeDurationSeconds => escapeDurationSeconds;

        public float TotalDurationSeconds =>
            preparationDurationSeconds + assaultDurationSeconds + escapeDurationSeconds;

        public float AssaultStartsAtSeconds => preparationDurationSeconds;

        public float EscapeStartsAtSeconds => preparationDurationSeconds + assaultDurationSeconds;

        public ActivityAsset PreparationActivity => preparationActivity;

        public ActivityAsset AssaultActivity => assaultActivity;

        public ActivityAsset EscapeActivity => escapeActivity;

        public ActivityAsset ResultsActivity => resultsActivity;

        public bool TryValidate(out string issue)
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                issue = "Mission ID is required.";
                return false;
            }

            if (!IsPositiveFinite(preparationDurationSeconds) ||
                !IsPositiveFinite(assaultDurationSeconds) ||
                !IsPositiveFinite(escapeDurationSeconds))
            {
                issue = "Preparation, Assault, and Escape durations must be finite and greater than zero.";
                return false;
            }

            double totalDuration = (double)preparationDurationSeconds +
                assaultDurationSeconds + escapeDurationSeconds;
            if (double.IsNaN(totalDuration) ||
                double.IsInfinity(totalDuration) ||
                totalDuration > float.MaxValue)
            {
                issue = "The combined mission duration is outside the supported timer range.";
                return false;
            }

            if (preparationActivity == null ||
                assaultActivity == null ||
                escapeActivity == null ||
                resultsActivity == null)
            {
                issue = "Preparation, Assault, Escape, and Results Activity references are required.";
                return false;
            }

            if (preparationActivity == assaultActivity ||
                preparationActivity == escapeActivity ||
                preparationActivity == resultsActivity ||
                assaultActivity == escapeActivity ||
                assaultActivity == resultsActivity ||
                escapeActivity == resultsActivity)
            {
                issue = "Each mission phase must reference a distinct Activity asset.";
                return false;
            }

            issue = string.Empty;
            return true;
        }

        private static bool IsPositiveFinite(float value) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
