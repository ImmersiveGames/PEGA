using System.Collections.Generic;
using Immersive.Framework.ObjectEntry;
using PEGA.Diagnostics;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using UnityEngine;

namespace PEGA.Player.Perception
{
    /// <summary>Discovers recognized Object Entries in a native, Actor-oriented 3D overlap volume.</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("PEGA/Player/Perception/Object Entry Discovery")]
    public sealed class PegaPlayerObjectEntryDiscoverySource : MonoBehaviour
    {
        private const int InitialColliderBufferSize = 32;
        private const int MaximumColliderBufferSize = 2048;
        private const string LogCategory = "PEGA.Gameplay.ObjectInteraction.Discovery";

        private sealed class CandidateBuilder
        {
            public GameObject Occurrence;
            public ObjectEntryId ObjectEntryId;
            public readonly List<Collider> Colliders = new List<Collider>();
        }

        [SerializeField, Min(0.1f)]
        [Tooltip("Forward extent of the Actor-oriented discovery box from its rear face (m).")]
        private float forwardDepthMeters = 2.5f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Half-width of the discovery box to either side of the Actor facing (m).")]
        private float lateralHalfWidthMeters = 0.8f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Vertical discovery reach above the CharacterController interaction origin (m).")]
        private float verticalReachAboveMeters = 1.5f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Vertical discovery reach below the CharacterController interaction origin (m).")]
        private float verticalReachBelowMeters = 1.5f;

        [SerializeField]
        [Tooltip("Physics layers that can contain physical Object Entry colliders.")]
        private LayerMask candidateLayers = ~0;

        [SerializeField]
        [Tooltip("Whether trigger colliders can contribute physical Object Entry candidates.")]
        private QueryTriggerInteraction triggerPolicy = QueryTriggerInteraction.Ignore;

        [SerializeField]
        [Tooltip("Show discovery geometry in the Scene View when this Actor is not selected.")]
        private bool showGeometryWhenUnselected;

        private CharacterController _characterController;
        private ObjectEntryOccurrenceQueryBinding _queryBinding;
        private IObjectEntryRecognitionQuery _recognitionQuery;
        private Collider[] _colliderBuffer = new Collider[InitialColliderBufferSize];
        private readonly Dictionary<GameObject, CandidateBuilder> _candidateBuilders =
            new Dictionary<GameObject, CandidateBuilder>();
        private readonly Dictionary<string, GameObject> _firstOccurrenceByIdentity =
            new Dictionary<string, GameObject>(System.StringComparer.Ordinal);
        private readonly HashSet<string> _ambiguousStableIdentities =
            new HashSet<string>(System.StringComparer.Ordinal);
        private readonly List<PegaPlayerObjectEntryCandidate> _candidates =
            new List<PegaPlayerObjectEntryCandidate>();
        private IReadOnlyList<PegaPlayerObjectEntryCandidate> _candidateView;
        private ScopedLogger _log;
        private bool _hasLoggedSaturatedBuffer;

        public float ForwardDepthMeters => forwardDepthMeters;
        public float LateralHalfWidthMeters => lateralHalfWidthMeters;
        public float VerticalReachAboveMeters => verticalReachAboveMeters;
        public float VerticalReachBelowMeters => verticalReachBelowMeters;
        public LayerMask CandidateLayers => candidateLayers;
        public QueryTriggerInteraction TriggerPolicy => triggerPolicy;
        public bool ShowGeometryWhenUnselected => showGeometryWhenUnselected;
        public bool IsSnapshotComplete { get; private set; }
        public string LastDiagnostic { get; private set; } = string.Empty;
        public int RejectedRecognitionCount { get; private set; }
        public int LastOverlapColliderCount { get; private set; }
        public IReadOnlyList<PegaPlayerObjectEntryCandidate> Candidates =>
            _candidateView ?? (_candidateView = _candidates.AsReadOnly());

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _log = PegaLogging.CreateScopedLogger<PegaPlayerObjectEntryDiscoverySource>(
                LogCategory,
                gameObject.name);
        }

        private void Update() => RefreshSnapshot();

