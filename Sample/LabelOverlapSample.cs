using NipaDebugs;
using UnityEngine;

namespace NipaUI.Samples
{
    public sealed class LabelOverlapSample : MonoBehaviour
    {
        private static readonly Color[] ClusterColors =
        {
            new Color32(57, 179, 212, 255), new Color32(237, 155, 78, 255),
            new Color32(161, 130, 232, 255), new Color32(89, 197, 146, 255),
            new Color32(230, 112, 144, 255), new Color32(108, 151, 232, 255),
        };

        [SerializeField] private LabelManager labelManager;
        [SerializeField] private Camera sampleCamera;
        [SerializeField, Range(12, 300)] private int labelCount = 120;

        private System.Random random;
        private MovingLabel[] labels;
        private Texture2D markerTexture;
        private Sprite markerSprite;
        private float sampleTime;
        private bool motionPaused;
        private int liveCount = -1;
        private string liveCountText;

        private void Start()
        {
            this.random = new System.Random(7253);
            this.markerTexture = CreateMarkerTexture();
            this.markerSprite = Sprite.Create(this.markerTexture, new Rect(0f, 0f, 16f, 16f),
                new Vector2(0.5f, 0.5f), 160f);
            this.labels = new MovingLabel[this.labelCount];
            for(var i = 0; i < this.labels.Length; i++)
            {
                var color = ClusterColors[i % ClusterColors.Length];
                var marker = new GameObject($"Anchor {i + 1:000}").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(this.transform, false);
                marker.sprite = this.markerSprite;
                marker.color = color;

                var style = LabelDrawStyle.Default;
                style.offset = new Vector3(9f, 12f, 0f);
                style.fontSize = 13 + i % 3;
                style.backgroundColor = Color.Lerp(color, Color.black, 0.54f);
                style.lineWidth = 1.5f;

                var label = new MovingLabel
                {
                    Cluster = i % ClusterColors.Length,
                    Number = i + 1,
                    Marker = marker,
                    Style = style,
                };
                this.Spawn(label);
                label.NextChange -= this.Range(0f, 3f);
                if(i % 4 == 0)
                {
                    this.Remove(label);
                }

                this.labels[i] = label;
            }
        }

        private void Update()
        {
            if(this.motionPaused == false)
            {
                this.sampleTime += Time.unscaledDeltaTime;
            }

            var live = 0;
            foreach(var label in this.labels)
            {
                if(this.sampleTime >= label.NextChange)
                {
                    if(label.Alive)
                    {
                        this.Remove(label);
                    }
                    else
                    {
                        this.Spawn(label);
                    }
                }

                if(label.Alive == false)
                {
                    continue;
                }

                var position = this.GetWorldPosition(label);
                label.Marker.transform.position = position;
                this.labelManager.DrawLabel(position, label.Text, label.Style);
                live++;
            }

            if(this.liveCount != live)
            {
                this.liveCount = live;
                this.liveCountText = $"Live labels: {live} / {this.labels.Length}";
            }
        }

        private void OnGUI()
        {
            if(this.labels == null)
            {
                return;
            }

            var panelWidth = Mathf.Min(474f, Screen.width - 24f);
            const float padding = 12f;
            const float buttonY = 71f;
            var buttonWidth = (panelWidth - 32f) * 0.5f;
            GUI.Box(new Rect(padding, padding, panelWidth, 94f), GUIContent.none);
            GUI.Label(new Rect(24f, 22f, panelWidth - 24f, 22f), "Label overlap sample");
            GUI.Label(new Rect(24f, 44f, panelWidth - 24f, 22f), this.liveCountText);

            var arranged = this.labelManager.ArrangeOverlappingLabels;
            if(GUI.Button(new Rect(24f, buttonY, buttonWidth, 24f),
                arranged ? "Arrangement: ON" : "Arrangement: OFF"))
            {
                this.labelManager.ArrangeOverlappingLabels = !arranged;
            }

            if(GUI.Button(new Rect(32f + buttonWidth, buttonY, buttonWidth, 24f),
                this.motionPaused ? "Resume motion" : "Pause motion"))
            {
                this.motionPaused = !this.motionPaused;
            }
        }

        private void OnDestroy()
        {
            Destroy(this.markerSprite);
            Destroy(this.markerTexture);
        }

        private void Spawn(MovingLabel label)
        {
            label.Alive = true;
            label.NextChange = this.sampleTime + this.Range(3f, 7f);
            label.Phase = this.Range(0f, 2f * Mathf.PI);
            label.Speed = this.Range(0.7f, 1.7f);
            label.Radius = this.Range(0.018f, 0.067f);
            label.Revision++;

            var id = $"{(char)('A' + label.Cluster)}{label.Number:000}";
            switch(label.Number % 5)
            {
                case 0:
                    label.Text = $"{id} / pass {label.Revision}";
                    break;
                case 1:
                    label.Text = $"{id}\nPass {label.Revision}";
                    break;
                default:
                    label.Text = id;
                    break;
            }

            label.Marker.enabled = true;
        }

        private void Remove(MovingLabel label)
        {
            label.Alive = false;
            label.NextChange = this.sampleTime + this.Range(0.5f, 2.4f);
            label.Marker.enabled = false;
        }

        private Vector3 GetWorldPosition(MovingLabel label)
        {
            var clusterAngle = this.sampleTime * 0.55f + label.Cluster * 0.85f;
            var spread = Mathf.Lerp(0.45f, 1f, (Mathf.Sin(this.sampleTime * 0.53f) + 1f) * 0.5f);
            var x = 0.5f + (label.Cluster % 3 - 1) * 0.24f * spread + Mathf.Sin(clusterAngle) * 0.037f;
            var y = 0.43f + (label.Cluster / 3 - 0.5f) * 0.33f * spread + Mathf.Cos(clusterAngle) * 0.03f;
            var angle = this.sampleTime * label.Speed + label.Phase;
            x += Mathf.Cos(angle) * label.Radius;
            y += Mathf.Sin(angle * 1.21f) * label.Radius;
            return this.sampleCamera.ViewportToWorldPoint(new Vector3(x, y, 10f));
        }

        private float Range(float min, float max)
            => Mathf.Lerp(min, max, (float)this.random.NextDouble());

        private static Texture2D CreateMarkerTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for(var y = 0; y < size; y++)
            {
                for(var x = 0; x < size; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), center);
                    var alpha = (byte)(Mathf.Clamp01(size * 0.5f - distance) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private sealed class MovingLabel
        {
            internal int Cluster;
            internal int Number;
            internal int Revision;
            internal SpriteRenderer Marker;
            internal string Text;
            internal LabelDrawStyle Style;
            internal float NextChange;
            internal float Phase;
            internal float Speed;
            internal float Radius;
            internal bool Alive;
        }
    }
}
