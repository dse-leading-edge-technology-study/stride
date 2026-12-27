using UnityEditor;
using UnityEngine;

namespace Dse.Stride.Editor
{
    [CustomEditor(typeof(StrideReceiver))]
    internal sealed class ReceiverInspector : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var receiver = (StrideReceiver)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"ws://127.0.0.1:{receiver.Port}/ws", EditorStyles.boldLabel);
            if (receiver.Input?.AllowPlayback == true)
                EditorGUILayout.HelpBox("デモ・動画ファイルでも移動します。実際の VR では Allow Playback をオフにしてください。", MessageType.Warning);
            if (!Application.isPlaying) return;

            var sample = receiver.Current;
            var frame = sample.Frame;
            EditorGUILayout.LabelField("受信状態", receiver.Suspended ? "Suspended" : sample.Status.ToString());
            if (!string.IsNullOrEmpty(receiver.LastError))
                EditorGUILayout.HelpBox(receiver.LastError, MessageType.Info);
            if (frame.Sequence == 0) return;
            EditorGUILayout.LabelField("入力 / 対象", $"{frame.Source ?? "—"}  /  ID {frame.Person}");
            EditorGUILayout.LabelField("速度  受信 → 許可", $"{frame.Speed:F2} → {sample.Speed:F2} m/s");
            EditorGUILayout.LabelField("歩調", $"{frame.Cadence:F0} steps/min");
            EditorGUILayout.LabelField("連番 / 経過", $"#{frame.Sequence}  /  {sample.AgeMilliseconds} ms");
            EditorGUILayout.LabelField("暫定 / 保持", $"{frame.Provisional}  /  {frame.Held}");
        }
    }

    [CustomEditor(typeof(StrideLocomotion))]
    internal sealed class LocomotionInspector : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var walker = (StrideLocomotion)target;
            if (!walker.RequireTrackedHeadset)
                EditorGUILayout.HelpBox("HMD の追跡チェックがオフです。デスクトップでのテスト用設定です。", MessageType.Warning);
            if (walker.Heading == StrideHeading.Custom && !walker.CustomForward)
                EditorGUILayout.HelpBox("進行方向として使う Transform を Custom Forward に指定してください。", MessageType.Error);
            if (walker.TryGetComponent<CharacterController>(out var body) && body.minMoveDistance > 0)
                EditorGUILayout.HelpBox("低速時の移動が消える場合は Character Controller の Min Move Distance を 0 にしてください。", MessageType.Warning);
            if (walker.transform.lossyScale != Vector3.one)
                EditorGUILayout.HelpBox("1 m の換算とカプセルのため、ルートと親の Scale を (1, 1, 1) にしてください。", MessageType.Warning);
            if (!Application.isPlaying) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("移動指令 → 実移動", $"{walker.RequestedSpeed:F2} → {walker.ActualSpeed:F2} m/s");
            EditorGUILayout.LabelField("水平移動距離", $"{walker.DistanceMetres:F2} m");
            if (walker.StopReason != null) EditorGUILayout.HelpBox(walker.StopReason, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(walker.MovementEnabled ? "移動を停止" : "移動を再開"))
                    walker.SetMovementEnabled(!walker.MovementEnabled);
                if (GUILayout.Button("距離をリセット")) walker.ResetDistance();
            }
        }
    }
}
