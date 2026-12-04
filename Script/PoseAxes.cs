using UnityEngine;

namespace NipaDebugs
{
    /// <summary>ワールド空間の姿勢を、ゲームビュー用の XYZ 矢印で描画します。</summary>
    public static class PoseAxes
    {
        private static readonly Color XColor = new Color(1f, 0.27f, 0.28f);
        private static readonly Color YColor = new Color(0.40f, 0.95f, 0.29f);
        private static readonly Color ZColor = new Color(0.29f, 0.61f, 1f);

        /// <summary>
        /// シーンの <see cref="ArrowManager"/> に X（赤）、Y（緑）、Z（青）の矢印を登録します。
        /// 表示するフレームごとに呼び出してください。
        /// </summary>
        /// <param name="worldPosition">3 本の矢印の起点となるワールド座標。</param>
        /// <param name="worldRotation">各軸の向きを決めるワールド回転。</param>
        /// <param name="axisLength">各軸のワールド空間での長さ。</param>
        /// <param name="thickness">画面上での矢印の太さ（ピクセル）。</param>
        public static void Draw(Vector3 worldPosition, Quaternion worldRotation, float axisLength = 1f,
            float thickness = 3f)
        {
            if (!(axisLength > 0f) || float.IsInfinity(axisLength))
            {
                return;
            }

            ArrowManager arrows = ArrowManager.Instance;
            if (arrows == null)
            {
                return;
            }

            arrows.DrawArrow(worldPosition, worldPosition + (worldRotation * Vector3.right) * axisLength, XColor, thickness);
            arrows.DrawArrow(worldPosition, worldPosition + (worldRotation * Vector3.up) * axisLength, YColor, thickness);
            arrows.DrawArrow(worldPosition, worldPosition + (worldRotation * Vector3.forward) * axisLength, ZColor, thickness);
        }
    }
}
