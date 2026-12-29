using System.Collections.Generic;

namespace GreatVoyage.Items
{
    internal sealed class KnownRecipes
    {
        private readonly HashSet<string> ids = new();
        private readonly List<string> defaults;
        internal List<string> Capture() => new(ids);

        internal void Restore(List<string> saved)
        {
            ids.Clear();
            ids.UnionWith(saved ?? defaults);
            Revision++;
        }

        internal int Revision { get; private set; }

        internal KnownRecipes(IEnumerable<RecipeDefinition> initial)
        {
            foreach (var recipe in initial)
                Discover(recipe);
            defaults = Capture();
        }

        internal bool Contains(RecipeDefinition recipe) => recipe && ids.Contains(recipe.RecipeId);

        internal bool Discover(RecipeDefinition recipe)
        {
            if (!recipe || !ids.Add(recipe.RecipeId))
                return false;
            Revision++;
            return true;
        }
    }
}
