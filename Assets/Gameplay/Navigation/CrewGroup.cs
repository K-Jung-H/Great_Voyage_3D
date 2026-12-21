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
            internal readonly string InventoryId = System.Guid.NewGuid().ToString("N");
            internal readonly CrewMovement Movement;
            internal readonly CrewWork Work;
            internal readonly SimulationZone Origin;
            internal readonly Vector3 Start;
            internal readonly SpriteRenderer Visual;

            internal Member(int id, ShipInstance ship, PlanarActor actor, SpriteRenderer visual)
            {
                Id = id;
                actor.ContactId = id;
                var items = ship.Grid.Catalog.Items;
                actor.EnsureInventory(items, items.CrewSlots);
                Movement = new CrewMovement(ship, actor);
                Work = new CrewWork(ship, Movement);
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
                member.Work.Cancel();
                actor.gameObject.SetActive(false);
                Object.Destroy(actor.gameObject);
            }
        }

        internal void Clear()
        {
            while (members.Count > 0)
                Remove(members[members.Count - 1]);
        }

        internal void Tick(float deltaTime)
        {
            if (deltaTime <= 0 || GameTime.IsPaused(PauseTarget.Crew))
                return;

            for (int i = members.Count - 1; i >= 0; i--)
            {
                if (!members[i].Movement.Actor)
                {
                    members.RemoveAt(i);
                }
            }

            foreach (var member in members)
            {
                member.Work.Prepare(deltaTime);
                member.Movement.Prepare(deltaTime);
            }

            foreach (var member in members)
            {
                member.Movement.Commit();
                member.Work.Commit(deltaTime);
                member.Visual.enabled = member.Movement.Zone.IsVisible;
            }
        }
    }
}
