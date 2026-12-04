using System.Collections.Generic;
using Immersive.Framework.Actors;
using Immersive.Framework.ObjectEntry;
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

        private readonly List<PegaObjectEntryPhysicalItem> _items =
            new List<PegaObjectEntryPhysicalItem>();
        private readonly Dictionary<long, SlotReservation> _slotReservations =
            new Dictionary<long, SlotReservation>();
        private IReadOnlyList<PegaObjectEntryPhysicalItem> _itemsView;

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
                !IsFinite(carriedItemAnchorOffset) || !IsPositiveFinite(carriedItemSpacingMeters))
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
        }

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsPositiveFinite(float value) => value > 0f && IsFinite(value);
    }
}
