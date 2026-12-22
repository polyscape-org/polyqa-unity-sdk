// ゲームのコードから呼ぶ公開 API。常にビルドに含まれ、#if で囲まずに呼べる。
// 定義シンボル POLYQA_DISABLE のときは SDK 本体が含まれず、呼び出しは [Conditional] で呼び出し側から消える。
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("PolyQA.Unity.Sdk")]

namespace PolyQA.Unity
{
    /// <summary>ゲームの状態を PolyQA Driver へ伝える。SDK が待ち受けていない（Driver から起動されていない）ときは記録に届かない。</summary>
    public static class PolyQAStatus
    {
        /// <summary>POLYQA_DISABLE のときに [Conditional] へ指定する、定義されないシンボル。</summary>
        internal const string NeverDefined = "POLYQA_DISABLE_NEVER_DEFINED_SYMBOL";

        private static readonly object Gate = new object();
        private static readonly HashSet<string> Busy = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>処理中の名前が変わった（SDK が受け取る）。</summary>
        internal static event Action? BusyChanged;

        /// <summary><see cref="Report"/> が呼ばれた（SDK が受け取る）。</summary>
        internal static event Action<string, string?>? Reported;

        /// <summary>処理中（通信・読み込み・演出など）を報告する。処理中の間、Driver は画面を操作可能（Ready）とみなさない。</summary>
#if POLYQA_DISABLE
        [Conditional(NeverDefined)]
#endif
        public static void SetBusy(string name, bool busy)
        {
            if (string.IsNullOrEmpty(name)) return;
            lock (Gate)
            {
                if (!(busy ? Busy.Add(name) : Busy.Remove(name))) return;
            }
            BusyChanged?.Invoke();
        }

        /// <summary>任意のイベントを Driver の記録へ送る（ゲーム内の出来事の印）。</summary>
#if POLYQA_DISABLE
        [Conditional(NeverDefined)]
#endif
        public static void Report(string message, string? detail = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            Reported?.Invoke(message, detail);
        }

        /// <summary>処理中の名前（SDK が読む）。</summary>
        public static string[] BusyNames()
        {
            lock (Gate)
            {
                var names = new string[Busy.Count];
                Busy.CopyTo(names);
                return names;
            }
        }
    }
}
