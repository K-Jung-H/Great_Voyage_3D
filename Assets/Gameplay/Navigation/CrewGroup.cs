using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal sealed class CrewGroup
    {
        internal sealed class Member
        {
            internal readonly int Id;
            internal readonly CrewMovement Movement;
            internal readonly SimulationZone Origin;
            internal readonly Vector3 Start;
            internal readonly SpriteRenderer Visual;

            internal Member(int id, ShipInstance ship, PlanarActor actor, SpriteRenderer visual)
            {
                Id = id;
                actor.ContactId = id;
                Movement = new CrewMovement(ship, actor);
                Origin = actor.CurrentSpace;
                Start = actor.SpacePosition;
                Visual = visual;
            }
        }

        private readonly List<Member> members = new();
        private int nextId;
        internal IReadOnlyList<Member> Members => members;

        internal Member Add(ShipInstance ship, PlanarActor actor, SpriteRenderer visual)
        {
            var member = new Member(++nextId, ship, actor, visual);
            members.Add(member);
            return member;
        }

        internal void Remove(Member member)
        {
            if (!members.Remove(member))
                return;

            var actor = member.Movement.Actor;
            if (actor)
            {
                actor.gameObject.SetActive(false);
                Object.Destroy(actor.gameObject);
            }
        }

        internal void Clear()
        {
            while (members.Count > 0)
                Remove(members[members.Count - 1]);
        }

        internal void Tick(float deltaTime, SimulationZone visible)
        {
            if (deltaTime <= 0 || GameTime.IsPaused)
                return;

            foreach (var member in members)
                member.Movement.Prepare(deltaTime);

            foreach (var member in members)
            {
                member.Movement.Commit();
                member.Visual.enabled = member.Movement.Zone == visible;
            }
        }
    }
}
