using UnityEngine;

namespace PEGA.Presentation.Actor
{
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Presentation/Actor/Animation Event Relay")]
    public sealed class PegaActorAnimationEventRelay : MonoBehaviour
    {
        private PegaActorAnimationPresenter _presenter;

        internal void Bind(PegaActorAnimationPresenter presenter)
        {
            _presenter = presenter;
        }

        internal void Unbind(PegaActorAnimationPresenter presenter)
        {
            if (_presenter == presenter)
                _presenter = null;
        }

        public void TackleImpact()
        {
            _presenter?.ReceiveTackleImpactAnimationEvent();
        }

        public void ApplyPendingKnockback()
        {
            _presenter?.ReceiveKnockdownImpactAnimationEvent();
        }
    }
}
