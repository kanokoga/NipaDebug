using System.Collections.Generic;
using NipaDebugs;
using UnityEngine;

namespace NipaUI.Samples
{
    public sealed class ArrowSample : MonoBehaviour
    {
        private const float CycleSeconds = 4f;
        private const float VisibleSeconds = 3f;
        private const int PathPointCount = 5;

        [SerializeField] private Color movingArrowColor = new Color(1f, 0.8f, 0.25f);
        [SerializeField, Min(1f)] private float movingArrowThickness = 3f;
        [SerializeField] private Color pathArrowColor = new Color(0.25f, 0.85f, 1f);
        [SerializeField, Min(1f)] private float pathArrowThickness = 2f;

        private readonly List<Vector3> path = new List<Vector3>(PathPointCount);
        private int pathCycle = -1;

        private void Update()
        {
            float time = Time.timeSinceLevelLoad;
            transform.position = new Vector3(Mathf.Sin(time) * 1.5f + 0.8f, 1.55f + Mathf.Cos(time) * 0.7f, 0f);

            ArrowManager arrows = ArrowManager.Instance;
            arrows.DrawArrow(new Vector3(-2.8f, 0.8f, 0f), transform.position, movingArrowColor, movingArrowThickness);

            // 1秒間だけ呼び出しを止め、矢印が自動で消えることを確認できるようにする。
            int cycle = Mathf.FloorToInt(time / CycleSeconds);
            if(time - cycle * CycleSeconds < VisibleSeconds)
            {
                if(cycle != pathCycle)
                {
                    UpdatePath(cycle);
                    pathCycle = cycle;
                }
                arrows.DrawArrow(path, pathArrowColor, pathArrowThickness);
            }
        }

        private void UpdatePath(int cycle)
        {
            path.Clear();
            for(int i = 0; i < PathPointCount; i++)
            {
                float x = Mathf.Lerp(-2.8f, 2.8f, (float)i / (PathPointCount - 1));
                float y = -2.15f + Mathf.Sin(cycle * 1.7f + i * 2.2f) * 0.65f;
                path.Add(new Vector3(x, y, 0f));
            }
        }
    }
}

