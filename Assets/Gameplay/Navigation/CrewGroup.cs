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
            internal readonly People.Human Human;
            internal readonly CrewMovement Movement;
            internal readonly CrewWork Work;
            internal readonly CrewStateMachine StateMachine;
            internal readonly SimulationZone Origin;
            internal readonly Vector3 Start;
            internal readonly SpriteRenderer Visual;

            internal Member(int id, ShipInstance ship, PlanarActor actor, SpriteRenderer visual, People.CrewAffiliation role, GameRule rules)
            {
                Id = id;
                actor.ContactId = id;
                Human = actor.Human;
                Movement = new CrewMovement(ship, actor);
                Work = new CrewWork(ship, Movement, rules);
                StateMachine = new CrewStateMachine(ship, Movement, Work, role, rules);
                Origin = actor.CurrentSpace;
                Start = actor.SpacePosition;
                Visual = visual;
            }
        }

        private readonly List<Member> members = new();
        private int nextId;
        internal IReadOnlyList<Member> Members => members;

        internal static PlanarActor CreateActor(ActorMovementProfile profile)
        {
            var actor = new GameObject("Crew").AddComponent<PlanarActor>();
            try
            {
                actor.ConfigureMovement(profile);
                return actor;
            }
            catch
            {
                actor.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(actor.gameObject);
                throw;
            }
        }

        internal Member Add(ShipInstance ship, PlanarActor actor, ActorSpriteView template, People.CrewAffiliation role, GameRule rules)
        {
            var visual = template.CreateVisual(actor, new Color(.35f, 1f, .85f));
            var member = new Member(++nextId, ship, actor, visual, role, rules);
            members.Add(member);
            actor.Disabled += OnActorDisabled;
            return member;
        }

        private void OnActorDisabled(PlanarActor actor)
        {
            Disembark(actor.Human);
        }

        internal bool Disembark(People.Human human)
        {
            var member = members.Find(entry => entry.Human == human);
            if (member == null)
                return false;
            Remove(member);
            return true;
        }

        internal void Remove(Member member)
        {
            if (!members.Remove(member))
                return;

            var actor = member.Movement.Actor;
            if (actor)
            {
                actor.Disabled -= OnActorDisabled;
                member.StateMachine.Detach();
                if (actor.gameObject.activeInHierarchy)
                    actor.gameObject.SetActive(false);
                actor.Human = null;
                Object.Destroy(actor.gameObject);
            }
        }

        internal void ReplaceWith(CrewGroup staged)
        {
            Clear();
            foreach (var member in staged.members)
            {
                member.Movement.Actor.Disabled -= staged.OnActorDisabled;
                member.Movement.Actor.Disabled += OnActorDisabled;
                members.Add(member);
            }
            nextId = staged.nextId;
            staged.members.Clear();
        }

        internal void Clear()
        {
            while (members.Count > 0)
                Remove(members[members.Count - 1]);
        }

        internal int ForceStateAll(ForceSource owner, ActorStateType state, SimulationZone zone = null,
            Vector3 goal = default, Grid.FurniturePlacement item = null, WorkingType type = WorkingType.None)
        {
            int accepted = 0;
            foreach (var member in members)
            {
                if (member.StateMachine.ForceState(owner, state, zone, goal, item, type))
                    accepted++;
            }
            return accepted;
        }

        internal int ReleaseForcedStateAll(ForceSource owner)
        {
            int released = 0;
            foreach (var member in members)
            {
                if (member.StateMachine.ReleaseForcedState(owner))
                    released++;
            }
            return released;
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
                member.StateMachine.Prepare(deltaTime);
            }

            foreach (var member in members)
            {
                member.StateMachine.Commit(deltaTime);
                member.Visual.enabled = member.Movement.Zone.IsVisible;
            }
        }
    }
}
