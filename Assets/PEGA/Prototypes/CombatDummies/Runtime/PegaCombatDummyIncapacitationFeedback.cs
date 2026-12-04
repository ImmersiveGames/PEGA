using PEGA.Actors.Runtime;
using UnityEngine;

namespace PEGA.Prototypes.CombatDummies
{
    /// <summary>
    /// Temporarily tints a combat dummy while its Actor is incapacitated.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PegaActorCombatState))]
    public sealed class PegaCombatDummyIncapacitationFeedback : MonoBehaviour
    {
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");

        [SerializeField]
        [Tooltip("Color shown by this prototype dummy while its Actor is incapacitated.")]
        private Color incapacitatedColor = Color.red;

        private PegaActorCombatState _combatState;
        private Renderer[] _renderers;
        private MaterialPropertyBlock[] _defaultPropertyBlocks;
        private int[] _colorProperties;

        private void Awake()
        {
            _combatState = GetComponent<PegaActorCombatState>();
            CacheRendererDefaults();
        }

        private void OnEnable()
        {
            if (_combatState == null)
                _combatState = GetComponent<PegaActorCombatState>();

            if (_combatState == null)
            {
                Debug.LogWarning(
                    "[PEGA Combat Dummy] Incapacitation feedback requires PegaActorCombatState on the same object.",
                    this);
                return;
            }

            _combatState.IncapacitationStarted -= OnIncapacitationStarted;
            _combatState.IncapacitationStarted += OnIncapacitationStarted;
            _combatState.IncapacitationEnded -= OnIncapacitationEnded;
            _combatState.IncapacitationEnded += OnIncapacitationEnded;
            SetIncapacitated(_combatState.IsIncapacitated);
        }

        private void OnDisable()
        {
            if (_combatState != null)
            {
                _combatState.IncapacitationStarted -= OnIncapacitationStarted;
                _combatState.IncapacitationEnded -= OnIncapacitationEnded;
            }

            SetIncapacitated(false);
        }

        private void OnIncapacitationStarted(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                SetIncapacitated(true);
        }

        private void OnIncapacitationEnded(PegaActorCombatState combatState)
        {
            if (combatState == _combatState)
                SetIncapacitated(false);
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

        private void SetIncapacitated(bool incapacitated)
        {
            if (_renderers == null || _defaultPropertyBlocks == null || _colorProperties == null)
                return;

            for (int index = 0; index < _renderers.Length; index++)
            {
                Renderer targetRenderer = _renderers[index];
                if (targetRenderer == null)
                    continue;

                if (!incapacitated || _colorProperties[index] == 0)
                {
                    targetRenderer.SetPropertyBlock(_defaultPropertyBlocks[index]);
                    continue;
                }

                MaterialPropertyBlock activeBlock = new MaterialPropertyBlock();
                targetRenderer.GetPropertyBlock(activeBlock);
                activeBlock.SetColor(_colorProperties[index], incapacitatedColor);
                targetRenderer.SetPropertyBlock(activeBlock);
            }
        }
    }
}
