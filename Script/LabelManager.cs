using System.Collections.Generic;
using UnityEngine;

namespace NipaDebugs
{
    using NipaFriends;

    /// <summary>
    /// 1 フレーム分のラベル描画スタイル（<see cref="LabelManager.DrawLabel"/> 用）。
    /// </summary>
    public struct LabelDrawStyle
    {
        internal const int DefaultMaxWidth = 300;

        public Vector3 offset;
        public int fontSize;
        /// <summary>左右の余白を含む最大幅。0 以下の場合は既定値を使用する。</summary>
        public int maxWidth;
        public Color textColor;
        public Color backgroundColor;
        public float lineWidth;

        public static LabelDrawStyle Default => new LabelDrawStyle
        {
            offset = new Vector3(20f, 20f, 0f),
            fontSize = 12,
            maxWidth = DefaultMaxWidth,
            textColor = Color.white,
            backgroundColor = Color.black,
            lineWidth = 2f,
        };
    }

    /// <summary>
    /// Unity の <c>Debug</c> に近いラベル表示。利用側は毎フレーム <see cref="DrawLabel"/> を呼ぶ必要がある。
    /// 呼ばれなかったスロットの <see cref="LabelUI"/> はオブジェクトプールへ戻る。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class LabelManager : SingletonMonoBehaviour<LabelManager>
    {
        private struct LabelArrow
        {
            public Vector3 Start;
            public Vector3 End;
            public Color? Color;
            public float Thickness;
        }

        public bool IsActive { get; private set; } = true;

        [SerializeField] private Canvas screenOverlayCanvas;

        [SerializeField, Tooltip("Arrange overlapping labels within the screen.")]
        private bool arrangeOverlappingLabels;

        public bool ArrangeOverlappingLabels
        {
            get => this.arrangeOverlappingLabels;
            set => this.arrangeOverlappingLabels = value;
        }

        [SerializeField] private PoolFactory<LabelUI> labelPoolFactory
            = new PoolFactory<LabelUI>();

        [SerializeField] private GameObject pool;

        private readonly List<LabelUI> rentedLabels = new List<LabelUI>();
        private readonly List<LabelArrow> labelArrows = new List<LabelArrow>();
        private LabelOverlapLayout overlapLayout;
        private int drawFrame = -1;
        private int drawnCount;

        private void Awake()
        {
            LabelUI.Camera = Camera.main;
            if(this.screenOverlayCanvas == null)
            {
                this.screenOverlayCanvas = this.GetComponentInParent<Canvas>();
            }
        }

        public void SetActive(bool active)
        {
            this.IsActive = active;
            if(this.pool != null)
            {
                this.pool.SetActive(active);
            }

            if(this.screenOverlayCanvas != null)
            {
                this.screenOverlayCanvas.enabled = active;
            }
        }

        /// <summary>
        /// 既定スタイルでラベルを 1 件描画登録する（このフレーム内の呼び出し順でスロットが決まる）。
        /// </summary>
        public void DrawLabel(Vector3 worldPosition, string message)
            => this.DrawLabel(worldPosition, message, LabelDrawStyle.Default);

        public void DrawLabel(Vector3 worldPosition, string message, Vector2 offset)
        {
            var style = LabelDrawStyle.Default;
            style.offset = offset;
            this.DrawLabel(worldPosition, message, style);
        }

        /// <summary>ワールド座標の始点から終点へ矢印を描き、中点に画面上のオフセットを加えてラベルを表示する。</summary>
        public void DrawArrowLabel(Vector3 start, Vector3 end, string message, Vector2 offset = default)
        {
            var style = LabelDrawStyle.Default;
            style.offset = offset;
            style.lineWidth = 0f;
            this.DrawArrowLabel(start, end, message, style);
        }

        /// <summary>ラベルのスタイルと矢印の色・太さを指定して、このフレームに描画する。</summary>
        public void DrawArrowLabel(Vector3 start, Vector3 end, string message, in LabelDrawStyle style,
            Color? arrowColor = null, float arrowThickness = 2f)
        {
            if(!this.IsActive)
            {
                return;
            }

            this.DrawLabel(Vector3.Lerp(start, end, 0.5f), message, style);
            if(!start.Equals(end) && arrowThickness > 0f && !float.IsInfinity(arrowThickness))
            {
                this.labelArrows.Add(new LabelArrow
                {
                    Start = start,
                    End = end,
                    Color = arrowColor,
                    Thickness = arrowThickness
                });
            }
        }

        /// <summary>
        /// スタイルを指定してラベルを 1 件描画登録する。
        /// </summary>
        public void DrawLabel(Vector3 worldPosition, string message, in LabelDrawStyle style)
        {
            if(this.IsActive == false)
            {
                return;
            }

            var frame = Time.frameCount;
            if(this.drawFrame != frame)
            {
                this.drawFrame = frame;
                this.drawnCount = 0;
                this.labelArrows.Clear();
            }

            if(this.drawnCount == this.rentedLabels.Count)
            {
                this.rentedLabels.Add(this.labelPoolFactory.GetObject());
            }

            var label = this.rentedLabels[this.drawnCount++];
            label.LastDrawFrame = frame;
            label.gameObject.SetActive(true);
            label.SetText(message);
            label.SetWorldPosition(worldPosition);
            label.SetOffset(style.offset);
            label.SetFontSize(style.fontSize);
            label.SetMaxWidth(style.maxWidth);
            label.SetTextColor(style.textColor);
            label.SetBackgroundColor(style.backgroundColor);
            label.ApplyLine(style.lineWidth, style.backgroundColor);
            if(this.arrangeOverlappingLabels == false || this.screenOverlayCanvas == null)
            {
                label.RefreshScreenPosition();
            }
        }

        private void LateUpdate()
        {
            var count = this.drawFrame == Time.frameCount ? this.drawnCount : 0;
            for(var i = this.rentedLabels.Count - 1; i >= count; i--)
            {
                this.ReturnLabel(this.rentedLabels[i]);
                this.rentedLabels.RemoveAt(i);
            }

            if(count == 0 || this.IsActive == false)
            {
                return;
            }

            if(this.arrangeOverlappingLabels && this.screenOverlayCanvas != null)
            {
                this.overlapLayout ??= new LabelOverlapLayout();
                this.overlapLayout.Arrange(this.rentedLabels, this.screenOverlayCanvas.pixelRect);
            }
            else
            {
                for(var i = 0; i < count; i++)
                {
                    this.rentedLabels[i].RefreshScreenPosition();
                }
            }

            if(this.screenOverlayCanvas != null && this.screenOverlayCanvas.isActiveAndEnabled)
            {
                if(this.labelArrows.Count > 0)
                {
                    var arrows = ArrowManager.GetOrCreate(this.gameObject.scene);
                    foreach(var arrow in this.labelArrows)
                    {
                        arrows.DrawLabelArrow(this.screenOverlayCanvas, arrow.Start, arrow.End,
                            arrow.Color, arrow.Thickness);
                    }
                }

                for(var i = 0; i < count; i++)
                {
                    this.rentedLabels[i].DrawConnection(this.screenOverlayCanvas);
                }
            }
        }

        private void ReturnLabel(LabelUI label)
        {
            label.LastDrawFrame = -1;
            label.DisposeLine();
            label.gameObject.SetActive(false);
            this.labelPoolFactory.PoolObject(label);
        }

        /// <summary>
        /// 保持中のラベルをすべてプールへ戻す。
        /// </summary>
        public void ClearAllLabels()
        {
            for(var i = 0; i < this.rentedLabels.Count; i++)
            {
                this.ReturnLabel(this.rentedLabels[i]);
            }

            this.rentedLabels.Clear();
            this.labelArrows.Clear();
            this.drawnCount = 0;
        }
    }
}
