using UnityEngine;

namespace Dse.Stride
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Stride/Stride Receiver")]
    public sealed class StrideReceiver : MonoBehaviour
    {
        [Tooltip("Stride サーバーの PORT と合わせます。接続先は 127.0.0.1 固定です。")]
        [Min(1)] public int Port = 3000;
        [Tooltip("Quest の USB 転送用。Android での接続時に PC 側の時刻を取得します。")]
        public bool SyncAndroidClock;

        [Tooltip("Allow Playback はデモ・動画用。Required Person が 0 の場合は Web UI の選択に従います。")]
        public StrideInputSettings Input = new StrideInputSettings();

        private StrideClient client;
        private bool paused, focused, activeSync;
        private int activePort;
        private bool UseSync => SyncAndroidClock && Application.platform == RuntimePlatform.Android;

        /// <summary>Always read a new snapshot for each movement update.</summary>
        public StrideReading Current => client == null || Input == null ? default : client.Read(Input);
        public string LastError => client?.LastError;
        public bool Suspended => paused || !focused;

        private void OnValidate()
        {
            Port = Mathf.Clamp(Port, 1, 65535);
            Input ??= new StrideInputSettings();
            Input.TimeoutMilliseconds = Mathf.Clamp(Input.TimeoutMilliseconds, 50, 500);
            Input.RequiredPerson = Mathf.Max(0, Input.RequiredPerson);
        }

        private void OnEnable()
        {
            paused = false;
            focused = Application.isFocused;
            Refresh();
        }

        private void Update()
        {
            if (activePort != Port || activeSync != UseSync) Refresh();
        }

        private void OnDisable() => Disconnect();
        private void OnApplicationQuit() => Disconnect();

        private void OnApplicationPause(bool value)
        {
            paused = value;
            Refresh();
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            Refresh();
        }

        private void Refresh()
        {
            if (Suspended || !isActiveAndEnabled || Port != activePort || activeSync != UseSync) Disconnect();
            activePort = Port;
            activeSync = UseSync;
            if (client == null && !Suspended && isActiveAndEnabled && Port > 0 && Port <= 65535)
                client = new StrideClient(Port, activeSync);
        }

        private void Disconnect()
        {
            client?.Dispose();
            client = null;
        }
    }
}
