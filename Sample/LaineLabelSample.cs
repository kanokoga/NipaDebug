using NipaDebugs;
using UnityEngine;

namespace NipaUI.Samples
{
    public class LaineLabelSample : MonoBehaviour
    {
        public Color textColor = Color.white;
        public Color backgroundColor = Color.green;

        private void Update()
        {
            var time = Time.time;
            var x = Mathf.Sin(time);
            var z = Mathf.Cos(time);
            this.transform.position = new Vector3(x * 5f, 0f, z * 5f);

            var style = LabelDrawStyle.Default;
            style.textColor = this.textColor;
            style.backgroundColor = this.backgroundColor;
            style.fontSize = 20;
            LabelManager.Instance.DrawLabel(this.transform.position, time.ToString(), style);
        }
    }
}
