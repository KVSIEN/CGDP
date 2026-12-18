using System.Collections.Generic;
using UnityEngine;

namespace CGD.Combat
{
    public class ActionContext
    {
        public Vector3 Origin;
        public Vector3 Forward;
        public Vector3 Up;
        public Transform SourceRoot;
        // Whoever plays the timeline, for events that pay something back to them (a zone's shield siphon). Null when unknown.
        public HealthManager Owner;

        public Vector3 TargetPoint;
        public bool HasTarget;

        public DamageSource Source;
        public LayerMask HitMask;
        // Scenery hit shapes can't strike through (the timeline's CoverMask); nothing = they reach through walls.
        public LayerMask CoverMask;

        // Set when a timeline delivers reflected damage: every damage event's authored
        // Damage is multiplied by this (so Damage 1 = all of it) and marked as reflected.
        public float DamageScale = 1f;
        public bool  Reflected;

        // Dedup sets: shared across the timeline, or one per event. Not who was struck: see Struck.
        public readonly HashSet<IDamageable> SharedHits = new();
        public HashSet<IDamageable>[] EventHits;
        public int CurrentEventIndex;
        // Hits from events in a hit group, held until every event has ticked (see HitGroups).
        public readonly HitGroups Groups = new();

        public bool DebugDraw;
        public float DebugDuration;

        public bool HitAnything;

        // Set by an event that cannot go ahead (a relocation with nowhere to land): the runner stops the
        // timeline before the events after it go off.
        public bool Cancelled;

        // Everything any hit event has struck so far, each once, whatever dedup the event used.
        // Events that act on the struck (a push, a buff, a heal) read this.
        public readonly HashSet<IDamageable> Struck = new();

        // Optional: the wielder's weapon socket, for events anchored to an animated weapon.
        public Transform Socket;
        public PoseTrail AimTrail;
        public PoseTrail SocketTrail;

        // The timeline frame being ticked, for events that animate over their frames.
        public int Frame;

        // Set when the timeline plays as a weapon's attack: the strike's own hit (rolled damage,
        // crit, armor penetration, effects). Swing hit events deal their authored Damage as a
        // multiple of it, so a weapon's stats reach a timeline-driven attack.
        public bool HasStrike;
        public DamageInfo Strike;

        // The strike's reach in metres (0 = not a weapon attack); swing hit events scale to it.
        public float Reach;

        // Notes a hit event struck `target`, so later events can act on it.
        public void RecordHit(IDamageable target)
        {
            Struck.Add(target);
            HitAnything = true;
        }

        // Lands the hits the hit groups picked this tick; the runner calls it after every event has ticked.
        public void ResolveGroupedHits()
        {
            if (!Groups.HasOffers) return;
            foreach (OfferedHit hit in Groups.TakeWinners()) ActionHits.Apply(this, hit);
        }

        // Applies DamageScale and Reflected to a hit an event built from its own fields.
        public virtual DamageInfo Prepare(DamageInfo info)
        {
            if (DamageScale != 1f) info = info.WithDamageScale(DamageScale);
            return Reflected ? info.AsReflected() : info;
        }

        // Records where the aim and socket are this tick; the runner calls it once per tick.
        public void TrackPoses()
        {
            AimTrail.Update(new Pose(Origin, Quaternion.LookRotation(Forward, Up)));
            if (Socket != null) SocketTrail.Update(new Pose(Socket.position, Socket.rotation));
        }

        public void Clear(int eventCount)
        {
            AimTrail.Reset();
            SocketTrail.Reset();
            SharedHits.Clear();
            Groups.Clear();
            Struck.Clear();
            HitAnything = false;
            Cancelled = false;

            if (EventHits == null || EventHits.Length < eventCount)
                EventHits = new HashSet<IDamageable>[eventCount];

            for (int i = 0; i < eventCount; i++)
            {
                if (EventHits[i] == null)
                    EventHits[i] = new HashSet<IDamageable>();
                else
                    EventHits[i].Clear();
            }
        }
    }
}
