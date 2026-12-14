using UnityEngine;

namespace CGD.Level
{
    // Sets up the particle system of one layer of a room's air (AmbientEffectLayer) as its motion
    // says. Two kinds:
    //   - a volume (Drift, Fall, Rise, Creep): emitted from the room's emitter mesh at a steady rate
    //     that keeps `count` particles alive, filled from the start (prewarmed), so the air is
    //     already full when the level opens;
    //   - a burst spot (Burst): a point under the ceiling that throws a handful of fast, falling
    //     particles now and then.
    // Colours are premultiplied for the Ambient Mote shader: rgb scaled by opacity, alpha lowered
    // by the layer's glow, so a glowing layer adds light. Every particle fades in and out over its
    // life. Each system draws from a fixed seed, so a level's air looks the same on every load,
    // and pauses while its room is hidden (RoomCuller). Casts and takes no shadows.
    public static class AmbientParticles
    {
        // Particles one burst throws, and the seconds between a spot's bursts (each skipped by chance).
        private const int BurstCount = 10;
        private const float BurstInterval = 2.5f;
        private const float BurstChance = 0.35f;
        // The Fall layer's leaves and flakes turn as they fall, up to this many degrees a second.
        private const float FallSpinDegrees = 90f;

        public static ParticleSystem AddVolume(GameObject host, AmbientEffectLayer layer, Mesh emitter, int count,
                                               uint seed, Material material)
        {
            ParticleSystem system = Prepare(host, layer, count, seed, material);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = count / layer.MeanLifetime;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType     = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh          = emitter;
            // Between one slice of the emitter and the next, never out of the layer's band (a thin
            // band, such as mist along the floor, is one slice and would otherwise reach under the floor).
            shape.randomPositionAmount = AmbientEmitterMesh.Spread(layer.LowestHeight, layer.HighestHeight);

            Move(system, layer);
            system.Play();
            return system;
        }

        public static ParticleSystem AddBurstSpot(GameObject host, AmbientEffectLayer layer, uint seed, Material material)
        {
            ParticleSystem system = Prepare(host, layer, BurstCount * 2, seed, material);
            ParticleSystem.MainModule main = system.main;
            main.duration        = BurstInterval;
            main.startSpeed      = new ParticleSystem.MinMaxCurve(layer.Speed * 0.3f, layer.Speed);
            main.gravityModifier = 1f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)BurstCount, (short)BurstCount, 1, BurstInterval) { probability = BurstChance } });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius    = 0.05f;
            // The hemisphere opens downward, away from the fitting.
            shape.rotation  = new Vector3(90f, 0f, 0f);

            system.Play();
            return system;
        }

        // A stopped system with what every layer shares: lifetime, size, colour, fade and renderer.
        private static ParticleSystem Prepare(GameObject host, AmbientEffectLayer layer, int maxParticles, uint seed, Material material)
        {
            ParticleSystem system = host.AddComponent<ParticleSystem>();
            // A new system starts playing; its duration and seed can only change while stopped.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed        = seed;

            ParticleSystem.MainModule main = system.main;
            main.duration        = layer.MaxLifetime;
            main.loop            = true;
            main.prewarm         = true;
            main.playOnAwake     = true;
            main.maxParticles    = Mathf.Max(1, maxParticles);
            main.startLifetime   = new ParticleSystem.MinMaxCurve(layer.MinLifetime, layer.MaxLifetime);
            main.startSize       = new ParticleSystem.MinMaxCurve(layer.MinSize, layer.MaxSize);
            main.startSpeed      = 0f;
            main.startColor      = new ParticleSystem.MinMaxGradient(Premultiplied(layer, layer.ColorA), Premultiplied(layer, layer.ColorB));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode     = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode     = ParticleSystemCullingMode.Pause;

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color   = FadeInAndOut();

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial    = material;
            renderer.renderMode        = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows    = false;
            return system;
        }

        // The particles' drift, fall, rise or creep.
        private static void Move(ParticleSystem system, AmbientEffectLayer layer)
        {
            float speed = layer.Speed;
            switch (layer.Motion)
            {
                case AmbientMotion.Drift:
                    Wander(system, speed);
                    break;
                case AmbientMotion.Fall:
                    Velocity(system, Vector3.zero, Vector3.down * speed);
                    Wander(system, speed * 0.5f);
                    Spin(system);
                    break;
                case AmbientMotion.Rise:
                    Velocity(system, Vector3.zero, Vector3.up * speed);
                    Wander(system, speed * 0.3f);
                    break;
                case AmbientMotion.Creep:
                    Velocity(system, new Vector3(-speed, 0f, -speed), new Vector3(speed, 0f, speed));
                    Swell(system);
                    break;
            }
        }

        // Each particle's own velocity, picked between `from` and `to` when it is born.
        private static void Velocity(ParticleSystem system, Vector3 from, Vector3 to)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space   = ParticleSystemSimulationSpace.Local;
            // All three axes must share one curve mode.
            velocity.x = new ParticleSystem.MinMaxCurve(from.x, to.x);
            velocity.y = new ParticleSystem.MinMaxCurve(from.y, to.y);
            velocity.z = new ParticleSystem.MinMaxCurve(from.z, to.z);
        }

        // Slow, smooth wandering, as air moves things that hang in it.
        private static void Wander(ParticleSystem system, float strength)
        {
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled     = true;
            noise.strength    = strength;
            noise.frequency   = 0.25f;
            noise.scrollSpeed = 0.1f;
            noise.quality     = ParticleSystemNoiseQuality.Low;
        }

        private static void Spin(ParticleSystem system)
        {
            ParticleSystem.MainModule main = system.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-FallSpinDegrees * Mathf.Deg2Rad, FallSpinDegrees * Mathf.Deg2Rad);
        }

        // Mist spreads as it creeps.
        private static void Swell(ParticleSystem system)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f));
        }

        // Black and clear at both ends, so the premultiplied colour fades as a whole.
        private static ParticleSystem.MinMaxGradient FadeInAndOut()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.white, 0.2f),
                        new GradientColorKey(Color.white, 0.8f), new GradientColorKey(Color.black, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                        new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(gradient);
        }

        private static Color Premultiplied(AmbientEffectLayer layer, Color color)
        {
            float opacity = layer.Opacity * color.a;
            return new Color(color.r * opacity, color.g * opacity, color.b * opacity, opacity * (1f - layer.Glow));
        }
    }
}
