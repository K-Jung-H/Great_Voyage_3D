using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.People;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Ships
{
    public sealed partial class ShipInstance
    {
        internal ShipSnapshot CaptureShip(ZoneSceneLoader zones)
        {
            var layout = grid.CaptureLayout();
            var inventory = new InventoryData();
            inventory.ReadShip(this, layout);
            return new ShipSnapshot
            {
                instanceId = grid.OwnerId,
                definitionId = definition.ShipTypeId,
                position = carrier.position,
                heading = movingPlatform ? movingPlatform.Heading : carrier.eulerAngles.y,
                simulationActive = ShipSimulationActive,
                layout = layout,
                inventory = inventory,
                crew = CaptureCrew(zones, inventory)
            };
        }

        internal CrewSnapshot CaptureCrew(ZoneSceneLoader zones, InventoryData inventory)
        {
            var data = new CrewSnapshot();
            ActorRecord Pose(PlanarActor actor)
            {
                var row = new ActorRecord
                {
                    person = actor.Human.Id, zone = actor.CurrentSpace.Id, position = actor.SpacePosition,
                    forward = actor.SpaceFacing
                };
                data.aboard.Add(row);
                return row;
            }

            Pose(zones.Player.GetComponent<PlanarActor>());
            var deliveries = new HashSet<string>();
            foreach (var order in inventory.deliveries)
                deliveries.Add(order.crew);
            foreach (var member in Crew.Members)
            {
                var motion = member.Movement;
                var row = Pose(motion.Actor);
                member.StateMachine.CaptureBehavior(row);
                if ((member.Work.Collecting || member.Work.Requested == WorkingType.Transport ||
                    motion.Actor.AssignedWork == WorkingType.Transport) && !deliveries.Contains(row.person))
                {
                    row.command = CommandType.Autonomous;
                    continue;
                }
                if (member.Work.Active)
                {
                    row.furniture = member.Work.FurnitureId;
                    row.work = member.Work.Requested;
                }
                else if (motion.Actor.AssignedWork != WorkingType.None)
                {
                    row.furniture = motion.Actor.Assignment.Item.InstanceId;
                    row.work = motion.Actor.AssignedWork;
                }
                else if (motion.Destination && motion.Actor.Assignment == null)
                {
                    row.destination = motion.Destination.Id;
                    row.goal = motion.Goal;
                    row.moving = motion.Active;
                }
            }
            data.count = data.aboard.Count;
            return data;
        }

        internal bool RestoreShip(ZoneSceneLoader zones, PopulationData people, ShipSnapshot saved, out string error)
        {
            if (saved == null || saved.instanceId != grid.OwnerId || saved.definitionId != definition.ShipTypeId ||
                !float.IsFinite(saved.position.sqrMagnitude) || !float.IsFinite(saved.heading))
            {
                error = "Incompatible ship or pose.";
                return false;
            }

            return RestorePeople(zones, people, saved.crew, saved.layout, saved.inventory, out error, saved);
        }

        internal bool RestorePeople(ZoneSceneLoader zones, PopulationData people, CrewSnapshot crew,
            FurnitureLayout layout, InventoryData inventory, out string error, ShipSnapshot saved = null)
        {
            using var candidate = new PopulationRestore(zones, people);
            try
            {
                zones.Population.ReadPeople(people, candidate);
                candidate.ReadCrew(crew);
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return false;
            }
            if (saved == null)
                return RestoreContents(layout, inventory, candidate, out error);

            // 실패 시 선박 좌표계를 먼저 되돌린 뒤 candidate.Dispose가 선장의 로컬 자세를 복원한다.
            var oldPosition = carrier.position;
            var oldRotation = carrier.rotation;
            bool applied = false;
            try
            {
                carrier.SetPositionAndRotation(saved.position, Quaternion.Euler(0, saved.heading, 0));
                PublishPoses();
                applied = RestoreContents(layout, inventory, candidate, out error);
                if (applied)
                {
                    if (movingPlatform)
                        movingPlatform.RestoreHeading(saved.heading);
                    SetShipSimulationActive(saved.simulationActive);
                }
                return applied;
            }
            finally
            {
                if (!applied)
                {
                    carrier.SetPositionAndRotation(oldPosition, oldRotation);
                    PublishPoses();
                }
            }
        }

        private bool RestoreContents(FurnitureLayout layout, InventoryData inventory, PopulationRestore people,
            out string error)
        {
            if (inventory == null || layout == null)
            {
                error = "Missing ship contents.";
                return false;
            }
            using var stores = new InventoryRestore(this, inventory, layout, people);
            try
            {
                people?.Stage();
                stores.Prepare();
            }
            catch (Exception exception)
            {
                error = "Ship preparation failed: " + exception.Message;
                return false;
            }

            var plan = new RestorePlan(this, people, inventory, stores);
            return grid.TryRestoreLayout(layout, plan, out error);
        }

        internal sealed class RestorePlan
        {
            private readonly ShipInstance ship;
            private readonly InventoryData inventory;
            internal readonly PopulationRestore People;
            internal readonly InventoryRestore Stores;

            internal RestorePlan(ShipInstance ship, PopulationRestore people, InventoryData inventory, InventoryRestore stores)
            {
                this.ship = ship;
                this.inventory = inventory;
                People = people;
                Stores = stores;
            }

            internal void ValidateWorkers(Dictionary<string, PlanarActor> remaining)
            {
                People?.ValidateWorkers(remaining, Stores.Layout, inventory);
            }

            internal void Commit()
            {
                var layout = Stores.Layout;
                ship.Grid.KnownRecipes?.Restore(layout.recipeVersion == 1 ? layout.recipes : null);
                People?.Commit();
                Stores.Commit();
                foreach (var item in ship.Grid.Furniture)
                    item.Machine?.AttachWorkers();
                People?.Resume();
                Stores.ResumeDeliveries();
            }
        }
    }
}
