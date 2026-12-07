using System.Collections.Generic;
using UnityEngine;
using CGD.Player;

namespace CGD.Weapons
{
    // Shows the model of the weapon in hand under the first-person weapon pivot: its
    // category's Held Model when it has one, else the placeholder for its kind (hand-authored
    // weapons have no category). Nothing in hand — an empty slot or fists — shows nothing.
    // Each model is built once and then switched on and off, so swapping doesn't allocate.
    // Sits on the Weapon object under WeaponRig, so a holster hides whatever is shown.
    public class HeldWeaponModel : MonoBehaviour
    {
        [SerializeField] private PlayerWeaponLoadout _loadout;
        [Tooltip("Shown for a firearm whose category has no Held Model")]
        [SerializeField] private GameObject _firearmModel;
        [Tooltip("Shown for a melee weapon whose category has no Held Model")]
        [SerializeField] private GameObject _meleeModel;

        private readonly Dictionary<GameObject, GameObject> _built = new();
        private GameObject _shown;

        private void Awake()
        {
            if (_loadout != null) _loadout.ActiveChanged += Show;
        }

        // The loadout may have equipped its first slot before Awake subscribed.
        private void Start()
        {
            if (_loadout != null) Show(_loadout.Active);
        }

        private void OnDestroy()
        {
            if (_loadout != null) _loadout.ActiveChanged -= Show;
        }

        private void Show(WeaponItem weapon)
        {
            GameObject next = Built(ModelFor(weapon));
            if (next == _shown) return;

            if (_shown != null) _shown.SetActive(false);
            _shown = next;
            if (_shown != null) _shown.SetActive(true);
        }

        private GameObject ModelFor(WeaponItem weapon)
        {
            if (weapon == null) return null;
            if (weapon.Definition is WeaponCategory category && category.HeldModel != null) return category.HeldModel;
            return weapon is MeleeWeaponInstance ? _meleeModel : _firearmModel;
        }

        private GameObject Built(GameObject prefab)
        {
            if (prefab == null) return null;
            if (_built.TryGetValue(prefab, out GameObject instance)) return instance;

            instance = Instantiate(prefab, transform, false);
            instance.SetActive(false);
            _built.Add(prefab, instance);
            return instance;
        }
    }
}
