#nullable enable
using System;
using System.Globalization;
using PolyQA.Unity.Protocol;
using PolyQA.Unity.Sdk.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PolyQA.Unity.Sdk
{
    /// <summary>
    /// PolyQA Driver から UI・内部状態を観測できるようにする。シーンへの配置は不要。
    /// <para>
    /// このアセンブリは定義シンボル <c>POLYQA_DISABLE</c> が無いときにビルドに含まれる（asmdef の defineConstraints。Development Build かどうかは問わない）。
    /// ゲーム側からは <see cref="PolyQAStatus"/>・<see cref="PolyQAValues"/> を #if なしで呼べる（POLYQA_DISABLE のときは呼び出しごと消える）。
    /// </para>
    /// <para>
    /// Driver がアプリを起動するときに渡したトークンとポート（Android は Intent extra、iOS は環境変数、PC・Editor はコマンドライン引数か環境変数）が
    /// あるときだけ 127.0.0.1 で待ち受ける。手動・一般の利用者が起動したアプリでは何もしない。
    /// </para>
    /// </summary>
    public static class PolyQASdk
    {
        public const string Version = "1.26.1222.0";
        private static UnitySdkHost? _host;
        private static SdkListener? _listener;
        private static GameObject? _runner;

        /// <summary>待ち受け中のポート。未起動なら 0。</summary>
        public static int Port => _listener?.Port ?? 0;
        public static bool IsRunning => _listener != null;
        /// <summary>Driver が接続して認証済みか。</summary>
        public static bool IsConnected => _listener?.HasDriver == true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        [UnityEngine.Scripting.Preserve]
        private static void AutoStart()
        {
            try
            {
                if (LaunchParameters() is { } launch) Start(launch.Port, launch.Token);
            }
            catch (Exception e)
            {
                // ゲームの起動を妨げない。
                Debug.LogError("[PolyQA] SDK を開始できません: " + e);
            }
        }

        /// <summary>Driver が起動時に渡した接続情報。無ければ null（待ち受けない）。</summary>
        private static (int Port, string Token)? LaunchParameters()
        {
            string? token = null;
            string? port = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity?.Call<AndroidJavaObject>("getIntent"))
                {
                    if (intent != null)
                    {
                        token = intent.Call<string>("getStringExtra", SdkProtocol.TokenExtra);
                        port = intent.Call<string>("getStringExtra", SdkProtocol.PortExtra);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PolyQA] 起動時の Intent を読めません: " + e.Message);
                return null;
            }
#else
            var args = Environment.GetCommandLineArgs();
            token = Argument(args, SdkProtocol.TokenArgument) ?? Environment.GetEnvironmentVariable(SdkProtocol.TokenVariable);
            port = Argument(args, SdkProtocol.PortArgument) ?? Environment.GetEnvironmentVariable(SdkProtocol.PortVariable);
#endif
            if (string.IsNullOrEmpty(token)) return null;
            if (token!.Length < 16 || !int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 1 || value > 65535)
            {
                Debug.LogWarning("[PolyQA] 起動時に渡された接続情報が不正なため、SDK を開始しません。");
                return null;
            }
            return (value, token);
        }

        private static string? Argument(string[] args, string name)
        {
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        /// <summary>待ち受けを開始する。既に動いていれば何もしない。</summary>
        private static void Start(int port, string token)
        {
            if (_listener != null) return;
            _host = new UnitySdkHost();
            _host.BindMainThread();
            var listener = new SdkListener(_host, token);
            try { listener.Start(port); }
            catch (Exception e)
            {
                // ポートが使用中など。Driver は渡したポートにしか接続しないので、別のポートでは待ち受けない。
                Debug.LogWarning($"[PolyQA] SDK が 127.0.0.1:{port} で待ち受けられません: " + e.Message);
                listener.Dispose();
                return;
            }
            _listener = listener;
            _runner = new GameObject("[PolyQA SDK]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(_runner);
            _runner.AddComponent<PolyQASdkRunner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            Application.logMessageReceivedThreaded += OnLog;
            Application.quitting += Stop;
            PolyQAStatus.BusyChanged += OnBusyChanged;
            PolyQAStatus.Reported += OnReported;
            Debug.Log($"[PolyQA] SDK {Version} が 127.0.0.1:{port} で待ち受けています。");
        }

        private static void Stop()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            Application.logMessageReceivedThreaded -= OnLog;
            Application.quitting -= Stop;
            PolyQAStatus.BusyChanged -= OnBusyChanged;
            PolyQAStatus.Reported -= OnReported;
            _listener?.Dispose();
            _listener = null;
            if (_runner != null) UnityEngine.Object.Destroy(_runner);
            _runner = null;
        }

        private static void OnBusyChanged() => _listener?.WakeAll();

        private static void OnReported(string message, string? detail)
            => _listener?.Broadcast(new SdkEvent { Kind = SdkEventKinds.Custom, Message = message, Detail = detail, Time = SdkSession.Now() }, false);

        internal static void Tick(float unscaledDeltaTime) => _host?.Pump(unscaledDeltaTime);
        internal static void Focus(bool focused) => _host?.SetFocused(focused);

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SceneEvent(SdkEventKinds.SceneLoaded, scene.name);
        private static void OnSceneUnloaded(Scene scene) => SceneEvent(SdkEventKinds.SceneUnloaded, scene.name);
        private static void OnActiveSceneChanged(Scene previous, Scene next) => SceneEvent(SdkEventKinds.SceneLoaded, next.name);

        private static void SceneEvent(string kind, string name)
        {
            _host?.SceneChanged();
            _listener?.Broadcast(new SdkEvent { Kind = kind, Message = name, Time = SdkSession.Now() }, false);
            _listener?.WakeAll();
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Log || condition.StartsWith("[PolyQA]", StringComparison.Ordinal)) return;
            _listener?.Broadcast(new SdkEvent
            {
                Kind = SdkEventKinds.Log,
                Level = type.ToString(),
                Message = condition.Length > 4000 ? condition.Substring(0, 4000) : condition,
                Detail = string.IsNullOrEmpty(stackTrace) ? null : stackTrace.Length > 8000 ? stackTrace.Substring(0, 8000) : stackTrace,
                Time = SdkSession.Now(),
            }, true);
        }
    }

    /// <summary>メインスレッドの処理（抽出・操作）をフレームごとに実行する。</summary>
    [AddComponentMenu("")]
    internal sealed class PolyQASdkRunner : MonoBehaviour
    {
        private void Update() => PolyQASdk.Tick(Time.unscaledDeltaTime);
        private void OnApplicationFocus(bool focus) => PolyQASdk.Focus(focus);
    }
}
