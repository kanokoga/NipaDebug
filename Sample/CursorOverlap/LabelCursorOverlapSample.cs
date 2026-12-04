using NipaDebugs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NipaUI.Samples
{
    public sealed class LabelCursorOverlapSample : MonoBehaviour
    {
        [SerializeField] private LabelManager labelManager;
        [SerializeField] private Camera sampleCamera;

        private static readonly FixedLabel[] FixedLabels =
        {
            new FixedLabel("Single", 0.20f, 0.53f),
            new FixedLabel("A1", 0.49f, 0.53f, -61f, 50f),
            new FixedLabel("A2 / Wide", 0.49f, 0.53f, 61f, 50f),
            new FixedLabel("B1 / Wide", 0.49f, 0.53f, -61f, 0f),
            new FixedLabel("B2", 0.49f, 0.53f, 61f, 0f),
            new FixedLabel("C1", 0.49f, 0.53f, -61f, -50f),
            new FixedLabel("C2\nTwo lines", 0.49f, 0.53f, 61f, -50f),
            new FixedLabel("Stack 1", 0.81f, 0.53f, 0f, 49f),
            new FixedLabel("Stack 2 / Wide", 0.81f, 0.53f),
            new FixedLabel("Stack 3", 0.81f, 0.53f, 0f, -49f),
            new FixedLabel("Bottom edge", 0.49f, 0.07f),
            new FixedLabel("Right edge", 0.92f, 0.26f),
        };

        private static readonly Color FixedMarkerColor = new Color32(104, 182, 232, 255);
        private static readonly Color CursorMarkerColor = new Color32(255, 192, 110, 255);

        private readonly Vector2[] fixedPositions = new Vector2[FixedLabels.Length];
        private Vector2 cursorPosition;
        private bool cursorInView;
        private LabelDrawStyle fixedStyle;
        private LabelDrawStyle cursorStyle;

        private void Awake()
        {
            this.fixedStyle = LabelDrawStyle.Default;
            this.fixedStyle.offset = Vector3.zero;
            this.fixedStyle.fontSize = 14;
            this.fixedStyle.backgroundColor = new Color32(43, 85, 116, 255);
            this.fixedStyle.lineWidth = 2f;

            this.cursorStyle = this.fixedStyle;
            this.cursorStyle.fontSize = 16;
            this.cursorStyle.backgroundColor = new Color32(162, 86, 34, 255);
        }

        private void Update()
        {
            if(Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            {
                this.ToggleArrangement();
            }

            var viewport = this.sampleCamera.pixelRect;
            // Fit the central fixtures in smaller Game views while preserving their original anchors.
            var spacing = Mathf.Min(1f, viewport.width / 780f, viewport.height / 420f);
            for(var i = 0; i < FixedLabels.Length; i++)
            {
                var label = FixedLabels[i];
                var screenPosition = viewport.min + Vector2.Scale(label.ViewportPosition, viewport.size) +
                    label.PixelOffset * spacing;
                this.fixedPositions[i] = screenPosition;
                this.DrawLabelAt(screenPosition, label.Text, this.fixedStyle);
            }

            var mouse = Mouse.current;
            this.cursorInView = mouse != null && viewport.Contains(this.cursorPosition = mouse.position.ReadValue());
            if(this.cursorInView)
            {
                this.DrawLabelAt(this.cursorPosition, "Cursor / overlap probe", this.cursorStyle);
            }
        }

        private void DrawLabelAt(Vector2 screenPosition, string text, in LabelDrawStyle style)
        {
            var worldPosition = this.sampleCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 10f));
            this.labelManager.DrawLabel(worldPosition, text, style);
        }

        private void OnGUI()
        {
            if(Event.current.type == EventType.Repaint)
            {
                foreach(var position in this.fixedPositions)
                {
                    DrawAnchor(position, FixedMarkerColor, 3f);
                }

                if(this.cursorInView)
                {
                    DrawAnchor(this.cursorPosition, CursorMarkerColor, 6f);
                }
            }

            var panelWidth = Mathf.Min(460f, Screen.width - 24f);
            GUI.Box(new Rect(12f, 12f, panelWidth, 94f), GUIContent.none);
            GUI.Label(new Rect(24f, 22f, panelWidth - 24f, 22f), "Cursor label overlap");
            GUI.Label(new Rect(24f, 44f, panelWidth - 24f, 22f), "Move the cursor across the fixed labels.");
            var arrangement = this.labelManager.ArrangeOverlappingLabels ? "ON" : "OFF";
            if(GUI.Button(new Rect(24f, 71f, panelWidth - 24f, 24f), $"Arrangement: {arrangement} (Space)"))
            {
                this.ToggleArrangement();
            }
        }

        private void ToggleArrangement()
        {
            this.labelManager.ArrangeOverlappingLabels = !this.labelManager.ArrangeOverlappingLabels;
        }

        private static void DrawAnchor(Vector2 position, Color color, float radius)
        {
            // Draw an outline so the source point remains visible without masking the label text.
            var x = position.x;
            var y = Screen.height - position.y;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - radius, y - radius, radius * 2f, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - radius, y + radius - 1f, radius * 2f, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - radius, y - radius, 1f, radius * 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + radius - 1f, y - radius, 1f, radius * 2f), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private readonly struct FixedLabel
        {
            internal readonly string Text;
            internal readonly Vector2 ViewportPosition;
            internal readonly Vector2 PixelOffset;

            internal FixedLabel(string text, float x, float y, float offsetX = 0f, float offsetY = 0f)
            {
                this.Text = text;
                this.ViewportPosition = new Vector2(x, y);
                this.PixelOffset = new Vector2(offsetX, offsetY);
            }
        }
    }
}
