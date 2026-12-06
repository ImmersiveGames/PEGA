using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using UnityEngine;

namespace PEGA.Prototypes.CombatDummies
{
    /// <summary>Shows incapacitated, custody, and captured status on a combat dummy.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PegaActorCombatState))]
    public sealed class PegaCombatDummyIncapacitationFeedback : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.CombatDummy.Feedback";
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");

        [SerializeField]
        [Tooltip("Color shown by this prototype dummy while its Actor is incapacitated.")]
        private Color incapacitatedColor = Color.red;

        [SerializeField]
        [Tooltip("Color shown by this prototype dummy while its Actor is in custody or captured.")]
        private Color custodyColor = new Color(0.05f, 0.72f, 1f, 1f);

        private PegaActorCombatState _combatState;
        private ScopedLogger _log;
        private Renderer[] _renderers;
        private MaterialPropertyBlock[] _defaultPropertyBlocks;
        private int[] _colorProperties;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaCombatDummyIncapacitationFeedback>(
                LogCategory,
                gameObject.name);
            _combatState = GetComponent<PegaActorCombatState>();
            CacheRendererDefaults();
        }

        private void OnEnable()
        {
            if (_combatState == null)
                _combatState = GetComponent<PegaActorCombatState>();

            if (_combatState == null)
            {
                _log?.Warning(
                    "Combat dummy feedback requires a combat state on the same Actor root.",
                    LogFields.Field("actorRoot", gameObject.name));
                return;
            }

            _combatState.IncapacitationStarted -= OnIncapacitationStarted;
            _combatState.IncapacitationStarted += OnIncapacitationStarted;
            _combatState.IncapacitationEnded -= OnIncapacitationEnded;
            _combatState.IncapacitationEnded += OnIncapacitationEnded;
            _combatState.CustodyStarted -= OnCustodyStarted;
            _combatState.CustodyStarted += OnCustodyStarted;
            _combatState.CaptureCompleted -= OnCaptureCompleted;
            _combatState.CaptureCompleted += OnCaptureCompleted;
            ApplyVisualState();
        }

        private void OnDisable()
        {
            if (_combatState != null)
            {
                _combatState.IncapacitationStarted -= OnIncapacitationStarted;
                _combatState.IncapacitationEnded -= OnIncapacitationEnded;
                _combatState.CustodyStarted -= OnCustodyStarted;
                _combatState.CaptureCompleted -= OnCaptureCompleted;
            }

            RestoreRendererDefaults();
        }

        private void OnIncapacitationStarted(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                ApplyVisualState();
        }

        private void OnIncapacitationEnded(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                ApplyVisualState();
        }

        private void OnCustodyStarted(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                ApplyVisualState();
        }

        private void OnCaptureCompleted(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                ApplyVisualState();
        }

        private void CacheRendererDefaults()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _defaultPropertyBlocks = new MaterialPropertyBlock[_renderers.Length];
            _colorProperties = new int[_renderers.Length];

            for (int index = 0; index < _renderers.Length; index++)
            {
                Renderer targetRenderer = _renderers[index];
                if (targetRenderer == null)
                    continue;

                _colorProperties[index] = FindColorProperty(targetRenderer);
                _defaultPropertyBlocks[index] = new MaterialPropertyBlock();
                targetRenderer.GetPropertyBlock(_defaultPropertyBlocks[index]);
            }
        }

        private static int FindColorProperty(Renderer targetRenderer)
        {
            Material[] materials = targetRenderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null)
                    continue;

                if (material.HasProperty(BaseColorProperty))
                    return BaseColorProperty;

                if (material.HasProperty(ColorProperty))
                    return ColorProperty;
            }

            return 0;
        }

        private void ApplyVisualState()
        {
            bool inCustody = _combatState != null &&
                (_combatState.IsInCustody || _combatState.IsCaptured);
            bool incapacitated = !inCustody && _combatState != null && _combatState.IsIncapacitated;

            if (inCustody)
                SetStatusColor(custodyColor);
            else if (incapacitated)
                SetStatusColor(incapacitatedColor);
            else
                RestoreRendererDefaults();
        }

        private void SetStatusColor(Color color)
        {
            if (_renderers == null || _colorProperties == null)
                return;

            for (int index = 0; index < _renderers.Length; index++)
            {
                Renderer targetRenderer = _renderers[index];
                if (targetRenderer == null)
                    continue;

                if (_colorProperties[index] == 0)
                {
                    targetRenderer.SetPropertyBlock(_defaultPropertyBlocks[index]);
                    continue;
                }

                MaterialPropertyBlock activeBlock = new MaterialPropertyBlock();
                targetRenderer.GetPropertyBlock(activeBlock);
                activeBlock.SetColor(_colorProperties[index], color);
                targetRenderer.SetPropertyBlock(activeBlock);
            }
        }

        private void RestoreRendererDefaults()
        {
            if (_renderers == null || _defaultPropertyBlocks == null)
                return;

            for (int index = 0; index < _renderers.Length; index++)
            {
                Renderer targetRenderer = _renderers[index];
                if (targetRenderer != null)
                    targetRenderer.SetPropertyBlock(_defaultPropertyBlocks[index]);
            }
        }
    }
}