using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

namespace Dse.Stride.Tests
{
    public class StrideTrackingTests
    {
        private const InputTrackingState Pose = InputTrackingState.Position | InputTrackingState.Rotation;

        [TestCase(true, true, InputTrackingState.None, true)]
        [TestCase(true, false, Pose, false)]
        [TestCase(false, false, Pose, true)]
        [TestCase(false, false, InputTrackingState.Position, false)]
        [TestCase(false, false, InputTrackingState.Rotation, false)]
        [TestCase(false, false, InputTrackingState.None, false)]
        public void RequiresExplicitTrackingOrAFullPose(bool supported, bool tracked,
            InputTrackingState state, bool expected)
        {
            Assert.AreEqual(expected, StrideRig.HasTracking(supported, tracked, state));
        }
    }

    public class StrideXRTests
    {
        private GameObject owner, body;
        private XROrigin origin;
        private Camera spectator, hmd;

        [SetUp]
        public void CreateOrigin()
        {
            // Keep the hierarchy inactive. Resolving a rig doesn't require a connected headset.
            owner = new GameObject("XR Origin");
            owner.SetActive(false);
            body = Child("Mobile base", owner);
            spectator = Child("Spectator", body).AddComponent<Camera>();
            hmd = Child("HMD", Child("Floor offset", body)).AddComponent<Camera>();
            origin = owner.AddComponent<XROrigin>();
            origin.Origin = body;
            origin.Camera = hmd;
        }

        private static GameObject Child(string name, GameObject parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        [TearDown]
        public void DisposeOrigin() => Object.DestroyImmediate(owner);

        [Test]
        public void SelectsOriginBaseAndDesignatedCameraInsteadOfFirstChild()
        {
            Assert.IsTrue(StrideRig.TryResolve(owner, out var root, out var head));
            Assert.AreSame(body, root);
            Assert.AreSame(hmd.transform, head);
        }

        [Test]
        public void KeepsAnExistingManualHead()
        {
            var walker = body.AddComponent<StrideLocomotion>();
            walker.Head = spectator.transform;
            Assert.IsTrue(StrideRig.TryResolve(owner, out _, out var head));
            Assert.AreSame(walker.Head, head);
        }

        [Test]
        public void RejectsCameraOutsideTheMovableBase()
        {
            origin.Origin = Child("Unrelated", owner);
            Assert.IsFalse(StrideRig.TryResolve(owner, out _, out _));
        }

        [Test]
        public void AmbiguousCamerasRequireAssignment()
        {
            origin.Camera = null;
            Assert.IsFalse(StrideRig.TryResolve(owner, out _, out _));
            Object.DestroyImmediate(spectator.gameObject);
            Assert.IsTrue(StrideRig.TryResolve(owner, out _, out var head));
            Assert.AreSame(hmd.transform, head);
        }

        [Test]
        public void OnlyOneMainCameraCanBeUsedAsFallback()
        {
            origin.Camera = null;
            hmd.tag = "MainCamera";
            Assert.IsTrue(StrideRig.TryResolve(owner, out _, out var head));
            Assert.AreSame(hmd.transform, head);
            spectator.tag = "MainCamera";
            Assert.IsFalse(StrideRig.TryResolve(owner, out _, out _));
        }

        [Test]
        public void NeverMoveTheTrackedCameraItself()
        {
            origin.Origin = hmd.gameObject;
            Assert.IsFalse(StrideRig.TryResolve(owner, out _, out _));
        }
    }
}
