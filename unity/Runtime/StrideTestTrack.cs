using UnityEngine;
using UnityEngine.Rendering;

namespace Dse.Stride
{
    /// <summary>Optional calibration course. Keep this object separate from the moving rig.</summary>
    [AddComponentMenu("Stride/Stride Test Track")]
    public sealed class StrideTestTrack : MonoBehaviour
    {
        public StrideLocomotion Walker;
        public bool DesktopOverlay;

        private static readonly Color Ink = new Color32(31, 49, 67, 255);
        private static readonly Color Lane = new Color32(64, 88, 108, 255);
        private static readonly Color Mint = new Color32(61, 222, 179, 255);
        private static readonly Color Gold = new Color32(252, 186, 84, 255);
        private MaterialPropertyBlock tint;
        private GUIStyle title;

        private void Start()
        {
            tint = new MaterialPropertyBlock();
            Box("Floor", 0, -0.1f, 19, 8, 0.2f, 46, Ink, true);
            Box("Lane", 0, 0, 20, 3, 0.006f, 44, Lane);
            Box("End wall", 0, 1, 41, 8, 2, 0.2f, Ink, true);
            Box("Finish", 0, 1.2f, 40.88f, 8, 0.16f, 0.02f, Gold);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Barrier", side * 2, 0.45f, 19, 0.12f, 0.9f, 46, Lane, true);
                Box("Edge", side * 1.45f, 0.005f, 20, 0.035f, 0.01f, 44, Mint);
            }
            for (int z = 0; z <= 40; z++)
            {
                bool gate = z % 5 == 0;
                var color = z == 40 ? Gold : Mint;
                Box("Metre " + z, 0, 0.01f, z, gate ? 2.9f : 0.15f, 0.01f, 0.045f,
                    gate ? color : Color.white);
                if (!gate || z == 0) continue;
                for (int side = -1; side <= 1; side += 2)
                    Box("Gate post", side * 1.93f, 1.55f, z, 0.09f, 3.1f, 0.12f, color);
                Box("Gate", 0, 3.1f, z, 3.95f, 0.12f, 0.12f, color);
                Box("Marker", 0, 2.85f, z, 1.22f, 0.4f, 0.12f, Ink);
                var label = new GameObject("Distance").AddComponent<TextMesh>();
                label.transform.SetParent(transform, false);
                label.transform.localPosition = new Vector3(0, 2.85f, z - 0.07f);
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
                label.anchor = TextAnchor.MiddleCenter;
                label.fontSize = 84;
                label.characterSize = 0.032f;
                label.color = Color.white;
                label.text = z + " m";
            }
        }

        private void Box(string label, float x, float y, float z, float width, float height, float depth,
            Color color, bool solid = false)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(transform, false);
            box.transform.localPosition = new Vector3(x, y, z);
            box.transform.localScale = new Vector3(width, height, depth);
            box.GetComponent<BoxCollider>().enabled = solid;
            var renderer = box.GetComponent<MeshRenderer>();
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline && pipeline.defaultMaterial) renderer.sharedMaterial = pipeline.defaultMaterial;
            tint.SetColor("_Color", color);
            tint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnGUI()
        {
            if (!DesktopOverlay || !Walker || !Walker.Receiver) return;
            var data = Walker.Receiver.Current;
            title ??= new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            GUILayout.BeginArea(new Rect(16, 16, 330, 174), GUI.skin.box);
            GUILayout.Label("STRIDE   /   40 m", title);
            GUILayout.Label($"{data.Status}   ·   {data.Frame.Source ?? "—"}   ·   ID {data.Frame.Person}");
            GUILayout.Label($"{Walker.ActualSpeed:F2} m/s     {Walker.DistanceMetres:F2} m", title);
            GUILayout.Label(Walker.StopReason ?? $"Packet #{data.Frame.Sequence}   ·   {data.AgeMilliseconds} ms");
            if (GUILayout.Button(Walker.MovementEnabled ? "Stop movement" : "Enable movement"))
                Walker.SetMovementEnabled(!Walker.MovementEnabled);
            GUILayout.EndArea();
        }
    }
}
