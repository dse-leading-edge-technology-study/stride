using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace Dse.Stride
{
    // Resolve once during setup or on enable. An XR Origin can delegate locomotion to another object.
    internal static class StrideRig
    {
        internal static bool HasTracking(bool reportsTracked, bool tracked, InputTrackingState state)
        {
            // An explicit tracking loss wins. Some XR providers expose just the pose flags.
            const InputTrackingState pose = InputTrackingState.Position | InputTrackingState.Rotation;
            return reportsTracked ? tracked : (state & pose) == pose;
        }

        internal static bool TryResolve(GameObject selected, out GameObject root, out Transform head)
        {
            root = selected;
            head = null;
            if (!selected) return false;

            var origin = selected.GetComponent<XROrigin>();
            if (origin && origin.Origin) root = origin.Origin;
            if (root.scene != selected.scene) return false;

            var walker = root.GetComponent<StrideLocomotion>();
            if (walker && walker.Head) head = walker.Head;
            else if (origin && origin.Camera) head = origin.Camera.transform;
            else
            {
                var cameras = root.GetComponentsInChildren<Camera>(true);
                if (cameras.Length == 1) head = cameras[0].transform;
                else
                {
                    // Camera.main is global and can pick an unrelated scene or either of two main cameras.
                    foreach (var camera in cameras)
                    {
                        if (!camera.enabled || !camera.CompareTag("MainCamera")) continue;
                        if (head) return false;
                        head = camera.transform;
                    }
                }
            }

            // Never move the tracked camera itself, or a rig that cannot carry it.
            return head && head != root.transform && head.IsChildOf(root.transform);
        }
    }
}
