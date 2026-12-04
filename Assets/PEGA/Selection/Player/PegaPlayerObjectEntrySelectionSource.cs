using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Immersive.Framework.ObjectEntry;
using PEGA.Actors.Runtime;
using PEGA.Interactions.Core;
using PEGA.Interactions.Core.Selection;
using PEGA.Interactions.Runtime.Actor;
using PEGA.Player.Perception;
using UnityEngine;

namespace PEGA.Selection.Player
{
    /// <summary>Filters discovered Object Entries and publishes one stable Player focus.</summary>
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PEGAActorObjectInteractionMechanic))]
    [RequireComponent(typeof(PegaPlayerObjectEntryDiscoverySource))]
    [AddComponentMenu("PEGA/Player/Selection/Object Entry Selection")]
    public sealed class PegaPlayerObjectEntrySelectionSource : MonoBehaviour
    {
        private const int InitialRaycastBufferSize = 16;
        private const int MaximumRaycastBufferSize = 512;

        private sealed class DiscoveryCandidateAuthority : IPegaObjectInteractionOccurrenceAuthority
        {
            private readonly PegaPlayerObjectEntryDiscoverySource _discovery;

            public DiscoveryCandidateAuthority(PegaPlayerObjectEntryDiscoverySource discovery)
            {
                _discovery = discovery;
            }

            public bool TryValidateCurrentOccurrence(
                GameObject targetRoot,
                ObjectEntryId objectEntryId,
                out string diagnostic)
            {
                if (_discovery == null ||
                    !_discovery.ContainsRecognizedOccurrence(targetRoot, objectEntryId))
                {
                    diagnostic = "The Object Entry is not present in the Player's latest complete recognized discovery snapshot.";
                    return false;
                }

                diagnostic = string.Empty;
                return true;
            }
        }

        private readonly struct EvaluatedCandidate
        {
            public EvaluatedCandidate(
                PegaPlayerObjectEntryCandidate candidate,
                IReadOnlyList<PegaObjectInteractionAction> availableActions)
            {
                Candidate = candidate;
                AvailableActions = availableActions;
            }

            public PegaPlayerObjectEntryCandidate Candidate { get; }
            public IReadOnlyList<PegaObjectInteractionAction> AvailableActions { get; }
        }

        private readonly struct CandidateEvaluationDiagnostic
        {
            public CandidateEvaluationDiagnostic(
                PegaPlayerObjectEntryCandidate candidate,
                string state,
                float surfaceDistanceMeters,
                float verticalOffsetMeters,
                float horizontalFacingAlignment,
                int availableActionCount,
                string diagnostic)
            {
                Candidate = candidate;
                State = state;
                SurfaceDistanceMeters = surfaceDistanceMeters;
                VerticalOffsetMeters = verticalOffsetMeters;
                HorizontalFacingAlignment = horizontalFacingAlignment;
                AvailableActionCount = availableActionCount;
                Diagnostic = diagnostic ?? string.Empty;
            }

            public PegaPlayerObjectEntryCandidate Candidate { get; }
            public string State { get; }
            public float SurfaceDistanceMeters { get; }
            public float VerticalOffsetMeters { get; }
            public float HorizontalFacingAlignment { get; }
            public int AvailableActionCount { get; }
            public string Diagnostic { get; }
        }

        private const int MaximumDiagnosticCandidates = 12;

        [SerializeField, Min(0.1f)]
        [Tooltip("Maximum 3D distance from the CharacterController interaction origin to a candidate surface (m).")]
        private float selectionReachMeters = 2.25f;

        [SerializeField, Min(0f)]
        [Tooltip("Distance band in which Actor-facing alignment and retained focus may break a nearest-distance tie (m).")]
        private float closeTieToleranceMeters = 0.05f;

        [SerializeField]
        [Tooltip("Physics layers that can block visibility from the Actor interaction origin to a target surface.")]
        private LayerMask obstructionLayers = ~0;

        [SerializeField]
        [Tooltip("Show selection geometry in the Scene View when this Actor is not selected.")]
        private bool showGeometryWhenUnselected;

        private PEGAActorObjectInteractionMechanic _interactionMechanic;
        private PegaPlayerObjectEntryDiscoverySource _discoverySource;
        private PegaActorCombatState _combatState;
        private DiscoveryCandidateAuthority _candidateAuthority;
        private RaycastHit[] _raycastBuffer = new RaycastHit[InitialRaycastBufferSize];
        private readonly List<EvaluatedCandidate> _evaluatedCandidates =
            new List<EvaluatedCandidate>();
        private readonly List<PegaPlayerObjectEntryPriorityInput> _priorityInputs =
            new List<PegaPlayerObjectEntryPriorityInput>();
        private readonly List<CandidateEvaluationDiagnostic> _candidateEvaluations =
            new List<CandidateEvaluationDiagnostic>();
        private IReadOnlyList<PegaObjectInteractionAction> _availableActions =
            Array.Empty<PegaObjectInteractionAction>();

        public event Action<PegaPlayerObjectEntryCandidate, PegaPlayerObjectEntryCandidate> SelectionChanged;

        public PegaPlayerObjectEntryCandidate CurrentSelection { get; private set; }
        public IReadOnlyList<PegaObjectInteractionAction> AvailableActions => _availableActions;
        public float SelectionReachMeters => selectionReachMeters;
        public float CloseTieToleranceMeters => closeTieToleranceMeters;
        public bool ShowGeometryWhenUnselected => showGeometryWhenUnselected;
        public PegaPlayerObjectEntryDiscoverySource DiscoverySource => _discoverySource;
        public string LastDiagnostic { get; private set; } = string.Empty;

        private void Awake()
        {
            _interactionMechanic = GetComponent<PEGAActorObjectInteractionMechanic>();
            _discoverySource = GetComponent<PegaPlayerObjectEntryDiscoverySource>();
            _combatState = GetComponent<PegaActorCombatState>();
            _candidateAuthority = new DiscoveryCandidateAuthority(_discoverySource);
        }

        private void Update() => RefreshSelection();

        public bool IsCurrentOrDiscoveredOccurrence(GameObject occurrence, ObjectEntryId objectEntryId) =>
            _discoverySource != null &&
            _discoverySource.ContainsRecognizedOccurrence(occurrence, objectEntryId);

        public void RefreshSelection()
        {
            _candidateEvaluations.Clear();
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy ||
                _interactionMechanic == null || !_interactionMechanic.isActiveAndEnabled ||
                _discoverySource == null || !_discoverySource.IsSnapshotComplete ||
                (_combatState != null && !_combatState.CanInteract))
            {
                SetSelection(null, Array.Empty<PegaObjectInteractionAction>());
                LastDiagnostic = _discoverySource != null && !_discoverySource.IsSnapshotComplete
                    ? _discoverySource.LastDiagnostic
                    : "The Player or its interaction composition is not currently eligible to select an Object Entry.";
                return;
            }

            _evaluatedCandidates.Clear();
            _priorityInputs.Clear();
            LastDiagnostic = string.Empty;
            Vector3 origin = _discoverySource.GetInteractionOriginWorld();
            Vector3 horizontalFacing = _discoverySource.GetHorizontalFacing();
            IReadOnlyList<PegaPlayerObjectEntryCandidate> candidates = _discoverySource.Candidates;
            for (int index = 0; index < candidates.Count; index++)
            {
                PegaPlayerObjectEntryCandidate candidate = candidates[index];
                if (candidate == null || candidate.Occurrence == null)
                {
                    _candidateEvaluations.Add(new CandidateEvaluationDiagnostic(
                        candidate, "invalid-occurrence", float.NaN, float.NaN, float.NaN, 0,
                        "The recognized candidate has no active occurrence root."));
                    continue;
                }

                if (!TryGetNearestUnobstructedSurfaceSample(
                        candidate,
                        origin,
                        out Vector3 closestVisiblePoint,
                        out float visibleDistanceMeters))
                {
                    _candidateEvaluations.Add(new CandidateEvaluationDiagnostic(
                        candidate, "no-visible-surface", float.NaN, float.NaN, float.NaN, 0,
                        "No enabled, non-trigger, unobstructed collider surface sample was found."));
                    continue;
                }

                Vector3 toSurface = Vector3.ProjectOnPlane(closestVisiblePoint - origin, Vector3.up);
                float horizontalAlignment = toSurface.sqrMagnitude > 0.0001f
                    ? Vector3.Dot(horizontalFacing, toSurface.normalized)
                    : 1f;
                float verticalOffsetMeters = closestVisiblePoint.y - origin.y;
                if (visibleDistanceMeters > selectionReachMeters)
                {
                    _candidateEvaluations.Add(new CandidateEvaluationDiagnostic(
                        candidate,
                        "outside-selection-reach",
                        visibleDistanceMeters,
                        verticalOffsetMeters,
                        horizontalAlignment,
                        0,
                        "The nearest unobstructed surface is farther than selectionReachMeters."));
                    continue;
                }

                if (!_interactionMechanic.TryGetAvailableActions(
                        candidate.Occurrence,
                        _candidateAuthority,
                        out PegaObjectInteractionRequest request,
                        out IReadOnlyList<PegaObjectInteractionAction> availableActions,
                        out string diagnostic) || availableActions.Count == 0)
                {
                    if (!string.IsNullOrWhiteSpace(diagnostic))
                    {
                        LastDiagnostic = diagnostic;
                    }

                    _candidateEvaluations.Add(new CandidateEvaluationDiagnostic(
                        candidate,
                        "no-available-action",
                        visibleDistanceMeters,
                        verticalOffsetMeters,
                        horizontalAlignment,
                        0,
                        string.IsNullOrWhiteSpace(diagnostic)
                            ? "No interaction action is currently available to this Actor."
                            : diagnostic));
                    continue;
                }

                _priorityInputs.Add(new PegaPlayerObjectEntryPriorityInput(
                    candidate.ObjectEntryId.StableText,
                    visibleDistanceMeters,
                    horizontalAlignment));
                _evaluatedCandidates.Add(new EvaluatedCandidate(candidate, availableActions));
                _candidateEvaluations.Add(new CandidateEvaluationDiagnostic(
                    candidate,
                    "eligible",
                    visibleDistanceMeters,
                    verticalOffsetMeters,
                    horizontalAlignment,
                    availableActions.Count,
                    string.Empty));
            }

            string retainedIdentity = CurrentSelection != null
                ? CurrentSelection.ObjectEntryId.StableText
                : string.Empty;
            if (!PegaPlayerObjectEntryCandidatePrioritizer.TrySelectIndex(
                    _priorityInputs,
                    closeTieToleranceMeters,
                    retainedIdentity,
                    out int selectedIndex,
                    out string priorityDiagnostic))
            {
                LastDiagnostic = priorityDiagnostic;
                SetSelection(null, Array.Empty<PegaObjectInteractionAction>());
                return;
            }

            if (selectedIndex < 0)
            {
                SetSelection(null, Array.Empty<PegaObjectInteractionAction>());
                return;
            }

            EvaluatedCandidate selected = _evaluatedCandidates[selectedIndex];
            SetSelection(selected.Candidate, selected.AvailableActions);
        }

        internal string BuildInputDiagnosticSummary()
        {
            StringBuilder summary = new StringBuilder(384);
            PegaPlayerObjectEntryDiscoverySource discovery = _discoverySource;
            int discoveredCount = discovery != null ? discovery.Candidates.Count : 0;
            summary.Append("snapshotComplete=").Append(discovery != null && discovery.IsSnapshotComplete)
                .Append(";overlapColliderCount=")
                .Append(discovery != null ? discovery.LastOverlapColliderCount : 0)
                .Append(";recognizedCandidateCount=").Append(discoveredCount)
                .Append(";rejectedRecognitionCount=")
                .Append(discovery != null ? discovery.RejectedRecognitionCount : 0)
                .Append(";selectionReachMeters=").Append(FormatMeters(selectionReachMeters))
                .Append(";closeTieToleranceMeters=").Append(FormatMeters(closeTieToleranceMeters))
                .Append(";selectedObjectEntryId=")
                .Append(CurrentSelection != null
                    ? CurrentSelection.ObjectEntryId.StableText
                    : "<none>");

            if (discovery != null)
            {
                discovery.GetDiscoveryBox(
                    out Vector3 volumeCenter,
                    out Vector3 volumeHalfExtents,
                    out Quaternion _);
                summary.Append(";volumeForwardDepthMeters=").Append(FormatMeters(discovery.ForwardDepthMeters))
                    .Append(";volumeLateralHalfWidthMeters=")
                    .Append(FormatMeters(discovery.LateralHalfWidthMeters))
                    .Append(";volumeVerticalLowerWorldY=")
                    .Append(FormatMeters(volumeCenter.y - volumeHalfExtents.y))
                    .Append(";volumeVerticalUpperWorldY=")
                    .Append(FormatMeters(volumeCenter.y + volumeHalfExtents.y));

                if (!string.IsNullOrWhiteSpace(discovery.LastDiagnostic))
                {
                    summary.Append(";discoveryDiagnostic=")
                        .Append(CompactDiagnostic(discovery.LastDiagnostic, 96));
                }
            }

            if (!string.IsNullOrWhiteSpace(LastDiagnostic))
            {
                summary.Append(";selectionDiagnostic=").Append(CompactDiagnostic(LastDiagnostic, 96));
            }

            summary.Append(";candidateEvaluations=[");
            int evaluationCount = Math.Min(_candidateEvaluations.Count, MaximumDiagnosticCandidates);
            for (int index = 0; index < evaluationCount; index++)
            {
                if (index > 0)
                {
                    summary.Append(" | ");
                }

                CandidateEvaluationDiagnostic evaluation = _candidateEvaluations[index];
                summary.Append(evaluation.Candidate != null
                        ? evaluation.Candidate.ObjectEntryId.StableText
                        : "<invalid>")
                    .Append(':').Append(evaluation.State);
                if (!float.IsNaN(evaluation.SurfaceDistanceMeters))
                {
                    summary.Append(",surfaceDistanceMeters=")
                        .Append(FormatMeters(evaluation.SurfaceDistanceMeters))
                        .Append(",surfaceHeightDeltaMeters=")
                        .Append(FormatMeters(evaluation.VerticalOffsetMeters))
                        .Append(",horizontalFacingAlignment=")
                        .Append(FormatMeters(evaluation.HorizontalFacingAlignment))
                        .Append(",availableActionCount=").Append(evaluation.AvailableActionCount);
                }

                if (evaluation.Candidate != null)
                {
                    summary.Append(",colliderCount=").Append(evaluation.Candidate.Colliders.Count);
                    if (CurrentSelection != null &&
                        evaluation.Candidate.Occurrence == CurrentSelection.Occurrence &&
                        evaluation.Candidate.ObjectEntryId == CurrentSelection.ObjectEntryId)
                    {
                        summary.Append(",selected=true");
                    }
                }

                if (!string.IsNullOrWhiteSpace(evaluation.Diagnostic))
                {
                    summary.Append(",reason=").Append(CompactDiagnostic(evaluation.Diagnostic, 96));
                }
            }

            if (_candidateEvaluations.Count > evaluationCount)
            {
                summary.Append(" | ...+")
                    .Append(_candidateEvaluations.Count - evaluationCount)
                    .Append(" candidates");
            }

            return summary.Append(']').ToString();
        }

        private void SetSelection(
            PegaPlayerObjectEntryCandidate selected,
            IReadOnlyList<PegaObjectInteractionAction> availableActions)
        {
            PegaPlayerObjectEntryCandidate previous = CurrentSelection;
            bool same = previous != null && selected != null &&
                        previous.Occurrence == selected.Occurrence &&
                        previous.ObjectEntryId == selected.ObjectEntryId;
            CurrentSelection = selected;
            _availableActions = availableActions ?? Array.Empty<PegaObjectInteractionAction>();
            if (!same && (previous != null || selected != null))
            {
                SelectionChanged?.Invoke(previous, selected);
            }
        }

        private bool TryGetNearestUnobstructedSurfaceSample(
            PegaPlayerObjectEntryCandidate candidate,
            Vector3 origin,
            out Vector3 closestVisiblePoint,
            out float visibleDistanceMeters)
        {
            closestVisiblePoint = default;
            visibleDistanceMeters = float.PositiveInfinity;
            IReadOnlyList<Collider> colliders = candidate.Colliders;
            for (int index = 0; index < colliders.Count; index++)
            {
                ConsiderColliderSamples(
                    candidate,
                    colliders[index],
                    origin,
                    ref closestVisiblePoint,
                    ref visibleDistanceMeters);
            }

            return !float.IsPositiveInfinity(visibleDistanceMeters);
        }

        private void ConsiderColliderSamples(
            PegaPlayerObjectEntryCandidate candidate,
            Collider candidateCollider,
            Vector3 origin,
            ref Vector3 closestVisiblePoint,
            ref float visibleDistanceMeters)
        {
            if (candidateCollider == null || !candidateCollider.enabled || candidateCollider.isTrigger ||
                !candidateCollider.gameObject.activeInHierarchy)
            {
                return;
            }

            Vector3 nearestSurfacePoint = candidateCollider.ClosestPoint(origin);
            float nearestSurfaceDistance = Vector3.Distance(origin, nearestSurfacePoint);
            if (nearestSurfaceDistance < visibleDistanceMeters &&
                IsSampleUnobstructed(candidate, origin, nearestSurfacePoint))
            {
                closestVisiblePoint = nearestSurfacePoint;
                visibleDistanceMeters = nearestSurfaceDistance;
                return;
            }

            Bounds bounds = candidateCollider.bounds;
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents + Vector3.one * 0.02f;
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center + Vector3.right * extents.x),
                ref closestVisiblePoint, ref visibleDistanceMeters);
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center - Vector3.right * extents.x),
                ref closestVisiblePoint, ref visibleDistanceMeters);
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center + Vector3.up * extents.y),
                ref closestVisiblePoint, ref visibleDistanceMeters);
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center - Vector3.up * extents.y),
                ref closestVisiblePoint, ref visibleDistanceMeters);
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center + Vector3.forward * extents.z),
                ref closestVisiblePoint, ref visibleDistanceMeters);
            ConsiderVisibleSample(candidate, origin,
                candidateCollider.ClosestPoint(center - Vector3.forward * extents.z),
                ref closestVisiblePoint, ref visibleDistanceMeters);
        }

        private void ConsiderVisibleSample(
            PegaPlayerObjectEntryCandidate candidate,
            Vector3 origin,
            Vector3 sample,
            ref Vector3 closestVisiblePoint,
            ref float visibleDistanceMeters)
        {
            float distanceMeters = Vector3.Distance(origin, sample);
            if (distanceMeters >= visibleDistanceMeters ||
                !IsSampleUnobstructed(candidate, origin, sample))
            {
                return;
            }

            closestVisiblePoint = sample;
            visibleDistanceMeters = distanceMeters;
        }

        private bool IsSampleUnobstructed(
            PegaPlayerObjectEntryCandidate candidate,
            Vector3 origin,
            Vector3 sample)
        {
            Vector3 toSample = sample - origin;
            float distance = toSample.magnitude;
            if (distance <= 0.001f)
            {
                return true;
            }

            Vector3 direction = toSample / distance;
            if (!TryGetAllRaycastHits(origin, direction, distance + 0.01f, out int hitCount))
            {
                LastDiagnostic = "Visibility ray reached its maximum non-alloc buffer; this candidate is treated as obstructed.";
                return false;
            }

            float blockerDistance = distance - 0.02f;
            for (int index = 0; index < hitCount; index++)
            {
                Collider hitCollider = _raycastBuffer[index].collider;
                if (hitCollider == null || IsUnderActor(hitCollider) || IsUnderOccurrence(hitCollider, candidate.Occurrence))
                {
                    continue;
                }

                if (_raycastBuffer[index].distance < blockerDistance)
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryGetAllRaycastHits(
            Vector3 origin,
            Vector3 direction,
            float distance,
            out int hitCount)
        {
            while (true)
            {
                hitCount = Physics.RaycastNonAlloc(
                    origin,
                    direction,
                    _raycastBuffer,
                    distance,
                    obstructionLayers,
                    QueryTriggerInteraction.Ignore);
                if (hitCount < _raycastBuffer.Length)
                {
                    return true;
                }

                if (_raycastBuffer.Length >= MaximumRaycastBufferSize)
                {
                    return false;
                }

                int newSize = Mathf.Min(_raycastBuffer.Length * 2, MaximumRaycastBufferSize);
                Array.Resize(ref _raycastBuffer, newSize);
            }
        }

        private bool IsUnderActor(Collider collider) =>
            collider.transform == transform || collider.transform.IsChildOf(transform);

        private static bool IsUnderOccurrence(Collider collider, GameObject occurrence)
        {
            ObjectEntryDeclaration declaration = collider.GetComponentInParent<ObjectEntryDeclaration>(true);
            return declaration != null && declaration.gameObject == occurrence;
        }

        private void OnDisable() => SetSelection(null, Array.Empty<PegaObjectInteractionAction>());

        private void OnValidate()
        {
            selectionReachMeters = PositiveFiniteOrDefault(selectionReachMeters, 2.25f);
            closeTieToleranceMeters = NonNegativeFiniteOrDefault(closeTieToleranceMeters, 0.05f);
        }

        private static float PositiveFiniteOrDefault(float value, float fallback) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : fallback;

        private static float NonNegativeFiniteOrDefault(float value, float fallback) =>
            value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : fallback;

        private static string FormatMeters(float value) =>
            float.IsNaN(value) || float.IsInfinity(value)
                ? "n/a"
                : value.ToString("0.00", CultureInfo.InvariantCulture);

        private static string CompactDiagnostic(string value, int maximumLength)
        {
            string compact = (value ?? string.Empty).Replace(';', ',').Replace('|', '/');
            return compact.Length <= maximumLength
                ? compact
                : compact.Substring(0, maximumLength) + "...";
        }
    }
}
