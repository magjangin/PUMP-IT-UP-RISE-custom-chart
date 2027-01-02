using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace PIURiseCustom.Tests
{
    public class HookFaultTests
    {
        private static List<string> Capture(Action act)
        {
            var log = new List<string>();
            HookFault.Reset();
            HookFault.Sink = log.Add;
            try { act(); }
            finally { HookFault.Sink = null; HookFault.Reset(); }
            return log;
        }

        [Fact]
        public void 같은_훅의_반복은_첫_번째와_100번째만_남긴다()
        {
            var log = Capture(() =>
            {
                for (int i = 0; i < 250; i++) HookFault.Report("A", new InvalidOperationException("x"));
            });
            Assert.Equal(2, log.Count);
            Assert.Contains("[A]", log[0]);
            Assert.Contains("InvalidOperationException: x", log[0]);
            Assert.Contains("100번째", log[1]);
        }

        [Fact]
        public void 훅마다_따로_센다_그리고_감싼_예외는_안쪽을_보여_준다()
        {
            var log = Capture(() =>
            {
                HookFault.Report("A", new MissingFieldException("a"));
                HookFault.Report("B", new TargetInvocationException(new NullReferenceException("b")));
            });
            Assert.Equal(2, log.Count);
            Assert.Contains("NullReferenceException: b", log[1]);
        }

        [Fact]
        public void 같은_훅의_반복은_10000번째도_남긴다()
        {
            var log = Capture(() =>
            {
                var ex = new InvalidOperationException("repeat");
                for (int i = 0; i < 10005; i++) HookFault.Report("R", ex);
            });
            Assert.Equal(3, log.Count);
            Assert.Contains("100번째", log[1]);
            Assert.Contains("10000번째", log[2]);
        }

        [Fact]
        public void 연결된_로그가_없어도_예외를_내지_않는다()
        {
            HookFault.Reset();
            HookFault.Sink = null;
            HookFault.Report("A", new Exception());
            HookFault.Report("A", null);
        }

        /// <summary>Harmony 훅 안의 예외는 반드시 기록한다. 빈 catch로 되돌아가면 게임 업데이트 뒤 어느 훅이 멈췄는지 알 수 없다.</summary>
        [Fact]
        public void 훅_파일에_빈_catch를_두지_않는다()
        {
            string mod = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "..", "mod", "PIURiseCustom"));
            var bad = new List<string>();
            foreach (string name in new[]
            {
                "GameplayOptionPatches.cs",
                "SongTableInjectorPatches.cs",
                "SongTableInjectorPatches.UIPatches.cs",
                "CustomMarathonPatches.cs",
                "CustomChannelPatches.cs",
                "CustomMediaPatches.Video.cs",
                "OfflineStubPatches.Hooks.cs",
                "NoteVisualPatches.Visuals.cs"
            })
            {
                string[] lines = File.ReadAllLines(Path.Combine(mod, name));
                bad.AddRange(lines.Select((l, i) => (l, i)).Where(x => Regex.IsMatch(x.l, @"^\s*catch\s*\{\s*\}\s*$", RegexOptions.None, TimeSpan.FromSeconds(2))).Select(x => $"{name}:{x.i + 1}"));
            }
            Assert.Empty(bad);
        }

        private static string ThisFile([CallerFilePath] string path = "") => path;
    }
}
