using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigCityLegacy.UI
{
    /// <summary>Wrap any control or group. The rectangle uses the current GUI clip and scale.</summary>
    public sealed class LegacyUIRightClickScope : IDisposable
    {
        public LegacyUIRightClickScope(Rect area, Action action)
        {
            Event e = Event.current;
            if (GUI.enabled && e != null && e.type == EventType.MouseDown && e.button == 1 && area.Contains(e.mousePosition))
            {
                e.Use();
                if (action != null)
                    action();
            }
        }

        public LegacyUIRightClickScope(Rect area, LegacyUIContextMenu menu) : this(area, () => menu.Open(Event.current.mousePosition))
        {
        }

        public void Dispose()
        {
        }
    }

    public sealed class LegacyUIContextItem
    {
        public string Text;
        public Action Click;
        public bool Enabled = true;
        public bool Separator;
        public LegacyUIContextItem(string text, Action click)
        {
            Text = text;
            Click = click;
        }

        public static LegacyUIContextItem Divider()
        {
            return new LegacyUIContextItem("", null)
            {
                Separator = true
            };
        }
    }

    /// <summary>Call HandleInput before controls and Draw last, outside window and scroll clips.</summary>
    public sealed class LegacyUIContextMenu
    {
        private readonly LegacyUIScrollView scroll = new LegacyUIScrollView(new Rect());
        private Rect rect;
        private Matrix4x4 matrix;
        private float scale;
        private Vector2 screenAnchor;
        private bool scrollbarDragging;
        private readonly int blocker = LegacyUIInputBlocker.AllocateOwnerId();
        public IList<LegacyUIContextItem> Items = new List<LegacyUIContextItem>();
        public bool IsOpen { get; private set; }

        public float Width = 235f;
        public float MaxHeight = 360f;
        public bool ShowScrollbars = true;
        public float ItemHeight = 28f;
        public void Open(Vector2 position)
        {
            scale = LegacyUI.Scale;
            // GUIToScreenPoint accounts for clips but leaves the GUI matrix to the caller.
            Vector2 origin = LegacyUI.GuiScreenOrigin;
            Vector2 unclipped = GUIUtility.GUIToScreenPoint(position) - origin;
            screenAnchor = origin + (Vector2)GUI.matrix.MultiplyPoint3x4(unclipped);
            matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = 8f;
            foreach (var item in Items)
                height += item.Separator ? 9f : ItemHeight;
            rect = new Rect(0f, 0f, Width, Mathf.Min(height, MaxHeight));
            scroll.ResetScroll();
            IsOpen = true;
        }

        /// <summary>Open at a root GUI coordinate, e.g. the bottom left corner of a toolbar button.</summary>
        public void OpenRoot(Vector2 position)
        {
            Open(position);
            screenAnchor = LegacyUI.GuiScreenOrigin + (Vector2)GUI.matrix.MultiplyPoint3x4(position);
        }

        public void Close()
        {
            IsOpen = false;
            scrollbarDragging = false;
            LegacyUIInputBlocker.ClearWindow(blocker);
        }

        private void PositionAtRoot()
        {
            Vector2 point = (screenAnchor - LegacyUI.GuiScreenOrigin) / Mathf.Max(0.001f, scale);
            rect.position = point;
            float screenWidth = Screen.width / Mathf.Max(0.001f, scale);
            float screenHeight = Screen.height / Mathf.Max(0.001f, scale);
            rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, screenWidth - rect.width));
            rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, screenHeight - rect.height));
        }

        public void HandleInput()
        {
            if (!IsOpen) return;
            PositionAtRoot();
            var e = Event.current;
            // Transform the pointer without changing GUI.matrix while handling an input event.
            Vector2 mouse = (Vector2)GUI.matrix.MultiplyPoint3x4(e.mousePosition) / Mathf.Max(0.001f, scale);
            float total = 8f;
            foreach (var item in Items) total += item.Separator ? 9f : ItemHeight;
            if (e.type == EventType.ScrollWheel && rect.Contains(mouse))
            {
                scroll.ScrollPosition = new Vector2(0f, Mathf.Clamp(scroll.ScrollPosition.y + e.delta.y * ItemHeight,
                    0f, Mathf.Max(0f, total - rect.height)));
                e.Use();
            }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                Close(); e.Use();
            }
            else if (e.type == EventType.MouseDown && !rect.Contains(mouse))
            {
                Close(); e.Use();
            }
            else if (e.type == EventType.MouseDrag && scrollbarDragging)
            {
                ScrollToPointer(mouse.y); e.Use();
            }
            else if (e.type == EventType.MouseUp && scrollbarDragging)
            {
                scrollbarDragging = false; e.Use();
            }
            else if (e.type == EventType.MouseDown && rect.Contains(mouse))
            {
                if (total > rect.height && mouse.x >= rect.xMax - 4f - scroll.ScrollbarSize && e.button == 0)
                {
                    scrollbarDragging = true; ScrollToPointer(mouse.y); e.Use();
                    return;
                }
                float y = rect.y + 4f - scroll.ScrollPosition.y;
                foreach (var item in Items)
                {
                    float height = item.Separator ? 9f : ItemHeight;
                    if (!item.Separator && mouse.y >= y && mouse.y < y + height && e.button == 0)
                    {
                        e.Use();
                        if (item.Enabled) { Close(); if (item.Click != null) item.Click(); }
                        break;
                    }
                    y += height;
                }
                if (e.type != EventType.Used) e.Use();
            }
        }

        private void ScrollToPointer(float y)
        {
            float total = 8f;
            foreach (var item in Items)
                total += item.Separator ? 9f : ItemHeight;
            float ratio = Mathf.Clamp01((y - rect.y - 4f) / Mathf.Max(1f, rect.height - 8f));
            scroll.ScrollPosition = new Vector2(0f, ratio * Mathf.Max(0f, total - rect.height));
        }

        public void Draw()
        {
            if (!IsOpen)
                return;
            var saved = GUI.matrix;
            float previousScale = LegacyUI.ActiveScale;
            GUI.matrix = matrix;
            LegacyUI.ActiveScale = scale;
            try
            {
                PositionAtRoot();
                LegacyUIInputBlocker.ReportWindow(blocker, LegacyUI.ToPhysicalRect(rect), LegacyUIInputBlockMode.Window);
                LegacyUI.Panel(rect);
                scroll.Padding = 0f;
                scroll.ShowHorizontalScrollbar = false;
                scroll.ShowVerticalScrollbar = ShowScrollbars && rect.height >= MaxHeight;
                scroll.ViewRect = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
                scroll.ShowHorizontalScrollbar = false;
                scroll.Draw(content =>
                {
                    float y = content.y;
                    foreach (var item in Items)
                    {
                        if (item.Separator)
                        {
                            LegacyUI.Panel(new Rect(content.x + 4f, y + 4f, content.width - 8f, 1f));
                            y += 9f;
                            continue;
                        }

                        bool enabled = GUI.enabled;
                        GUI.enabled = enabled && item.Enabled;
                        LegacyUI.Button(new Rect(content.x, y, content.width, ItemHeight), item.Text);
                        GUI.enabled = enabled;
                        y += ItemHeight;
                    }
                });
            }
            finally
            {
                GUI.matrix = saved;
                LegacyUI.ActiveScale = previousScale;
            }
        }
    }

    /// <summary>One instance per host. Draw after all zones in the same unclipped GUI scope.</summary>
    public sealed class LegacyUITooltip
    {
        private string text;
        private Rect area;
        private float enteredAt;
        private int lastFrame = -10;
        private Vector2 pointer;
        public float Delay = 0.55f;
        public IDisposable Zone(Rect rect, string message, float? delay = null)
        {
            var e = Event.current;
            if (e != null && GUI.enabled && rect.Contains(e.mousePosition))
            {
                Rect physical = LegacyUI.ToPhysicalRect(rect);
                Vector2 mouse = GUIUtility.GUIToScreenPoint(e.mousePosition);
                if (text != message || area != physical || Time.frameCount - lastFrame > 1 || (mouse - pointer).sqrMagnitude > 9f)
                    enteredAt = Time.realtimeSinceStartup;
                text = message;
                area = physical;
                pointer = mouse;
                lastFrame = Time.frameCount;
                activeDelay = delay ?? Delay;
            }

            return EmptyScope.Instance;
        }

        private float activeDelay;
        public void Draw()
        {
            if (lastFrame != Time.frameCount || Time.realtimeSinceStartup - enteredAt < activeDelay || string.IsNullOrEmpty(text))
                return;
            var e = Event.current;
            var style = new GUIStyle(LegacyUI.Styles.Label)
            {
                wordWrap = true
            };
            float width = Mathf.Min(320f, style.CalcSize(new GUIContent(text)).x + 24f);
            float height = style.CalcHeight(new GUIContent(text), width - 20f) + 16f;
            Vector2 screen = LegacyUI.VirtualScreenSize;
            Rect box = new Rect(Mathf.Clamp(e.mousePosition.x + 16f, 0f, Mathf.Max(0f, screen.x - width)), Mathf.Clamp(e.mousePosition.y + 22f, 0f, Mathf.Max(0f, screen.y - height)), width, height);
            LegacyUI.Panel(box, 0.96f);
            GUI.Label(new Rect(box.x + 10f, box.y + 8f, box.width - 20f, box.height - 16f), text, style);
        }

        private sealed class EmptyScope : IDisposable
        {
            internal static readonly EmptyScope Instance = new EmptyScope();
            public void Dispose()
            {
            }
        }
    }
}
