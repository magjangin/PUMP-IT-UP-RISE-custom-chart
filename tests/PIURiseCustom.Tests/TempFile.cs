using System;
using System.IO;
using System.Text;

namespace PIURiseCustom.Tests
{
    /// <summary>테스트용 임시 파일. Dispose에서 지운다.</summary>
    internal sealed class TempFile : IDisposable
    {
        public string Path { get; }

        private TempFile(string path) => Path = path;

        public static TempFile WithBytes(string extension, byte[] bytes)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "piurise-test-" + Guid.NewGuid().ToString("N") + extension);
            File.WriteAllBytes(path, bytes);
            return new TempFile(path);
        }

        public static TempFile WithText(string extension, string text) =>
            WithBytes(extension, new UTF8Encoding(false).GetBytes(text));

        public void Dispose()
        {
            try { File.Delete(Path); } catch { }
        }
    }
}
