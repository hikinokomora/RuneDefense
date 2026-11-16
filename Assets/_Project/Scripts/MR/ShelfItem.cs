using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// A figurine standing on the summoning shelf. Pinching near it starts carrying its unit type.
    /// </summary>
    public sealed class ShelfItem : MonoBehaviour
    {
        [SerializeField] private UnitDefinition definition;
        [SerializeField] private string runeName;

        public UnitDefinition Definition => definition;
        public string RuneName => runeName;

        public void Configure(UnitDefinition unitDefinition, string rune)
        {
            definition = unitDefinition;
            runeName = rune;
        }

        /// <summary>Rebuilds the visual model from the unit prefab (editor and runtime).</summary>
        public void BuildVisual()
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
                ObjectUtility.Destroy(transform.GetChild(i).gameObject);

            if (definition == null || definition.prefab == null) return;

            var visual = Instantiate(definition.prefab, transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            var colliders = visual.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++) ObjectUtility.Destroy(colliders[i]);
        }
    }
}
