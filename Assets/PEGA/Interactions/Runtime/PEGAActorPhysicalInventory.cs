using System.Collections.Generic;
using Immersive.Framework.Actors;
using Immersive.Framework.ObjectEntry;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using PEGA.Interactions.Core;
using PEGA.Interactions.Runtime.ObjectEntry;
using UnityEngine;

namespace PEGA.Interactions.Runtime
{
    /// <summary>Owns physical items and capacity for one exact Actor occurrence.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorDeclaration))]
    [AddComponentMenu("PEGA/Actors/Physical Inventory")]
    public sealed class PegaActorPhysicalInventory : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.Inventory";

        private struct SlotReservation
        {
            public PegaObjectInteractionAction Action;
            public ObjectEntryId ObjectEntryId;
        }

        [SerializeField, Min(1)]
        [Tooltip("Maximum number of physical items carried by this Actor (items).")]
        private int capacity = 1;

        [SerializeField]
        [Tooltip("Actor-local position where carried physical items are displayed (m).")]
        private Vector3 carriedItemAnchorOffset = new Vector3(0f, 1.15f, 0f);

        [SerializeField, Min(0.05f)]
        [Tooltip("Spacing between displayed carried items (m).")]
        private float carriedItemSpacingMeters = 0.25f;

        [SerializeField, Min(0f)]
        [Tooltip("Upward launch speed when carried items are dropped by an impact (m/s).")]
        private float dropVerticalSpeedMetersPerSecond = 4f;

        [SerializeField, Min(0f)]
        [Tooltip("Horizontal launch speed used to spread dropped items around the Actor (m/s).")]
        private float dropHorizontalSpeedMetersPerSecond = 2.5f;

        [SerializeField, Min(0f)]
        [Tooltip("Angular speed applied to each dropped item's Rigidbody (degrees/s).")]
        private float dropSpinSpeedDegreesPerSecond = 720f;

        private readonly List<PegaObjectEntryPhysicalItem> _items =
            new List<PegaObjectEntryPhysicalItem>();
        private readonly Dictionary<long, SlotReservation> _slotReservations =
            new Dictionary<long, SlotReservation>();
        private IReadOnlyList<PegaObjectEntryPhysicalItem> _itemsView;
        private PegaActorCombatState _combatState;
        private ScopedLogger _log;

        public int Capacity => capacity;
        public int Count
        {
            get
            {
                PruneDestroyedItems();
                return _items.Count;
            }
        }

        public bool HasFreeCapacity =>
            TryValidateActor(out _) && Count + _slotReservations.Count < capacity;

        public IReadOnlyList<PegaObjectEntryPhysicalItem> Items
        {
            get
            {
                PruneDestroyedItems();
                _itemsView ??= _items.AsReadOnly();
                return _itemsView;
            }
        }

        private void OnEnable()
        {
            _combatState = GetComponent<PegaActorCombatState>();
            if (_combatState != null)
            {
                _combatState.ImpactReceived += HandleImpactReceived;
            }
        }

        private void OnDisable()
        {
            if (_combatState != null)
            {
                _combatState.ImpactReceived -= HandleImpactReceived;
                _combatState = null;
            }
        }

        private void HandleImpactReceived(
            PegaActorCombatState combatState,
            PegaActorCombatOutcome outcome)
        {
            if (combatState == null ||
                (outcome != PegaActorCombatOutcome.KnockbackOnly &&
                 outcome != PegaActorCombatOutcome.Incapacitated))
            {
                return;
            }

            DropAllItems(combatState.transform, outcome);
        }

