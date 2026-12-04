using Immersive.Framework.ObjectEntry;
using PEGA.Interactions.Core;
using UnityEngine;

namespace PEGA.Interactions.Runtime.ObjectEntry
{
    /// <summary>Physical state for an Object Entry that can be carried by an Actor.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectEntryDeclaration))]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Physical Item")]
    public sealed class PegaObjectEntryPhysicalItem : MonoBehaviour
    {
        private ObjectEntryDeclaration _declaration;
        private bool _availableOnGround = true;
        private PegaObjectInteractionAction _reservationOwner;
        private long _reservationId;

        public bool IsAvailableOnGround =>
            _availableOnGround && _reservationOwner == null && isActiveAndEnabled && gameObject.activeInHierarchy;

        public bool IsReserved => _reservationOwner != null;

        public ObjectEntryId ObjectEntryId =>
            _declaration != null && _declaration.TryGetObjectEntryId(out ObjectEntryId id) ? id : default;

        private void Awake()
        {
            _declaration = GetComponent<ObjectEntryDeclaration>();
        }

        public bool TryGetObjectEntryId(out ObjectEntryId objectEntryId)
        {
            _declaration = _declaration != null ? _declaration : GetComponent<ObjectEntryDeclaration>();
            objectEntryId = default;
            return _declaration != null && _declaration.TryGetObjectEntryId(out objectEntryId);
        }

        internal bool TryReserve(PegaObjectInteractionAction action, long executionId)
        {
            if (action == null || executionId <= 0 || !IsAvailableOnGround || _reservationOwner != null)
            {
                return false;
            }

            _reservationOwner = action;
            _reservationId = executionId;
            return true;
        }

        internal bool HasReservation(PegaObjectInteractionAction action, long executionId) =>
            _availableOnGround && isActiveAndEnabled && gameObject.activeInHierarchy &&
            _reservationOwner == action && _reservationId == executionId;

        internal bool ReleaseReservation(PegaObjectInteractionAction action, long executionId)
        {
            if (executionId <= 0 || _reservationOwner != action || _reservationId != executionId)
            {
                return false;
            }

            _reservationOwner = null;
            _reservationId = 0;
            return true;
        }

        internal bool CommitPossession(PegaObjectInteractionAction action, long executionId)
        {
            if (!HasReservation(action, executionId))
            {
                return false;
            }

            _availableOnGround = false;
            _reservationOwner = null;
            _reservationId = 0;

            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider itemCollider = colliders[index];
                ObjectEntryDeclaration nearestDeclaration = itemCollider != null
                    ? itemCollider.GetComponentInParent<ObjectEntryDeclaration>(true)
                    : null;
                if (itemCollider != null && nearestDeclaration == _declaration)
                {
                    itemCollider.enabled = false;
                }
            }

            Rigidbody[] rigidbodies = GetComponentsInChildren<Rigidbody>(true);
            for (int index = 0; index < rigidbodies.Length; index++)
            {
                Rigidbody body = rigidbodies[index];
                if (body != null)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.isKinematic = true;
                    body.useGravity = false;
                }
            }

            return true;
        }
    }
}
