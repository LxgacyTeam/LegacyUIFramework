using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigCityLegacy.UI
{
    /// <summary>
    /// Stateful dropdown with a fixed-width popup and a bounded-height styled scrollview.
    /// Call Draw() in normal control order, and DrawPopup() LAST in an unclipped GUI scope.
    /// For overlapping controls, call HandlePopupInput() BEFORE the window's other controls.
    /// Keep this instance across OnGUI events (never instantiate inside OnGUI).
    /// </summary>
    public sealed class LegacyUIDropdown
    {
        private readonly LegacyUIScrollView list;
        private Rect anchorRect;
        private bool anchorKnown;
        private bool scrollbarDragging;
        private Matrix4x4 anchorMatrix;
        private float anchorScale = 1f;
        private readonly int inputBlockId = LegacyUIInputBlocker.AllocateOwnerId();
        private int selectedIndex;
        private readonly LegacyUIFade popupFade = new LegacyUIFade();
        private LegacyUIAnimationSettings anchorAnimations;
        private float anchorAlpha = 1f;
        private bool anchorEnabled = true;
        public LegacyUIAnimationSettings Animations { get; set; }

        public IList<string> Items { get; set; }
        public int SelectedIndex
        {
            get { return selectedIndex; }
            set { selectedIndex = value; }
        }
        public bool IsOpen { get; set; }
        private bool enabled = true;
        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                if (!value)
                {
                    IsOpen = false;
                    scrollbarDragging = false;
                    LegacyUIInputBlocker.ClearWindow(inputBlockId);
                }
            }
        }
        /// <summary>Popup width in design pixels; <= 0 uses anchor width.</summary>
        public float PopupWidth { get; set; }
        public float MaxHeight { get; set; }
        public float ItemHeight { get; set; }
        public float Gap { get; set; }
        public LegacyUITheme Theme { get; set; }
        public event Action<int> SelectionChanged;

        public LegacyUIDropdown(IList<string> items, int selectedIndex = 0)
        {
            popupFade.Reset(0f, Time.realtimeSinceStartup);
            Items = items ?? new string[0];
            this.selectedIndex = selectedIndex;
            PopupWidth = 0f;
            MaxHeight = 180f;
            ItemHeight = 27f;
            Gap = 3f;
            list = new LegacyUIScrollView(new Rect(0, 0, 1, 1), new Rect(0, 0, 1, 1));
            list.Padding = 0f;
            list.ShowHorizontalScrollbar = false;
            list.ShowVerticalScrollbar = false;
            list.DrawBackground = true;
        }

        public int Draw(Rect rect)
        {
            using (LegacyUI.DisabledScope(!Enabled)) return DrawControl(rect);
        }

        private int DrawControl(Rect rect)
        {
            Vector2 origin = LegacyUI.GuiScreenOrigin;
            // Unity's screen conversion inside a scroll clip includes platform-dependent offsets.
            // Use the scroll view's logical origin before applying the active UI scale.
            Vector2 root = LegacyUI.ScrollClipDepth > 0 ? rect.position + LegacyUI.ScrollClipOffset : GUIUtility.GUIToScreenPoint(rect.position) - origin;
            Vector2 physical = GUI.matrix.MultiplyPoint3x4(root);
            anchorRect = new Rect(physical.x / LegacyUI.Scale, physical.y / LegacyUI.Scale, rect.width, rect.height);
            anchorKnown = true;
            anchorMatrix = Matrix4x4.Scale(new Vector3(LegacyUI.Scale, LegacyUI.Scale, 1f));
            anchorScale = LegacyUI.ActiveScale;
            anchorAnimations = LegacyUI.CurrentAnimations;
            anchorAlpha = GUI.color.a;
            anchorEnabled = GUI.enabled;
            if (!anchorEnabled) IsOpen = false;
            using (LegacyUI.WithTheme(Theme))
            {
                int count = Items == null ? 0 : Items.Count;
                string text = selectedIndex >= 0 && selectedIndex < count ? Items[selectedIndex] : "Select...";
                if (LegacyUI.Button(rect, text + (IsOpen ? "  ▲" : "  ▼")))
                {
                    IsOpen = !IsOpen;
                    if (IsOpen) list.ResetScroll();
                }
            }
            return selectedIndex;
        }

        /// <summary>
        /// Optional early input handling. Call inside LegacyUIGuiScope before the window
        /// is drawn, to prevent click-through. Uses the cached transform of the anchor.
        /// </summary>
        public void HandlePopupInput()
        {
            if (!Enabled || !IsOpen || !anchorEnabled || !anchorKnown || Items == null) return;
            Event e = Event.current;
            if (e == null) return;
            Rect popup = GetPopupRect();
            Vector2 mouse = (Vector2)GUI.matrix.MultiplyPoint3x4(e.mousePosition) / Mathf.Max(0.001f, anchorScale);
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (anchorRect.Contains(mouse))
                {
                    scrollbarDragging = false;
                    IsOpen = false;
                    e.Use();
                    return;
                }
                if (!popup.Contains(mouse))
                {
                    scrollbarDragging = false;
                    IsOpen = false;
                    return; // Do not swallow an intentional click outside the popup.
                }
                float localY = mouse.y - popup.y + list.ScrollPosition.y;
                int index = Mathf.FloorToInt(localY / Mathf.Max(1f, ItemHeight));
                float scrollbarWidth = list.ShowVerticalScrollbar ? list.ScrollbarSize + list.ScrollbarSpacing : 0f;
                if (mouse.x >= popup.x + popup.width - scrollbarWidth && scrollbarWidth > 0f)
                {
                    scrollbarDragging = true;
                    ScrollToPointer(popup, mouse.y);
                    e.Use();
                    return;
                }
                if (index >= 0 && index < Items.Count)
                {
                    SetSelectedIndex(index);
                    IsOpen = false;
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDrag && scrollbarDragging)
            {
                ScrollToPointer(popup, mouse.y);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && scrollbarDragging)
            {
                scrollbarDragging = false;
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel && popup.Contains(mouse))
            {
                float maxScroll = Mathf.Max(0f, Items.Count * ItemHeight - popup.height);
                Vector2 scroll = list.ScrollPosition;
                scroll.y = Mathf.Clamp(scroll.y + e.delta.y * ItemHeight, 0f, maxScroll);
                list.ScrollPosition = scroll;
                e.Use();
            }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                IsOpen = false;
                e.Use();
            }
        }

        /// <summary>Draw after other controls; do not call inside GUI.BeginScrollView.</summary>
        public void DrawPopup()
        {
            LegacyUIAnimationSettings settings = Animations ?? anchorAnimations ?? LegacyUI.CurrentAnimations;
            float alpha = popupFade.Sample(IsOpen ? 1f : 0f, settings.DropdownDuration, settings.Enabled, Time.realtimeSinceStartup);
            if ((!IsOpen && alpha <= 0.001f) || !anchorKnown || Items == null || Items.Count == 0)
            {
                LegacyUIInputBlocker.ClearWindow(inputBlockId);
                return;
            }
            Color beforeColor = GUI.color;
            bool beforeEnabled = GUI.enabled;
            Matrix4x4 beforeMatrix = GUI.matrix;
            float beforeScale = LegacyUI.ActiveScale;
            GUI.color = new Color(beforeColor.r, beforeColor.g, beforeColor.b, beforeColor.a * anchorAlpha * alpha);
            GUI.enabled = beforeEnabled && anchorEnabled && IsOpen;
            GUI.matrix = anchorMatrix;
            LegacyUI.ActiveScale = anchorScale;
            try
            {
            using (new LegacyUIAnimationScope(settings, inputBlockId))
            using (LegacyUI.WithTheme(Theme))
            {
                Rect popup = GetPopupRect();
                // Block the game's polling-based mouse input under the popup as well.
                LegacyUIInputBlocker.ReportWindow(inputBlockId,
                    LegacyUI.ToPhysicalRect(popup), LegacyUIInputBlockMode.Window);
                float fullHeight = Items.Count * Mathf.Max(1f, ItemHeight);
                list.ViewRect = popup;
                list.ContentRect = new Rect(0f, 0f, popup.width, fullHeight);
                list.ShowVerticalScrollbar = fullHeight > popup.height + 0.5f;
                list.Draw(delegate(Rect area)
                {
                    // Draw elements in the same control order for Layout/Repaint/Mouse events.
                    float width = Mathf.Max(0f, area.width);
                    for (int i = 0; i < Items.Count; i++)
                    {
                        if (LegacyUI.TabButton(new Rect(area.x, area.y + i * ItemHeight, width, ItemHeight),
                                               Items[i] ?? string.Empty, i == selectedIndex))
                        {
                            SetSelectedIndex(i);
                            IsOpen = false;
                        }
                    }
                });
            }
            }
            finally
            {
                GUI.color = beforeColor;
                GUI.enabled = beforeEnabled;
                GUI.matrix = beforeMatrix;
                LegacyUI.ActiveScale = beforeScale;
            }
        }

        private void ScrollToPointer(Rect popup, float mouseY)
        {
            if (Items == null) return;
            float total = Items.Count * Mathf.Max(1f, ItemHeight);
            float maxScroll = Mathf.Max(0f, total - popup.height);
            float fraction = Mathf.Clamp01((mouseY - popup.y) / Mathf.Max(1f, popup.height));
            Vector2 scroll = list.ScrollPosition;
            scroll.y = fraction * maxScroll;
            list.ScrollPosition = scroll;
        }

        private Rect GetPopupRect()
        {
            float width = PopupWidth > 0f ? PopupWidth : anchorRect.width;
            float height = Mathf.Min(Mathf.Max(1f, MaxHeight), Math.Max(1, Items == null ? 0 : Items.Count) * Mathf.Max(1f, ItemHeight));
            Vector2 screen = new Vector2(Screen.width / Mathf.Max(0.001f, anchorScale), Screen.height / Mathf.Max(0.001f, anchorScale));
            width = Mathf.Min(width, screen.x);
            height = Mathf.Min(height, screen.y);
            float x = Mathf.Clamp(anchorRect.x, 0f, Mathf.Max(0f, screen.x - width));
            float y = anchorRect.yMax + Gap;
            if (y + height > screen.y && anchorRect.y - Gap >= height)
                y = anchorRect.y - Gap - height;
            else
                y = Mathf.Clamp(y, 0f, Mathf.Max(0f, screen.y - height));
            return new Rect(x, y, width, height);
        }

        private void SetSelectedIndex(int index)
        {
            if (index == selectedIndex) return;
            selectedIndex = index;
            if (SelectionChanged != null) SelectionChanged(index);
        }
    }
}
