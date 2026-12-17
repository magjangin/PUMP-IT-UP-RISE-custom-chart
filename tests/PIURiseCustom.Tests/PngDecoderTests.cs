using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using Xunit;

namespace PIURiseCustom.Tests
{
    public class PngDecoderTests
    {
        // ===== 최소 PNG 인코더 (테스트 입력 생성용, CRC는 디코더가 검사하지 않으므로 0) =====
        private static void Chunk(MemoryStream ms, string type, byte[] body)
        {
            Span<byte> hdr = stackalloc byte[8];
            BinaryPrimitives.WriteInt32BigEndian(hdr, body.Length);
            Encoding.ASCII.GetBytes(type).CopyTo(hdr.Slice(4));
            ms.Write(hdr);
            ms.Write(body);
            ms.Write(new byte[4]);
        }

        private static byte[] Ihdr(int w, int h, byte depth, byte colorType, byte interlace = 0)
        {
            var b = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(b, w);
            BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(4), h);
            b[8] = depth; b[9] = colorType; b[12] = interlace;
            return b;
        }

        private static byte[] Zlib(byte[] raw)
        {
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                z.Write(raw);
            return ms.ToArray();
        }

        private static byte[] BuildPng(byte[] ihdr, byte[] rawScanlines, Action<MemoryStream> extra = null, int idatSplit = 0)
        {
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            Chunk(ms, "IHDR", ihdr);
            extra?.Invoke(ms);
            byte[] z = Zlib(rawScanlines);
            if (idatSplit > 0 && idatSplit < z.Length)
            {
                Chunk(ms, "IDAT", z.AsSpan(0, idatSplit).ToArray());
                Chunk(ms, "IDAT", z.AsSpan(idatSplit).ToArray());
            }
            else
            {
                Chunk(ms, "IDAT", z);
            }
            Chunk(ms, "IEND", Array.Empty<byte>());
            return ms.ToArray();
        }

        // 2×2 RGBA: 위 행 = 빨강, 초록 / 아래 행 = 파랑, 반투명 흰색. 필터 0
        private static readonly byte[] Rgba2x2Raw =
        {
            0, 255, 0, 0, 255,   0, 255, 0, 255,
            0, 0, 0, 255, 255,   255, 255, 255, 128,
        };

        [Fact]
        public void IsPng_ChecksSignature()
        {
            Assert.True(PngDecoder.IsPng(BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw)));
            Assert.False(PngDecoder.IsPng(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0 }));
            Assert.False(PngDecoder.IsPng((byte[])null));
        }

        [Fact]
        public void Rgba8_DecodesBottomRowFirst()
        {
            var img = PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw));
            Assert.NotNull(img);
            Assert.Equal(2, img.Width);
            Assert.Equal(2, img.Height);
            // Unity LoadRawTextureData 순서: 출력 0행 = PNG 마지막 행
            Assert.Equal(new byte[] { 0, 0, 255, 255, 255, 255, 255, 128, 255, 0, 0, 255, 0, 255, 0, 255 }, img.Rgba);
        }

        [Fact]
        public void MultipleIdatChunks_DecodeSameAsSingle()
        {
            byte[] single = PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw)).Rgba;
            byte[] multi = PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw, idatSplit: 5)).Rgba;
            Assert.Equal(single, multi);
        }

        [Fact]
        public void SubAndUpFilters_AreReversed()
        {
            // 1×... 회색 8비트 3×2: 0행 Sub 필터(10, +5, +5 → 10,15,20), 1행 Up 필터(+1 → 11,16,21)
            byte[] raw = { 1, 10, 5, 5, 2, 1, 1, 1 };
            var img = PngDecoder.TryDecode(BuildPng(Ihdr(3, 2, 8, 0), raw));
            Assert.NotNull(img);
            // 출력 0행 = PNG 1행
            Assert.Equal(new byte[] { 11, 11, 11, 255, 16, 16, 16, 255, 21, 21, 21, 255 }, img.Rgba.AsSpan(0, 12).ToArray());
            Assert.Equal(new byte[] { 10, 10, 10, 255, 15, 15, 15, 255, 20, 20, 20, 255 }, img.Rgba.AsSpan(12, 12).ToArray());
        }

        [Fact]
        public void Palette_WithTrns()
        {
            byte[] raw = { 0, 0, 1 }; // 1×... 2×1, 8비트 인덱스 0, 1
            byte[] png = BuildPng(Ihdr(2, 1, 8, 3), raw, ms =>
            {
                Chunk(ms, "PLTE", new byte[] { 10, 20, 30, 40, 50, 60 });
                Chunk(ms, "tRNS", new byte[] { 0 }); // 인덱스 0만 투명, 1은 불투명
            });
            var img = PngDecoder.TryDecode(png);
            Assert.NotNull(img);
            Assert.Equal(new byte[] { 10, 20, 30, 0, 40, 50, 60, 255 }, img.Rgba);
        }

        [Fact]
        public void Interlaced_FallsBack()
        {
            Assert.Null(PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 6, interlace: 1), Rgba2x2Raw)));
        }

        [Fact]
        public void NonStandardGamma_FallsBack()
        {
            byte[] png = BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw, ms =>
            {
                var g = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(g, 100000);
                Chunk(ms, "gAMA", g);
            });
            Assert.Null(PngDecoder.TryDecode(png));
        }

        [Fact]
        public void TruncatedData_FallsBack()
        {
            byte[] png = BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw);
            Assert.Null(PngDecoder.TryDecode(png.AsSpan(0, png.Length - 20).ToArray()));
            Assert.Null(PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 6), new byte[] { 0, 1, 2 })));
        }

        [Fact]
        public void PaletteWithoutPlte_FallsBack()
        {
            Assert.Null(PngDecoder.TryDecode(BuildPng(Ihdr(2, 1, 8, 3), new byte[] { 0, 0, 1 })));
        }
    }
}
