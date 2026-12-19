using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CGD.Input;

namespace CGD.UI
{
    // Keybinding list of the SettingsMenu, in two views of the same InputBindingSettings rows:
    // Keyboard & Mouse (primary and secondary control, input mode) and Controller (controller
    // control, its own input mode). Both work at once in play; the views only split what is
    // edited. The rebindable slots of both go through one BindingListView, so the listening
    // card, shared-control warnings and reset are the same in each.
    public class KeybindingSection
    {
        private const float RowHeight = 28f;

        private static readonly string[] ModeLabels = { "Press", "Hold", "Toggle", "Dbl" };
        private static readonly string[] ViewNames  = { "Keyboard & Mouse", "Controller" };
        private static readonly Color SelectedColor   = new Color(0.3f, 0.55f, 1f, 0.95f);
        private static readonly Color UnselectedColor = new Color(0.16f, 0.16f, 0.22f, 0.95f);

        private readonly PlayerInputHandler   _input;
        private readonly InputBindingSettings _bindings;
        private readonly BindingListView<GameAction> _slots;

        // [scheme] view root, its tab image and its rows' mode buttons ([row][mode]).
        private readonly GameObject[] _views     = new GameObject[ViewNames.Length];
        private readonly Image[]      _viewTabs  = new Image[ViewNames.Length];
        private readonly Image[][][]  _modeImages = new Image[ViewNames.Length][][];

        public bool IsListening => _slots.IsListening;

        public KeybindingSection(RectTransform window, RectTransform overlayParent,
            PlayerInputHandler input, InputBindingSettings bindings, float windowWidth)
        {
            _input    = input;
            _bindings = bindings;
            _slots    = new BindingListView<GameAction>(bindings, input.GetRebindTarget, input.RebuildActions, omitDevice: false);
            _slots.Changed += RefreshModes;
            Build(window, windowWidth);
            // Over the whole window, not just this page.
            _slots.BuildOverlay(overlayParent, new Vector2(440f, 130f));
            ShowScheme(InputScheme.KeyboardMouse);
        }

        public void Tick(float unscaledDeltaTime) => _slots.Tick(unscaledDeltaTime);

        public void CancelRebind() => _slots.Cancel();

        public void ResetToDefaults() => _slots.ResetToDefaults();

        // Shows the bindings of one device (the menu opens on the one the player is using), with
        // controller names for the pad last used.
        public void ShowScheme(InputScheme scheme)
        {
            _slots.Cancel();
            _slots.Refresh();
            for (int i = 0; i < _views.Length; i++)
            {
                bool shown = i == (int)scheme;
                _views[i].SetActive(shown);
                _viewTabs[i].color = shown ? SelectedColor : UnselectedColor;
            }
        }

        private void Build(RectTransform window, float windowWidth)
        {
            var header = UIFactory.MakeLabel("KeybindingsHeader", window, "── Keybindings ──", 13f);
            UIFactory.Place(header.rectTransform, new Vector2(10f, -132f), new Vector2(240f, 20f));

            for (int i = 0; i < ViewNames.Length; i++)
            {
                var scheme = (InputScheme)i;
                Button tab = UIFactory.MakeButton(ViewNames[i] + "View", window, ViewNames[i], out _);
                UIFactory.Place(tab.GetComponent<RectTransform>(), new Vector2(windowWidth - 330f + i * 160f, -130f), new Vector2(150f, 22f));
                tab.onClick.AddListener(() => ShowScheme(scheme));
                _viewTabs[i] = (Image)tab.targetGraphic;

                _views[i] = BuildView(window, windowWidth, scheme);
            }

            _slots.Refresh(); // rows built earlier can only see sharing with later rows now
        }

