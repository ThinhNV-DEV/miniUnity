// Unity 6 renamed or removed some API the hand-written engine implements against the 2022.3 surface. Only compiled against
// a Unity 6 Editor (UNITY_6000_0_OR_NEWER, set in MiniUnity.Common.props). Values match Unity 2022.3.
#if UNITY_6000_0_OR_NEWER
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace UnityEngine
{
    /// <summary>Unity 6 name: PhysicsMaterialCombine.</summary>
    public enum PhysicMaterialCombine { Average = 0, Multiply = 1, Minimum = 2, Maximum = 3 }

    /// <summary>Removed in Unity 6 (JointDrive.mode).</summary>
    public enum JointDriveMode { None = 0, Position = 1, Velocity = 2, PositionAndVelocity = 3 }

    /// <summary>Unity 6 name: PhysicsMaterial. The hand-written implementation keeps the 2022.3 class.</summary>
    public partial class PhysicMaterial : Object { }

    public sealed partial class RectTransform
    {
        /// <summary>Unity 6: LayoutGroup sets it so children get OnRectTransformDimensionsChange.</summary>
        public bool sendChildDimensionsChange { get; set; }
    }

    public partial class Sprite
    {
        /// <summary>Unity 6 uGUI Image asks for secondary textures (normal / mask maps); MiniUnity sprites have none.</summary>
        public int GetSecondaryTextureCount() => 0;
    }

    public sealed partial class CanvasRenderer
    {
        /// <summary>Unity 6 uGUI: secondary sprite textures are not rendered by MiniUnity.</summary>
        public void SetSecondaryTextureCount(int count) { }
        public void SetSecondaryTexture(int index, string name, Texture2D texture) { }
    }

    public sealed partial class SystemInfo
    {
        public static GraphicsFormat GetCompatibleFormat(GraphicsFormat format, GraphicsFormatUsage usage) => format;
    }

    public partial class RenderTexture
    {
        internal static GraphicsFormat GetDepthStencilFormatLegacy(int depthBits, ShadowSamplingMode mode) =>
            GetDepthStencilFormatLegacy(depthBits, mode != ShadowSamplingMode.None);
    }
}

namespace UnityEngineInternal
{
    internal partial class DisplayInternal
    {
        /// <summary>MiniUnity renders a single display.</summary>
        internal static bool IsASecondaryDisplayIndex(int displayIndex) => displayIndex > 0;
    }
}

namespace UnityEngine.UIElements
{
    // uGUI 2.0's EventSystem reads these (UI Toolkit interop) when it is constructed.
    public sealed partial class PanelInputConfiguration
    {
        internal partial struct Settings
        {
            public static Settings Default => new Settings
            {
                m_ProcessWorldSpaceInput = true,
                m_InteractionLayers = -5,
                m_MaxInteractionDistance = float.PositiveInfinity,
                m_DefaultEventCameraIsMainCamera = true,
                m_EventCameras = new Camera[0],
                m_PanelInputRedirection = PanelInputRedirection.AutoSwitch,
            };
        }

        internal Settings settings => Settings.Default;
    }
}

namespace UnityEngine.TextCore.LowLevel
{
    // Unity 6 takes the point size as float.
    public sealed partial class FontEngine
    {
        public static FontEngineError LoadFontFace(Font font, float pointSize) => LoadFontFace(font, (int)System.Math.Round(pointSize));
        public static FontEngineError LoadFontFace(Font font, float pointSize, int faceIndex) => LoadFontFace(font, (int)System.Math.Round(pointSize), faceIndex);
        public static FontEngineError LoadFontFace(string filePath, float pointSize) => LoadFontFace(filePath, (int)System.Math.Round(pointSize));
        public static FontEngineError LoadFontFace(string filePath, float pointSize, int faceIndex) => LoadFontFace(filePath, (int)System.Math.Round(pointSize), faceIndex);
        public static FontEngineError LoadFontFace(string familyName, string styleName, float pointSize) => LoadFontFace(familyName, styleName, (int)System.Math.Round(pointSize));
    }
}
#endif
