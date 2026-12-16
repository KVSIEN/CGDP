using UnityEngine;
using CGD.Input;
using CGD.Player;

namespace CGD.Weapons
{
    // Reloading: starting, interrupting and topping up the magazine.
    public partial class WeaponController
    {
        // Using an ability or a consumable, or starting a melee attack (the gun's bash), takes
        // the hands off the reload, like a sprint or dodge: lost before the commit point, done
        // early after it. A reload in steps keeps every step already loaded. So a shell loaded,
        // then a bash, cancels the rest of the reload and keeps the shell. The weapon still
        // waits for the ability or item, so these mostly just save the time.
        private void OnActionStarted(PlayerActionKind kind)
        {
            if (PlayerActionRules.CancelsReload(kind) && _reloader.IsReloading) InterruptReload();
        }

        private void HandleReloadInput()
        {
            if (!_reloader.IsReloading && _input.GetAction(GameAction.Reload) && CanReload)
                StartReload();
        }

        private bool CanReload => _reloader.CanReload;

        private void StartReload() => _reload = StartCoroutine(_reloader.Run());

        // Loads up to `count` rounds into the weapon in hand, outside a reload (perks use this).
        // Rounds come from the reserve unless `free`. Returns how many went in.
        public int LoadRounds(int count, bool free) => _reloader.LoadRounds(count, free);

        // Ends the reload where it is: finished if the rounds are in, lost if not.
        private void InterruptReload()
        {
            if (_reload != null) StopCoroutine(_reload);
            _reload = null;
            _reloader.End();
        }
    }
}
