using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using PEGA.Interactions.Core;
using PEGA.Interactions.Runtime;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using UnityEngine;

namespace PEGA.Interactions.Runtime.ObjectEntry
{
    /// <summary>Transfers one available physical Object Entry into the requesting Actor inventory.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PegaObjectEntryPhysicalItem))]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Actions/Pick Up")]
    public sealed class PegaObjectEntryPickUpAction : PegaObjectInteractionAction
    {
        private const string LogCategory = "PEGA.Gameplay.ObjectInteraction";

        [SerializeField, Min(0f)]
        [Tooltip("Maximum 3D distance from the Actor interaction origin to the item's physical surface (m).")]
        private float interactionRangeMeters = 1.25f;

        [SerializeField, Min(0f)]
        [Tooltip("Continuous gameplay time required before transferring the item (s).")]
        private float executionDurationSeconds = 0.25f;

        private double _startedAtTimeSeconds;
        private PegaActorPhysicalInventory _reservedInventory;
        private PegaObjectEntryPhysicalItem _reservedItem;
        private ScopedLogger _log;
        private bool _hasLoggedPausedGameClock;

        public override string DisplayName => "Pick Up";

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaObjectEntryPickUpAction>(
                LogCategory,
                gameObject.name);
        }

        protected override bool CanExecute(
            PegaObjectInteractionRequest request,
            out string diagnostic)
        {
            if (!TryGetRequirements(request, out PegaActorPhysicalInventory inventory,
                    out PegaObjectEntryPhysicalItem item, out diagnostic) ||
                !TryBuildConfiguration(out diagnostic))
            {
                return false;
            }

            if (!CanActorContinueInteracting(request.ActorRoot, out diagnostic))
            {
                return false;
            }

            if (!item.IsAvailableOnGround || inventory.Contains(request.ObjectEntryId) ||
                !inventory.HasFreeCapacity)
            {
                diagnostic = "The item is unavailable, already carried, or the Actor's inventory is full.";
                return false;
            }

            return IsWithinRange(request.ActorRoot, request.TargetRoot, interactionRangeMeters, out diagnostic);
        }

        protected override bool BeginExecution(
            PegaObjectInteractionRequest request,
            long executionId,
            out string diagnostic)
        {
            _reservedInventory = null;
            _reservedItem = null;
            if (!TryGetRequirements(request, out PegaActorPhysicalInventory inventory,
                    out PegaObjectEntryPhysicalItem item, out diagnostic))
            {
                return false;
            }

            if (!inventory.TryReserveSlot(request, item, this, executionId, out diagnostic))
            {
                return false;
            }

            if (!item.TryReserve(this, executionId))
            {
                inventory.ReleaseSlotReservation(this, executionId);
                diagnostic = "Another interaction reserved this physical Object Entry before Pick Up could start.";
                return false;
            }

            _reservedInventory = inventory;
            _reservedItem = item;
            _startedAtTimeSeconds = Time.timeAsDouble;
            _hasLoggedPausedGameClock = false;
            _log?.Info(
                "Pick Up execution started after reserving the item and inventory slot.",
                LogFields.Field("participant", request.Participant),
                LogFields.Field("actorId", request.ActorId.StableText),
                LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                LogFields.Field("executionId", executionId),
                LogFields.Field("executionDurationSeconds", executionDurationSeconds),
                LogFields.Field("interactionRangeMeters", interactionRangeMeters),
                LogFields.Field("timeScaleAtStart", Time.timeScale));
            diagnostic = string.Empty;
            return true;
        }

