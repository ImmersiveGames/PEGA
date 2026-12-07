using System.Collections;
using Immersive.Framework.ObjectEntry;
using Immersive.Framework.RouteLifecycle;
using Immersive.Framework.RuntimeContent;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.GameFlow.Mission.Timing;
using PEGA.Interactions.Runtime.ObjectEntry;
using UnityEngine;

namespace PEGA.GameFlow.Mission
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectEntryOccurrenceQueryBinding))]
    [AddComponentMenu("PEGA/Game Flow/Mission/Mission Relic Runtime")]
    public sealed class PegaMissionRelicRuntime : RouteContentBehaviour
    {
        private const float RegistrationTimeoutSeconds = 10f;
        private const float RegistrationRetrySeconds = 0.1f;

        [SerializeField, Tooltip("Mission configuration supplied by the Route flow coordinator.")]
        private PegaMissionFlowCoordinator missionFlow;

        private ScopedLogger _log;
        private IObjectEntryOccurrenceQuery _occurrences;
        private Coroutine _registration;

        public PegaMissionRelicKnowledge Knowledge { get; private set; }

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaMissionRelicRuntime>("PEGA.GameFlow.Mission.Relic", gameObject.name);
            _occurrences = GetComponent<ObjectEntryOccurrenceQueryBinding>();
        }

        protected override void OnRouteContentEntered(RouteContentLifecycleContext context)
        {
            PegaMissionDefinition definition = missionFlow != null ? missionFlow.MissionDefinition : null;
            if (definition == null || !definition.TryGetRelicId(out ObjectEntryId relicId))
            {
                _log.Error("The mission relic is not configured.");
                return;
            }

            _registration = StartCoroutine(RegisterWhenAvailable(definition, relicId));
        }

        private IEnumerator RegisterWhenAvailable(PegaMissionDefinition definition, ObjectEntryId relicId)
        {
            // In Framework 1.2.3 the Route binding commits after its startup Activity.
            var reference = new StableObjectReference(relicId);
            var retryDelay = new WaitForSecondsRealtime(RegistrationRetrySeconds);
            double deadline = Time.realtimeSinceStartupAsDouble + RegistrationTimeoutSeconds;
            ObjectEntryOccurrenceResolution resolution = _occurrences.Resolve(reference);
            while (resolution.Status == ObjectEntryOccurrenceResolutionStatus.Unavailable &&
                   Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return retryDelay;
                resolution = _occurrences.Resolve(reference);
            }

            if (!resolution.Succeeded ||
                !resolution.Occurrence.TryGetComponent(out PegaObjectEntryPhysicalItem item) ||
                !item.TryGetObjectEntryId(out ObjectEntryId itemId) || !definition.IsRelic(itemId))
            {
                _log.Error("The mission relic must resolve to exactly one current physical item.",
                    LogFields.Field("missionId", definition.MissionId),
                    LogFields.Field("relicId", relicId.StableText),
                    LogFields.Field("status", resolution.Status.ToString()),
                    LogFields.Field("diagnostic", resolution.Diagnostic));
                yield break;
            }

            Knowledge = new PegaMissionRelicKnowledge(relicId);
            _log.Info("The mission relic is registered.",
                LogFields.Field("missionId", definition.MissionId),
                LogFields.Field("relicId", relicId.StableText));
        }

        protected override void OnRouteContentExited(RouteContentLifecycleContext context)
        {
            if (_registration != null)
            {
                StopCoroutine(_registration);
                _registration = null;
            }

            Knowledge = null;
        }

        /// <summary>Called by an authorized observation producer after identifying the physical item.</summary>
        public bool TryReportRelicDiscovery(PegaObjectEntryPhysicalItem observedItem)
        {
            if (!IsRouteContentActive || Knowledge == null || Knowledge.HasBeenDiscovered || observedItem == null ||
                !observedItem.TryGetObjectEntryId(out ObjectEntryId observedId) || !Knowledge.RelicId.Equals(observedId))
            {
                return false;
            }

            ObjectEntryOccurrenceResolution resolution = _occurrences.Resolve(new StableObjectReference(observedId));
            return resolution.Succeeded && resolution.Occurrence == observedItem.gameObject &&
                Knowledge.TryRecordDiscovery(observedId);
        }
    }
}
