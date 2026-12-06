using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using UnityEngine;

namespace PEGA.Gameplay.Runtime
{
    /// <summary>Marks a trigger volume whose interior accepts a released captured Actor.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("PEGA/Gameplay/Prison Region")]
    public sealed class PegaPrisonRegion : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.PrisonRegion";
        private const float ContainmentToleranceSquared = 0.000001f;

        private BoxCollider _volume;
        private ScopedLogger _log;

        public string RegionId => gameObject.name;
        public BoxCollider Volume => _volume != null ? _volume : GetComponent<BoxCollider>();

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaPrisonRegion>(LogCategory, gameObject.name);
            _volume = GetComponent<BoxCollider>();

            if (!TryValidateVolume(out string diagnostic))
            {
                _log?.Error(
                    "Prison region is not configured with an active trigger BoxCollider.",
                    LogFields.Field("regionId", RegionId),
                    LogFields.Field("diagnostic", diagnostic));
                return;
            }

            _log?.Info(
                "Prison region initialized.",
                LogFields.Field("regionId", RegionId),
                LogFields.Field("volumeCenter", _volume.bounds.center),
                LogFields.Field("volumeSize", _volume.bounds.size));
        }

        public bool ContainsWorldPosition(Vector3 worldPosition, out string diagnostic)
        {
            if (!TryValidateVolume(out diagnostic))
            {
                _log?.Error(
                    "Cannot check a point against an invalid prison region.",
                    LogFields.Field("regionId", RegionId),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            if (!IsFinite(worldPosition.x) || !IsFinite(worldPosition.y) || !IsFinite(worldPosition.z))
            {
                diagnostic = "The prison containment query requires a finite world position.";
                _log?.Warning(
                    "Prison region rejected a non-finite release position.",
                    LogFields.Field("regionId", RegionId),
                    LogFields.Field("worldPosition", worldPosition));
                return false;
            }

            Vector3 nearestPoint = _volume.ClosestPoint(worldPosition);
            bool contains = (nearestPoint - worldPosition).sqrMagnitude <= ContainmentToleranceSquared;
            diagnostic = contains ? string.Empty : "Release point is outside this prison region.";
            return contains;
        }

        private bool TryValidateVolume(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                diagnostic = "The prison region component must be active.";
                return false;
            }

            if (_volume == null)
                _volume = GetComponent<BoxCollider>();

            if (_volume == null || !_volume.enabled || !_volume.isTrigger)
            {
                diagnostic = "The prison region requires an enabled BoxCollider configured as a trigger.";
                return false;
            }

            if (_volume.size.x <= 0f || _volume.size.y <= 0f || _volume.size.z <= 0f)
            {
                diagnostic = "The prison trigger must have a positive size on all axes.";
                return false;
            }

            return true;
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}