        private GameObject BuildView(RectTransform window, float windowWidth, InputScheme scheme)
        {
            // Stretched over the page, so rows keep the page's coordinates.
            var view = new GameObject(ViewNames[(int)scheme] + " Bindings", typeof(RectTransform)).GetComponent<RectTransform>();
            view.SetParent(window, false);
            UIFactory.Stretch(view);

            bool gamepad = scheme == InputScheme.Gamepad;
            MakeColumnHeader(view, "Action", 10f, 135f);
            if (gamepad)
            {
                MakeColumnHeader(view, "Controller", 150f, 245f);
            }
            else
            {
                MakeColumnHeader(view, "Primary",   150f, 120f);
                MakeColumnHeader(view, "Secondary", 275f, 120f);
            }
            MakeColumnHeader(view, "Mode", 400f, 200f);

            int count = _bindings.Bindings.Count;
            _modeImages[(int)scheme] = new Image[count][];

            var content = UIFactory.MakeScrollList("BindingsScroll", view, new Vector2(10f, -174f), new Vector2(windowWidth - 20f, 310f),
                windowWidth - 40f, count * RowHeight);

            for (int i = 0; i < count; i++)
                BuildBindingRow(scheme, i, content, i * RowHeight);

            return view.gameObject;
        }

        private static void MakeColumnHeader(RectTransform parent, string label, float x, float width)
        {
            var text = UIFactory.MakeLabel("Header_" + label, parent, label, 12f);
            UIFactory.Place(text.rectTransform, new Vector2(x, -154f), new Vector2(width, 20f));
        }

        private void BuildBindingRow(InputScheme scheme, int rowIndex, RectTransform content, float rowY)
        {
            GameAction action = _bindings.ActionAt(rowIndex);

            var label = UIFactory.MakeLabel("Action_" + rowIndex, content, action.ToString(), 12f, TextAlignmentOptions.MidlineLeft);
            UIFactory.Place(label.rectTransform, new Vector2(0f, -rowY), new Vector2(140f, 24f));

            if (scheme == InputScheme.Gamepad)
            {
                _slots.AddSlot(content, action, BindingSlot.Gamepad, new Vector2(145f, -rowY), new Vector2(245f, 24f));
            }
            else
            {
                _slots.AddSlot(content, action, BindingSlot.Primary,   new Vector2(145f, -rowY), new Vector2(120f, 24f));
                _slots.AddSlot(content, action, BindingSlot.Secondary, new Vector2(270f, -rowY), new Vector2(120f, 24f));
            }

            var modeImages = new Image[ModeLabels.Length];
            float modeBtnWidth = 195f / ModeLabels.Length;
            for (int m = 0; m < ModeLabels.Length; m++)
            {
                var mode = (InputActionMode)m;
                var modeBtn = UIFactory.MakeButton("Mode_" + rowIndex + "_" + m, content, ModeLabels[m], out var modeLabel);
                modeLabel.fontSize = 10f;
                UIFactory.Place(modeBtn.GetComponent<RectTransform>(),
                    new Vector2(395f + m * modeBtnWidth, -rowY), new Vector2(modeBtnWidth - 2f, 24f));
                modeBtn.onClick.AddListener(() => OnModeClicked(scheme, rowIndex, mode));
                modeImages[m] = (Image)modeBtn.targetGraphic;
            }
            _modeImages[(int)scheme][rowIndex] = modeImages;
        }

        private void RefreshModes()
        {
            for (int s = 0; s < _modeImages.Length; s++)
            {
                if (_modeImages[s] == null) continue;
                for (int row = 0; row < _modeImages[s].Length; row++)
                    RefreshMode((InputScheme)s, row);
            }
        }

        private void RefreshMode(InputScheme scheme, int rowIndex)
        {
            Image[] images = _modeImages[(int)scheme][rowIndex];
            if (images == null) return;

            int mode = (int)_bindings.Bindings[rowIndex].ModeOf(scheme);
            for (int m = 0; m < images.Length; m++)
                images[m].color = mode == m ? SelectedColor : UnselectedColor;
        }

        private void OnModeClicked(InputScheme scheme, int rowIndex, InputActionMode mode)
        {
            _bindings.SetMode(rowIndex, scheme, mode);
            _input.SetMode(_bindings.ActionAt(rowIndex), scheme, mode);
            _bindings.Save();
            RefreshMode(scheme, rowIndex);
        }
    }
}
