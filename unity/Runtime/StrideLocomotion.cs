using UnityEngine;
using UnityEngine.XR;

namespace Dse.Stride
{
    public enum StrideHeading { Head, Origin, Custom }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(StrideReceiver), typeof(CharacterController))]
    [AddComponentMenu("Stride/Stride Locomotion")]
    public sealed class StrideLocomotion : MonoBehaviour
    {
        public const string HeadsetStopReason = "Check HMD tracking / presence";

        [Header("Rig")]
        [Tooltip("XR Origin の子の HMD カメラ。空欄の場合は子カメラを自動検出します。")]
        public Transform Head;
        [Tooltip("Head は視線の水平成分、Origin はリグ正面、Custom は指定した Transform の正面です。")]
        public StrideHeading Heading;
        public Transform CustomForward;
        [Tooltip("HMD の追跡状態を確認します。PC 画面だけでテストする場合に限りオフにします。")]
        public bool RequireTrackedHeadset = true;
        [Tooltip("HMD が装着センサーに対応する場合、外している間は停止します。")]
        public bool CheckUserPresence = true;

        [Header("Movement")]
        [SerializeField] private bool movementEnabled = true;
        [Range(0, 5)] public float SpeedMultiplier = 1;
        [Range(0.1f, 8)] public float SpeedLimit = 2;
        [Tooltip("カプセルの位置と高さを頭部に追従させます。他のドライバーを使う場合はオフにします。")]
        public bool FitCapsuleToHead = true;
        [Tooltip("床コライダーがあるシーン用。別のシステムが重力を扱う場合はオフにします。")]
        public bool ApplyGravity;

        public bool MovementEnabled => movementEnabled;
        public float RequestedSpeed { get; private set; }
        public float ActualSpeed { get; private set; }
        public double DistanceMetres { get; private set; }
        public string StopReason { get; private set; }
        public StrideReceiver Receiver { get; private set; }

        private CharacterController body;
        private float verticalSpeed;
        private long blockedSequence;

        private void OnEnable()
        {
            Receiver = GetComponent<StrideReceiver>();
            body = GetComponent<CharacterController>();
            if (!Head && StrideRig.TryResolve(gameObject, out var root, out var head) && root == gameObject)
                Head = head;
            Block("Waiting for new input");
        }

        private void OnDisable() => Block("Disabled");

        /// <summary>Can be wired to an Input Action or a UnityEvent for a latched stop.</summary>
        public void SetMovementEnabled(bool value)
        {
            movementEnabled = value;
            Block(value ? "Waiting for new input" : "Movement disabled");
        }

        public void StopImmediately() => SetMovementEnabled(false);
        public void ResumeMovement() => SetMovementEnabled(true);
        public void ResetDistance() => DistanceMetres = 0;

        private void Block(string reason)
        {
            RequestedSpeed = ActualSpeed = verticalSpeed = 0;
            StopReason = reason;
            blockedSequence = Receiver ? Receiver.Current.Frame.Sequence : 0;
        }

        private bool HeadsetReady()
        {
            if (!RequireTrackedHeadset) return true;
            var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!device.isValid) return false;
            bool reportsTracked = device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked);
            InputTrackingState state = InputTrackingState.None;
            if (!reportsTracked && !device.TryGetFeatureValue(CommonUsages.trackingState, out state))
                return false;
            if (!StrideRig.HasTracking(reportsTracked, tracked, state)) return false;
            return !CheckUserPresence || !device.TryGetFeatureValue(CommonUsages.userPresence, out bool present) || present;
        }

        private void LateUpdate()
        {
            if (!Receiver || !Receiver.isActiveAndEnabled || Receiver.Suspended) { Block("Receiver suspended"); return; }
            UpdateMovement(Receiver.Current, Time.deltaTime, Time.unscaledDeltaTime);
        }

        internal void UpdateMovement(StrideReading reading, float delta, float unscaledDelta)
        {
            if (!movementEnabled) { Block("Movement disabled"); return; }
            if (!body || !body.enabled) { Block("Character Controller disabled"); return; }
            if (!Head || Head == transform || !Head.IsChildOf(transform) || !Head.gameObject.activeInHierarchy)
            { Block("Assign a child HMD camera"); return; }
            if (!(delta > 0 && delta <= 0.1f && unscaledDelta > 0 && unscaledDelta <= 0.1f))
            { Block("Paused or frame stalled"); return; }
            if (!HeadsetReady()) { Block(HeadsetStopReason); return; }

            Transform reference = Heading == StrideHeading.Head ? Head :
                Heading == StrideHeading.Origin ? transform : CustomForward;
            if (!reference) { Block("Assign Custom Forward"); return; }

            if (blockedSequence != 0 && blockedSequence == reading.Frame.Sequence)
            { StopReason = "Waiting for new input"; return; }
            blockedSequence = 0;

            if (FitCapsuleToHead) FitCapsule();
            Vector3 forward = reference.forward;
            var step = StrideStep.Calculate(reading, forward.x, forward.z, delta, SpeedMultiplier, SpeedLimit);
            RequestedSpeed = step.Speed;
            StopReason = reading.Speed <= 0 ? "Check Stride Receiver" :
                step.Speed <= 0 ? "Check heading / speed settings" : null;

            float dt = Mathf.Min(delta, 0.05f);
            if (ApplyGravity)
                verticalSpeed = body.isGrounded ? -1 : Mathf.Max(-15, verticalSpeed + Physics.gravity.y * dt);
            else verticalSpeed = 0;
            ActualSpeed = 0;
            if (step.Speed <= 0 && verticalSpeed == 0) return;

            Vector3 before = transform.position;
            // Move the rig, never the tracked camera or its local tracking pose.
            var collision = body.Move(new Vector3(step.X, verticalSpeed * dt, step.Z));
            if ((collision & CollisionFlags.Below) != 0) verticalSpeed = 0;
            Vector3 offset = transform.position - before;
            offset.y = 0;
            ActualSpeed = offset.magnitude / dt;
            DistanceMetres += offset.magnitude;
        }

        private void FitCapsule()
        {
            Vector3 head = transform.InverseTransformPoint(Head.position);
            float min = Mathf.Max(body.radius * 2, body.stepOffset + 0.01f);
            float height = Mathf.Clamp(head.y + 0.12f, Mathf.Max(0.5f, min), Mathf.Max(2.5f, min));
            var center = new Vector3(head.x, height * 0.5f, head.z);
            if (Mathf.Abs(body.height - height) > 0.005f) body.height = height;
            if ((body.center - center).sqrMagnitude > 0.000025f) body.center = center;
        }
    }
}