        private void DropAllItems(Transform actorTransform, PegaActorCombatOutcome outcome)
        {
            PruneDestroyedItems();
            int itemCount = _items.Count;
            if (itemCount == 0)
            {
                return;
            }

            List<string> droppedItemIds = new List<string>(itemCount);
            List<string> droppedItemLaunchDetails = new List<string>(itemCount);
            bool inventoryChanged = false;
            for (int index = itemCount - 1; index >= 0; index--)
            {
                PegaObjectEntryPhysicalItem item = _items[index];
                if (item == null)
                {
                    _items.RemoveAt(index);
                    inventoryChanged = true;
                    continue;
                }

                Vector3 lateralDirection = GetDropDirection(actorTransform, index, itemCount);
                Vector3 launchVelocity =
                    Vector3.up * dropVerticalSpeedMetersPerSecond +
                    lateralDirection * dropHorizontalSpeedMetersPerSecond;
                Vector3 spinAxis = Vector3.Cross(Vector3.up, lateralDirection);
                if (spinAxis.sqrMagnitude <= 0.000001f)
                {
                    spinAxis = Vector3.right;
                }

                Vector3 angularVelocity =
                    spinAxis.normalized * (dropSpinSpeedDegreesPerSecond * Mathf.Deg2Rad);
                if (!item.TryDropFromInventory(launchVelocity, angularVelocity))
                {
                    continue;
                }

                droppedItemIds.Add(item.ObjectEntryId.ToString());
                string positionText = item.transform.position.ToString("F2");
                string velocityText = launchVelocity.ToString("F2");
                droppedItemLaunchDetails.Add($"{item.ObjectEntryId}@{positionText} velocity={velocityText}");
                _items.RemoveAt(index);
                inventoryChanged = true;
            }

            if (inventoryChanged)
            {
                _itemsView = null;
            }

            if (droppedItemIds.Count == 0)
            {
                return;
            }

            _log ??= PegaLogging.CreateScopedLogger<PegaActorPhysicalInventory>(
                LogCategory,
                gameObject.name);
            _log.Info(
                "Actor dropped carried physical items after a combat impact.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("outcome", outcome),
                LogFields.Field("droppedItemCount", droppedItemIds.Count),
                LogFields.Field("objectEntryIds", string.Join(", ", droppedItemIds)),
                LogFields.Field("dropPositionsAndVelocities", string.Join(" | ", droppedItemLaunchDetails)));
        }

        private static Vector3 GetDropDirection(Transform actorTransform, int itemIndex, int itemCount)
        {
            Vector3 forward = actorTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude <= 0.000001f)
            {
                forward = Vector3.forward;
            }

