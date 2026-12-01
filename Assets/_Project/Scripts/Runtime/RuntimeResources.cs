using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Owner of runtime-created materials, meshes and audio clips of one scene instance. Resources are
    /// tracked by the instance that is current when they are created and destroyed with it, so a reload
    /// never destroys what the freshly loaded scene has already created (old OnDestroy runs late).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class RuntimeResources : MonoBehaviour
    {
        private static RuntimeResources s_current;
        private static readonly List<Object> s_orphans = new List<Object>(16);
        private readonly List<Object> _owned = new List<Object>(128);

        public static void Track(Object resource)
        {
            if (resource == null || !Application.isPlaying) return;
            if (s_current != null) s_current._owned.Add(resource);
            else s_orphans.Add(resource);
        }

        private void Awake()
        {
            s_current = this;
            // Created before any owner existed (first scene load): this scene owns them.
            _owned.AddRange(s_orphans);
            s_orphans.Clear();
        }

        private void OnDestroy()
        {
            if (s_current == this) s_current = null;
            for (var i = 0; i < _owned.Count; i++)
                if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
        }
    }
}
