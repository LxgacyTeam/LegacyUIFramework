using System;
using UnityEngine;

namespace BigCityLegacy.UI
{
    /// <summary>
    /// Saves Unity IMGUI global state and restores it at the end of the frame section.
    /// Use this before drawing mod UI to avoid inheriting game GUI state.
    /// </summary>
    public sealed class LegacyUIGuiScope : IDisposable
    {
        private readonly Matrix4x4 matrix;
        private readonly float previousScale;
        private readonly Vector2 previousScreenOrigin;
        private readonly Color color;
        private readonly Color backgroundColor;
        private readonly bool enabled;
        private readonly int depth;
        private bool disposed;
        private readonly LegacyUIAnimationScope animations;
        private readonly ILegacyUIBackdrop backdrop;

        public LegacyUIGuiScope(int depth = -10000)
            : this(depth, null)
        {
        }

        /// <summary>Use a distinct settings instance for each plugin sharing this framework DLL.</summary>
        public LegacyUIGuiScope(int depth, LegacyUIScaleSettings settings)
            : this(depth, settings, null, null) { }

        public LegacyUIGuiScope(int depth, LegacyUIScaleSettings settings,
            LegacyUIAnimationSettings animationSettings, ILegacyUIBackdrop backdrop = null)
        {
            animations = new LegacyUIAnimationScope(animationSettings, null);
            this.backdrop = LegacyUI.ActiveBackdrop;
            LegacyUI.ActiveBackdrop = backdrop;
            matrix = GUI.matrix;
            previousScale = LegacyUI.ActiveScale;
            previousScreenOrigin = LegacyUI.GuiScreenOrigin;
            color = GUI.color;
            backgroundColor = GUI.backgroundColor;
            enabled = GUI.enabled;
            this.depth = GUI.depth;

            float scale = (settings ?? LegacyUI.ScaleSettings).ResolveScale();
            LegacyUI.ActiveScale = scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            LegacyUI.GuiScreenOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            GUI.color = Color.white;
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUI.depth = depth;

            LegacyUI.EnsureInitialized();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            LegacyUI.ActiveBackdrop = backdrop;
            animations.Dispose();
            GUI.depth = depth;
            GUI.enabled = enabled;
            GUI.backgroundColor = backgroundColor;
            GUI.color = color;
            GUI.matrix = matrix;
            LegacyUI.ActiveScale = previousScale;
            LegacyUI.GuiScreenOrigin = previousScreenOrigin;
        }
    }
}
