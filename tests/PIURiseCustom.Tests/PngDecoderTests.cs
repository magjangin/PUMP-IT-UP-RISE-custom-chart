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
        public void AverageAndPaethFilters_AreReversed()
        {
            // 3×2 RGB24 (bpp=3):
            // 0행 Average: px0=(10,20,30) → pred=0 → raw(10,20,30); px1=(15,25,35) → pred=(5,10,15) → raw(10,15,20); px2=(20,30,40) → pred=(7,12,17) → raw(13,18,23)
            // 1행 Average: px0=(20,30,40) → pred=(5,10,15) → raw(15,20,25); px1=(30,40,50) → pred=((20+15)/2,(30+25)/2,(40+35)/2)=(17,27,37) → raw(13,13,13); px2=(40,50,60) → pred=((30+20)/2,(40+30)/2,(50+40)/2)=(25,35,45) → raw(15,15,15)
            byte[] rawAvg =
            {
                3, 10, 20, 30,  10, 15, 20,  13, 18, 23,
                3, 15, 20, 25,  13, 13, 13,  15, 15, 15
            };
            var img = PngDecoder.TryDecode(BuildPng(Ihdr(3, 2, 8, 2), rawAvg));
            Assert.NotNull(img);
            // 출력 0행 = PNG 1행, 출력 1행 = PNG 0행
            Assert.Equal(new byte[]
            {
                20, 30, 40, 255,  30, 40, 50, 255,  40, 50, 60, 255,
                10, 20, 30, 255,  15, 25, 35, 255,  20, 30, 40, 255
            }, img.Rgba);

            // 2×2 Gray8 Paeth: 0행 (10, 20) → raw(10, 10); 1행 (12, 22) → px0 pred=10 raw=2, px1 a=12 b=20 c=10 p=22 → pa=10 pb=2 pc=12 pred=20 raw=2
            byte[] rawPaeth = { 4, 10, 10,  4, 2, 2 };
            var pImg = PngDecoder.TryDecode(BuildPng(Ihdr(2, 2, 8, 0), rawPaeth));
            Assert.NotNull(pImg);
            Assert.Equal(new byte[]
            {
                12, 12, 12, 255,  22, 22, 22, 255,
                10, 10, 10, 255,  20, 20, 20, 255
            }, pImg.Rgba);
        }

        [Fact]
        public void Rgb24_WithTrnsColorKey_MakesMatchingPixelTransparent()
        {
            byte[] raw = { 0, 1, 2, 3,  4, 5, 6 };
            byte[] png = BuildPng(Ihdr(2, 1, 8, 2), raw, ms =>
            {
                Chunk(ms, "tRNS", new byte[] { 0, 1, 0, 2, 0, 3 });
            });
            var img = PngDecoder.TryDecode(png);
            Assert.NotNull(img);
            Assert.Equal(new byte[] { 1, 2, 3, 0,  4, 5, 6, 255 }, img.Rgba);
        }

        [Fact]
        public void PaletteWithoutPlte_FallsBack()
        {
            Assert.Null(PngDecoder.TryDecode(BuildPng(Ihdr(2, 1, 8, 3), new byte[] { 0, 0, 1 })));
        }

        [Fact]
        public void DuplicatePlte_FallsBack()
        {
            byte[] png = BuildPng(Ihdr(2, 1, 8, 3), new byte[] { 0, 0, 1 }, ms =>
            {
                Chunk(ms, "PLTE", new byte[] { 10, 20, 30, 40, 50, 60 });
                Chunk(ms, "PLTE", new byte[] { 70, 80, 90, 100, 110, 120 });
            });
            Assert.Null(PngDecoder.TryDecode(png));
        }

        [Fact]
        public void Rgba16_TakesHighBytes()
        {
            // 1×1 16-bit RGBA: R=0xAB12, G=0xCD34, B=0xEF56, A=0x8000
            byte[] raw = { 0, 0xAB, 0x12, 0xCD, 0x34, 0xEF, 0x56, 0x80, 0x00 };
            var img = PngDecoder.TryDecode(BuildPng(Ihdr(1, 1, 16, 6), raw));
            Assert.NotNull(img);
            Assert.Equal(new byte[] { 0xAB, 0xCD, 0xEF, 0x80 }, img.Rgba);
        }

        [Fact]
        public void Gray1BitAnd4Bit_ScaleTo8Bit()
        {
            // 4×1 1-bit Gray: 0b1010_0000 → 255, 0, 255, 0
            var g1 = PngDecoder.TryDecode(BuildPng(Ihdr(4, 1, 1, 0), new byte[] { 0, 0b1010_0000 }));
            Assert.NotNull(g1);
            Assert.Equal(new byte[]
            {
                255, 255, 255, 255,  0, 0, 0, 255,
                255, 255, 255, 255,  0, 0, 0, 255
            }, g1.Rgba);

            // 2×1 4-bit Gray: 0x0F → 0, 255
            var g4 = PngDecoder.TryDecode(BuildPng(Ihdr(2, 1, 4, 0), new byte[] { 0, 0x0F }));
            Assert.NotNull(g4);
            Assert.Equal(new byte[] { 0, 0, 0, 255, 255, 255, 255, 255 }, g4.Rgba);
        }

        [Fact]
        public void StandardGamma_IsAccepted()
        {
            byte[] png = BuildPng(Ihdr(2, 2, 8, 6), Rgba2x2Raw, ms =>
            {
                var g = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(g, 45455);
                Chunk(ms, "gAMA", g);
            });
            Assert.NotNull(PngDecoder.TryDecode(png));
        }

        [Fact]
        public void InvalidPlteLength_AndUnknownFilter_FallBack()
        {
            byte[] badPlte = BuildPng(Ihdr(1, 1, 8, 3), new byte[] { 0, 0 }, ms => Chunk(ms, "PLTE", new byte[] { 1, 2, 3, 4 }));
            Assert.Null(PngDecoder.TryDecode(badPlte));
            Assert.Null(PngDecoder.TryDecode(BuildPng(Ihdr(1, 1, 8, 0), new byte[] { 5, 10 })));
        }

        [Fact]
        public void IdatBeforeIhdr_FallsBack()
        {
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            Chunk(ms, "IDAT", Zlib(new byte[] { 0, 10 }));
            Chunk(ms, "IHDR", Ihdr(1, 1, 8, 0));
            Chunk(ms, "IEND", Array.Empty<byte>());
            Assert.Null(PngDecoder.TryDecode(ms.ToArray()));
        }

        [Fact]
        public void PaethFilter_FirstRow_MatchesSub()
        {
            // 3×1 Gray8, first row filter 4 (Paeth) == Sub: raw(10, 5, 7) → 10, 15, 22
            var img = PngDecoder.TryDecode(BuildPng(Ihdr(3, 1, 8, 0), new byte[] { 4, 10, 5, 7 }));
            Assert.NotNull(img);
            Assert.Equal(new byte[]
            {
                10, 10, 10, 255,  15, 15, 15, 255,  22, 22, 22, 255
            }, img.Rgba);
        }
    }
}
