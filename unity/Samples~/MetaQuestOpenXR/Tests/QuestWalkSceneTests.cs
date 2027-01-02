using System.Linq;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;

namespace Dse.Stride.Samples.MetaQuest.Tests
{
    public class QuestWalkSignTests
    {
        [TestCase(StrideStatus.Idle, StrideLocomotion.HeadsetStopReason, "Check HMD tracking")]
        [TestCase(StrideStatus.Walking, StrideLocomotion.HeadsetStopReason, "Check HMD tracking")]
        [TestCase(StrideStatus.Idle, "Check Stride Receiver", "Ready    B  Stop")]
        [TestCase(StrideStatus.Idle, null, "Ready    B  Stop")]
        [TestCase(StrideStatus.Offline, StrideLocomotion.HeadsetStopReason, "Offline")]
        public void ShowTrackingBlockersWithoutHidingReceiverErrors(StrideStatus state, string reason, string expected)
        {
            Assert.AreEqual(expected, QuestWalk.FormatStatus(state, reason, 0));
        }
    }

    public class QuestWalkSceneTests
    {
        private Scene scene;

        [SetUp]
        public void LoadSample()
        {
            var path = AssetDatabase.GUIDToAssetPath("74ffaa087e9e5392a731cd5b16bb02b0");
            Assert.IsNotEmpty(path, "Import the Meta Quest OpenXR sample first.");
            scene = EditorSceneManager.OpenPreviewScene(path);
        }

        [TearDown]
        public void CloseSample()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        private T Only<T>() where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        [Test]
        public void TrackedCameraDrivesOneInitiallyStoppedRig()
        {
            var origin = Only<XROrigin>();
            var camera = Only<Camera>();
            var driver = Only<TrackedPoseDriver>();
            var walker = Only<StrideLocomotion>();
            var receiver = Only<StrideReceiver>();
            Assert.AreEqual(origin.Camera, camera);
            Assert.AreEqual(camera.gameObject, driver.gameObject);
            Assert.AreEqual(camera.transform, walker.Head);
            Assert.AreEqual(XROrigin.TrackingOriginMode.Floor, origin.RequestedTrackingOriginMode);
            Assert.AreEqual(origin.Origin, walker.gameObject);
            Assert.AreEqual(origin.Origin, receiver.gameObject);
            Assert.AreEqual(origin.Origin, Only<CharacterController>().gameObject);
            Assert.IsFalse(walker.MovementEnabled);
            Assert.AreEqual(1.5f, walker.SpeedLimit);
            Assert.IsTrue(walker.RequireTrackedHeadset && walker.CheckUserPresence);
            Assert.IsFalse(receiver.Input.AllowPlayback);
            Assert.AreEqual(200, receiver.Input.TimeoutMilliseconds);
            Assert.IsTrue(receiver.SyncAndroidClock);
            Assert.AreEqual("<XRHMD>/centerEyePosition", driver.positionInput.action.bindings.Single().path);
            Assert.AreEqual("<XRHMD>/centerEyeRotation", driver.rotationInput.action.bindings.Single().path);
            Assert.AreEqual("<XRHMD>/trackingState", driver.trackingStateInput.action.bindings.Single().path);
        }

        [Test]
        public void SignButtonsAndCourseResolveAfterImport()
        {
            using var sample = new SerializedObject(Only<QuestWalk>());
            Assert.AreEqual(Only<TextMesh>(), sample.FindProperty("sign").objectReferenceValue);
            Assert.AreEqual(Only<StrideLocomotion>(), sample.FindProperty("walker").objectReferenceValue);
            Assert.AreEqual(Only<XROrigin>(), sample.FindProperty("origin").objectReferenceValue);
            var actions = sample.FindProperty("buttons").objectReferenceValue as InputActionAsset;
            Assert.IsNotNull(actions);
            foreach (var layout in new[] { "OculusTouchController", "QuestTouchPlusController", "QuestProTouchController" })
            {
                Assert.IsTrue(actions["Walk/Start"].bindings.Any(b => b.path == "<" + layout + ">{RightHand}/primaryButton"));
                Assert.IsTrue(actions["Walk/Stop"].bindings.Any(b => b.path == "<" + layout + ">{RightHand}/secondaryButton"));
                Assert.IsTrue(actions["Walk/Reset"].bindings.Any(b => b.path == "<" + layout + ">{LeftHand}/primaryButton"));
            }
            var pier = Only<Pier>();
            Assert.AreEqual(5, pier.GetComponents<BoxCollider>().Count(c => c.enabled && !c.isTrigger));
            Assert.AreEqual("Stride/Samples/Quest Pier", pier.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
        }
    }
}
