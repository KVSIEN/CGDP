using UnityEngine;
using CGD.Input;

namespace CGD.UI
{
    public abstract class HUDElement : MonoBehaviour
    {
        [Tooltip("The HUD palette. Leave empty to use the built-in defaults")]
        [SerializeField] private HUDTheme _theme;

        [Tooltip("Optional: a prefab that replaces this element's built-in layout. It needs the named parts listed for this element in SETUP.md; with a part missing the built-in layout is used")]
        [SerializeField] private RectTransform _skin;

        // The skin instantiated under this element, stretched to fill it, or null to build the
        // built-in layout.
        protected SkinParts UseSkin() =>
            _skin != null ? SkinParts.Create(_skin, (RectTransform)transform, GetType().Name) : null;

        // For an element made of repeated items (slots, rows) the skin is one item. The element
        // makes one per slot, places it, and sizes itself from the item's size.
        protected bool HasSkin => _skin != null;

        protected SkinParts NewSkinItem(RectTransform parent) =>
            SkinParts.Create(_skin, parent, GetType().Name, stretch: false);

        protected HUDTheme Theme => _theme != null ? _theme : HUDTheme.Fallback;

        [Tooltip("The key bindings, for elements that show which key does what. Leave empty and key hints show as unbound")]
        [SerializeField] private InputBindingSettings _bindings;

        // Subscribe in OnEnable and redraw hints on Changed: bindings can be rebound while playing,
        // and Changed is also raised when the player switches between keyboard and controller.
        protected InputBindingSettings Bindings => _bindings;

        // The control bound to an action on the device in use, as rich text (a controller's face
        // button in its colour, so the hint also says which device and which pad).
        protected string KeyOf(GameAction action) =>
            _bindings != null ? _bindings.RichPromptFor(action) : InputPromptLabels.Unbound;

        // The plain name, for a badge that shows the colour itself (KeyColorOf).
        protected string PlainKeyOf(GameAction action) =>
            _bindings != null ? _bindings.PromptFor(action) : InputPromptLabels.Unbound;

        protected Color? KeyColorOf(GameAction action) => _bindings != null ? _bindings.PromptColorOf(action) : null;

        protected bool IsKeyBound(GameAction action) => _bindings != null && _bindings.IsBound(action);

        protected bool OnController => _bindings != null && _bindings.PromptScheme == InputScheme.Gamepad;

        // How a menu row is picked on the device in use: "click", or the pad's Submit button ("A").
        protected string SelectVerb => OnController
            ? InputPromptLabels.Rich(InputPromptLabels.SubmitPath, _bindings.PromptGamepad)
            : "click";

        public bool IsVisible { get; protected set; } = true;

        // False keeps the element hidden when HUDManager.ShowAll restores the HUD
        // (e.g. panels the player opens on demand).
        public virtual bool ShowWithHud => true;

        public virtual void Show()
        {
            IsVisible = true;
            gameObject.SetActive(true);
        }

        public virtual void Hide()
        {
            IsVisible = false;
            gameObject.SetActive(false);
        }

        public virtual void Toggle()
        {
            if (IsVisible) Hide(); else Show();
        }

        public abstract void Refresh();
    }
}