        public bool TryBindRecognitionQuery(
            ObjectEntryOccurrenceQueryBinding binding,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            if (binding == null || !binding.isActiveAndEnabled ||
                !(binding is IObjectEntryRecognitionQuery recognitionQuery))
            {
                diagnostic = "Object Entry discovery requires an active Framework recognition query binding.";
                return false;
            }

            if (_queryBinding != null && _queryBinding != binding)
            {
                diagnostic = "A different Route recognition query is already bound to this Player discovery source.";
                return false;
            }

            _queryBinding = binding;
            _recognitionQuery = recognitionQuery;
            LastDiagnostic = string.Empty;
            return true;
        }

        public void UnbindRecognitionQuery(ObjectEntryOccurrenceQueryBinding binding)
        {
            if (binding == null || _queryBinding != binding)
            {
                return;
            }

            _queryBinding = null;
            _recognitionQuery = null;
            ClearSnapshot("The Route Object Entry recognition query is no longer bound.");
        }

        public Vector3 GetInteractionOriginWorld()
        {
            CharacterController controller = _characterController != null
                ? _characterController
                : GetComponent<CharacterController>();
            return controller != null
                ? controller.transform.TransformPoint(controller.center)
                : transform.position;
        }

        public Vector3 GetHorizontalFacing()
        {
            Vector3 facing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            return facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector3.forward;
        }

        public void GetDiscoveryBox(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
        {
            Vector3 facing = GetHorizontalFacing();
            rotation = Quaternion.LookRotation(facing, Vector3.up);
            halfExtents = new Vector3(
                lateralHalfWidthMeters,
                (verticalReachAboveMeters + verticalReachBelowMeters) * 0.5f,
                forwardDepthMeters * 0.5f);
            center = GetInteractionOriginWorld() +
                     facing * (forwardDepthMeters * 0.5f) +
                     Vector3.up * ((verticalReachAboveMeters - verticalReachBelowMeters) * 0.5f);
        }

        public bool ContainsRecognizedOccurrence(GameObject occurrence, ObjectEntryId objectEntryId)
        {
            if (!IsSnapshotComplete || occurrence == null || !objectEntryId.IsValid)
            {
                return false;
            }

            for (int index = 0; index < _candidates.Count; index++)
            {
                PegaPlayerObjectEntryCandidate candidate = _candidates[index];
                if (candidate.Occurrence == occurrence && candidate.ObjectEntryId == objectEntryId)
                {
                    return true;
                }
            }

            return false;
        }

        public bool RefreshSnapshot()
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy ||
                _queryBinding == null || !_queryBinding.isActiveAndEnabled || _recognitionQuery == null)
            {
                ClearSnapshot("The Player discovery source has no live Route recognition query.");
                return false;
            }

            if (!TryGetAllOverlaps(out int overlapCount))
            {
                ClearSnapshot(LastDiagnostic);
                if (!_hasLoggedSaturatedBuffer)
                {
                    _log?.Warning(
                        "Object Entry discovery could not acquire a complete Physics overlap result.",
                        LogFields.Field("diagnostic", LastDiagnostic),
                        LogFields.Field("maximumColliderBufferSize", MaximumColliderBufferSize));
                    _hasLoggedSaturatedBuffer = true;
                }

                return false;
            }

            _hasLoggedSaturatedBuffer = false;
            LastOverlapColliderCount = overlapCount;
            _candidateBuilders.Clear();
            _firstOccurrenceByIdentity.Clear();
            _ambiguousStableIdentities.Clear();
            _candidates.Clear();
            RejectedRecognitionCount = 0;
            LastDiagnostic = string.Empty;