        protected override void TickExecution(
            PegaObjectInteractionRequest request,
            long executionId)
        {
            string diagnostic = string.Empty;
            if (_reservedInventory == null || _reservedItem == null ||
                _reservedInventory.gameObject != request.ActorRoot ||
                _reservedItem.gameObject != request.TargetRoot ||
                !CanActorContinueInteracting(request.ActorRoot, out diagnostic) ||
                !_reservedInventory.CanAcceptReserved(
                    request,
                    _reservedItem,
                    this,
                    executionId,
                    out diagnostic) ||
                !IsWithinRange(
                    request.ActorRoot,
                    request.TargetRoot,
                    interactionRangeMeters,
                    out diagnostic))
            {
                CompleteExecution(
                    executionId,
                    PegaObjectInteractionExecutionStatus.Failed,
                    string.IsNullOrWhiteSpace(diagnostic)
                        ? "Actor state, item state, capacity, authority or range changed before Pick Up committed."
                        : diagnostic);
                return;
            }

            double elapsedGameTimeSeconds = Time.timeAsDouble - _startedAtTimeSeconds;
            if (elapsedGameTimeSeconds < executionDurationSeconds)
            {
                if (Time.timeScale <= 0f && !_hasLoggedPausedGameClock)
                {
                    _log?.Warning(
                        "Pick Up is waiting because Unity gameplay time is paused.",
                        LogFields.Field("participant", request.Participant),
                        LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                        LogFields.Field("executionId", executionId),
                        LogFields.Field("elapsedGameTimeSeconds", elapsedGameTimeSeconds),
                        LogFields.Field("remainingGameTimeSeconds",
                            executionDurationSeconds - elapsedGameTimeSeconds),
                        LogFields.Field("timeScale", Time.timeScale));
                    _hasLoggedPausedGameClock = true;
                }
                else if (Time.timeScale > 0f && _hasLoggedPausedGameClock)
                {
                    _log?.Info(
                        "Pick Up resumed after Unity gameplay time started advancing.",
                        LogFields.Field("participant", request.Participant),
                        LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                        LogFields.Field("executionId", executionId),
                        LogFields.Field("elapsedGameTimeSeconds", elapsedGameTimeSeconds),
                        LogFields.Field("timeScale", Time.timeScale));
                    _hasLoggedPausedGameClock = false;
                }

                return;
            }

            if (!_reservedInventory.TryAcceptReserved(
                    request,
                    _reservedItem,
                    this,
                    executionId,
                    out diagnostic))
            {
                CompleteExecution(executionId, PegaObjectInteractionExecutionStatus.Failed, diagnostic);
                return;
            }

            CompleteExecution(
                executionId,
                PegaObjectInteractionExecutionStatus.Succeeded,
                "Pick Up transferred this Object Entry to the Actor's physical inventory.");
        }

        protected override void OnExecutionCompleted(
            PegaObjectInteractionRequest request,
            long executionId,
            PegaObjectInteractionExecutionStatus status,
            string diagnostic)
        {
            bool executionStarted = _reservedInventory != null;
            double elapsedGameTimeSeconds = executionStarted
                ? Time.timeAsDouble - _startedAtTimeSeconds
                : -1d;
            if (status != PegaObjectInteractionExecutionStatus.Succeeded)
            {
                _reservedItem?.ReleaseReservation(this, executionId);
                _reservedInventory?.ReleaseSlotReservation(this, executionId);
                _log?.Warning(
                    "Pick Up execution ended without transferring the Object Entry.",
                    LogFields.Field("participant", request.Participant),
                    LogFields.Field("actorId", request.ActorId.StableText),
                    LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                    LogFields.Field("executionId", executionId),
                    LogFields.Field("status", status),
                    LogFields.Field("executionStarted", executionStarted),
                    LogFields.Field("elapsedGameTimeSeconds", elapsedGameTimeSeconds),
                    LogFields.Field("executionDurationSeconds", executionDurationSeconds),
                    LogFields.Field("timeScale", Time.timeScale),
                    LogFields.Field("diagnostic", diagnostic));
            }
            else
            {
                _log ??= PegaLogging.CreateScopedLogger<PegaObjectEntryPickUpAction>(
                    LogCategory,
                    gameObject.name);
                _log.Info(
                    "Pick Up transferred a physical Object Entry to an Actor inventory.",
                    LogFields.Field("participant", request.Participant),
                    LogFields.Field("actorId", request.ActorId.StableText),
                    LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                    LogFields.Field("executionId", executionId),
                    LogFields.Field("elapsedGameTimeSeconds", elapsedGameTimeSeconds),
                    LogFields.Field("executionDurationSeconds", executionDurationSeconds),
                    LogFields.Field("timeScale", Time.timeScale));
            }

            _hasLoggedPausedGameClock = false;
            _reservedInventory = null;
            _reservedItem = null;
        }

