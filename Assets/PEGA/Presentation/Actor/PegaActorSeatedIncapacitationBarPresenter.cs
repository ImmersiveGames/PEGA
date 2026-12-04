using System;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using UnityEngine;

namespace PEGA.Presentation.Actor
{
    /// <summary>
    /// Binds the reusable world-space bar to the seated incapacitation phase of one Actor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PegaActorSeatedIncapacitationBarPresenter : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Presentation.Actor";

        [SerializeField] private PegaWorldSpaceProgressBarView view;
        [SerializeField, Min(0f)] private float offsetAboveHeadMeters = 0.2f;
        [SerializeField, Min(0f)] private float humanoidHeadOffsetAboveBoneMeters = 0.6f;
        [SerializeField, Min(0.1f)] private float fallbackHeadHeightMeters = 2f;

        private PegaActorCombatState _combatState;
        private ScopedLogger _log;
        private Transform _headBone;
        private bool _isVisible;

        private void Start()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorSeatedIncapacitationBarPresenter>(
                LogCategory,
                gameObject.name);

            if (view == null)
                view = GetComponentInChildren<PegaWorldSpaceProgressBarView>(true);

            _combatState = GetComponentInParent<PegaActorCombatState>();
            if (view == null || _combatState == null)
            {
                _log.Error(
                    "Seated incapacitation bar requires its progress view and a parent Actor combat state.",
                    LogFields.Field("actorRoot", _combatState != null ? _combatState.gameObject.name : "missing"));
                enabled = false;
                return;
            }

            _combatState.SeatedIncapacitationStarted += OnSeatedIncapacitationStarted;
            _combatState.IncapacitationEnded += OnIncapacitationEnded;

            if (_combatState.IsSeatedIncapacitated)
                Show();
            else
                Hide();
        }

        private void LateUpdate()
        {
            if (!_isVisible)
                return;

            if (_combatState == null || view == null || !_combatState.IsSeatedIncapacitated)
            {
                Hide();
                return;
            }

            float duration = _combatState.SeatedIncapacitationDurationSeconds;
            float remainingFraction = duration > 0f
                ? _combatState.SeatedIncapacitationRemainingSeconds / duration
                : 0f;

            view.SetRemainingFraction(remainingFraction);
            bool usesHumanoidHead;
            Vector3 anchorPosition = ResolveHeadPosition(out usesHumanoidHead);
            float heightOffsetMeters = usesHumanoidHead
                ? humanoidHeadOffsetAboveBoneMeters
                : offsetAboveHeadMeters;
            transform.position = anchorPosition + Vector3.up * heightOffsetMeters;
            view.FaceCamera(Camera.main);
        }

        private void OnSeatedIncapacitationStarted(PegaActorCombatState source)
        {
            if (ReferenceEquals(source, _combatState))
                Show();
        }

        private void OnIncapacitationEnded(PegaActorCombatState source)
        {
            if (ReferenceEquals(source, _combatState))
                Hide();
        }

        private void Show()
        {
            _isVisible = true;
            enabled = true;
            if (view != null)
                view.SetVisible(true);
        }

        private void Hide()
        {
            _isVisible = false;
            if (view != null)
                view.SetVisible(false);

            if (_combatState != null)
                enabled = false;
        }

        private Vector3 ResolveHeadPosition(out bool usesHumanoidHead)
        {
            Transform headBone = ResolveHeadBone();
            usesHumanoidHead = headBone != null;
            if (headBone != null)
                return headBone.position;

            Collider[] colliders = _combatState.GetComponentsInChildren<Collider>(true);
            float highestColliderPoint = float.NegativeInfinity;
            for (int index = 0; index < colliders.Length; index++)
            {
                Collider candidate = colliders[index];
                if (candidate == null || !candidate.enabled || candidate.isTrigger ||
                    !candidate.gameObject.activeInHierarchy)
                    continue;

                highestColliderPoint = Mathf.Max(highestColliderPoint, candidate.bounds.max.y);
            }

            Vector3 actorPosition = _combatState.transform.position;
            if (!float.IsNegativeInfinity(highestColliderPoint))
                return new Vector3(actorPosition.x, highestColliderPoint, actorPosition.z);

            return actorPosition + Vector3.up * fallbackHeadHeightMeters;
        }

        private Transform ResolveHeadBone()
        {
            if (_headBone != null && _headBone.IsChildOf(_combatState.transform))
                return _headBone;

            _headBone = null;
            Animator[] animators = _combatState.GetComponentsInChildren<Animator>(true);
            for (int index = 0; index < animators.Length; index++)
            {
                Animator animator = animators[index];
                if (animator == null || !animator.isHuman || animator.avatar == null)
                    continue;

                try
                {
                    _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                }
                catch (InvalidOperationException)
                {
                    _headBone = null;
                }

                if (_headBone != null)
                    return _headBone;
            }

            return null;
        }

        private void OnDestroy()
        {
            if (_combatState == null)
                return;

            _combatState.SeatedIncapacitationStarted -= OnSeatedIncapacitationStarted;
            _combatState.IncapacitationEnded -= OnIncapacitationEnded;
        }
    }
}