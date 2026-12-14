using System;
using UnityEngine;

namespace CGD.Combat
{
    // What goes off at a point: a blast, a lingering patch of ground, and a cluster of smaller
    // rounds, each optional. Whatever sets it off supplies the damage and its source
    // (PayloadHit): a projectile's round, an exploding barrel's own numbers. Used by projectile
    // profiles and DeathPayload; any other system that goes off can hold one the same way.
    [Serializable]
    public class Payload
    {
        private const float SurfaceGap = 0.1f;

        public PayloadBlast      Blast   = new();
        public PayloadZone       Zone    = new();
        public ProjectileCluster Cluster = new();

        public void GoOff(in PayloadHit hit)
        {
            Vector3 centre = hit.OnSurface ? hit.Point + hit.Normal * SurfaceGap : hit.Point;

            float radius = Blast.RadiusOr(hit.FallbackRadius);
            if (radius > 0f) Explosion.Detonate(Blast.Request(hit, centre, radius));

            Zone.Leave(hit);
            Cluster.Scatter(hit, centre);
        }
    }
}
