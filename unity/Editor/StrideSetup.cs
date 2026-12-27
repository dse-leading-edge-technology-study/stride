using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dse.Stride.Editor
{
    internal static class StrideSetup
    {
        private const string Menu = "Tools/Stride/";

        [MenuItem(Menu + "Set Up Selected XR Origin", false, 10)]
        private static void SetUpSelected()
        {
            var selection = Selection.activeGameObject;
            if (!selection || !selection.scene.IsValid() ||
                !StrideRig.TryResolve(selection, out var root, out var head))
            {
                EditorUtility.DisplayDialog("Stride",
                    "Hierarchy で XR Origin を選び、Camera に移動対象の子の HMD カメラを指定してください。", "OK");
                return;
            }
            if (root != selection && selection.TryGetComponent<StrideLocomotion>(out _))
            {
                EditorUtility.DisplayDialog("Stride",
                    "選択したオブジェクトに既存の Stride Locomotion があります。二重移動を防ぐため、先に Origin Base GameObject の設定を確認してください。", "OK");
                return;
            }
            if (root.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic)
            {
                EditorUtility.DisplayDialog("Stride",
                    "動的な Rigidbody と Character Controller は同じルートで併用できません。受信のみなら Stride Receiver を追加してください。", "OK");
                return;
            }
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set up Stride");
            var walker = Configure(root, head);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(walker);
            Debug.Log("Stride: Head に HMD カメラが割り当てられているか確認してください。既存の連続移動はオフにしてください。", walker);
        }

        private static StrideLocomotion Configure(GameObject root, Transform head)
        {
            if (!root.TryGetComponent<CharacterController>(out _))
            {
                var body = Undo.AddComponent<CharacterController>(root);
                body.radius = 0.22f;
                body.height = 1.75f;
                body.center = Vector3.up * 0.875f;
                body.skinWidth = 0.025f;
                body.stepOffset = 0.2f;
                body.minMoveDistance = 0;
            }
            if (!root.TryGetComponent<StrideReceiver>(out _)) Undo.AddComponent<StrideReceiver>(root);
            if (!root.TryGetComponent<StrideLocomotion>(out var walker))
                walker = Undo.AddComponent<StrideLocomotion>(root);
            Undo.RecordObject(walker, "Assign Stride head camera");
            if (!walker.Head) walker.Head = head;
            if (PrefabUtility.IsPartOfPrefabInstance(walker))
                PrefabUtility.RecordPrefabInstancePropertyModifications(walker);
            return walker;
        }

        [MenuItem(Menu + "Create Desktop Test Scene", false, 30)]
        private static void CreateTestScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject("Stride Desktop Rig");
            Undo.RegisterCreatedObjectUndo(root, "Create Stride desktop rig");
            var camera = Camera.main;
            if (!camera)
            {
                camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            camera.transform.SetParent(root.transform, false);
            camera.transform.localPosition = Vector3.up * 1.65f;
            camera.transform.localRotation = Quaternion.identity;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 73;
            var walker = Configure(root, camera.transform);
            walker.RequireTrackedHeadset = false;
            walker.ApplyGravity = true;
            root.GetComponent<StrideReceiver>().Input.AllowPlayback = true;
            CreateCourse(walker, true);
            Selection.activeGameObject = root;
        }

        [MenuItem(Menu + "Add Test Track at Selected Rig", false, 31)]
        private static void AddTestTrack()
        {
            var root = Selection.activeGameObject;
            if (!root || !root.scene.IsValid() || !root.TryGetComponent<StrideLocomotion>(out var walker))
            {
                EditorUtility.DisplayDialog("Stride", "Stride Locomotion のあるルートを選択してください。", "OK");
                return;
            }
            CreateCourse(walker, false);
        }

        private static void CreateCourse(StrideLocomotion walker, bool overlay)
        {
            var track = new GameObject("Stride Test Track (built on Play)");
            Undo.RegisterCreatedObjectUndo(track, "Create Stride test track");
            track.transform.SetPositionAndRotation(walker.transform.position,
                Quaternion.Euler(0, walker.transform.eulerAngles.y, 0));
            var course = Undo.AddComponent<StrideTestTrack>(track);
            course.Walker = walker;
            course.DesktopOverlay = overlay;
            EditorSceneManager.MarkSceneDirty(track.scene);
        }

        [MenuItem(Menu + "Set Up Selected XR Origin", true)]
        [MenuItem(Menu + "Create Desktop Test Scene", true)]
        [MenuItem(Menu + "Add Test Track at Selected Rig", true)]
        private static bool CanSetUp() => !EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
