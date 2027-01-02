using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Dse.Stride.Samples.MetaQuest.Tests")]

namespace Dse.Stride.Samples.MetaQuest
{
    // StrideLocomotion owns movement. This sample only handles the buttons and the sign.
    public sealed class QuestWalk : MonoBehaviour
    {
        [SerializeField] private XROrigin origin = null;
        [SerializeField] private StrideLocomotion walker = null;
        [SerializeField] private TextMesh sign = null;
        [SerializeField] private InputActionAsset buttons = null;

        private InputAction resume, stop, reset;
        private Vector3 start;
        private float nextDisplay;

        private void Awake()
        {
            CaptureStart();
            resume = buttons["Walk/Start"];
            stop = buttons["Walk/Stop"];
            reset = buttons["Walk/Reset"];
        }

        internal void CaptureStart() => start = origin.Origin.transform.position;

        private void OnEnable()
        {
            walker.StopImmediately();
            var xr = XRGeneralSettings.Instance;
            if (!xr || !xr.Manager || !(xr.Manager.activeLoader is OpenXRLoader))
            {
                sign.text = "OpenXR inactive";
                Debug.LogWarning("Quest Walk: Enable OpenXR and Initialize XR on Startup for the active platform.", this);
                enabled = false;
                return;
            }
            buttons.Enable();
        }

        private void OnDisable()
        {
            if (buttons) buttons.Disable();
            if (walker) walker.StopImmediately();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) walker.StopImmediately();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) walker.StopImmediately();
        }

        private void Update()
        {
            ApplyButtons(stop.WasPressedThisFrame() || stop.IsPressed(),
                reset.WasPressedThisFrame(), resume.WasPressedThisFrame());

            // Only the sign is throttled. The stop button is checked before every LateUpdate.
            if (Time.unscaledTime < nextDisplay) return;
            nextDisplay = Time.unscaledTime + 0.1f;
            sign.text = Status();
        }

        internal void ApplyButtons(bool stopPressed, bool resetPressed, bool resumePressed)
        {
            if (stopPressed)
            {
                if (walker.MovementEnabled) walker.StopImmediately();
            }
            else if (!walker.MovementEnabled)
            {
                if (resetPressed) ReturnToStart();
                else if (resumePressed) walker.ResumeMovement();
            }
        }

        private string Status()
        {
            if (!walker.MovementEnabled) return "A  Start    X  Reset";
            return FormatStatus(walker.Receiver.Current.Status, walker.StopReason, walker.ActualSpeed);
        }

        internal static string FormatStatus(StrideStatus state, string stopReason, float speed)
        {
            if (state != StrideStatus.Idle && state != StrideStatus.Walking) return state.ToString();
            if (stopReason == StrideLocomotion.HeadsetStopReason) return "Check HMD tracking";
            if (state == StrideStatus.Idle) return "Ready    B  Stop";
            if (stopReason != null) return "Stopped";
            return $"{speed:0.00} m/s    B  Stop";
        }

        private void ReturnToStart()
        {
            // Reposition the origin horizontally, preserving the local HMD pose.
            var body = walker.GetComponent<CharacterController>();
            var position = start;
            position.y = origin.Camera.transform.position.y;
            bool wasEnabled = body.enabled;
            body.enabled = false;
            try
            {
                if (origin.MoveCameraToWorldLocation(position)) walker.ResetDistance();
            }
            finally
            {
                body.enabled = wasEnabled;
            }
        }
    }
}
