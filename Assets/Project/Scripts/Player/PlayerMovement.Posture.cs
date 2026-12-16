using UnityEngine;
using CGD.Combat;
using CGD.Core;
using CGD.Input;
using CGD.Settings;
using CGD.Stats;

namespace CGD.Player
{
    // Crouching and the collider height that follows it.
    public partial class PlayerMovement
    {
        private void HandleCrouch()
        {
            bool want = IsSliding || _input.GetAction(GameAction.Crouch);

            if (want && !IsCrouching)
                _isCrouching = true;
            else if (!want && IsCrouching && CanStandUp())
                _isCrouching = false;

            float targetHeight = IsCrouching ? _settings.CrouchHeight : _settings.StandHeight;
            float current = _col.height;
            float next = Mathf.MoveTowards(current, targetHeight, _settings.CrouchTransitionSpeed * Time.fixedDeltaTime);

            if (Mathf.Approximately(next, current)) return;

            SetColliderHeight(next);
        }

        private bool CanStandUp()
        {
            float radius = _col.radius * 0.9f;
            float checkDist = _settings.StandHeight - _settings.CrouchHeight - radius;
            Vector3 origin = transform.position + Vector3.up * (_settings.CrouchHeight + radius);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, checkDist,
                _settings.GroundMask, QueryTriggerInteraction.Ignore);
        }

        private void SetColliderHeight(float height)
        {
            _col.height = height;
            _col.center = Vector3.up * (height * 0.5f);

            if (_playerMesh == null) return;
            // Reposition and squish the mesh so it always sits on the ground (y=0)
            // and matches the collider height visually.
            _playerMesh.localPosition = new Vector3(0f, height * 0.5f, 0f);
            _playerMesh.localScale    = new Vector3(1f, height / _settings.StandHeight, 1f);
        }
    }
}