            for (int index = 0; index < overlapCount; index++)
            {
                Collider candidateCollider = _colliderBuffer[index];
                if (candidateCollider == null || !candidateCollider.enabled ||
                    !candidateCollider.gameObject.activeInHierarchy ||
                    candidateCollider.transform == transform || candidateCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                ObjectEntryRecognitionResult result = _recognitionQuery.Recognize(candidateCollider);
                if (!result.Succeeded || result.Occurrence == null || !result.ObjectEntryId.IsValid)
                {
                    RejectedRecognitionCount++;
                    LastDiagnostic = string.IsNullOrWhiteSpace(result.Diagnostic)
                        ? $"Recognition rejected the Collider with status {result.Status}."
                        : result.Diagnostic;
                    continue;
                }

                GameObject occurrence = result.Occurrence;
                if (!occurrence.activeInHierarchy ||
                    !occurrence.TryGetComponent(out ObjectEntryDeclaration declaration) ||
                    !declaration.TryGetObjectEntryId(out ObjectEntryId declaredId) ||
                    declaredId != result.ObjectEntryId)
                {
                    RejectedRecognitionCount++;
                    LastDiagnostic = "Recognition did not resolve to the exact active Object Entry declaration root.";
                    continue;
                }

                if (!_candidateBuilders.TryGetValue(occurrence, out CandidateBuilder builder))
                {
                    builder = new CandidateBuilder
                    {
                        Occurrence = occurrence,
                        ObjectEntryId = result.ObjectEntryId
                    };
                    _candidateBuilders.Add(occurrence, builder);

                    string stableIdentity = result.ObjectEntryId.StableText;
                    if (_firstOccurrenceByIdentity.TryGetValue(stableIdentity, out GameObject firstOccurrence) &&
                        firstOccurrence != occurrence)
                    {
                        _ambiguousStableIdentities.Add(stableIdentity);
                        RejectedRecognitionCount++;
                        LastDiagnostic = "More than one physical occurrence resolved to the same stable Object Entry identity in this snapshot.";
                    }
                    else
                    {
                        _firstOccurrenceByIdentity[stableIdentity] = occurrence;
                    }
                }
                else if (builder.ObjectEntryId != result.ObjectEntryId)
                {
                    RejectedRecognitionCount++;
                    LastDiagnostic = "Colliders under one recognized Object Entry root resolved to conflicting stable identities.";
                    continue;
                }

                if (!builder.Colliders.Contains(candidateCollider))
                {
                    builder.Colliders.Add(candidateCollider);
                }
            }

            foreach (CandidateBuilder builder in _candidateBuilders.Values)
            {
                if (_ambiguousStableIdentities.Contains(builder.ObjectEntryId.StableText))
                {
                    continue;
                }

                _candidates.Add(new PegaPlayerObjectEntryCandidate(
                    builder.Occurrence,
                    builder.ObjectEntryId,
                    builder.Colliders));
            }

            _candidateView = null;
            IsSnapshotComplete = true;
            return true;
        }

        private bool TryGetAllOverlaps(out int overlapCount)
        {
            GetDiscoveryBox(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation);
            while (true)
            {
                overlapCount = Physics.OverlapBoxNonAlloc(
                    center,
                    halfExtents,
                    _colliderBuffer,
                    rotation,
                    candidateLayers,
                    triggerPolicy);
                if (overlapCount < _colliderBuffer.Length)
                {
                    return true;
                }

                if (_colliderBuffer.Length >= MaximumColliderBufferSize)
                {
                    LastDiagnostic = "The Object Entry discovery volume exceeded its maximum non-alloc Collider buffer; selection is suspended to avoid using an incomplete set.";
                    return false;
                }

                int newSize = Mathf.Min(_colliderBuffer.Length * 2, MaximumColliderBufferSize);
                System.Array.Resize(ref _colliderBuffer, newSize);
            }
        }

        private void ClearSnapshot(string diagnostic)
        {
            _candidateBuilders.Clear();
            _firstOccurrenceByIdentity.Clear();
            _ambiguousStableIdentities.Clear();
            _candidates.Clear();
            _candidateView = null;
            RejectedRecognitionCount = 0;
            LastOverlapColliderCount = 0;
            IsSnapshotComplete = false;
            LastDiagnostic = diagnostic ?? string.Empty;
        }

        private void OnValidate()
        {
            forwardDepthMeters = PositiveFiniteOrDefault(forwardDepthMeters, 2.5f);
            lateralHalfWidthMeters = PositiveFiniteOrDefault(lateralHalfWidthMeters, 0.8f);
            verticalReachAboveMeters = PositiveFiniteOrDefault(verticalReachAboveMeters, 1.5f);
            verticalReachBelowMeters = PositiveFiniteOrDefault(verticalReachBelowMeters, 1.5f);
        }

        private static float PositiveFiniteOrDefault(float value, float fallback) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : fallback;
    }
}
