using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CGD.Input;

namespace CGD.UI
{
    // Makes every runtime-built menu work from a controller without per-menu code. While the
    // player is on a gamepad: when nothing usable is selected (a menu just opened, the selected
    // row was rebuilt away) the top-left interactable control on screen is selected, so the
    // D-pad and stick have somewhere to start; the selection gets a clear frame, since the
    // buttons' own tint barely shows; and a selection inside a scroll list is scrolled into view.
    // Switching to the mouse drops the selection, so no stale highlight sits under the pointer.
    // Only while the cursor is free, which is exactly while a menu is open: in play nothing is
    // selected, so the pad's A (the UI's Submit, and Jump) can never press a button by accident.
    // Lives next to the EventSystem; reads the device in use from the binding settings.
    [RequireComponent(typeof(EventSystem))]
    public class GamepadMenuFocus : MonoBehaviour
    {
        // How often to look for a control to select while none is usable (nothing open is the
        // common case: then there's nothing to find and no reason to look every frame).
        private const float SearchInterval = 0.1f;
        private const float FrameThickness = 2f;
        private const float FramePadding   = 2f;

        private static readonly Color FrameColor = new(1f, 0.82f, 0.3f, 1f);

        [Tooltip("The player's bindings, which also say whether the player is on a controller")]
        [SerializeField] private InputBindingSettings _bindings;

        private EventSystem   _events;
        private Selectable[]  _buffer = new Selectable[64];
        private GameObject    _lastSelected;
        private RectTransform _frame;
        private float         _nextSearch;
        private bool          _wasGamepad;

        private void Awake() => _events = GetComponent<EventSystem>();

        private void OnDisable() => HideFrame();

        private void LateUpdate()
        {
            bool gamepad = _bindings != null && _bindings.ActiveScheme == InputScheme.Gamepad
                        && Cursor.lockState != CursorLockMode.Locked;
            if (gamepad != _wasGamepad)
            {
                _wasGamepad = gamepad;
                if (!gamepad) _events.SetSelectedGameObject(null);
                _nextSearch = 0f;
            }

            if (!gamepad)
            {
                HideFrame();
                _lastSelected = null;
                return;
            }

            GameObject selected = _events.currentSelectedGameObject;
            if (!IsUsable(selected))
            {
                HideFrame();
                _lastSelected = null;
                if (Time.unscaledTime < _nextSearch) return;
                _nextSearch = Time.unscaledTime + SearchInterval;

                Selectable first = TopLeftSelectable();
                if (first == null) return;
                _events.SetSelectedGameObject(first.gameObject);
                selected = first.gameObject;
            }

            if (selected == _lastSelected) return;
            _lastSelected = selected;
            OnSelected((RectTransform)selected.transform);
        }

        private static bool IsUsable(GameObject selected) =>
            selected != null && selected.activeInHierarchy
            && selected.TryGetComponent(out Selectable selectable) && selectable.IsInteractable();

        // Selectable keeps the list of every enabled one; IsInteractable also honours a hidden
        // panel's CanvasGroup, so only controls of open menus count.
        private Selectable TopLeftSelectable()
        {
            if (_buffer.Length < Selectable.allSelectableCount)
                _buffer = new Selectable[Mathf.NextPowerOfTwo(Selectable.allSelectableCount)];
            int count = Selectable.AllSelectablesNoAlloc(_buffer);

            Selectable best = null;
            Vector3 bestPosition = default;
            for (int i = 0; i < count; i++)
            {
                Selectable candidate = _buffer[i];
                if (!candidate.IsInteractable() || candidate.navigation.mode == Navigation.Mode.None) continue;

                Vector3 position = candidate.transform.position;
                if (best != null && !IsAboveOrLeftOf(position, bestPosition)) continue;
                best = candidate;
                bestPosition = position;
            }
            System.Array.Clear(_buffer, 0, count);
            return best;
        }

        // Rows a few pixels apart count as one line, so a row's first control wins over its others.
        private static bool IsAboveOrLeftOf(Vector3 a, Vector3 b)
        {
            const float SameLine = 4f;
            if (Mathf.Abs(a.y - b.y) > SameLine) return a.y > b.y;
            return a.x < b.x;
        }

        private void OnSelected(RectTransform selected)
        {
            ShowFrame(selected);
            ScrollRect scroll = selected.GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.ScrollIntoView(selected);
        }

        // One frame, moved onto whatever is selected; it never takes clicks or layout space.
        private void ShowFrame(RectTransform target)
        {
            if (_frame == null) _frame = BuildFrame();
            _frame.SetParent(target, false);
            _frame.SetAsLastSibling();
            UIFactory.Stretch(_frame);
            _frame.offsetMin = new Vector2(-FramePadding, -FramePadding);
            _frame.offsetMax = new Vector2(FramePadding, FramePadding);
            _frame.gameObject.SetActive(true);
        }

        private void HideFrame()
        {
            if (_frame == null || !_frame.gameObject.activeSelf) return;
            _frame.gameObject.SetActive(false);
            _frame.SetParent(transform, false);
        }

        private static RectTransform BuildFrame()
        {
            var frame = new GameObject("Gamepad Focus Frame", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            frame.GetComponent<LayoutElement>().ignoreLayout = true;
            Edge(frame, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -FrameThickness), Vector2.zero);
            Edge(frame, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, FrameThickness));
            Edge(frame, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(FrameThickness, 0f));
            Edge(frame, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-FrameThickness, 0f), Vector2.zero);
            return frame;
        }

        private static void Edge(RectTransform frame, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            Image edge = UIFactory.MakeImage("Edge", frame);
            edge.color = FrameColor;
            edge.raycastTarget = false;
            RectTransform rt = edge.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
