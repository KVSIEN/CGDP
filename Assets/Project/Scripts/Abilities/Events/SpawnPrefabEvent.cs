using System;
using UnityEngine;
using CGD.Combat;
using CGD.Core;

namespace CGD.Abilities
{
    // Puts a pooled prefab at the caster's feet: a smoke or spore cloud, whose own components do the rest
    // (a concealment zone hides whoever is inside).
    [Serializable]
    public class SpawnPrefabEvent : IActionEvent
    {
        [SerializeField] private int _startFrame;
        [SerializeField] private GameObject _prefab;

        public int StartFrame => _startFrame;
        public int EndFrame => -1;

        public void OnEnter(ActionContext ctx)
        {
            if (_prefab == null || ctx is not AbilityActionContext action) return;

            PrefabPool.Spawn(_prefab, action.Caster.CasterTransform.position, Quaternion.identity);
        }

        public void OnTick(ActionContext ctx) { }
        public void OnExit(ActionContext ctx) { }
    }
}
