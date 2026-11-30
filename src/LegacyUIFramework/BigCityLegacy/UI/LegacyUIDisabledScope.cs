using System;
using UnityEngine;

namespace BigCityLegacy.UI
{
    /// <summary>Disables one control or a group without enabling an already disabled parent.</summary>
    public sealed class LegacyUIDisabledScope : IDisposable
    {
        private readonly bool previous;
        private bool disposed;

        public LegacyUIDisabledScope(bool disabled = true)
        {
            previous = GUI.enabled;
            GUI.enabled = previous && !disabled;
        }

        public void Dispose()
        {
            if (disposed) return;
            GUI.enabled = previous;
            disposed = true;
        }
    }

    // Applied at individual drawing sites, never to the enclosing group: nested
    // disabled scopes must not repeatedly darken their children.
    internal struct LegacyUIDisabledVisualScope : IDisposable
    {
        private readonly Color previous;
        internal LegacyUIDisabledVisualScope(bool icon = false)
        {
            previous = GUI.color;
            if (GUI.enabled) return;
            if (icon)
                GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * Mathf.Clamp01(LegacyUI.Palette.DisabledIconAlpha));
            else
            {
                float brightness = Mathf.Clamp01(LegacyUI.Palette.DisabledBrightness);
                GUI.color = new Color(previous.r * brightness, previous.g * brightness, previous.b * brightness, previous.a);
            }
        }
        public void Dispose() { GUI.color = previous; }
    }
}
