using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using CGD.Combat;

namespace CGD.DevTools
{
    // /projectile: fires a catalog projectile from where the player looks, with a catalog profile
    // or its own, to try a profile's flight and payload without wiring it to a weapon first.
    // Several rounds fan out ahead, or for an orbiting profile, spread evenly round the player.
    public sealed class DevProjectileCommand
    {
        private const float Speed    = 30f;
        private const float Damage   = 25f;
        private const float Lifetime = 8f;
        private const float SpawnGap = 1f;    // metres ahead of the eye it leaves from
        private const float FanStep  = 4f;    // degrees between rounds fired together
        private const int   MaxCount = 24;

        private readonly DevCatalog _catalog;
        private readonly Transform  _aim;
        private readonly GameObject _shooter;

        public DevProjectileCommand(DevCatalog catalog, Transform aim, GameObject shooter)
        {
            _catalog = catalog;
            _aim     = aim;
            _shooter = shooter;
        }

        public void Register(DevConsole console) =>
            console.Register("projectile", "<projectile> [profile] [count]",
                "Fire a projectile where you're looking (30 m/s, 25 damage, normal gravity), with a profile or its own",
                Run, example: "/projectile bolt clusterbomb 3", complete: Options);

        private IEnumerable<string> Options(string[] previous, int index)
        {
            if (_catalog == null) return null;
            if (index == 0) return DevCatalog.Tokens(_catalog.Projectiles, null);
            if (index == 1) return DevCatalog.Tokens(_catalog.ProjectileProfiles, null);
            return null;
        }

        private string Run(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (_catalog == null) return "Assign a DevCatalog to DevCommands.";

            GameObject prefab = DevCatalog.Find(_catalog.Projectiles, args[0], null, out string error);
            if (prefab == null) return $"{error} Type /list projectiles to see them.";

            int next = 1;
            ProjectileProfile profile = null;
            if (args.Length > next && !IsCount(args[next]))
            {
                profile = DevCatalog.Find(_catalog.ProjectileProfiles, args[next], null, out error);
                if (profile == null) return $"{error} Type /list profiles to see them.";
                next++;
            }

            int count = 1;
            if (args.Length > next)
            {
                if (!IsCount(args[next])) throw new UsageException();
                count = Mathf.Clamp(int.Parse(args[next], CultureInfo.InvariantCulture), 1, MaxCount);
            }

            if (!prefab.TryGetComponent(out Projectile projectile)) return $"{prefab.name} has no Projectile component.";

            Fire(prefab, profile, (profile != null ? profile : projectile.DefaultProfile).Orbit.Enabled, count);
            return $"Fired {count} × {prefab.name}{(profile != null ? $" as {profile.name}" : "")}.";
        }

        private void Fire(GameObject prefab, ProjectileProfile profile, bool ring, int count)
        {
            var source = DamageSource.Of(_shooter);
            for (int i = 0; i < count; i++)
            {
                float   yaw       = ring ? 360f * i / count : (i - (count - 1) * 0.5f) * FanStep;
                Vector3 direction = Quaternion.AngleAxis(yaw, Vector3.up) * _aim.forward;

                Projectile.Spawn(prefab, _aim.position + direction * SpawnGap, new ProjectileLaunch
                {
                    Damage      = new DamageInfo(Damage, source: source),
                    Velocity    = direction * Speed,
                    Gravity     = -Physics.gravity.y,
                    Lifetime    = Lifetime,
                    MaxDistance = Mathf.Infinity,
                    HitMask     = ~0,
                    Falloff     = DamageFalloff.None,
                    Profile     = profile,
                });
            }
        }

        private static bool IsCount(string text) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
    }
}
