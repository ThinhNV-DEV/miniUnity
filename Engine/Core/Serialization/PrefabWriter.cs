using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniUnity
{
    /// <summary>Writes a prefab asset from a GameObject hierarchy (SceneWriter in prefab mode): nested prefab instances are written as
    /// PrefabInstances, and when the root is itself a prefab instance the asset is a prefab variant of that prefab.</summary>
    public static class PrefabWriter
    {
        /// <param name="srcToClone">objects loaded from the asset being overwritten (LoadPrefabContents) → their editable copies: the
        /// copies keep the asset's file ids.</param>
        public static string Write(GameObject root, string path, Dictionary<Object, Object> srcToClone)
        {
            var keep = new Dictionary<Object, long>();
            if (srcToClone != null)
            {
                foreach (var kv in srcToClone) if (kv.Key.m_Asset != null) keep[kv.Value] = kv.Key.m_Asset.FileID;
            }
            else if (path != null && System.IO.File.Exists(AssetIndex.Abs(path)))
            {
                var old = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (old != null) MatchByName(root, old, keep);
            }
            return new SceneWriter(root, keep).Write();
        }

        /// <summary>A new hierarchy saved over an existing prefab keeps the file ids of the objects it replaces, matched by name path and
        /// component type (Unity's name-based replace), so references to the prefab's objects and the YAML stay stable across saves.</summary>
        static void MatchByName(GameObject now, GameObject old, Dictionary<Object, long> keep)
        {
            if (old.m_Asset != null) keep[now] = old.m_Asset.FileID;
            var used = new HashSet<Component>();
            foreach (var c in now.m_Components)
            {
                if (c == null || c.m_Destroyed) continue;
                foreach (var o in old.m_Components)
                    if (o != null && o.GetType() == c.GetType() && o.m_Asset != null && used.Add(o)) { keep[c] = o.m_Asset.FileID; break; }
            }
            var taken = new HashSet<Transform>();
            foreach (var child in now.m_Transform.m_Children)
                foreach (var oc in old.m_Transform.m_Children)
                    if (oc.gameObject.m_Name == child.gameObject.m_Name && taken.Add(oc)) { MatchByName(child.gameObject, oc.gameObject, keep); break; }
        }
    }
}
