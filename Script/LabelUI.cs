using UnityEngine;
using UnityEngine.UI;

namespace NipaDebugs
{
    /// <summary>
    /// 毎フレーム <see cref="LabelManager"/> から状態を与えられるラベル。
    /// </summary>
    public class LabelUI : MonoBehaviour
    {
        public static Camera Camera;

        /// <summary>最後に <see cref="LabelManager.DrawLabel"/> されたフレーム（未使用スロットは -1）。</summary>
        public int LastDrawFrame { get; set; } = -1;

        [SerializeField] private TextWithBgUI textWithBg;
        [SerializeField] private RectTransform rectTransform;

        private Vector3 worldPosition;
        private Vector3 offset;
        private Vector2 lineStart;
        private float lineWidth;
        private Color lineColor;
        private bool hasScreenPosition;
        private bool layoutVisible;
        private bool layoutDirty = true;
        private CanvasGroup layoutVisibility;

        public void SetText(string text)
        {
            text ??= string.Empty;
            if(this.textWithBg.TextComponent.text != text ||
                this.textWithBg.gameObject.activeSelf != (text.Length > 0))
            {
                this.textWithBg.SetText(text);
                this.layoutDirty = true;
            }
        }

        public void SetOffset(Vector3 offset)
            => this.offset = offset;

        public void SetFontSize(int size)
        {
            if(this.textWithBg.TextComponent.fontSize != size)
            {
                this.textWithBg.TextComponent.fontSize = size;
                this.layoutDirty = true;
            }
        }

        internal void SetMaxWidth(int maxWidth)
        {
            if(this.textWithBg.SetMaxWidth(maxWidth > 0 ? maxWidth : LabelDrawStyle.DefaultMaxWidth))
            {
                this.layoutDirty = true;
            }
        }

        public void SetTextColor(Color color)
            => this.textWithBg.TextComponent.color = color;

        public void SetWorldPosition(Vector3 position)
            => this.worldPosition = position;

        public void SetBackgroundColor(Color color)
            => this.textWithBg.BackgroundImage.color = color;

        /// <summary>
        /// ワールド座標をスクリーンへ反映する。
        /// </summary>
        public void RefreshScreenPosition()
        {
            var cam = Camera;
            if(cam == null)
            {
                this.hasScreenPosition = false;
                this.SetLayoutVisible(true);
                return;
            }

            this.ApplyScreenPosition(cam.WorldToScreenPoint(this.worldPosition), Vector2.zero);
        }

        internal bool TryGetScreenRect(Vector3[] corners, out Vector3 screenPosition, out Rect rect)
        {
            rect = default;
            screenPosition = default;
            var cam = Camera;
            if(cam == null || this.textWithBg.gameObject.activeInHierarchy == false)
            {
                return false;
            }

            screenPosition = cam.WorldToScreenPoint(this.worldPosition);
            if(screenPosition.z <= 0f)
            {
                return false;
            }

            var background = this.textWithBg.BackgroundRect;
            if(this.layoutDirty)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(background);
                this.layoutDirty = false;
            }

            // Overlay Canvas のワールド座標は画面ピクセル。背景のピボットとスケールを含める。
            background.GetWorldCorners(corners);
            Vector2 min = corners[0];
            Vector2 max = corners[0];
            for(var i = 1; i < corners.Length; i++)
            {
                min = Vector2.Min(min, corners[i]);
                max = Vector2.Max(max, corners[i]);
            }

            Vector2 translation = screenPosition + this.offset - this.rectTransform.position;
            min += translation;
            max += translation;
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return rect.width > 0f && rect.height > 0f;
        }

        internal void ApplyScreenPosition(Vector3 screenPosition, Vector2 displacement)
        {
            this.SetLayoutVisible(true);
            var position = screenPosition + this.offset + (Vector3)displacement;
            this.rectTransform.position = position;
            this.lineStart = screenPosition;
            this.hasScreenPosition = true;
        }

        internal void SetLayoutVisible(bool visible)
        {
            this.layoutVisible = visible;
            if(visible == false && this.layoutVisibility == null && this.textWithBg.gameObject.activeSelf)
            {
                this.layoutVisibility = this.textWithBg.gameObject.AddComponent<CanvasGroup>();
            }

            if(this.layoutVisibility != null)
            {
                this.layoutVisibility.alpha = visible ? 1f : 0f;
                this.layoutVisibility.blocksRaycasts = visible;
            }
        }

        public void ApplyLine(float lineWidth, Color lineColor)
        {
            this.lineWidth = lineWidth;
            this.lineColor = lineColor;
        }

        public void DisposeLine() => this.lineWidth = 0f;

        internal void DrawConnection(Canvas canvas)
        {
            if(this.layoutVisible && this.hasScreenPosition && this.isActiveAndEnabled &&
                this.lineWidth > 0f && !float.IsInfinity(this.lineWidth))
            {
                ArrowManager.GetOrCreate(this.gameObject.scene).DrawLabelLine(canvas, this.lineStart, this.rectTransform.position,
                    this.lineColor, this.lineWidth);
            }
        }
    }
}
