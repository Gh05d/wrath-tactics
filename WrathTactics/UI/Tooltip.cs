using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WrathTactics.Localization;

namespace WrathTactics.UI {
    /// <summary>
    /// Shows a help text after the cursor rested on this object. Needs a raycast target on the
    /// object or a child. The text is asked for when it is shown, so it follows the selection.
    /// </summary>
    public class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        const float Delay = 0.4f;   // unscaled: the game is often paused while rules are edited

        Func<string> title;
        Func<string> text;
        RectTransform beside;       // popup rows: open next to the list instead of over it
        float showAt = -1f;

        public static void Attach(GameObject obj, Func<string> title, Func<string> text, RectTransform beside = null) {
            var t = obj.GetComponent<TooltipTrigger>() ?? obj.AddComponent<TooltipTrigger>();
            t.title = title;
            t.text = text;
            t.beside = beside;
        }

        /// <summary>Fixed title plus the localized text of a help key.</summary>
        public static void Attach(GameObject obj, string title, string helpKey) =>
            Attach(obj, () => title, () => helpKey.i18n());

        public void OnPointerEnter(PointerEventData eventData) => showAt = Time.unscaledTime + Delay;

        public void OnPointerExit(PointerEventData eventData) => Cancel();

        void OnDisable() => Cancel();   // also runs when a rebuild destroys the control

        void Cancel() {
            showAt = -1f;
            TooltipView.Hide(this);
        }

        void Update() {
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.mouseScrollDelta.y != 0f) {
                Cancel();   // stays away until the cursor enters again
                return;
            }
            if (showAt < 0f || Time.unscaledTime < showAt) return;
            showAt = -1f;
            string body = text?.Invoke();
            if (!string.IsNullOrEmpty(body)) TooltipView.Show(this, title?.Invoke(), body, beside);
        }
    }

    /// <summary>The one tooltip sheet. Never a raycast target, so it cannot swallow a click.</summary>
    static class TooltipView {
        static GameObject root;
        static TooltipTrigger owner;

        public static void Hide(TooltipTrigger by) {
            if (owner != by) return;
            owner = null;
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
        }

        public static void Show(TooltipTrigger by, string title, string body, RectTransform beside) {
            if (owner != null) Hide(owner);
            var canvas = Kingmaker.Game.Instance?.UI?.Canvas;
            if (canvas == null) return;
            var parent = (RectTransform)canvas.transform;

            var (obj, rect) = UIHelpers.Create("WrathTacticsTooltip", parent);   // last sibling = above popups
            root = obj;
            owner = by;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var paper = obj.AddComponent<Image>();
            paper.raycastTarget = false;
            if (ThemeProvider.PopupPaper != null) {
                paper.sprite = ThemeProvider.PopupPaper;
                paper.type = Image.Type.Sliced;
                paper.pixelsPerUnitMultiplier = 2f;
            } else {
                paper.color = Theme.PaperFallback;
            }

            float padX = Theme.TooltipPaddingX, padY = Theme.TooltipPaddingY, gap = Theme.RowGap;
            float width = Theme.TooltipWidth - 2f * padX;
            int split = body.IndexOf('|');
            string example = split < 0 ? null : body.Substring(split + 1);
            if (split >= 0) body = body.Substring(0, split);

            float y = padY;
            void Block(string text, float size, Color color, bool bold, bool italic) {
                if (string.IsNullOrEmpty(text)) return;
                if (y > padY) y += gap;
                var (line, lineRect) = UIHelpers.Create("Line", obj.transform);
                var tmp = Widgets.InkLabel(line, text, size, TextAlignmentOptions.TopLeft, color, italic);
                if (bold) tmp.fontStyle |= FontStyles.Bold;
                tmp.enableWordWrapping = true;
                tmp.overflowMode = TextOverflowModes.Overflow;
                if (tmp.font == null) tmp.font = TMP_Settings.defaultFontAsset;
                float h = Mathf.Ceil(tmp.GetPreferredValues(text, width, 0f).y);
                lineRect.anchorMin = lineRect.anchorMax = lineRect.pivot = new Vector2(0f, 1f);
                lineRect.sizeDelta = new Vector2(width, h);
                lineRect.anchoredPosition = new Vector2(padX, -y);
                y += h;
            }
            Block(title, 16f, Theme.Ink, true, false);
            Block(body, 14f, Theme.Ink, false, false);
            Block(example, 14f, Theme.InkMuted, false, true);
            rect.sizeDelta = new Vector2(Theme.TooltipWidth, y + padY);

            var uiCanvas = parent.GetComponentInParent<Canvas>();
            var cam = uiCanvas == null || uiCanvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : uiCanvas.rootCanvas.worldCamera;
            Place(rect, parent, cam, beside);
        }

        static readonly Vector3[] corners = new Vector3[4];

        static void Place(RectTransform rect, RectTransform parent, Camera cam, RectTransform beside) {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, cam, out var cursor))
                return;
            // Anchored at the parent's centre; local points are relative to its pivot.
            var area = parent.rect;
            var size = rect.sizeDelta;
            float left, right;
            if (beside != null) {
                beside.GetWorldCorners(corners);
                left = parent.InverseTransformPoint(corners[0]).x;
                right = parent.InverseTransformPoint(corners[2]).x;
            } else {
                left = cursor.x;
                right = cursor.x + Theme.TooltipCursorGap;
            }
            var p = TooltipPlacement.Place(area, size, left, right, cursor.y, beside != null ? 0f : Theme.TooltipCursorGap);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = p - area.center;
        }
    }

    /// <summary>Pure geometry: top-left corner of the tooltip so that it stays inside the screen.</summary>
    static class TooltipPlacement {
        public static Vector2 Place(Rect area, Vector2 size, float left, float right, float cursorY, float gapY) {
            float x = right;
            if (x + size.x > area.xMax) x = left - size.x;             // no room on the right
            x = Mathf.Max(area.xMin, Mathf.Min(x, area.xMax - size.x));
            float top = cursorY - gapY;
            if (top - size.y < area.yMin) top = gapY > 0f ? cursorY + gapY + size.y : area.yMin + size.y;
            top = Mathf.Min(area.yMax, Mathf.Max(top, area.yMin + size.y));
            return new Vector2(x, top);
        }
    }
}
