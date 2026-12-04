using System.Collections.Generic;
using Immersive.Framework.ObjectEntry;
using PEGA.Interactions.Core;
using UnityEngine;

namespace PEGA.Interactions.Runtime.ObjectEntry
{
    /// <summary>Physical state for an Object Entry that can be carried by an Actor.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectEntryDeclaration), typeof(Rigidbody))]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Physical Item")]
    public sealed class PegaObjectEntryPhysicalItem : MonoBehaviour
    {
        private ObjectEntryDeclaration _declaration;
        private Rigidbody _rigidbody;
        private Collider[] _possessedColliders;
        private bool[] _colliderEnabledBeforePossession;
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
            _rigidbody = GetComponent<Rigidbody>();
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

            _rigidbody = _rigidbody != null ? _rigidbody : GetComponent<Rigidbody>();
            if (_rigidbody == null)
            {
                return false;
            }

            _availableOnGround = false;
            _reservationOwner = null;
            _reservationId = 0;

            List<Collider> ownedColliders = new List<Collider>();
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider itemCollider = colliders[index];
                ObjectEntryDeclaration nearestDeclaration = itemCollider != null
                    ? itemCollider.GetComponentInParent<ObjectEntryDeclaration>(true)
                    : null;
                if (itemCollider != null && nearestDeclaration == _declaration)
                {
                    ownedColliders.Add(itemCollider);
                }
            }

            _possessedColliders = ownedColliders.ToArray();
            _colliderEnabledBeforePossession = new bool[_possessedColliders.Length];
            for (int index = 0; index < _possessedColliders.Length; index++)
            {
                Collider itemCollider = _possessedColliders[index];
                _colliderEnabledBeforePossession[index] = itemCollider.enabled;
                itemCollider.enabled = false;
            }

            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;
            return true;
        }

        internal bool TryDropFromInventory(Vector3 linearVelocity, Vector3 angularVelocity)
        {
            if (_availableOnGround || _reservationOwner != null)
            {
                return false;
            }

            _rigidbody = _rigidbody != null ? _rigidbody : GetComponent<Rigidbody>();
            if (_rigidbody == null)
            {
                return false;
            }

            if (_possessedColliders != null && _colliderEnabledBeforePossession != null)
            {
                int count = Mathf.Min(_possessedColliders.Length, _colliderEnabledBeforePossession.Length);
                for (int index = 0; index < count; index++)
                {
                    Collider itemCollider = _possessedColliders[index];
                    if (itemCollider != null)
                    {
                        itemCollider.enabled = _colliderEnabledBeforePossession[index];
                    }
                }
            }

            _possessedColliders = null;
            _colliderEnabledBeforePossession = null;

            _rigidbody.isKinematic = false;
            _rigidbody.useGravity = true;
            _rigidbody.linearVelocity = linearVelocity;
            _rigidbody.angularVelocity = angularVelocity;
            _rigidbody.WakeUp();
            _availableOnGround = true;
            return true;
        }
    }
}
