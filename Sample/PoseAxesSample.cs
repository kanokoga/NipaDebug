using NipaDebugs;
using UnityEngine;

namespace NipaUI.Samples
{
    [RequireComponent(typeof(ArrowManager))]
    public sealed class PoseAxesSample : MonoBehaviour
    {
        [SerializeField] private Transform fixedPose;
        [SerializeField] private Transform rotatingPose;
        [SerializeField, Min(0f)] private float degreesPerSecond = 45f;

        private void Update()
        {
            PoseAxes.Draw(fixedPose.position, fixedPose.rotation, axisLength: 1.25f, thickness: 4f);

            rotatingPose.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
            PoseAxes.Draw(rotatingPose.position, rotatingPose.rotation, axisLength: 1.25f, thickness: 4f);
        }
    }
}
