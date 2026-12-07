using System;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class MovementFrameValidation
    {
        public static string Run()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Edit Mode required.");
            var root = new GameObject("Movement frame validation") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                SimulationZone Space(string name, Vector3 position, Quaternion rotation)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(position, rotation);
                    var zone = go.AddComponent<SimulationZone>();
                    var body = go.GetComponent<Rigidbody>();
                    body.isKinematic = true;
                    body.useGravity = false;
                    zone.Configure(name, Vector3.zero, new Bounds(Vector3.zero, new Vector3(8, 4, 8)),
                        Array.Empty<Renderer>(), Array.Empty<Renderer>());
                    var floor = new GameObject("Floor");
                    floor.transform.SetParent(go.transform, false);
                    floor.transform.localPosition = Vector3.down * .25f;
                    floor.layer = 30;
                    floor.AddComponent<BoxCollider>().size = new Vector3(8, .5f, 8);
                    return zone;
                }

                void Require(bool condition, string message)
                {
                    if (!condition) throw new InvalidOperationException(message);
                }

                var space = Space("Own", new Vector3(2000, 0, 0), Quaternion.Euler(15, 30, -12));
                var actorObject = new GameObject("Actor");
                actorObject.transform.SetParent(root.transform, false);
                var actor = actorObject.AddComponent<PlanarActor>();
                actor.TerrainMask = 1 << 30;
                actor.Teleport(space.transform.position, Vector3.forward);
                actor.BindSpace(space);
                var original = actor.SpacePosition;
                var unrelated = new GameObject("Unrelated parent");
                unrelated.transform.SetParent(root.transform, false);
                unrelated.transform.rotation = Quaternion.Euler(60, 20, 45);
                actor.transform.SetParent(unrelated.transform, true);
                space.transform.SetPositionAndRotation(new Vector3(2010, 2, 3), Quaternion.Euler(-18, 70, 8));
                typeof(PlanarActor).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(actor, null);
                Physics.SyncTransforms();
                Require(Vector3.Distance(actor.transform.position, space.transform.TransformPoint(original)) < .001f,
                    $"Actor frame mismatch: actual={actor.transform.position}, expected={space.transform.TransformPoint(original)}, local={original}, frame={actor.CurrentSpace}, saved={actor.SpacePosition}.");
                Require(actor.TryGetArrival(actor.transform.position, out _), "Tilted own floor was not found.");

                // A closer foreign floor must not hide the owned floor in the ray query.
                var foreign = Space("Foreign", space.transform.position + space.transform.up * .1f, space.transform.rotation);
                var obstruction = new GameObject("Foreign obstruction");
                obstruction.transform.SetParent(foreign.transform, false);
                obstruction.transform.localPosition = Vector3.up * .6f;
                obstruction.layer = 29;
                obstruction.AddComponent<BoxCollider>();
                for (int i = 0; i < 40; i++)
                {
                    var extra = new GameObject("Foreign buffer saturation");
                    extra.transform.SetParent(foreign.transform, false);
                    extra.transform.localPosition = Vector3.up * (.12f + i * .001f);
                    extra.layer = 30;
                    extra.AddComponent<BoxCollider>().size = new Vector3(2, .01f, 2);
                }
                Physics.SyncTransforms();
                Require(actor.TryGetArrival(actor.transform.position, out var grounded), "Foreign geometry blocked own arrival.");
                Require(Mathf.Abs(space.transform.InverseTransformPoint(grounded).y) < .001f, "Foreign floor supplied support.");
                var ownObstacle = new GameObject("Own obstruction");
                ownObstacle.transform.SetParent(space.transform, false);
                ownObstacle.transform.localPosition = Vector3.up * .6f;
                ownObstacle.layer = 29;
                ownObstacle.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                Require(!actor.TryGetArrival(actor.transform.position, out _), "Owned obstacle was ignored.");
                UnityEngine.Object.DestroyImmediate(ownObstacle);
                Physics.SyncTransforms();
                var before = actor.transform.position;
                actor.Move(Vector3.right, .1f);
                Require(Vector3.Distance(before, actor.transform.position) > .1f, "Foreign geometry blocked movement.");
                Require(Mathf.Abs(space.transform.InverseTransformPoint(actor.transform.position).y) < .001f, "Movement left the plane.");
                Require(!actor.TryGetArrival(space.transform.TransformPoint(new Vector3(4.1f, 0, 0)), out _), "Outside-space arrival accepted.");

                var target = Space("Target", new Vector3(2030, 5, 0), Quaternion.Euler(28, 0, -20));
                Physics.SyncTransforms();
                Require(actor.TryGetArrival(target.transform.position, target, out _), "Destination plane was not used.");
                Require(actor.CurrentSpace == space, "Arrival validation mutated actor membership.");
                UnityEngine.Object.DestroyImmediate(space.gameObject);
                before = actor.transform.position;
                actor.Move(Vector3.right, 1);
                Require(actor.transform.position == before, "Released-space actor moved without a binding.");
                return "PASS: explicit tilted frame, arbitrary parent, foreign floor/obstacle rejection, movement plane, boundary, destination frame and released-space guard.";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }
    }
}