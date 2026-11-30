using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace BigCityLegacy.UI
{
    /// <summary>
    /// Main immediate-mode UI facade. Contains helpers for the default BigCityLegacy visual style.
    /// </summary>
    public static class LegacyUI
    {
        private static LegacyUITheme theme;
        /// <summary>Effective element state, including any disabled parent group.</summary>
        public static bool IsDisabled { get { return !GUI.enabled; } }
        public static LegacyUIDisabledScope DisabledScope(bool disabled = true)
        { return new LegacyUIDisabledScope(disabled); }

        private static readonly LegacyUIScaleSettings globalScaleSettings = new LegacyUIScaleSettings();
        internal static float ActiveScale = 1f;
        internal static Vector2 GuiScreenOrigin;
        internal static Vector2 ScrollClipOffset;
        internal static int ScrollClipDepth;
        private static readonly LegacyUIAnimationSettings animationSettings = new LegacyUIAnimationSettings();
        internal static LegacyUIAnimationSettings ActiveAnimations;
        internal static int AnimationOwner;
        internal static ILegacyUIBackdrop ActiveBackdrop;
        // Only an explicitly configured window alpha is inherited by child panels.
        // The blur-specific default and tint are local to the window background.
        internal static float? ActivePanelBackgroundAlpha;
        public static LegacyUIAnimationSettings AnimationSettings { get { return animationSettings; } }
        internal static LegacyUIAnimationSettings CurrentAnimations { get { return ActiveAnimations ?? animationSettings; } }
        public static LegacyUIAnimationScope WithAnimations(LegacyUIAnimationSettings settings)
        { return new LegacyUIAnimationScope(settings, null); }


        /// <summary>Defaults used by LegacyUIGuiScope unless that plugin provides its own settings.</summary>
        public static LegacyUIScaleSettings ScaleSettings { get { return globalScaleSettings; } }

        /// <summary>Current scale inside an IMGUI scope (1 outside one).</summary>
        public static float Scale { get { return ActiveScale; } }

        /// <summary>Virtual screen size available at the current scale.</summary>
        public static Vector2 VirtualScreenSize
        {
            get { return new Vector2(Screen.width / Mathf.Max(0.001f, ActiveScale),
                                     Screen.height / Mathf.Max(0.001f, ActiveScale)); }
        }

        /// <summary>Mouse position in current virtual GUI coordinates for manual hit-testing.</summary>
        public static Vector2 MousePosition
        {
            get
            {
                Event e = Event.current;
                if (e == null) return Vector2.zero;
                // IMGUI's Event position is in the active GUI coordinate system.
                // Do NOT multiply it by GUI.matrix.inverse: Unity already resolves
                // the GUI event/clip coordinate space. Applying the inverse again
                // offsets drags and hit tests whenever the UI scale is not 1x.
                // Unlike LegacyInput.MousePosition, this also works inside GUI clips.
                return e.mousePosition;
            }
        }

        /// <summary>Scale a group around a pivot in its current virtual coordinate system.</summary>
        public static LegacyUIScaleScope WithScale(float multiplier, Vector2 pivot)
        {
            return new LegacyUIScaleScope(multiplier, pivot);
        }

        /// <summary>Screen-space (physical GUI pixel) rect for the game input blocker.</summary>
        public static Rect ToPhysicalRect(Rect virtualRect)
        {
            Matrix4x4 matrix = GUI.matrix;
            Vector3 a = matrix.MultiplyPoint3x4(new Vector3(virtualRect.xMin, virtualRect.yMin, 0f));
            Vector3 b = matrix.MultiplyPoint3x4(new Vector3(virtualRect.xMax, virtualRect.yMax, 0f));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                                   Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        public static LegacyUIScaleScope WithScale(float multiplier)
        {
            return new LegacyUIScaleScope(multiplier, Vector2.zero);
        }

        private static readonly List<LegacyUITheme> themeStack = new List<LegacyUITheme>();
        private static readonly List<LegacyUIContentTracker> contentTrackerStack = new List<LegacyUIContentTracker>();

        public static string Version = GetInformationalVersion();

        private static string GetInformationalVersion()
        {
            try
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(
                    typeof(AssemblyInformationalVersionAttribute),
                    false);

                if (attributes != null && attributes.Length > 0)
                {
                    AssemblyInformationalVersionAttribute attribute =
                        attributes[0] as AssemblyInformationalVersionAttribute;

                    if (attribute != null && !string.IsNullOrEmpty(attribute.InformationalVersion))
                        return attribute.InformationalVersion;
                }
            }
            catch
            {
            }

            return "???";
        }

        public static LegacyUITheme Theme
        {
            get
            {
                EnsureInitialized();
                if (themeStack.Count > 0)
                {
                    return themeStack[themeStack.Count - 1];
                }
                return theme;
            }
        }

        /// <summary>
        /// Base global theme used when no scoped theme is active.
        /// </summary>
        public static LegacyUITheme GlobalTheme
        {
            get
            {
                EnsureInitialized();
                return theme;
            }
        }

        public static LegacyUIStyles Styles
        {
            get { return Theme.Styles; }
        }

        public static LegacyUITextures Textures
        {
            get { return Theme.Textures; }
        }

        public static LegacyUIPalette Palette
        {
            get { return Theme.Palette; }
        }

        public static void SetTheme(LegacyUITheme newTheme)
        {
            theme = newTheme ?? new LegacyUITheme();
        }

        /// <summary>
        /// Temporarily uses a theme for a group of IMGUI calls without changing the global theme.
        /// </summary>
        public static LegacyUIThemeScope WithTheme(LegacyUITheme scopedTheme)
        {
            EnsureInitialized();
            return new LegacyUIThemeScope(scopedTheme);
        }

        /// <summary>
        /// Alias for WithTheme, useful when the call site reads better as a scope.
        /// </summary>
        public static LegacyUIThemeScope ThemeScope(LegacyUITheme scopedTheme)
        {
            return WithTheme(scopedTheme);
        }

        public static void EnsureInitialized()
        {
            if (theme == null)
                theme = new LegacyUITheme();
        }

        internal static void PushTheme(LegacyUITheme scopedTheme)
        {
            if (scopedTheme == null)
            {
                return;
            }
            EnsureInitialized();
            themeStack.Add(scopedTheme);
        }

        internal static void PopTheme(LegacyUITheme scopedTheme)
        {
            if (scopedTheme == null || themeStack.Count == 0)
            {
                return;
            }

            int last = themeStack.Count - 1;
            if (ReferenceEquals(themeStack[last], scopedTheme))
            {
                themeStack.RemoveAt(last);
                return;
            }

            for (int i = last; i >= 0; i--)
            {
                if (ReferenceEquals(themeStack[i], scopedTheme))
                {
                    themeStack.RemoveAt(i);
                    return;
                }
            }
        }

        internal static void RegisterElementRect(Rect rect)
        {
            if (contentTrackerStack.Count == 0)
                return;

            contentTrackerStack[contentTrackerStack.Count - 1].Include(rect);
        }

        internal static void PushContentTracker(LegacyUIContentTracker tracker)
        {
            if (tracker != null)
                contentTrackerStack.Add(tracker);
        }

        internal static void PopContentTracker(LegacyUIContentTracker tracker)
        {
            if (tracker == null || contentTrackerStack.Count == 0)
                return;

            int last = contentTrackerStack.Count - 1;
            if (ReferenceEquals(contentTrackerStack[last], tracker))
            {
                contentTrackerStack.RemoveAt(last);
                return;
            }

            for (int i = last; i >= 0; i--)
            {
                if (ReferenceEquals(contentTrackerStack[i], tracker))
                {
                    contentTrackerStack.RemoveAt(i);
                    return;
                }
            }
        }

        public static void Panel(Rect rect, float? backgroundAlpha = null)
        {
            RegisterElementRect(rect);
            if (backgroundAlpha.HasValue)
                DrawPanelBackground(rect, Mathf.Clamp01(backgroundAlpha.Value));
            else
                GUI.Box(rect, string.Empty, Styles.Window);

            DrawBorder(rect);
        }

        public static void Panel(Rect rect, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Panel(rect);
            }
        }

        public static void Panel(Rect rect, float? backgroundAlpha, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Panel(rect, backgroundAlpha);
            }
        }

        private static void DrawPanelBackground(Rect rect, float alpha)
        {
            Color oldColor = GUI.color;
            Color background = Palette.WindowBackground;
            background.a = alpha;

            GUI.color = new Color(
                oldColor.r * background.r,
                oldColor.g * background.g,
                oldColor.b * background.b,
                oldColor.a * background.a);

            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = oldColor;
        }

        public static void DrawBorder(Rect rect, int width = 1)
        {
            RegisterElementRect(rect);
            if (width <= 0) return;
            Texture2D tex = Textures.Border;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, width), tex);
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - width, rect.width, width), tex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, width, rect.height), tex);
            GUI.DrawTexture(new Rect(rect.x + rect.width - width, rect.y, width, rect.height), tex);
        }

        public static void DrawBorder(Rect rect, LegacyUITheme scopedTheme, int width = 1)
        {
            using (WithTheme(scopedTheme))
            {
                DrawBorder(rect, width);
            }
        }

        public static void Separator(Rect rect)
        {
            RegisterElementRect(rect);
            GUI.DrawTexture(rect, Textures.Border);
        }

        public static void Separator(Rect rect, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Separator(rect);
            }
        }

        /// <summary>Custom label style with normal content tracking and disabled rendering.</summary>
        public static void StyledLabel(Rect rect, string text, GUIStyle style)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
                GUI.Label(rect, text ?? string.Empty, style ?? Styles.Label);
        }

        public static void Label(Rect rect, string text)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
                GUI.Label(rect, text ?? string.Empty, Styles.Label);
        }

        public static void Label(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Label(rect, text);
            }
        }

        public static void Title(Rect rect, string text)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
                GUI.Label(rect, text ?? string.Empty, Styles.Title);
        }

        public static void Title(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Title(rect, text);
            }
        }

        public static void MiniHint(Rect rect, string text)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
                GUI.Label(rect, text ?? string.Empty, Styles.MiniHint);
        }

        public static void MiniHint(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                MiniHint(rect, text);
            }
        }

        public static void HintBox(Rect rect, string text)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
            {
                GUI.Box(rect, string.Empty, Styles.Hint);
                GUI.Label(rect, text ?? string.Empty, Styles.Hint);
                DrawBorder(rect);
            }
        }

        public static void HintBox(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                HintBox(rect, text);
            }
        }

        public static void HintBoxAlt(Rect rect, string text)
        {
            LegacyUIHintBox.DrawImmediate(rect, text, null);
        }

        public static void StyledHintBoxAlt(Rect rect, string text, LegacyUIHintBoxOptions options)
        { LegacyUIHintBox.DrawImmediate(rect, text, options); }

        public static void HintBoxAlt(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                HintBoxAlt(rect, text);
            }
        }

        public static void Status(Rect rect, string text)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
                GUI.Label(rect, text ?? string.Empty, Styles.Status);
        }

        public static void Status(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                Status(rect, text);
            }
        }

        public static string TextField(Rect rect, string value)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
            using (new LegacyUITextInputSkinScope(Palette))
            {
                string result = GUI.TextField(rect, value ?? string.Empty, Styles.TextField);
                LegacyUIAnimatedControls.FieldHover(rect);
                return GUI.enabled ? result : value ?? string.Empty;
            }
        }

        public static string TextField(Rect rect, string value, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return TextField(rect, value);
            }
        }

        public static string TextArea(Rect rect, string value)
        {
            RegisterElementRect(rect);
            using (new LegacyUIDisabledVisualScope(false))
            using (new LegacyUITextInputSkinScope(Palette))
            {
                string result = GUI.TextArea(rect, value ?? string.Empty, Styles.TextArea);
                LegacyUIAnimatedControls.FieldHover(rect);
                return GUI.enabled ? result : value ?? string.Empty;
            }
        }

        public static string TextArea(Rect rect, string value, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return TextArea(rect, value);
            }
        }

        /// <summary>A styled button with a centered icon, or an icon followed by text.</summary>
        public static bool IconButton(Rect rect, Texture2D icon, string text = null, bool alignLeft = false)
        {
            return IconButton(rect,icon,text,alignLeft,false,null);
        }

        public static bool IconButton(Rect rect, Texture2D icon, string text, bool alignLeft, bool selected, GUIStyle style)
        {
            RegisterElementRect(rect);
            bool clicked = LegacyUIAnimatedControls.Button(rect, "", style ?? Styles.Button, selected);
            if (alignLeft && !string.IsNullOrEmpty(text))
                Label(new Rect(rect.x + 36f, rect.y, Mathf.Max(0f, rect.width - 40f), rect.height), text);
            if (icon != null && Event.current.type == EventType.Repaint)
            {
                float size = Mathf.Min(rect.height - 8f, string.IsNullOrEmpty(text) ? rect.width - 8f : 24f);
                Rect image = new Rect(alignLeft ? rect.x + 6f : rect.center.x - size * 0.5f,
                    rect.center.y - size * 0.5f, size, size);
                using (new LegacyUIDisabledVisualScope(true))
                    GUI.DrawTexture(image, icon, ScaleMode.ScaleToFit, true);
            }
            return clicked;
        }

        public static bool Button(Rect rect, string text)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Button(rect, text, Styles.Button);
        }

        public static bool StyledButton(Rect rect, string text, GUIStyle style)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Button(rect, text, style ?? Styles.Button);
        }

        public static bool Button(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return Button(rect, text);
            }
        }

        public static bool GreenButton(Rect rect, string text)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Button(rect, text, Styles.GreenButton);
        }

        public static bool GreenButton(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return GreenButton(rect, text);
            }
        }

        public static bool DangerButton(Rect rect, string text)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Button(rect, text, Styles.DangerButton);
        }

        public static bool DangerButton(Rect rect, string text, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return DangerButton(rect, text);
            }
        }

        public static bool TabButton(Rect rect, string text, bool selected)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Button(rect, text, Styles.Tab, selected);
        }

        public static bool TabButton(Rect rect, string text, bool selected, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return TabButton(rect, text, selected);
            }
        }

        public static bool Toggle(Rect rect, bool value, string label)
        {
            RegisterElementRect(rect);
            return LegacyUIAnimatedControls.Toggle(rect, value, label);
        }

        public static bool Toggle(Rect rect, bool value, string label, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return Toggle(rect, value, label);
            }
        }

        public static float HorizontalSlider(Rect rect, float value, float min, float max)
        {
            RegisterElementRect(rect);
            return LegacyUIValueControls.HorizontalSlider(rect, value, min, max);
        }

        public static float HorizontalSlider(Rect rect, float value, float min, float max, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return HorizontalSlider(rect, value, min, max);
            }
        }

        public static float VerticalSlider(Rect rect, float value, float min, float max)
        {
            RegisterElementRect(rect);
            return LegacyUIValueControls.VerticalSlider(rect, value, min, max);
        }

        public static float VerticalSlider(Rect rect, float value, float min, float max, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return VerticalSlider(rect, value, min, max);
            }
        }

        public static float HorizontalScrollbar(Rect rect, float value, float visibleSize, float leftValue, float rightValue)
        {
            RegisterElementRect(rect);
            return LegacyUIValueControls.HorizontalScrollbar(rect, value, visibleSize, leftValue, rightValue);
        }

        public static float HorizontalScrollbar(Rect rect, float value, float visibleSize, float leftValue, float rightValue, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return HorizontalScrollbar(rect, value, visibleSize, leftValue, rightValue);
            }
        }

        public static float VerticalScrollbar(Rect rect, float value, float visibleSize, float topValue, float bottomValue)
        {
            RegisterElementRect(rect);
            return LegacyUIValueControls.VerticalScrollbar(rect, value, visibleSize, topValue, bottomValue);
        }

        public static float VerticalScrollbar(Rect rect, float value, float visibleSize, float topValue, float bottomValue, LegacyUITheme scopedTheme)
        {
            using (WithTheme(scopedTheme))
            {
                return VerticalScrollbar(rect, value, visibleSize, topValue, bottomValue);
            }
        }

        /// <summary>Simple integer stepper. For editable numeric input use LegacyUICounter.</summary>
        public static int Counter(Rect rect, int value, int step = 1,
                                  int minValue = int.MinValue, int maxValue = int.MaxValue)
        {
            if (maxValue < minValue) { int t = minValue; minValue = maxValue; maxValue = t; }
            value = Mathf.Clamp(value, minValue, maxValue);
            float buttonWidth = Mathf.Min(rect.height, Mathf.Max(18f, rect.width * 0.25f));
            if (Button(new Rect(rect.x, rect.y, buttonWidth, rect.height), "−"))
                value = (int)Math.Max(minValue, (long)value - Math.Max(1, step));
            HintBox(new Rect(rect.x + buttonWidth + 3f, rect.y,
                             Mathf.Max(0f, rect.width - 2f * buttonWidth - 6f), rect.height),
                    value.ToString());
            if (Button(new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rect.height), "+"))
                value = (int)Math.Min(maxValue, (long)value + Math.Max(1, step));
            RegisterElementRect(rect);
            return value;
        }

        public static void ProgressBar(Rect rect, double value, double min = 0d, double max = 1d, string label = null)
        {
            RegisterElementRect(rect);
            if (rect.width <= 0f || rect.height <= 0f) return;
            GUI.DrawTexture(rect, Textures.ProgressTrack);
            float width = Mathf.Max(0f, rect.width - 2f);
            float height = Mathf.Max(0f, rect.height - 2f);
            float fill = (float)LegacyUIProgressBar.Normalize(value, min, max);
            if (fill > 0f && width > 0f && height > 0f)
                GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, width * fill, height), Textures.ProgressFill);
            if (label != null) GUI.Label(rect, label, Styles.ProgressLabel);
            DrawBorder(rect);
        }

        internal static Rect ClampRectToScreen(Rect rect, float padding)
        {
            if (rect.width < 1f || rect.height < 1f) return rect;
            float maxX = Mathf.Max(padding, VirtualScreenSize.x - rect.width - padding);
            float maxY = Mathf.Max(padding, VirtualScreenSize.y - rect.height - padding);
            rect.x = Mathf.Clamp(rect.x, padding, maxX);
            rect.y = Mathf.Clamp(rect.y, padding, maxY);
            return rect;
        }
    }
}
