using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GreatVoyage.Navigation
{
    [DisallowMultipleComponent]
    public sealed class RoutePreview : MonoBehaviour
    {
        private ZoneSceneLoader loader;
        private ShipInstance ship;
        private SpaceNavigation navigation;
        private CrewGroup group;
        private PlayerInteraction interaction;
        private FurnitureSelection selection;
        private FurniturePlacement inspected;
        private CrewGroup.Member selected;
        private CrewMovement crew => selected?.Movement;
        private PlanarActor actor => crew?.Actor;
        private Route route;
        private bool vectors = true;
        private string status;
        private string hint;
        private ZonePortal[] portals;
        private GUIStyle label;
        private readonly List<Rect> badges = new();

        internal void Bind(ZoneSceneLoader owner, ShipInstance vessel)
        {
            loader = owner;
            ship = vessel;
            group = vessel.Crew;
            interaction = FindAnyObjectByType<PlayerInteraction>();
            selection = interaction ? interaction.GetComponent<FurnitureSelection>() : null;
            navigation = vessel.GetComponent<SpaceNavigation>();
            loader.CurrentZoneChanged += ChangeZone;
            loader.EnvironmentReleased += Clear;
            ChangeZone(loader.CurrentZone);
        }

        private void OnDestroy()
        {
            Clear();
            if (!loader)
                return;

            loader.CurrentZoneChanged -= ChangeZone;
            loader.EnvironmentReleased -= Clear;
        }

        private void ChangeZone(SimulationZone zone)
        {
            inspected = null;
            portals = zone ? zone.GetComponentsInChildren<ZonePortal>() : null;
        }

        private readonly Dictionary<CrewGroup.Member, (SimulationZone zone, Vector3 goal)> pending = new();

        private void HandleDebugMoves(Keyboard keys)
        {
            if (GameTime.DebugOnly && !loader.PlayerInput.TransitionInProgress)
            {
                if (keys.digit6Key.wasPressedThisFrame)
                    PickCrew();
                if (keys.digit2Key.wasPressedThisFrame && selected != null && TryPick(out var point))
                {
                    pending[selected] = (loader.CurrentZone, point);
                    hint = null;
                }
                return;
            }
            if (pending.Count == 0 || GameTime.IsPaused(PauseTarget.Gameplay) ||
                loader.PlayerInput.TransitionLocked || !ship.ShipSimulationActive)
                return;

            foreach (var pair in pending)
            {
                var member = pair.Key;
                if (!member.Movement.Actor || !pair.Value.zone)
                    continue;
                member.Work.Cancel();
                member.Movement.MoveTo(pair.Value.zone, pair.Value.goal);
            }
            pending.Clear();
        }

        private void Clear()
        {
            pending.Clear();
            inspected = null;
            if (interaction)
            {
                interaction.CloseCrewMenu();
            }
            group?.Clear();
            selected = null;
            route = null;
            hint = status = null;
        }

        private void Place(Vector3 point)
        {
            var player = loader.Player.GetComponent<PlanarActor>();
            var template = player.GetComponentInChildren<ActorSpriteView>(true);
            if (!template)
            {
                hint = "Missing player visual";
                return;
            }

            var candidate = new GameObject("Crew").AddComponent<PlanarActor>();
            candidate.ConfigureMovement(player.Profile);
            if (!ship.TryMoveActor(candidate, loader.CurrentZone, point, Vector3.forward))
            {
                Destroy(candidate.gameObject);
                hint = "Cannot place crew here";
                return;
            }

            var visual = template.CreateVisual(candidate, new Color(.35f, 1f, .85f));
            Select(group.Add(ship, candidate, visual));
        }

        private void LateUpdate()
        {
            if (crew != null && !actor)
            {
                Select(group.Members.Count > 0 ? group.Members[0] : null);
            }
            if (crew == null || !loader || !loader.Ready)
                return;

            crew.InspectDirections = vectors && crew.Zone == loader.CurrentZone;
            if (route != crew.Path)
                ShowPlan();
        }

        private void Select(CrewGroup.Member member)
        {
            if (crew != null)
            {
                crew.InspectDirections = false;
            }
            selected = member;
            route = null;
            hint = status = null;
            if (crew == null)
                return;

            if (crew.Destination)
                ShowPlan();
            else
                status = "Pick goal with 2";
        }

        private void PickCrew()
        {
            if (Mouse.current == null)
                return;

            var ray = loader.PlayerInput.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            float nearest = float.PositiveInfinity;
            foreach (var member in group.Members)
            {
                if (member.Movement.Zone == loader.CurrentZone &&
                    member.Movement.Actor.Body.Raycast(ray, out var hit, nearest))
                {
                    nearest = hit.distance;
                    Select(member);
                }
            }
        }

        private void Update()
        {
            if (!loader || !loader.Ready)
                return;

            var keys = Keyboard.current;
            if (keys == null)
                return;

            if (loader.PlayerInput.InventoryOpen)
                return;

            if (Debug.isDebugBuild)
                HandleDebugMoves(keys);
            if (keys.digit0Key.wasPressedThisFrame && !GameTime.IsPaused(PauseTarget.Crew))
            {
                Clear();
                return;
            }

            if (keys.vKey.wasPressedThisFrame)
                vectors = !vectors;

            if (GameTime.IsPaused(PauseTarget.Crew) || loader.PlayerInput.TransitionLocked)
                return;

            // Temporary sample supplies until R23 purchases provide a source of goods.
            if (keys.f8Key.wasPressedThisFrame)
            {
                var bag = loader.Player.GetComponent<PlanarActor>().Inventory;
                foreach (var id in new[] { "jerky", "meat", "repair_tool", "sword" })
                {
                    if (bag.Catalog.TryGetIndex(id, out int index))
                    {
                        Items.InventoryTransfer.Add(bag, index, Mathf.Min(12, bag.Catalog[index].MaxStack), true);
                    }
                }
                return;
            }

            if (keys.gKey.wasPressedThisFrame && selected != null)
            {
                interaction?.CloseCrewMenu();
                selected.Work.Cancel();
                hint = status = null;
                return;
            }
            if (loader.PlayerInput.ChoosingWork)
                return;
            if (keys.hKey.wasPressedThisFrame || keys.jKey.wasPressedThisFrame || keys.kKey.wasPressedThisFrame)
            {
                InspectHealth(keys);
                return;
            }
            if (keys.fKey.wasPressedThisFrame)
            {
                IssueWork();
                return;
            }
            if (keys.digit6Key.wasPressedThisFrame)
                PickCrew();
            else if (keys.digit7Key.wasPressedThisFrame && selected != null)
            {
                group.Remove(selected);
                Select(group.Members.Count > 0 ? group.Members[0] : null);
            }
            else if (keys.digit8Key.wasPressedThisFrame || keys.digit9Key.wasPressedThisFrame)
            {
                foreach (var member in group.Members)
                {
                    if (member.Work.Active)
                    {
                        if (keys.digit9Key.wasPressedThisFrame)
                        {
                            member.Work.Cancel();
                        }
                        continue;
                    }
                    if (keys.digit8Key.wasPressedThisFrame)
                        member.Movement.Resume();
                    else if (member.Movement.Active)
                        member.Movement.Stop();
                }
            }
            else if (keys.digit1Key.wasPressedThisFrame)
            {
                if (TryPick(out var point))
                {
                    Place(point);
                }
            }
            else if (keys.digit2Key.wasPressedThisFrame)
            {
                if (crew == null)
                {
                    hint = "Select a start with 1";
                    return;
                }

                if (TryPick(out var point))
                {
                    selected.Work.Cancel();
                    crew.MoveTo(loader.CurrentZone, point);
                    ShowPlan();
                }
            }
            else if (selected != null && selected.Work.Active)
            {
                if (keys.digit5Key.wasPressedThisFrame)
                {
                    selected.Work.Cancel();
                }
            }
            else if (keys.digit3Key.wasPressedThisFrame)
            {
                Calculate();
            }
            else if (keys.digit4Key.wasPressedThisFrame && crew != null)
            {
                if (!crew.Destination)
                    hint = "Select a goal with 2";
                else
                    crew.Resume();
            }
            else if (keys.digit5Key.wasPressedThisFrame && crew != null && crew.Active)
            {
                crew.Stop();
            }
        }

        private FurniturePlacement PickFurniture()
        {
            if (!selection || Mouse.current == null ||
                EventSystem.current && EventSystem.current.IsPointerOverGameObject())
                return null;

            var camera = loader.PlayerInput.ViewCamera;
            var cursor = Mouse.current.position.ReadValue();
            if (!camera.pixelRect.Contains(cursor))
                return null;
            return selection.Pick(camera.ScreenPointToRay(cursor), camera.farClipPlane, loader.CurrentZone, ship.Grid);
        }

        private void InspectHealth(Keyboard keys)
        {
            inspected = PickFurniture();
            if (!inspected || inspected.Machine == null)
            {
                hint = "Point at functional furniture";
                return;
            }

            hint = null;
            if (keys.hKey.wasPressedThisFrame)
            {
                inspected.ApplyDamage(keys.shiftKey.isPressed ? 1 : 10);
            }
            else if (keys.jKey.wasPressedThisFrame)
            {
                inspected.RestoreAtShipyard();
            }
            else if (inspected.CurrentHp > 0)
            {
                var machine = inspected.Machine;
                machine.SetDisabled(machine.State != FurnitureStateType.Disabled);
            }
        }

        private void IssueWork()
        {
            hint = "Select crew and point at usable furniture";
            if (selected == null || !interaction)
                return;

            if (Mouse.current == null || EventSystem.current && EventSystem.current.IsPointerOverGameObject())
                return;
            var ray = loader.PlayerInput.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            Items.FieldItem pickup = null;
            float closest = float.PositiveInfinity;
            foreach (var drop in loader.CurrentZone.FieldItems)
            {
                if (drop.HitSprite(ray, out float distance) && distance < closest)
                {
                    closest = distance;
                    pickup = drop;
                }
            }
            if (pickup)
            {
                hint = selected.Work.Collect(pickup) ? null : "No room for this item";
                status = null;
                return;
            }

            var item = PickFurniture();
            if (interaction.ChooseForCrew(selected.Work, item))
            {
                inspected = item;
                hint = status = null;
            }
        }

        private bool TryPick(out Vector3 point)
        {
            point = default;
            hint = "Pick a walkable floor in the current space";
            var mouse = Mouse.current;
            var camera = loader.PlayerInput.ViewCamera;
            var zone = loader.CurrentZone;
            if (mouse == null || !camera || !zone ||
                (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) ||
                !navigation.TryGet(zone.Id, out var space))
                return false;

            var cursor = mouse.position.ReadValue();
            if (!camera.pixelRect.Contains(cursor))
                return false;

            var ray = camera.ScreenPointToRay(cursor);
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(ray, camera.farClipPlane, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<SimulationZone>() != zone)
                {
                    continue;
                }

                nearest = hit.distance;
                point = zone.transform.InverseTransformPoint(hit.point);
            }

            if (float.IsInfinity(nearest) || !space.TryCalculateLocalPath(point, point, out var path, out _) ||
                path.Corners.Count == 0)
                return false;

            point = path.Corners[0];
            return true;
        }

        private void Calculate()
        {
            if (crew == null || !crew.Destination)
            {
                hint = "Select start and goal first";
                return;
            }

            crew.Recalculate();
            ShowPlan();
        }

        private void ShowPlan()
        {
            hint = null;
            route = crew.Path;
            if (!crew.Destination)
            {
                status = null;
                return;
            }
            status = $"{crew.Zone.Id}  >  {crew.Destination.Id}";
            if (route == null)
                return;

            int transitions = 0;
            int waypoints = 0;
            string stairs = "";
            foreach (var step in route.Segments)
            {
                if (step.IsTransition)
                {
                    transitions++;
                    stairs += " " + step.Transition.ExitId;
                }
                else
                {
                    waypoints += Mathf.Max(0, step.Walk.Corners.Count - 2);
                }
            }

            status += $"\n{route.TotalLength:F2} m     Transfers {transitions}{stairs}     Corners {waypoints}";
        }

        private static string Describe(CrewGroup.Member member)
        {
            var job = member.Work;
            if (job.Delivery != null)
                return job.Delivery;
            if (job.Working)
                return $"{job.Requested} {job.Seconds:F1}s";
            if (job.Active)
                return (job.Waiting ? "Waiting " : "Move > ") + job.Requested;
            return member.Movement.Active ? "Move" : "Idle";
        }

        private void DrawMember(CrewGroup.Member member, Vector2 position)
        {
            bool compact = group.Members.Count > 12 && selected != member;
            string prefix = member == selected ? "> " : "";
            string title = compact ? $"#{member.Id}" : $"{prefix}#{member.Id}  {Describe(member)}";
            float width = label.CalcSize(new GUIContent(title)).x + 14;
            var rect = new Rect(position.x - width / 2, position.y - 78, width, 20);
            if (!compact)
            {
                for (int i = 0; i < badges.Count; i++)
                {
                    if (rect.Overlaps(badges[i]))
                    {
                        rect.y = badges[i].y - 22;
                        i = -1;
                    }
                }
                if (rect.y < position.y - 80)
                {
                    Fill(new Rect(rect.center.x, rect.yMax, 1, position.y - 40 - rect.yMax), Color.gray, 0);
                }
                badges.Add(rect);
            }
            Badge(rect, title);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !loader || !loader.Ready)
                return;

            var camera = loader.PlayerInput.ViewCamera;
            var zone = loader.CurrentZone;
            if (!camera || !zone)
                return;

            label ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            label.normal.textColor = Color.white;
            if (GameTime.IsPaused(PauseTarget.Crew))
            {
                DrawGoal(camera, zone);
                if (GameTime.DebugOnly && pending.Count > 0)
                    Badge(new Rect(12, 48, 200, 24), $"Queued moves: {pending.Count}");
                return;
            }

            if (inspected && inspected.Zone == zone && inspected.Machine != null)
            {
                var machine = inspected.Machine;
                var repair = ActorStateType.Repair;
                string health = $"{inspected.TypeId}    HP {inspected.CurrentHp}/{inspected.Definition.MaxHp}    {machine.State}";
                string demand = $"Repair {machine.Assigned(repair)}/{machine.Required(repair)}    {machine.WorkSeconds(repair):F1}s";
                Badge(new Rect(Screen.width - 366, 12, 354, 66),
                    health + "\n" + demand + "\nH Damage    K Disable/Enable    J Shipyard");
            }

            bool stale = route != null && !route.IsCurrent;
            if (route != null && !stale)
            {
                DrawRoute(camera, zone);
            }

            if (selected != null && selected.Origin == zone)
            {
                Mark(camera, zone.transform.TransformPoint(selected.Start), Color.green, 14);
            }

            if (portals != null)
            {
                foreach (var portal in portals)
                {
                    if (!portal || !Project(camera, portal.TriggerCenter, out var pos))
                    {
                        continue;
                    }

                    Badge(new Rect(pos.x - 33, pos.y - 34, 66, 21), portal.PortalId + " / E");
                }
            }

            badges.Clear();
            foreach (var member in group.Members)
            {
                if (member.Movement.Actor && member.Movement.Zone == zone && Project(camera, member.Movement.Actor.transform.position, out var pos))
                {
                    DrawMember(member, pos);
                }
            }

            if (vectors && selected != null && selected.Visual.enabled)
                DrawDirections(camera);

            DrawGoal(camera, zone);
            var message = stale ? "Route invalidated   /   3 to recalculate" : status;
            string text = zone.Id + "    |    1 Add   2 Goal   3 Retry   0 Clear\n6 Select   7 Remove   8 All move   9 All stop\n4 Move   5 Stop   V Vectors";
            text += "   F Work   G Cancel";
            if (crew != null)
            {
                text += $"\n#{selected.Id} {crew.Zone.Id}   {(selected.Work.Active ? Describe(selected) : crew.State)}";
                var bag = selected.Work.Bag;
                if (bag != null && bag.Occupied > 0)
                {
                    text += "\nBag";
                    for (int i = 0; i < bag.Capacity; i++)
                    {
                        var stack = bag[i];
                        if (!stack.IsEmpty)
                        {
                            text += $"   {bag.Catalog[stack.ItemIndex].ItemId} x{stack.Count}";
                        }
                    }
                }
            }
            if (!string.IsNullOrEmpty(message))
            {
                text += "\n" + message;
            }

            if (hint != null)
            {
                text += "\n" + hint;
            }

            if (crew != null && crew.Destination)
                text += $"\n{GoalLabel}   Left {actor.RemainingTransfers} stairs / {actor.RemainingCorners} corners";

            float height = label.CalcSize(new GUIContent(text)).y + 14;
            float bottom = loader.PlayerInput.ChoosingWork ? 145 : 12;
            Badge(new Rect(12, Screen.height - height - bottom, Mathf.Min(480, Screen.width - 24), height), text);
        }

        private string GoalLabel => $"Goal   {crew.Destination.Id}   X {crew.Goal.x:F2}   Z {crew.Goal.z:F2}";

        private void DrawGoal(Camera camera, SimulationZone zone)
        {
            if (crew == null || !crew.Destination)
                return;

            if (crew.Destination == zone)
            {
                var world = zone.transform.TransformPoint(crew.Goal);
                Mark(camera, world, Color.red, 14);
                if (crew.Active && !crew.Running && Project(camera, world, out var pos))
                    Badge(new Rect(pos.x - 28, pos.y + 10, 56, 20), "Goal");
            }

            if (GameTime.IsPaused(PauseTarget.Crew))
                Badge(new Rect(12, 12, 240, 24), GoalLabel);
        }

        private void DrawRoute(Camera camera, SimulationZone zone)
        {
            foreach (var step in route.Segments)
            {
                if (step.IsTransition)
                {
                    var link = step.Transition;
                    if (link.From == zone)
                    {
                        Mark(camera, zone.transform.TransformPoint(link.Goal), new Color(.8f, .32f, 1), 13);
                    }

                    if (link.To == zone)
                    {
                        Mark(camera, zone.transform.TransformPoint(link.Arrival), new Color(.8f, .32f, 1), 13);
                    }

                    continue;
                }

                if (step.Walk.Zone != zone)
                {
                    continue;
                }

                var points = step.Walk.Corners;
                for (int i = 1; i < points.Count; i++)
                {
                    var a = zone.transform.TransformPoint(points[i - 1]);
                    var b = zone.transform.TransformPoint(points[i]);
                    if (Project(camera, a, out var from) && Project(camera, b, out var to))
                    {
                        Line(from, to, Color.yellow);
                    }
                }

                for (int i = 1; i < points.Count - 1; i++)
                {
                    Mark(camera, zone.transform.TransformPoint(points[i]), new Color(.15f, .6f, 1), 10);
                }
            }
        }

        private void Badge(Rect rect, string text)
        {
            Fill(rect, new Color(.03f, .075f, .13f, .9f), 5);
            GUI.Label(rect, text, label);
        }

        private static bool Project(Camera camera, Vector3 world, out Vector2 point)
        {
            var projected = camera.WorldToScreenPoint(world);
            point = new Vector2(projected.x, Screen.height - projected.y);
            return projected.z > camera.nearClipPlane;
        }

        private static void Mark(Camera camera, Vector3 world, Color color, float size)
        {
            if (!Project(camera, world, out var pos))
                return;

            var rect = new Rect(pos.x - size / 2, pos.y - size / 2, size, size);
            Fill(new Rect(rect.x - 2, rect.y - 2, size + 4, size + 4), Color.black, size);
            Fill(rect, color, size);
        }

        private void DrawDirections(Camera camera)
        {
            if (!crew.Running || !Project(camera, actor.transform.position, out var center))
                return;

            for (int i = 0; i < 8; i++)
            {
                var axis = PlanarActor.InputDirection(i);
                var color = (crew.Restricted & (1 << i)) != 0 ? Color.red : Color.gray;
                Draw(axis, 19, color);
            }

            Draw(crew.TargetDirection, 74, Color.cyan);
            Draw(crew.Input, 54, Color.green);
            Draw(crew.Travel, 34, new Color(1, .48f, .08f));

            void Draw(Vector3 direction, float length, Color color)
            {
                if (direction == Vector3.zero ||
                    !Project(camera, actor.transform.position + direction.normalized, out var end))
                    return;

                var tip = center + (end - center).normalized * length;
                Line(center, tip, color);
                Fill(new Rect(tip.x - 4, tip.y - 4, 8, 8), color, 4);
            }
        }

        private static void Line(Vector2 from, Vector2 to, Color color)
        {
            var delta = to - from;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
            Fill(new Rect(from.x, from.y - 3, delta.magnitude, 6), Color.black, 0);
            Fill(new Rect(from.x, from.y - 2, delta.magnitude, 4), color, 0);
            GUI.matrix = matrix;
        }

        private static void Fill(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
