using UnityEngine;
using CGD.Core;

namespace CGD.Interaction
{
    // Tints an interactable's renderers while the player is aiming at it, so it's clear
    // which of several nearby objects the Interact key will use. Add next to the
    // IInteractable (on its collider's GameObject). Marked used (a searched locker), it stays
    // dimmed while not aimed at, so what is done reads at a glance.
    public class InteractionHighlight : MonoBehaviour, IInteractionFocusListener
    {
        [Tooltip("Empty = every renderer on this object and its children")]
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Color _highlightColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField, Range(0f, 1f)] private float _strength = 0.45f;
        [Tooltip("Brightness left once marked used (1 = unchanged)")]
        [SerializeField, Range(0f, 1f)] private float _usedBrightness = 0.55f;

        private Color[] _baseColors;
        private bool    _used;

        private void Awake()
        {
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<Renderer>();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material material = _renderers[i] != null ? _renderers[i].sharedMaterial : null;
                _baseColors[i] = material != null && material.HasProperty(RendererTint.BaseColorId) ? material.GetColor(RendererTint.BaseColorId) : Color.white;
            }
        }

        private void OnDisable() => OnInteractionFocus(false);

        public void MarkUsed()
        {
            _used = true;
            OnInteractionFocus(false);
        }

        public void ClearUsed()
        {
            _used = false;
            OnInteractionFocus(false);
        }

        private Color Dimmed(Color color)
        {
            Color dim = color * _usedBrightness;
            dim.a = color.a;
            return dim;
        }

        public void OnInteractionFocus(bool focused)
        {
            if (_renderers == null || _baseColors == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;

                if (!focused)
                {
                    if (_used) r.SetTint(Dimmed(_baseColors[i]));
                    else r.ClearTint();
                    continue;
                }

                r.SetTint(Color.Lerp(_baseColors[i], _highlightColor, _strength));
            }
        }
    }
}
