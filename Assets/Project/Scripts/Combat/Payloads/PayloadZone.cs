using System;
using UnityEngine;
using CGD.Core;

namespace CGD.Combat
{
    // A payload's lingering patch of harmful ground (a pool of acid, a fire), using the shared
    // DamageZone prefab. It hits what the payload hits and applies the payload's status effects.
    [Serializable]
    public class PayloadZone
    {
        [Tooltip("Pooled prefab with a DamageZone (Prefabs/VFX/DamageZone). Empty = none")]
        public GameObject Prefab;
        public ZoneSettings Settings = new();

        public void Leave(in PayloadHit hit) => Leave(Prefab, Settings, hit.Point, hit.HitMask, hit.Damage);

        // Sat on the floor below `point`, so one that goes off against a wall or a body still
        // leaves it underfoot. Does nothing without a prefab, settings or radius.
        public static void Leave(GameObject prefab, ZoneSettings settings, Vector3 point, LayerMask hitMask, in DamageInfo damage)
        {
            if (prefab == null || settings == null || settings.Radius <= 0f) return;

            Vector3 centre = point;
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, hitMask, QueryTriggerInteraction.Ignore))
                centre = ground.point;

            GameObject go = PrefabPool.Spawn(prefab, centre + Vector3.up * 0.02f, Quaternion.identity);
            if (go.TryGetComponent(out DamageZone zone))
                zone.Begin(settings, settings.Radius, damage.Source, hitMask, damage.OnHitEffects);
        }
    }
}
