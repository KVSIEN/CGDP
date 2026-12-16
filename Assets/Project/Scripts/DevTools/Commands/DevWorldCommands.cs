using UnityEngine;
using UnityEngine.AI;
using CGD.Core;
using CGD.Timing;
using CGD.WorldMap;

namespace CGD.DevTools
{
    // /spawn, /timescale and /revealmap: the world around the player.
    internal sealed class DevWorldCommands
    {
        private static readonly string[] TimeScales = { "0.25", "0.5", "1", "2", "5" };

        private readonly DevCatalog   _catalog;
        private readonly Transform    _aim;
        private readonly WorldMapArea _map;

        private TimeScaleRequest _timeScale;

        // `aim`: where /spawn looks from (the camera, else the player).
        public DevWorldCommands(DevCatalog catalog, Transform aim, WorldMapArea map)
        {
            _catalog = catalog;
            _aim     = aim;
            _map     = map;
        }

        public void Register(DevConsole console)
        {
            console.Register("spawn",     "<enemy> [count]", "Spawn enemies where you're looking", Spawn,
                example: "/spawn husk 3",
                complete: (_, i) => i == 0 ? DevCatalog.Tokens(_catalog != null ? _catalog.Enemies : null, null) : null);
            console.Register("timescale", "<scale>",         "Set game speed (1 = normal)", TimeScale,
                example: "/timescale 0.5",
                complete: (_, i) => i == 0 ? TimeScales : null);
            console.Register("revealmap", "",                "Uncover all fog of war", _ => RevealMap());
        }

        private string Spawn(string[] args)
        {
            if (args.Length < 1) throw new UsageException();

            GameObject prefab = DevArgs.Find(_catalog != null ? _catalog.Enemies : null, args[0], null, "enemies", out string error);
            if (prefab == null) return error;

            int count = args.Length > 1 ? Mathf.Clamp(DevArgs.Int(args[1]), 1, 50) : 1;
            Vector3 point = SpawnPoint();
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = count > 1 ? Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * 1.5f : Vector3.zero;
                PrefabPool.Spawn(prefab, OnNavMesh(point + offset), Quaternion.LookRotation(-FlatForward()));
            }
            return $"Spawned {count} × {prefab.name}.";
        }

        private string TimeScale(string[] args)
        {
            if (args.Length < 1) throw new UsageException();

            float scale = Mathf.Clamp(DevArgs.Float(args[0]), 0.05f, 10f);
            _timeScale?.Release();
            _timeScale = Mathf.Approximately(scale, 1f) ? null : GameTime.Instance.Clock.RequestScale(scale);
            return $"Time scale {scale:0.##}.";
        }

        private string RevealMap()
        {
            if (!DevArgs.Need(_map, "WorldMapArea", out string missing)) return missing;
            if (_map.Fog == null) return "This map has no fog of war.";

            _map.Fog.RevealAll();
            return "Map revealed.";
        }

        private Vector3 SpawnPoint() =>
            Physics.Raycast(_aim.position, _aim.forward, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : _aim.position + _aim.forward * 8f;

        private static Vector3 OnNavMesh(Vector3 point) =>
            NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : point;

        private Vector3 FlatForward()
        {
            Vector3 forward = _aim.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
        }
    }
}
