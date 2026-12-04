using System.Collections.Generic;
using Immersive.Framework.ObjectEntry;
using UnityEngine;

namespace PEGA.Player.Perception
{
    /// <summary>One recognized Object Entry occurrence found by the latest native Physics query.</summary>
    public sealed class PegaPlayerObjectEntryCandidate
    {
        private readonly Collider[] _colliders;

        internal PegaPlayerObjectEntryCandidate(
            GameObject occurrence,
            ObjectEntryId objectEntryId,
            List<Collider> colliders)
        {
            Occurrence = occurrence;
            ObjectEntryId = objectEntryId;
            _colliders = colliders.ToArray();
        }

        public GameObject Occurrence { get; }
        public ObjectEntryId ObjectEntryId { get; }
        public IReadOnlyList<Collider> Colliders => _colliders;

        public bool TryGetClosestSurfacePoint(Vector3 origin, out Vector3 point, out float distanceMeters)
        {
            point = default;
            distanceMeters = float.PositiveInfinity;
            if (Occurrence == null)
            {
                return false;
            }

            float nearestSqrDistance = float.PositiveInfinity;
            for (int index = 0; index < _colliders.Length; index++)
            {
                Collider candidateCollider = _colliders[index];
                if (candidateCollider == null || !candidateCollider.enabled || candidateCollider.isTrigger ||
                    !candidateCollider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 closestPoint = candidateCollider.ClosestPoint(origin);
                float sqrDistance = (closestPoint - origin).sqrMagnitude;
                if (sqrDistance < nearestSqrDistance)
                {
                    nearestSqrDistance = sqrDistance;
                    point = closestPoint;
                }
            }

            if (float.IsPositiveInfinity(nearestSqrDistance))
            {
                return false;
            }

            distanceMeters = Mathf.Sqrt(nearestSqrDistance);
            return true;
        }
    }
}
