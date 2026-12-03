using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using NipaDebugs.NipaFriends;

namespace NipaDebugs
{
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public sealed class ArrowManager : SingletonMonoBehaviour<ArrowManager>
    {
        private struct Arrow
        {
            public int EndIndex;
            public Color32 Color;
            public float Thickness;
        }

        [SerializeField] private Camera targetCamera;

        private readonly List<Arrow> arrows = new List<Arrow>(32);
        private readonly List<Vector3> worldPoints = new List<Vector3>(64);
        private readonly List<Vector3> vertices = new List<Vector3>(224);
        private readonly List<Color32> colors = new List<Color32>(224);
        private readonly List<int> indices = new List<int>(288);

        private int submissionFrame = -1;
        private Canvas canvas;
        private CanvasRenderer canvasRenderer;
        private Mesh mesh;
        private bool hasVisibleMesh;

        private void Awake()
        {
            if(!HasInstance)
            {
                SetInstance(this);
            }
            else if(Instance != this)
            {
                enabled = false;
                Destroy(this);
            }
        }

        /// <summary>ワールド座標の2点を結ぶ矢印を、このフレームに描画します。</summary>
        public void DrawArrow(Vector3 start, Vector3 end, Color? color = null, float thickness = 1f)
        {
            if(!CanDraw(thickness) || start.Equals(end))
            {
                return;
            }

            BeginSubmission();
            worldPoints.Add(start);
            worldPoints.Add(end);
            AddArrow(color, thickness);
        }

        /// <summary>ワールド座標を順に結び、最後の点に矢尻を描画します。</summary>
        public void DrawArrow(IReadOnlyList<Vector3> points, Color? color = null, float thickness = 1f)
        {
            if(!CanDraw(thickness) || points == null || points.Count < 2)
            {
                return;
            }

            int last = points.Count - 1;
            while(last > 0 && points[last - 1].Equals(points[last]))
            {
                last--;
            }

            if(last == 0)
            {
                return;
            }

            BeginSubmission();
            for(int i = 0; i <= last; i++)
            {
                worldPoints.Add(points[i]);
            }
            AddArrow(color, thickness);
        }

        private bool CanDraw(float thickness)
        {
            return isActiveAndEnabled && thickness > 0f && !float.IsInfinity(thickness);
        }

        private void BeginSubmission()
        {
            if(submissionFrame != Time.frameCount)
            {
                submissionFrame = Time.frameCount;
                arrows.Clear();
                worldPoints.Clear();
            }
        }

        private void AddArrow(Color? color, float thickness)
        {
            arrows.Add(new Arrow
            {
                EndIndex = worldPoints.Count - 1,
                Color = color ?? Color.white,
                Thickness = thickness
            });
        }

        private void LateUpdate()
        {
            if(submissionFrame != Time.frameCount || arrows.Count == 0)
            {
                ClearOverlay();
                return;
            }

            Camera camera = targetCamera != null ? targetCamera : Camera.main;
            if(camera == null)
            {
                ClearOverlay();
                return;
            }

            vertices.Clear();
            colors.Clear();
            indices.Clear();

            int first = 0;
            float near = camera.nearClipPlane;
            float far = camera.farClipPlane;
            foreach(Arrow arrow in arrows)
            {
                Vector3 previous = camera.WorldToScreenPoint(worldPoints[first]);
                for(int i = first + 1; i <= arrow.EndIndex; i++)
                {
                    Vector3 current = camera.WorldToScreenPoint(worldPoints[i]);
                    bool drawHead = i == arrow.EndIndex && current.z >= near && current.z <= far;
                    if(previous.z >= near && previous.z <= far && current.z >= near && current.z <= far)
                    {
                        AddSegment(previous, current, arrow, drawHead);
                    }
                    else if((previous.z >= near || current.z >= near) &&
                            (previous.z <= far || current.z <= far))
                    {
                        Vector3 start = ClipToDepth(camera, worldPoints[i - 1], worldPoints[i], previous, current, near, far);
                        Vector3 end = ClipToDepth(camera, worldPoints[i], worldPoints[i - 1], current, previous, near, far);
                        AddSegment(start, end, arrow, drawHead);
                    }
                    previous = current;
                }
                first = arrow.EndIndex + 1;
            }

            if(vertices.Count == 0)
            {
                ClearOverlay();
                return;
            }

            EnsureOverlay();
            if(canvas.targetDisplay != camera.targetDisplay)
            {
                canvas.targetDisplay = camera.targetDisplay;
            }

            mesh.Clear();
            if(vertices.Count > ushort.MaxValue && mesh.indexFormat != IndexFormat.UInt32)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            canvasRenderer.SetMesh(mesh);
            hasVisibleMesh = true;
        }

        private static Vector3 ClipToDepth(Camera camera, Vector3 worldPoint, Vector3 otherWorldPoint,
            Vector3 screenPoint, Vector3 otherScreenPoint, float near, float far)
        {
            if(screenPoint.z >= near && screenPoint.z <= far)
            {
                return screenPoint;
            }

            // 透視投影では、スクリーン座標を補間する前にワールド座標でクリップする。
            float depth = Mathf.Clamp(screenPoint.z, near, far);
            float t = (depth - screenPoint.z) / (otherScreenPoint.z - screenPoint.z);
            return camera.WorldToScreenPoint(Vector3.LerpUnclamped(worldPoint, otherWorldPoint, t));
        }

        private void AddSegment(Vector2 start, Vector2 end, Arrow arrow, bool drawHead)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;
            if(!(length > 0.01f) || float.IsInfinity(length))
            {
                return;
            }

            Vector2 direction = delta / length;
            Vector2 normal = new Vector2(-direction.y, direction.x);
            Vector2 shaftEnd = end;
            if(drawHead)
            {
                float headLength = Mathf.Max(10f, arrow.Thickness * 2f);
                float actualLength = Mathf.Min(headLength, length * 0.7f);
                float headHalfWidth = Mathf.Max(4f, arrow.Thickness) * (actualLength / headLength);
                shaftEnd -= direction * actualLength;

                int head = vertices.Count;
                AddVertex(end, arrow.Color);
                AddVertex(shaftEnd - normal * headHalfWidth, arrow.Color);
                AddVertex(shaftEnd + normal * headHalfWidth, arrow.Color);
                AddTriangle(head, head + 1, head + 2);
            }

            Vector2 halfWidth = normal * (arrow.Thickness * 0.5f);
            int shaft = vertices.Count;
            AddVertex(start + halfWidth, arrow.Color);
            AddVertex(shaftEnd + halfWidth, arrow.Color);
            AddVertex(shaftEnd - halfWidth, arrow.Color);
            AddVertex(start - halfWidth, arrow.Color);
            AddTriangle(shaft, shaft + 1, shaft + 2);
            AddTriangle(shaft, shaft + 2, shaft + 3);
        }

