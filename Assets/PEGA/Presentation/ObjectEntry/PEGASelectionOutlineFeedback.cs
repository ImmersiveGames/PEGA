using UnityEngine;

namespace PEGA.Presentation.ObjectEntry
{
    /// <summary>Applies a reversible material-property highlight to one focused Object Entry.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Presentation/Object Entry/Selection Feedback")]
    public sealed class PEGASelectionOutlineFeedback : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        private sealed class RendererState
        {
            public Renderer Renderer;
            public Material[] Materials;
            public Color[] BaseColors;
            public Color[] LegacyColors;
            public bool[] HasBaseColor;
            public bool[] HasLegacyColor;
            public MaterialPropertyBlock PropertyBlock;
        }

        [SerializeField]
        [Tooltip("Tint used while this Object Entry is the single current Player focus.")]
        private Color focusTint = new Color(1f, 0.72f, 0.12f, 1f);

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Blend from the authored material color toward the selection tint (0–1).")]
        private float focusTintBlend = 0.45f;

        private RendererState[] _rendererStates = System.Array.Empty<RendererState>();
        private bool _isFocused;

        private void Awake() => CacheRenderers();

        public void SetFocused(bool focused)
        {
            if (_isFocused == focused)
            {
                return;
            }

            _isFocused = focused;
            if (_rendererStates.Length == 0)
            {
                CacheRenderers();
            }

            for (int rendererIndex = 0; rendererIndex < _rendererStates.Length; rendererIndex++)
            {
                RendererState state = _rendererStates[rendererIndex];
                if (state.Renderer == null)
                {
                    continue;
                }

                for (int materialIndex = 0; materialIndex < state.Materials.Length; materialIndex++)
                {
                    state.Renderer.GetPropertyBlock(state.PropertyBlock, materialIndex);
                    if (state.HasBaseColor[materialIndex])
                    {
                        state.PropertyBlock.SetColor(
                            BaseColorId,
                            focused
                                ? Color.Lerp(state.BaseColors[materialIndex], focusTint, focusTintBlend)
                                : state.BaseColors[materialIndex]);
                    }

                    if (state.HasLegacyColor[materialIndex])
                    {
                        state.PropertyBlock.SetColor(
                            LegacyColorId,
                            focused
                                ? Color.Lerp(state.LegacyColors[materialIndex], focusTint, focusTintBlend)
                                : state.LegacyColors[materialIndex]);
                    }

                    state.Renderer.SetPropertyBlock(state.PropertyBlock, materialIndex);
                }
            }
        }

        private void OnDisable() => SetFocused(false);

        private void CacheRenderers()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            System.Collections.Generic.List<RendererState> states =
                new System.Collections.Generic.List<RendererState>(renderers.Length);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Renderer renderer = renderers[rendererIndex];
                if (renderer == null)
                {
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;
                RendererState state = new RendererState
                {
                    Renderer = renderer,
                    Materials = materials,
                    BaseColors = new Color[materials.Length],
                    LegacyColors = new Color[materials.Length],
                    HasBaseColor = new bool[materials.Length],
                    HasLegacyColor = new bool[materials.Length],
                    PropertyBlock = new MaterialPropertyBlock()
                };

                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material material = materials[materialIndex];
                    if (material == null)
                    {
                        continue;
                    }

                    renderer.GetPropertyBlock(state.PropertyBlock, materialIndex);
                    state.HasBaseColor[materialIndex] = material.HasProperty(BaseColorId);
                    state.HasLegacyColor[materialIndex] = material.HasProperty(LegacyColorId);
                    if (state.HasBaseColor[materialIndex])
                    {
                        state.BaseColors[materialIndex] = state.PropertyBlock.HasProperty(BaseColorId)
                            ? state.PropertyBlock.GetColor(BaseColorId)
                            : material.GetColor(BaseColorId);
                    }

                    if (state.HasLegacyColor[materialIndex])
                    {
                        state.LegacyColors[materialIndex] = state.PropertyBlock.HasProperty(LegacyColorId)
                            ? state.PropertyBlock.GetColor(LegacyColorId)
                            : material.GetColor(LegacyColorId);
                    }
                }

                states.Add(state);
            }

            _rendererStates = states.ToArray();
        }

        private void OnValidate() => focusTintBlend = Mathf.Clamp01(focusTintBlend);
    }
}
