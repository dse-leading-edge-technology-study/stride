using NUnit.Framework;
using UnityEngine;

namespace Dse.Stride.Tests
{
    // These tests use the actual Unity Character Controller in the Play Mode test runner.
    public class StrideRigTests
    {
        private GameObject rig, wall;
        private Transform head;
        private StrideLocomotion walker;
        private StrideReading walking;
        private Vector3 start;

        [SetUp]
        public void SetUpRig()
        {
            rig = new GameObject("Stride test");
            rig.SetActive(false);
            rig.transform.position = start = new Vector3(50, 50, 50);
            head = new GameObject("Tracked pose").transform;
            head.SetParent(rig.transform, false);
            head.localPosition = new Vector3(0, 1.65f, 0);
            var body = rig.AddComponent<CharacterController>();
            body.radius = 0.2f;
            body.skinWidth = 0.02f;
            body.minMoveDistance = 0;
            rig.AddComponent<StrideReceiver>().enabled = false;
            walker = rig.AddComponent<StrideLocomotion>();
            walker.RequireTrackedHeadset = false;
            walker.Head = head;
            rig.SetActive(true);

            const string message = "{\"state\":\"walking\",\"speed\":1.5,\"cadence\":120,\"person\":1," +
                "\"source\":\"camera\",\"provisional\":false,\"held\":false,\"seq\":2,\"sentAt\":1798189479582}";
            Assert.IsTrue(StrideFrame.TryParse(message, out var frame));
            walking = new StrideReading(StrideStatus.Walking, frame);
        }

        [TearDown]
        public void TearDownRig()
        {
            if (wall) Object.DestroyImmediate(wall);
            if (rig) Object.DestroyImmediate(rig);
        }

        [Test]
        public void TurnsHorizontallyWithoutChangingLocalPose()
        {
            head.localRotation = Quaternion.Euler(45, 90, 0);
            Vector3 local = head.localPosition;
            Quaternion rotation = head.localRotation;
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.AreEqual(start.x + 0.03f, rig.transform.position.x, 0.0001f);
            Assert.AreEqual(start.y, rig.transform.position.y, 0.0001f);
            Assert.AreEqual(start.z, rig.transform.position.z, 0.0001f);
            Assert.AreEqual(local, head.localPosition);
            Assert.Less(Quaternion.Angle(rotation, head.localRotation), 0.01f);

            walker.Heading = StrideHeading.Origin;
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.AreEqual(start.z + 0.03f, rig.transform.position.z, 0.0001f);
            walker.Heading = StrideHeading.Custom;
            walker.CustomForward = null;
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.Zero(walker.ActualSpeed);
            Assert.AreEqual(0.06, walker.DistanceMetres, 0.0001);
        }

        [Test]
        public void CollisionRestrictsMotionAndDoesNotAccumulateTravelThroughWall()
        {
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = start + new Vector3(0, 1.5f, 1);
            wall.transform.localScale = new Vector3(5, 3, 0.2f);
            Physics.SyncTransforms();
            for (int i = 0; i < 100; i++) walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.That(rig.transform.position.z - start.z, Is.InRange(0.6f, 0.8f));
            Assert.Less(walker.DistanceMetres, 0.8);
            Assert.Less(walker.ActualSpeed, 0.01f);
        }

        [Test]
        public void IdleManualStopAndFrameStallNeverCoast()
        {
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            var before = rig.transform.position;
            walker.UpdateMovement(default, 0.02f, 0.02f);
            Assert.Zero(walker.ActualSpeed);
            walker.UpdateMovement(walking, 0.02f, 0.3f);
            walker.UpdateMovement(walking, 0, 0.01f);
            walker.StopImmediately();
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.AreEqual(before, rig.transform.position);
            walker.ResumeMovement();
            walker.UpdateMovement(walking, 0.02f, 0.02f);
            Assert.Greater(walker.ActualSpeed, 0);
        }
    }
}
