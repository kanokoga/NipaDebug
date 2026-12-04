using NipaDebugs;
using UnityEngine;

namespace NipaUI.Samples
{
    public sealed class ArrowLabelSample : MonoBehaviour
    {
        private void Update()
        {
            var labels = LabelManager.Instance;
            var start = new Vector3(-1.8f, 1.1f, 0f);
            var end = new Vector3(1.8f, 1.1f, 0f);
            labels.DrawArrowLabel(start, end, "Midpoint");

            start.y = -1.2f;
            end.y = start.y + Mathf.Sin(Time.time) * 0.5f;
            var style = LabelDrawStyle.Default;
            style.offset = new Vector3(0f, 34f, 0f);
            style.fontSize = 16;
            style.backgroundColor = new Color(0.13f, 0.28f, 0.34f);
            labels.DrawArrowLabel(start, end, "Offset +34 px", style,
                new Color(0.35f, 0.9f, 0.95f), 4f);
        }
    }
}
