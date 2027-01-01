using System;
using System.Collections.Concurrent;

namespace PIURiseCustom
{
    /// <summary>
    /// 훅 안에서 잡은 예외를 훅마다 첫 번째만 로그에 남긴다(그다음은 100번째, 10000번째). 예전에는 조용히 삼켜서, 게임 업데이트로 필드가 바뀌어
    /// 자동 연주·자켓·판정 기록이 멈춰도 로그에 아무 흔적이 없었다. 노트마다 불리는 훅에서도 로그가 불어나지 않는다.
    /// 시험 프로젝트가 이 파일을 그대로 가져다 쓰므로 게임·MelonLoader 형식을 쓰지 말 것.
    /// </summary>
    internal static class HookFault
    {
        private static readonly ConcurrentDictionary<string, int> _counts = new();

        /// <summary>경고를 내보낼 곳. 모드가 켜질 때 연결한다.</summary>
        internal static Action<string> Sink;

        public static void Report(string hook, Exception ex)
        {
            int count = _counts.AddOrUpdate(hook, 1, static (_, n) => n == int.MaxValue ? n : n + 1);
            if (count != 1 && count != 100 && count != 10000)
                return;

            Exception root = ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex;
            string repeat = count == 1 ? "원래 게임 동작으로 진행, 반복은 생략" : $"{count}번째";
            Sink?.Invoke($"[{hook}] 훅 처리 실패({repeat}): {root?.GetType().Name}: {root?.Message}");
        }

        internal static void Reset() => _counts.Clear();
    }
}
