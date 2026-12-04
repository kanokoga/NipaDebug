using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NipaDebugs
{
    [DisallowMultipleComponent]
    [AddComponentMenu("NipaDebug/Runtime Transform Gizmo")]
    public sealed class RuntimeTransformGizmo : MonoBehaviour
    {
        public enum TransformMode { Move, Rotate, Scale }
        public enum AxisSpace { World, Local }

        private const int RingSegments = 64;
        private const int UniformHandle = 3;
        private const float PickRadius = 9f;
        private const float LineWidth = 3f;
        private static readonly Color[] HandleColors =
        {
            new Color(1f, 0.27f, 0.28f),
            new Color(0.40f, 0.95f, 0.29f),
            new Color(0.29f, 0.61f, 1f),
            Color.white
        };
        private static readonly Color SelectedColor = new Color(1f, 0.84f, 0.22f);

        [SerializeField] private GameObject target;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private TransformMode mode;
        [SerializeField] private AxisSpace space;
        [SerializeField, Min(32f)] private float handleSize = 86f;

        public GameObject Target { get => target; set => target = value; }
        public TransformMode Mode { get => mode; set => SetMode(value); }
        public AxisSpace Space { get => space; set => space = value; }
        public bool IsDragging => activeHandle >= 0;

        public void SetMoveMode() => SetMode(TransformMode.Move);
        public void SetRotateMode() => SetMode(TransformMode.Rotate);
        public void SetScaleMode() => SetMode(TransformMode.Scale);

        private struct Stroke
        {
            public Vector2 From;
            public Vector2 To;
            public int Handle;
            public bool Back;
        }

        private readonly List<Stroke> strokes = new List<Stroke>(RingSegments * 3);
        private readonly List<Vector3> vertices = new List<Vector3>(2048);
        private readonly List<Color32> colors = new List<Color32>(2048);
        private readonly List<int> indices = new List<int>(3072);
        private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
        private readonly Vector3[] axes = new Vector3[3];

        private Canvas canvas;
        private CanvasRenderer canvasRenderer;
        private Mesh mesh;
        private Vector2 pivotScreen;
        private float worldRadius;
        private int activeHandle = -1;
        private Transform dragTarget;
        private Camera dragCamera;
        private TransformMode dragMode;
        private AxisSpace dragSpace;
        private Vector2 dragPointer;
        private Vector2 dragDirection;
        private float dragPixels;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private Vector3 startScale;
        private Vector3 dragAxis;
        private Plane rotationPlane;
        private Vector3 startRadial;
        private bool rotateOnPlane;

        private void Reset()
        {
            target = gameObject;
        }

        private void SetMode(TransformMode nextMode)
        {
            if (mode != nextMode)
            {
                mode = nextMode;
                activeHandle = -1;
            }
        }

        private void LateUpdate()
        {
            Camera camera = targetCamera != null ? targetCamera : Camera.main;
            if (target == null || camera == null || !camera.isActiveAndEnabled)
            {
                activeHandle = -1;
                ClearOverlay();
                return;
            }

            Transform subject = target.transform;
            Mouse mouse = Mouse.current;
            Vector2 pointer = mouse != null ? mouse.position.ReadValue() : default;
            if (IsDragging && (mouse == null || dragTarget != subject || dragCamera != camera ||
                dragMode != mode || dragSpace != space))
            {
                activeHandle = -1;
            }

            if (IsDragging)
            {
                if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                {
                    ApplyDrag(subject, camera, pointer);
                }
                if (!mouse.leftButton.isPressed)
                {
                    activeHandle = -1;
                }
            }
            if (!BuildStrokes(subject, camera))
            {
                ClearOverlay();
                return;
            }

            int highlighted = activeHandle;
            if (!IsDragging && mouse != null && camera.pixelRect.Contains(pointer))
            {
                int picked = Pick(pointer);
                if (picked >= 0)
                {
                    highlighted = strokes[picked].Handle;
                    if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI(pointer))
                    {
                        BeginDrag(subject, camera, pointer, strokes[picked]);
                    }
                }
            }
            DrawOverlay(camera, highlighted);
        }

        private bool IsPointerOverUI(Vector2 pointer)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = pointer }, pointerHits);
            bool isOverUI = pointerHits.Exists(hit => hit.module is GraphicRaycaster);
            pointerHits.Clear();
            return isOverUI;
        }

        private bool BuildStrokes(Transform subject, Camera camera)
        {
            strokes.Clear();
            Vector3 pivot = subject.position;
            Vector3 projectedPivot = camera.WorldToScreenPoint(pivot);
            if (!IsInDepth(camera, projectedPivot.z) || !camera.pixelRect.Contains(projectedPivot))
            {
                return false;
            }

            pivotScreen = projectedPivot;
            Vector3 screenOffset = Vector3.up * Mathf.Max(32f, handleSize);
            worldRadius = Vector3.Distance(camera.ScreenToWorldPoint(projectedPivot),
                camera.ScreenToWorldPoint(projectedPivot + screenOffset));

            Quaternion orientation = Quaternion.identity;
            if (mode == TransformMode.Scale || space == AxisSpace.Local)
            {
                orientation = IsDragging && mode == TransformMode.Rotate ? startRotation : subject.rotation;
            }
            axes[0] = orientation * Vector3.right;
            axes[1] = orientation * Vector3.up;
            axes[2] = orientation * Vector3.forward;

            for (int axis = 0; axis < axes.Length; axis++)
            {
                if (mode == TransformMode.Rotate)
                {
                    BuildRing(camera, pivot, projectedPivot.z, axis);
                    continue;
                }

                Vector3 end = camera.WorldToScreenPoint(pivot + axes[axis] * worldRadius);
                if (IsInDepth(camera, end.z) && ((Vector2)end - pivotScreen).sqrMagnitude >= 144f)
                {
                    strokes.Add(new Stroke { From = pivotScreen, To = end, Handle = axis });
                }
            }
            if (mode == TransformMode.Scale)
            {
                strokes.Add(new Stroke { From = pivotScreen, To = pivotScreen, Handle = UniformHandle });
            }
            return strokes.Count > 0;
        }

        private void BuildRing(Camera camera, Vector3 pivot, float pivotDepth, int axis)
        {
            Vector3 radial = axes[(axis + 1) % 3] * worldRadius;
            Vector3 tangent = axes[(axis + 2) % 3] * worldRadius;
            Vector3 previous = camera.WorldToScreenPoint(pivot + radial);
            for (int i = 1; i <= RingSegments; i++)
            {
                float angle = i * (2f * Mathf.PI / RingSegments);
                Vector3 current = camera.WorldToScreenPoint(pivot + radial * Mathf.Cos(angle) + tangent * Mathf.Sin(angle));
                if (IsInDepth(camera, previous.z) && IsInDepth(camera, current.z))
                {
                    strokes.Add(new Stroke
                    {
                        From = previous,
                        To = current,
                        Handle = axis,
                        Back = (previous.z + current.z) * 0.5f > pivotDepth + worldRadius * 0.01f
                    });
                }
                previous = current;
            }
        }

        private static bool IsInDepth(Camera camera, float depth)
        {
            return depth >= camera.nearClipPlane && depth <= camera.farClipPlane;
        }

        private int Pick(Vector2 pointer)
        {
            if (mode == TransformMode.Scale && (pointer - pivotScreen).sqrMagnitude <= PickRadius * PickRadius)
            {
                return strokes.Count - 1;
            }

            int closest = -1;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < strokes.Count; i++)
            {
                Stroke stroke = strokes[i];
                Vector2 line = stroke.To - stroke.From;
                float lengthSquared = line.sqrMagnitude;
                if (lengthSquared < 0.25f)
                {
                    continue;
                }
                float t = Mathf.Clamp01(Vector2.Dot(pointer - stroke.From, line) / lengthSquared);
                if (mode == TransformMode.Move && t * t * lengthSquared < PickRadius * PickRadius)
                {
                    continue;
                }
                float distance = (pointer - (stroke.From + line * t)).magnitude;
                float score = distance + (stroke.Back ? 2f : 0f);
                if (distance <= PickRadius && score < bestScore)
                {
                    closest = i;
                    bestScore = score;
                }
            }
            return closest;
        }

        private void BeginDrag(Transform subject, Camera camera, Vector2 pointer, Stroke stroke)
        {
            activeHandle = stroke.Handle;
            dragTarget = subject;
            dragCamera = camera;
            dragMode = mode;
            dragSpace = space;
            dragPointer = pointer;
            startPosition = subject.position;
            startRotation = subject.rotation;
            startScale = subject.localScale;

            Vector2 line = stroke.To - stroke.From;
            dragDirection = line.normalized;
            dragPixels = line.magnitude;
            if (activeHandle == UniformHandle)
            {
                dragDirection = new Vector2(1f, 1f).normalized;
                dragPixels = Mathf.Max(32f, handleSize);
                return;
            }

            dragAxis = axes[activeHandle];
            if (dragMode == TransformMode.Rotate)
            {
                rotationPlane = new Plane(dragAxis, startPosition);
                Ray ray = camera.ScreenPointToRay(pointer);
                rotateOnPlane = Mathf.Abs(Vector3.Dot(ray.direction, dragAxis)) >= 0.25f &&
                    TryGetRadial(ray, out startRadial);
                // 真横から見たリングでは、掴んだ位置の接線に沿って回転させる。
                dragPixels = Mathf.Max(24f, dragPixels * RingSegments / (2f * Mathf.PI));
            }
            else if (dragMode == TransformMode.Move)
            {
                dragPixels /= worldRadius;
            }
        }

        private void ApplyDrag(Transform subject, Camera camera, Vector2 pointer)
        {
            float delta = Vector2.Dot(pointer - dragPointer, dragDirection) / dragPixels;
            switch (dragMode)
            {
                case TransformMode.Move:
                    subject.position = startPosition + dragAxis * delta;
                    break;
                case TransformMode.Rotate:
                    float angle = delta * Mathf.Rad2Deg;
                    if (rotateOnPlane)
                    {
                        if (!TryGetRadial(camera.ScreenPointToRay(pointer), out Vector3 radial))
                        {
                            return;
                        }
                        angle = Vector3.SignedAngle(startRadial, radial, dragAxis);
                    }
                    subject.rotation = Quaternion.AngleAxis(angle, dragAxis) * startRotation;
                    break;
                case TransformMode.Scale:
                    float factor = Mathf.Max(0.01f, 1f + delta);
                    Vector3 scale = startScale;
                    if (activeHandle == UniformHandle)
                    {
                        scale *= factor;
                    }
                    else
                    {
                        float initial = startScale[activeHandle];
                        scale[activeHandle] = initial != 0f ? initial * factor : Mathf.Max(0f, delta);
                    }
                    subject.localScale = scale;
                    break;
            }
        }

        private bool TryGetRadial(Ray ray, out Vector3 radial)
        {
            radial = Vector3.zero;
            if (!rotationPlane.Raycast(ray, out float distance))
            {
                return false;
            }
            radial = ray.GetPoint(distance) - startPosition;
            return radial.sqrMagnitude > worldRadius * worldRadius * 0.0025f;
        }

        private void DrawOverlay(Camera camera, int highlighted)
        {
            EnsureOverlay();
            canvas.targetDisplay = camera.targetDisplay;
            vertices.Clear();
            colors.Clear();
            indices.Clear();

            // 背面、手前、選択中の順で描き、重なったリングの見分けをつける。
            foreach (Stroke stroke in strokes)
            {
                if (stroke.Back && stroke.Handle != highlighted) DrawStroke(stroke, false);
            }
            foreach (Stroke stroke in strokes)
            {
                if (!stroke.Back && stroke.Handle != highlighted) DrawStroke(stroke, false);
            }
            foreach (Stroke stroke in strokes)
            {
                if (stroke.Handle == highlighted) DrawStroke(stroke, true);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            canvasRenderer.SetMesh(mesh);
        }

        private void DrawStroke(Stroke stroke, bool highlighted)
        {
            Color color = highlighted ? SelectedColor : HandleColors[stroke.Handle];
            if (stroke.Back) color.a = 0.48f;
            float width = highlighted ? LineWidth + 1f : LineWidth;
            Vector2 direction = (stroke.To - stroke.From).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x);
            Vector2 shaftEnd = stroke.To;

            if (mode == TransformMode.Move)
            {
                float headLength = Mathf.Min(15f, (stroke.To - stroke.From).magnitude * 0.65f);
                shaftEnd -= direction * headLength;
                AddTriangle(stroke.To, shaftEnd - normal * 6f, shaftEnd + normal * 6f, color);
            }
            if (stroke.Handle != UniformHandle && direction != Vector2.zero)
            {
                Vector2 halfWidth = normal * (width * 0.5f);
                AddQuad(stroke.From + halfWidth, shaftEnd + halfWidth,
                    shaftEnd - halfWidth, stroke.From - halfWidth, color);
            }
            if (mode == TransformMode.Scale)
            {
                float extent = stroke.Handle == UniformHandle ? 5f : 5.5f;
                Vector2 horizontal = Vector2.right * extent;
                Vector2 vertical = Vector2.up * extent;
                AddQuad(stroke.To - horizontal - vertical, stroke.To - horizontal + vertical,
                    stroke.To + horizontal + vertical, stroke.To + horizontal - vertical, color);
            }
        }

        private void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int first = vertices.Count;
            AddTriangle(a, b, c, color);
            vertices.Add(d);
            colors.Add(color);
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 3);
        }

        private void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            indices.Add(first);
            indices.Add(first + 1);
            indices.Add(first + 2);
        }

        private void EnsureOverlay()
        {
            if (canvas != null)
            {
                return;
            }

            // 独立した Overlay Canvas で、シーンの物体や CanvasScaler の影響を受けずに描画する。
            var root = new GameObject("Transform Gizmo Overlay", typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var child = new GameObject("Handles", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)child.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            canvasRenderer = child.GetComponent<CanvasRenderer>();
            canvasRenderer.SetMaterial(Canvas.GetDefaultCanvasMaterial(), Texture2D.whiteTexture);
            mesh = new Mesh { name = "Transform Gizmo Handles", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
        }

        private void ClearOverlay()
        {
            if (canvasRenderer != null) canvasRenderer.SetMesh(null);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) activeHandle = -1;
        }

        private void OnDisable()
        {
            activeHandle = -1;
            ClearOverlay();
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            if (mesh != null) Destroy(mesh);
        }
    }
}
