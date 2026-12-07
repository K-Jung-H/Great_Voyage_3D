using System;
using System.Collections.Generic;
using GreatVoyage.Ships;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class ShipDefinitionChecks
    {
        public static string Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit Mode required.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Ships/TestShip.prefab");
            var errors = ShipDefinitionValidation.Check(source.GetComponent<ShipDefinition>());
            if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors));
            var created = new List<GameObject>();
            try
            {
                ShipDefinition Clone()
                {
                    var clone = UnityEngine.Object.Instantiate(source); created.Add(clone);
                    clone.hideFlags = HideFlags.HideAndDontSave;
                    return clone.GetComponent<ShipDefinition>();
                }
                void Expect(ShipDefinition definition, string message)
                {
                    var found = new List<string>(); definition.Validate(found);
                    if (!found.Exists(x => x.Contains(message)))
                        throw new InvalidOperationException("Expected '" + message + "', got: " + string.Join("; ", found));
                }
                var missing = Clone(); var data = new SerializedObject(missing);
                data.FindProperty("spaces").GetArrayElementAtIndex(1).FindPropertyRelative("prefab").objectReferenceValue = null;
                data.ApplyModifiedPropertiesWithoutUndo(); Expect(missing, "missing space prefab"); Expect(missing, "not prepared");

                var duplicate = Clone(); data = new SerializedObject(duplicate);
                data.FindProperty("spaces").GetArrayElementAtIndex(1).FindPropertyRelative("type").intValue = (int)ShipSpaceType.Deck;
                data.ApplyModifiedPropertiesWithoutUndo(); Expect(duplicate, "duplicate space type");

                var mismatch = Clone(); data = new SerializedObject(mismatch);
                data.FindProperty("spaces").GetArrayElementAtIndex(0).FindPropertyRelative("type").intValue = (int)ShipSpaceType.ThirdDeck;
                data.ApplyModifiedPropertiesWithoutUndo(); Expect(mismatch, "prefab declares");

                var badPortal = Clone();
                var spaceObject = UnityEngine.Object.Instantiate(badPortal.Spaces[0].prefab.gameObject); created.Add(spaceObject);
                spaceObject.hideFlags = HideFlags.HideAndDontSave;
                data = new SerializedObject(badPortal);
                data.FindProperty("spaces").GetArrayElementAtIndex(0).FindPropertyRelative("prefab").objectReferenceValue = spaceObject.GetComponent<ShipSpaceDefinition>();
                data.ApplyModifiedPropertiesWithoutUndo();
                var portal = spaceObject.GetComponentInChildren<GreatVoyage.Zones.ZonePortal>(true);
                var portalData = new SerializedObject(portal);
                portalData.FindProperty("destinationPortalId").stringValue = "Missing";
                portalData.ApplyModifiedPropertiesWithoutUndo(); Expect(badPortal, "destination portal not found");
                portalData.FindProperty("destinationPortalId").stringValue = "MainStairs";
                portalData.FindProperty("arrivalLocalPosition").vector3Value = Vector3.one * 10000;
                portalData.ApplyModifiedPropertiesWithoutUndo(); Expect(badPortal, "outside its space bounds");
                portalData.FindProperty("arrivalLocalPosition").vector3Value = Vector3.zero;
                portalData.ApplyModifiedPropertiesWithoutUndo();
                var extra = UnityEngine.Object.Instantiate(portal.gameObject, portal.transform.parent);
                Expect(badPortal, "duplicate Portal ID");
                UnityEngine.Object.DestroyImmediate(extra);
                if (!ShipDefinitionValidation.Check(badPortal).Exists(x => x.Contains("prefab asset")))
                    throw new InvalidOperationException("Scene reference accepted as prefab.");
                var oneWay = Clone();
                var upper = UnityEngine.Object.Instantiate(oneWay.Spaces[0].prefab.gameObject); created.Add(upper);
                var lower = UnityEngine.Object.Instantiate(oneWay.Spaces[1].prefab.gameObject); created.Add(lower);
                // Additional portals in one space may independently link to an existing destination.
                var newPortal = UnityEngine.Object.Instantiate(upper.GetComponentInChildren<GreatVoyage.Zones.ZonePortal>().gameObject, upper.transform);
                var np = new SerializedObject(newPortal.GetComponent<GreatVoyage.Zones.ZonePortal>());
                np.FindProperty("portalId").stringValue = "SecondStairs"; np.ApplyModifiedPropertiesWithoutUndo();
                data = new SerializedObject(oneWay);
                data.FindProperty("spaces").GetArrayElementAtIndex(0).FindPropertyRelative("prefab").objectReferenceValue = upper.GetComponent<ShipSpaceDefinition>();
                data.FindProperty("spaces").GetArrayElementAtIndex(1).FindPropertyRelative("prefab").objectReferenceValue = lower.GetComponent<ShipSpaceDefinition>();
                data.ApplyModifiedPropertiesWithoutUndo();
                if (!oneWay.Validate(errors)) throw new InvalidOperationException("Multiple outgoing portals rejected: " + string.Join("; ", errors));
                return "PASS: valid definition, missing prefab/target, duplicate space/portal, type mismatch, invalid arrival, scene reference rejection, multiple outgoing portals without forced reverse links.";
            }
            finally { foreach (var item in created) if (item) UnityEngine.Object.DestroyImmediate(item); }
        }
    }
}
