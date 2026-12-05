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

        public bool IsCaptured => _isCaptured;
        public bool IsInCustody => _isInCustody;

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

        internal bool TryMarkCaptured()
        {
            if (!_isInCustody || _isCaptured || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return false;
            }

            _isInCustody = false;
            _isCaptured = true;
            return true;
        }
    }
}
