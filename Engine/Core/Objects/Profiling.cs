// Unity.Profiling categories and counters that packages touch from static initialisers (Addressables' ProfilerRuntime,
// Unity.Profiling.Core counters): categories carry their id, counter values live in native memory so reads and writes work.
using System;
using System.Runtime.InteropServices;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;

namespace Unity.Profiling
{
    public readonly unsafe partial struct ProfilerCategory
    {
        readonly ushort m_CategoryId;
        static ushort next = 64;

        public ProfilerCategory(string categoryName) { m_CategoryId = Next(); }
        public ProfilerCategory(string categoryName, ProfilerCategoryColor color) { m_CategoryId = Next(); }
        internal ProfilerCategory(ushort category) { m_CategoryId = category; }
        static ushort Next() { lock (typeof(ProfilerCategory)) return next++; }

        public override string ToString() => Name;
        public static implicit operator ushort(ProfilerCategory category) => category.m_CategoryId;
        public string Name => "Category" + m_CategoryId;
        public UnityEngine.Color32 Color => new UnityEngine.Color32(128, 128, 128, 255);

        public static ProfilerCategory Render => new(ProfilerUnsafeUtility.CategoryRender);
        public static ProfilerCategory Scripts => new(ProfilerUnsafeUtility.CategoryScripts);
        public static ProfilerCategory Gui => new(ProfilerUnsafeUtility.CategoryGUI);
        public static ProfilerCategory Physics => new(ProfilerUnsafeUtility.CategoryPhysics);
        public static ProfilerCategory Physics2D => new(ProfilerUnsafeUtility.CategoryPhysics2D);
        public static ProfilerCategory Animation => new(ProfilerUnsafeUtility.CategoryAnimation);
        public static ProfilerCategory Ai => new(ProfilerUnsafeUtility.CategoryAi);
        public static ProfilerCategory Audio => new(ProfilerUnsafeUtility.CategoryAudio);
        public static ProfilerCategory Video => new(ProfilerUnsafeUtility.CategoryVideo);
        public static ProfilerCategory Particles => new(ProfilerUnsafeUtility.CategoryParticles);
        public static ProfilerCategory Lighting => new(ProfilerUnsafeUtility.CategoryLighting);
        public static ProfilerCategory Network => new(ProfilerUnsafeUtility.CategoryNetwork);
        public static ProfilerCategory Loading => new(ProfilerUnsafeUtility.CategoryLoading);
        public static ProfilerCategory Vr => new(ProfilerUnsafeUtility.CategoryVr);
        public static ProfilerCategory Input => new(ProfilerUnsafeUtility.CategoryInput);
        public static ProfilerCategory Memory => new(ProfilerUnsafeUtility.CategoryAllocation);
        public static ProfilerCategory VirtualTexturing => new(ProfilerUnsafeUtility.CategoryVirtualTexturing);
        public static ProfilerCategory FileIO => new(ProfilerUnsafeUtility.CategoryFileIO);
        public static ProfilerCategory Internal => new(ProfilerUnsafeUtility.CategoryInternal);
        internal static ProfilerCategory Any => new(ProfilerUnsafeUtility.CategoryAny);
        internal static ProfilerCategory GPU => new(ProfilerUnsafeUtility.CategoryGPU);
    }
}

namespace Unity.Profiling.LowLevel.Unsafe
{
    public static unsafe partial class ProfilerUnsafeUtility
    {
        static void* Counter(out IntPtr counterPtr, int dataSize)
        {
            var p = NativeMemory.AllocZeroed((nuint)Math.Max(dataSize, 8));
            counterPtr = (IntPtr)p;
            return p;
        }

        public static void* CreateCounterValue(out IntPtr counterPtr, string name, ushort categoryId, MarkerFlags flags, byte dataType, byte dataUnit, int dataSize, ProfilerCounterOptions counterOptions) =>
            Counter(out counterPtr, dataSize);
        internal static void* CreateCounterValue__Unmanaged(out IntPtr counterPtr, byte* name, int nameLen, ushort categoryId, MarkerFlags flags, byte dataType, byte dataUnit, int dataSize, ProfilerCounterOptions counterOptions) =>
            Counter(out counterPtr, dataSize);
        public static void* CreateCounterValue(out IntPtr counterPtr, char* name, int nameLen, ushort categoryId, MarkerFlags flags, byte dataType, byte dataUnit, int dataSize, ProfilerCounterOptions counterOptions) =>
            Counter(out counterPtr, dataSize);
    }
}
