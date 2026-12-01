using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    /// <summary>Fusion recipes: dropping one defender on another of a listed pair turns them into a hybrid.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Fusion Book", fileName = "FusionBook")]
    public sealed class FusionBook : ScriptableObject
    {
        [Serializable]
        public sealed class Recipe
        {
            public UnitDefinition first;
            public UnitDefinition second;
            public UnitDefinition result;
        }

        public List<Recipe> recipes = new List<Recipe>(8);

        /// <summary>Hybrid of the two types in any order, or null.</summary>
        public UnitDefinition Find(UnitDefinition a, UnitDefinition b)
        {
            if (a == null || b == null) return null;
            for (var i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                if ((recipe.first == a && recipe.second == b) || (recipe.first == b && recipe.second == a)) return recipe.result;
            }

            return null;
        }
    }
}