            float angleDegrees = 360f * itemIndex / itemCount;
            return Quaternion.AngleAxis(angleDegrees, Vector3.up) * forward.normalized;
        }

        private void LateUpdate()
        {
            PruneDestroyedItems();
            for (int index = 0; index < _items.Count; index++)
            {
                PegaObjectEntryPhysicalItem item = _items[index];
                if (item == null)
                {
                    continue;
                }

                Vector3 localOffset = carriedItemAnchorOffset + Vector3.right *
                    (index * carriedItemSpacingMeters);
                item.transform.position = transform.TransformPoint(localOffset);
            }
        }

        public bool Contains(ObjectEntryId objectEntryId)
        {
            PruneDestroyedItems();
            if (!objectEntryId.IsValid)
            {
                return false;
            }

            for (int index = 0; index < _items.Count; index++)
            {
                if (_items[index] != null && _items[index].ObjectEntryId == objectEntryId)
                {
                    return true;
                }
            }

            return false;
        }

        internal bool TryReserveSlot(
            PegaObjectInteractionRequest request,
            PegaObjectEntryPhysicalItem item,
            PegaObjectInteractionAction action,
            long executionId,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!TryValidateRequestAndItem(request, item, out ObjectEntryId objectEntryId, out diagnostic) ||
                action == null || executionId <= 0)
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "A valid interaction, physical item, action and execution ID are required to reserve inventory capacity.";
                }

                return false;
            }

            if (Contains(objectEntryId) || IsObjectEntryReserved(objectEntryId))
            {
                diagnostic = "This physical Object Entry is already carried or reserved by this Actor.";
                return false;
            }

            if (!item.IsAvailableOnGround)
            {
                diagnostic = "The physical Object Entry is no longer available on the ground.";
                return false;
            }

            if (Count + _slotReservations.Count >= capacity)
            {
                diagnostic = "The Actor's physical inventory has no unreserved item slot.";
                return false;
            }

            _slotReservations.Add(executionId, new SlotReservation
            {
                Action = action,
                ObjectEntryId = objectEntryId
            });
            return true;
        }

        internal bool CanAcceptReserved(
            PegaObjectInteractionRequest request,
            PegaObjectEntryPhysicalItem item,
            PegaObjectInteractionAction action,
            long executionId,
            out string diagnostic)
        {
            if (!TryValidateRequestAndItem(request, item, out ObjectEntryId objectEntryId, out diagnostic) ||
                !_slotReservations.TryGetValue(executionId, out SlotReservation reservation) ||
                reservation.Action != action || reservation.ObjectEntryId != objectEntryId ||
                !item.HasReservation(action, executionId))
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "The inventory capacity reservation or item reservation is no longer valid.";
                }

                return false;
            }

            if (Count + _slotReservations.Count > capacity)
            {
                diagnostic = "Inventory capacity changed before the physical item transfer could commit.";
                return false;
            }

            if (Contains(objectEntryId))
            {
                diagnostic = "This Object Entry is already present in the Actor's physical inventory.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        internal bool TryAcceptReserved(
            PegaObjectInteractionRequest request,
            PegaObjectEntryPhysicalItem item,
            PegaObjectInteractionAction action,
            long executionId,
            out string diagnostic)
        {
            if (!CanAcceptReserved(request, item, action, executionId, out diagnostic))
            {
                return false;
            }

            if (!item.CommitPossession(action, executionId))
            {
                diagnostic = "The item reservation changed before the inventory transfer could commit.";
                return false;
            }

            _slotReservations.Remove(executionId);
            _items.Add(item);
            diagnostic = string.Empty;
            return true;
        }

        internal void ReleaseSlotReservation(PegaObjectInteractionAction action, long executionId)
        {
            if (_slotReservations.TryGetValue(executionId, out SlotReservation reservation) &&
                reservation.Action == action)
            {
                _slotReservations.Remove(executionId);
            }
        }

        private bool TryValidateRequestAndItem(
            PegaObjectInteractionRequest request,
            PegaObjectEntryPhysicalItem item,
            out ObjectEntryId objectEntryId,
            out string diagnostic)
        {
            objectEntryId = default;
            diagnostic = string.Empty;
            if (!request.IsValid || request.ActorRoot != gameObject || request.TargetRoot == null ||
                item == null || item.gameObject != request.TargetRoot ||
                !request.TryValidateCurrentAuthority(out diagnostic) ||
                !item.TryGetObjectEntryId(out objectEntryId) || objectEntryId != request.ObjectEntryId ||
                !TryValidateActor(out diagnostic))
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "The inventory request must address this Actor and the exact physical Object Entry root.";
                }

                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        private bool IsObjectEntryReserved(ObjectEntryId objectEntryId)
        {
            foreach (SlotReservation reservation in _slotReservations.Values)
            {
                if (reservation.ObjectEntryId == objectEntryId)
                {
                    return true;
                }
            }

            return false;
        }

        private void PruneDestroyedItems()
        {
            bool changed = false;
            for (int index = _items.Count - 1; index >= 0; index--)
            {
                if (_items[index] == null)
                {
                    _items.RemoveAt(index);
                    changed = true;
                }
            }

            if (changed)
            {
                _itemsView = null;
            }
        }

        private bool TryValidateActor(out string diagnostic)
        {
            diagnostic = string.Empty;
            ActorDeclaration declaration = GetComponent<ActorDeclaration>();
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || declaration == null || capacity < 1 ||
                !IsFinite(carriedItemAnchorOffset) || !IsPositiveFinite(carriedItemSpacingMeters) ||
                !IsNonNegativeFinite(dropVerticalSpeedMetersPerSecond) ||
                !IsNonNegativeFinite(dropHorizontalSpeedMetersPerSecond) ||
                !IsNonNegativeFinite(dropSpinSpeedDegreesPerSecond))
            {
                diagnostic = "The Actor requires an active Framework identity and a valid physical inventory configuration.";
                return false;
            }

            try
            {
                if (!declaration.ActorId.IsValid)
                {
                    diagnostic = "The Actor's Framework ActorId is invalid.";
                    return false;
                }
            }
            catch (System.ArgumentException exception)
            {
                diagnostic = exception.Message;
                return false;
            }

            return true;
        }

        private void OnValidate()
        {
            capacity = Mathf.Max(1, capacity);
            carriedItemSpacingMeters = IsPositiveFinite(carriedItemSpacingMeters)
                ? carriedItemSpacingMeters
                : 0.25f;
            dropVerticalSpeedMetersPerSecond = IsNonNegativeFinite(dropVerticalSpeedMetersPerSecond)
                ? dropVerticalSpeedMetersPerSecond
                : 4f;
            dropHorizontalSpeedMetersPerSecond = IsNonNegativeFinite(dropHorizontalSpeedMetersPerSecond)
                ? dropHorizontalSpeedMetersPerSecond
                : 2.5f;
            dropSpinSpeedDegreesPerSecond = IsNonNegativeFinite(dropSpinSpeedDegreesPerSecond)
                ? dropSpinSpeedDegreesPerSecond
                : 720f;
        }

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsNonNegativeFinite(float value) => value >= 0f && IsFinite(value);

        private static bool IsPositiveFinite(float value) => value > 0f && IsFinite(value);
    }
}
