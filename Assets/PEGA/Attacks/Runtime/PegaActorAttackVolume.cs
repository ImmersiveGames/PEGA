using UnityEngine;

namespace PEGA.Attacks.Runtime
{
    /// <summary>
    /// Marks the BoxCollider whose geometry defines this Actor's outgoing attack volume.
    /// The attack mechanic owns activation timing and target resolution.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("PEGA/Combat/Actor/Attack Volume")]
    public sealed class PegaActorAttackVolume : MonoBehaviour
    {
        private BoxCollider _volumeCollider;

        public BoxCollider VolumeCollider
        {
            get
            {
                if (_volumeCollider == null)
                    _volumeCollider = GetComponent<BoxCollider>();

                return _volumeCollider;
            }
        }

        private void Reset()
        {
            _volumeCollider = GetComponent<BoxCollider>();
            if (_volumeCollider == null)
                return;

            _volumeCollider.isTrigger = true;
            _volumeCollider.enabled = false;
        }

        private void OnValidate()
        {
            _volumeCollider = GetComponent<BoxCollider>();
        }
    }
}