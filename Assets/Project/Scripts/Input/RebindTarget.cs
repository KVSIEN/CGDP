using UnityEngine.InputSystem;

namespace CGD.Input
{
    // The live InputAction and binding index a binding slot drives, for interactive rebinding.
    public readonly struct RebindTarget
    {
        public readonly InputAction Action;
        public readonly int         BindingIndex;

        public RebindTarget(InputAction action, int bindingIndex)
        {
            Action       = action;
            BindingIndex = bindingIndex;
        }
    }
}