        private bool TryBuildConfiguration(out string diagnostic)
        {
            if (!IsNonNegativeFinite(interactionRangeMeters) ||
                !IsNonNegativeFinite(executionDurationSeconds))
            {
                diagnostic = "Pick Up requires finite, non-negative interaction range and duration values.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        private static bool TryGetRequirements(
            PegaObjectInteractionRequest request,
            out PegaActorPhysicalInventory inventory,
            out PegaObjectEntryPhysicalItem item,
            out string diagnostic)
        {
            inventory = request.ActorRoot != null
                ? request.ActorRoot.GetComponent<PegaActorPhysicalInventory>()
                : null;
            item = request.TargetRoot != null
                ? request.TargetRoot.GetComponent<PegaObjectEntryPhysicalItem>()
                : null;
            if (!request.IsValid || inventory == null || inventory.gameObject != request.ActorRoot ||
                item == null || item.gameObject != request.TargetRoot ||
                !item.TryGetObjectEntryId(out Immersive.Framework.ObjectEntry.ObjectEntryId itemId) ||
                itemId != request.ObjectEntryId)
            {
                diagnostic = "Pick Up requires the requesting Actor inventory and physical item on the exact Framework roots.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        private static bool IsWithinRange(
            GameObject actorRoot,
            GameObject targetRoot,
            float maximumDistanceMeters,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            if (actorRoot == null || targetRoot == null || !IsNonNegativeFinite(maximumDistanceMeters))
            {
                diagnostic = "Pick Up requires live Actor and target roots and a finite range.";
                return false;
            }

            CharacterController controller = actorRoot.GetComponent<CharacterController>();
            Vector3 origin = controller != null
                ? controller.transform.TransformPoint(controller.center)
                : actorRoot.transform.position;
            Collider[] colliders = targetRoot.GetComponentsInChildren<Collider>();
            float maximumSqrDistance = maximumDistanceMeters * maximumDistanceMeters;
            float nearestSqrDistance = float.PositiveInfinity;
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider targetCollider = colliders[index];
                if (targetCollider == null || !targetCollider.enabled || targetCollider.isTrigger ||
                    !targetCollider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 closestPoint = targetCollider.ClosestPoint(origin);
                nearestSqrDistance = Mathf.Min(nearestSqrDistance, (closestPoint - origin).sqrMagnitude);
            }

            if (nearestSqrDistance > maximumSqrDistance)
            {
                diagnostic = "The Actor is outside the configured 3D Pick Up surface range.";
                return false;
            }

            return true;
        }

        private static bool CanActorContinueInteracting(GameObject actorRoot, out string diagnostic)
        {
            if (actorRoot == null)
            {
                diagnostic = "The Actor is no longer available to continue this interaction.";
                return false;
            }

            PegaActorCombatState combatState = actorRoot.GetComponent<PegaActorCombatState>();
            if (combatState != null && (!combatState.isActiveAndEnabled || !combatState.CanInteract))
            {
                diagnostic = "The Actor's current physical state does not allow object interactions.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        private void OnValidate()
        {
            interactionRangeMeters = IsNonNegativeFinite(interactionRangeMeters)
                ? interactionRangeMeters
                : 1.25f;
            executionDurationSeconds = IsNonNegativeFinite(executionDurationSeconds)
                ? executionDurationSeconds
                : 1f;
        }

        private static bool IsNonNegativeFinite(float value) =>
            value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
