// The part of UnityEditor.Build.Content that editor tools query without building anything: the objects an asset holds and their
// types. Addressables' Fast Mode ("Use Asset Database") asks it which types an addressable entry can be loaded as (Texture2D, Sprite…).
using System;
using System.Collections.Generic;
using MiniUnity;
using Object = UnityEngine.Object;

namespace UnityEditor.Build.Content
{
    public partial struct ObjectIdentifier
    {
        GUID m_GUID;
        long m_LocalIdentifierInFile;
        FileType m_FileType;
        string m_FilePath;

        internal ObjectIdentifier(GUID guid, long localId, string filePath)
        {
            m_GUID = guid; m_LocalIdentifierInFile = localId; m_FileType = FileType.MetaAssetType; m_FilePath = filePath ?? "";
        }

        public GUID guid => m_GUID;
        public long localIdentifierInFile => m_LocalIdentifierInFile;
        public FileType fileType => m_FileType;
        public string filePath => m_FilePath ?? "";

        public override string ToString() => $"{{guid: {m_GUID}, fileID: {m_LocalIdentifierInFile}, type: {m_FileType}, path: {filePath}}}";
        public int CompareTo(ObjectIdentifier other)
        {
            int c = m_GUID.CompareTo(other.m_GUID);
            if (c != 0) return c;
            c = m_LocalIdentifierInFile.CompareTo(other.m_LocalIdentifierInFile);
            if (c != 0) return c;
            c = m_FileType.CompareTo(other.m_FileType);
            return c != 0 ? c : string.CompareOrdinal(filePath, other.filePath);
        }
        public static bool operator ==(ObjectIdentifier a, ObjectIdentifier b) => a.CompareTo(b) == 0;
        public static bool operator !=(ObjectIdentifier a, ObjectIdentifier b) => a.CompareTo(b) != 0;
        public static bool operator <(ObjectIdentifier a, ObjectIdentifier b) => a.CompareTo(b) < 0;
        public static bool operator >(ObjectIdentifier a, ObjectIdentifier b) => a.CompareTo(b) > 0;
        public override bool Equals(object obj) => obj is ObjectIdentifier o && o == this;
        public bool Equals(ObjectIdentifier other) => other == this;
        public override int GetHashCode() => HashCode.Combine(m_GUID, m_LocalIdentifierInFile, m_FileType, filePath);

        public static Object ToObject(ObjectIdentifier objectId)
        {
            var path = AssetIndex.PathOf(objectId.m_GUID.ToString());
            var la = string.IsNullOrEmpty(path) ? null : AssetLoader.Load(path);
            return la != null && la.Objects.TryGetValue(objectId.m_LocalIdentifierInFile, out var o) ? o : null;
        }
        public static int ToInstanceID(ObjectIdentifier objectId) { var o = ToObject(objectId); return o != null ? o.GetInstanceID() : 0; }
        public static bool TryGetObjectIdentifier(Object targetObject, out ObjectIdentifier objectId)
        {
            objectId = default;
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(targetObject, out var g, out var id)) return false;
            objectId = new ObjectIdentifier(new GUID(g), id, AssetDatabase.GetAssetPath(targetObject));
            return true;
        }
        public static bool TryGetObjectIdentifier(int instanceID, out ObjectIdentifier objectId) =>
            TryGetObjectIdentifier(Object.FindObjectFromInstanceID(instanceID), out objectId);
    }

    public static partial class ContentBuildInterface
    {
        public static ObjectIdentifier[] GetPlayerObjectIdentifiersInAsset(GUID asset, BuildTarget target)
        {
            var path = AssetIndex.PathOf(asset.ToString());
            var la = string.IsNullOrEmpty(path) ? null : AssetLoader.Load(path);
            if (la == null) return Array.Empty<ObjectIdentifier>();
            var ids = new List<ObjectIdentifier>(la.Order.Count);
            foreach (var id in la.Order) if (la.Objects[id] != null) ids.Add(new ObjectIdentifier(asset, id, path));
            return ids.ToArray();
        }

        public static Type GetTypeForObject(ObjectIdentifier objectID) => ObjectIdentifier.ToObject(objectID)?.GetType();

        public static Type[] GetTypesForObject(ObjectIdentifier objectID)
        {
            var t = GetTypeForObject(objectID);
            return t == null ? Array.Empty<Type>() : new[] { t };
        }

        public static Type[] GetTypeForObjects(ObjectIdentifier[] objectIDs)
        {
            var r = new Type[objectIDs?.Length ?? 0];
            for (int i = 0; i < r.Length; i++) r[i] = GetTypeForObject(objectIDs[i]);
            return r;
        }
    }
}
