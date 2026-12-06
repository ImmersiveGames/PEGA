using UnityEngine;

namespace PEGA.Actors.Runtime
{
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Actors/Participation State")]
    public sealed class PegaActorParticipationState : MonoBehaviour
    {
        [System.NonSerialized]
        private bool _isCaptured;

        [System.NonSerialized]
        private bool _isInCustody;

        [System.NonSerialized]
        private bool _isBeingCarried;

        public bool IsCaptured => _isCaptured;
        public bool IsInCustody => _isInCustody;
        public bool IsBeingCarried => _isBeingCarried;

        public bool IsParticipating =>
            isActiveAndEnabled && gameObject.activeInHierarchy && !_isCaptured && !_isInCustody;

        internal bool TryMarkInCustody()
        {
            if (_isCaptured || _isInCustody || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return false;
            }

            _isInCustody = true;
            return true;
        }

        internal bool TryBeginTransport()
        {
            if (!_isInCustody || _isCaptured || _isBeingCarried ||
                !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return false;
            }

            _isBeingCarried = true;
            return true;
        }

        internal bool TryEndTransport()
        {
            if (!_isInCustody || _isCaptured || !_isBeingCarried ||
                !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return false;
            }

            _isBeingCarried = false;
            return true;
        }

        internal bool TryMarkCaptured()
        {
            if (!_isInCustody || _isCaptured || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return false;
            }

            _isBeingCarried = false;
            _isInCustody = false;
            _isCaptured = true;
            return true;
        }
    }
}