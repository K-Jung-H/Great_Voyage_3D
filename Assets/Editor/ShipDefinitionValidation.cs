using System.Collections.Generic;
using GreatVoyage.Ships;
using UnityEditor;

namespace GreatVoyage.Editor
{
    public static class ShipDefinitionValidation
    {
        public static List<string> Check(ShipDefinition definition)
        {
            var errors = new List<string>();
            definition.Validate(errors);
            foreach (var space in definition.Spaces)
                if (space.prefab && !PrefabUtility.IsPartOfPrefabAsset(space.prefab))
                    errors.Add(space.type + ": assign a prefab asset, not a Scene object.");
            return errors;
        }
    }
}