        private void AddVertex(Vector2 point, Color32 color)
        {
            vertices.Add(point);
            colors.Add(color);
        }

        private void AddTriangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        private void EnsureOverlay()
        {
            if(canvas != null)
            {
                return;
            }

            // Overlay Canvas は別の Canvas の子にせず、スケーラーの影響を受けないようにする。
            var root = new GameObject("Arrow Overlay", typeof(Canvas));
            root.hideFlags = HideFlags.DontSave;
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var child = new GameObject("Arrow Mesh", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)child.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            canvasRenderer = child.GetComponent<CanvasRenderer>();
            canvasRenderer.SetMaterial(Canvas.GetDefaultCanvasMaterial(), Texture2D.whiteTexture);
            if(mesh == null)
            {
                mesh = new Mesh { name = "Arrow Mesh", hideFlags = HideFlags.DontSave };
                mesh.MarkDynamic();
            }
        }

        private void ClearOverlay()
        {
            if(hasVisibleMesh && canvasRenderer != null)
            {
                canvasRenderer.SetMesh(null);
            }
            hasVisibleMesh = false;
        }

        private void OnDisable()
        {
            submissionFrame = -1;
            arrows.Clear();
            worldPoints.Clear();
            ClearOverlay();
        }

        protected override void OnDestroy()
        {
            if(canvas != null)
            {
                Destroy(canvas.gameObject);
            }
            if(mesh != null)
            {
                Destroy(mesh);
            }
            base.OnDestroy();
        }
    }
}
