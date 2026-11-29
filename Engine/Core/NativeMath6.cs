// Unity 6 renamed the math bindings (Internal_*, `in` parameters, instance externs on readonly structs).
// These forward to the 2022.3-named implementations in NativeMath.cs.
#if UNITY_6000_0_OR_NEWER
using System.Runtime.CompilerServices;
using UnityEngine;
namespace MiniUnity {
    public static partial class Native {
        static ref T R<T>(in T x) => ref Unsafe.AsRef(in x);

        public static void Bounds_Internal_ClosestPoint_Injected(ref Bounds _unity_self, in Vector3 point, out Vector3 ret) => Bounds_ClosestPoint_Injected(ref _unity_self, ref R(point), out ret);
        public static bool Bounds_Internal_Contains(in Bounds _unity_self, in Vector3 point) => Bounds_Contains_Injected(ref R(_unity_self), ref R(point));
        public static float Bounds_Internal_SqrDistance(in Bounds _unity_self, in Vector3 point) => Bounds_SqrDistance_Injected(ref R(_unity_self), ref R(point));
        public static bool Bounds_IntersectRayAABB(in Ray ray, in Bounds bounds, out float dist) => Bounds_IntersectRayAABB_Injected(ref R(ray), ref R(bounds), out dist);

        public static float Matrix4x4_GetDeterminant(in Matrix4x4 _unity_self) => Matrix4x4_GetDeterminant_Injected(ref R(_unity_self));
        public static bool Matrix4x4_IsIdentity(in Matrix4x4 _unity_self) => Matrix4x4_IsIdentity_Injected(ref R(_unity_self));
        public static bool Matrix4x4_ValidTRS(in Matrix4x4 _unity_self) => Matrix4x4_ValidTRS_Injected(ref R(_unity_self));
        public static bool Matrix4x4_Internal_CompareApproximately(in Matrix4x4 a, in Matrix4x4 b, float threshold) => Matrix4x4_CompareApproximately_Injected(ref R(a), ref R(b), threshold);
        public static bool Matrix4x4_Internal_Inverse3DAffine(in Matrix4x4 input, ref Matrix4x4 result) => Matrix4x4_Inverse3DAffine_Injected(ref R(input), ref result);
        public static void Matrix4x4_Internal_Inverse_Injected(in Matrix4x4 m, out Matrix4x4 ret) => Matrix4x4_Inverse_Injected(ref R(m), out ret);
        public static void Matrix4x4_Internal_LookAt_Injected(in Vector3 from, in Vector3 to, in Vector3 up, out Matrix4x4 ret) => Matrix4x4_LookAt_Injected(ref R(from), ref R(to), ref R(up), out ret);
        public static void Matrix4x4_Internal_SetTRS(ref Matrix4x4 m, in Vector3 pos, in Quaternion q, in Vector3 s) => Matrix4x4_TRS_Injected(ref R(pos), ref R(q), ref R(s), out m);
        public static void Matrix4x4_Internal_TRS_Injected(in Vector3 pos, in Quaternion q, in Vector3 s, out Matrix4x4 ret) => Matrix4x4_TRS_Injected(ref R(pos), ref R(q), ref R(s), out ret);
        public static void Matrix4x4_Internal_Transpose_Injected(in Matrix4x4 m, out Matrix4x4 ret) => Matrix4x4_Transpose_Injected(ref R(m), out ret);

        public static void Quaternion_Internal_AngleAxis_Injected(float angle, in Vector3 axis, out Quaternion ret) => Quaternion_AngleAxis_Injected(angle, ref R(axis), out ret);
        public static void Quaternion_Internal_FromToRotation_Injected(in Vector3 fromDirection, in Vector3 toDirection, out Quaternion ret) => Quaternion_FromToRotation_Injected(ref R(fromDirection), ref R(toDirection), out ret);
        public static void Quaternion_Internal_Inverse_Injected(in Quaternion rotation, out Quaternion ret) => Quaternion_Inverse_Injected(ref R(rotation), out ret);
        public static void Quaternion_Internal_Lerp_Injected(in Quaternion a, in Quaternion b, float t, out Quaternion ret) => Quaternion_Lerp_Injected(ref R(a), ref R(b), t, out ret);
        public static void Quaternion_Internal_LerpUnclamped_Injected(in Quaternion a, in Quaternion b, float t, out Quaternion ret) => Quaternion_LerpUnclamped_Injected(ref R(a), ref R(b), t, out ret);
        public static void Quaternion_Internal_Slerp_Injected(in Quaternion a, in Quaternion b, float t, out Quaternion ret) => Quaternion_Slerp_Injected(ref R(a), ref R(b), t, out ret);
        public static void Quaternion_Internal_SlerpUnclamped_Injected(in Quaternion a, in Quaternion b, float t, out Quaternion ret) => Quaternion_SlerpUnclamped_Injected(ref R(a), ref R(b), t, out ret);
        public static void Quaternion_Internal_LookRotation_Injected(in Vector3 forward, in Vector3 upwards, out Quaternion ret) => Quaternion_LookRotation_Injected(ref R(forward), ref R(upwards), out ret);
        public static void Quaternion_Internal_ToAxisAngleRad(in Quaternion q, out Vector3 axis, out float angle) => Quaternion_Internal_ToAxisAngleRad_Injected(ref R(q), out axis, out angle);

        public static void Vector3_Internal_Slerp_Injected(in Vector3 a, in Vector3 b, float t, out Vector3 ret) => Vector3_Slerp_Injected(ref R(a), ref R(b), t, out ret);
        public static void Vector3_Internal_SlerpUnclamped_Injected(in Vector3 a, in Vector3 b, float t, out Vector3 ret) => Vector3_SlerpUnclamped_Injected(ref R(a), ref R(b), t, out ret);
        public static void Vector3_Internal_RotateTowards_Injected(in Vector3 current, in Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta, out Vector3 ret) => Vector3_RotateTowards_Injected(ref R(current), ref R(target), maxRadiansDelta, maxMagnitudeDelta, out ret);
    }
}
#endif
