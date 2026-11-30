using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Runtime
{
    public sealed class RuntimeResources : MonoBehaviour
    {
        private static readonly List<Object> Owned = new List<Object>(128);

        public static void Track(Object resource)
        {
            if (resource != null && Application.isPlaying) Owned.Add(resource);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < Owned.Count; i++)
                if (Owned[i] != null) Destroy(Owned[i]);
            Owned.Clear();
        }
    }
}
