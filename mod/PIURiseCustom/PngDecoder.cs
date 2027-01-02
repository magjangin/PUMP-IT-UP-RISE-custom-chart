using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;

namespace PIURiseCustom
{
    /// <summary>디코딩한 이미지: RGBA32, 아래 행부터(Unity Texture2D.LoadRawTextureData 순서).</summary>
    internal sealed class DecodedImage
    {
        public int Width;
        public int Height;
        public byte[] Rgba;
    }

    /// <summary>
    /// 순수 관리 코드 PNG 디코더 (v0.3.12). Unity·Il2Cpp를 전혀 쓰지 않아 백그라운드 스레드에서 돌릴 수 있다.
    /// 자켓·로딩 썸네일을 ImageConversion.LoadImage(메인 스레드 동기 디코딩)로 풀면 큰 PNG에서 수십 ms씩 프레임이 멈췄다.
    /// 여기서 미리 RGBA로 풀어 두면 메인 스레드는 LoadRawTextureData(복사)만 한다.
    ///
    /// 지원: 비인터레이스, 비트 깊이 1/2/4/8/16, 색 형식 0(회색)/2(RGB)/3(팔레트)/4(회색+알파)/6(RGBA), tRNS.
    /// 그 밖(인터레이스, 손상 파일, 너무 큰 이미지 등)은 null을 돌려준다 → 호출자가 원래 LoadImage 경로로 폴백한다.
    /// 감마·ICC 보정은 하지 않는다(Unity LoadImage와 같게 픽셀 값을 그대로 쓴다 — 표준이 아닌 gAMA가 있으면 폴백).
    /// </summary>
    internal static class PngDecoder
    {
        private const int MaxDimension = 16384;          // Unity 최대 텍스처 크기
        private const long MaxPixels = 64L * 1024 * 1024; // RGBA 256MB 상한
        private const long MaxIdatBytes = 64L * 1024 * 1024; // 압축 IDAT 총합 상한(악성/손상 OOM 방어)

        private const uint ChunkIhdr = 0x49484452; // "IHDR"
        private const uint ChunkPlte = 0x504C5445; // "PLTE"
        private const uint ChunkTrns = 0x74524E53; // "tRNS"
        private const uint ChunkGama = 0x67414D41; // "gAMA"
        private const uint ChunkIdat = 0x49444154; // "IDAT"
        private const uint ChunkIend = 0x49454E44; // "IEND"

        public static bool IsPng(byte[] data) => data != null && IsPng(data.AsSpan());

        public static bool IsPng(ReadOnlySpan<byte> data) =>
            data.Length >= 8 &&
            data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
            data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A;

        public static DecodedImage TryDecode(byte[] data)
        {
            try { return Decode(data); }
            catch { return null; }
        }

        private static DecodedImage Decode(byte[] data)
        {
            if (!IsPng(data))
                return null;

            using var png = new PngInfo(data);
            if (!ReadChunks(data, png) || !png.TryMeasure(out int rawLength))
                return null;

            byte[] raw = ArrayPool<byte>.Shared.Rent(rawLength);
            try
            {
                if (!Inflate(png, raw, rawLength) || !Unfilter(raw, png))
                    return null;
                byte[] rgba = ToRgba(raw, png);
                return rgba == null ? null : new DecodedImage { Width = png.Width, Height = png.Height, Rgba = rgba };
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(raw);
            }
        }

        /// <summary>청크에서 모은 값과 압축 데이터 위치.</summary>
        private sealed class PngInfo : IDisposable
        {
            public int Width, Height, BitDepth, ColorType = -1;
            public byte[] Palette;      // RGB 트리플
            public byte[] PaletteAlpha;
            public int KeyR = -1, KeyG = -1, KeyB = -1; // tRNS 색 키(색 형식 0/2), 원래 비트 깊이 기준 값
            public int Stride;          // 필터 바이트를 뺀 한 행의 바이트 수
            public int BytesPerPixel;   // 필터 계산용 바이트 간격(최소 1)

            // 단일 IDAT PNG는 원본 슬라이스를 복사 없이(Zero-Copy) ZLibStream에 넘기고, 2번째 IDAT를 만날 때만 MemoryStream을 지연 생성한다
            private readonly byte[] _file;
            private MemoryStream _joinedIdat;
            private int _idatOffset = -1, _idatLength;
            private long _idatBytes;

            public PngInfo(byte[] file) => _file = file;

            public bool AddIdat(int offset, int length)
            {
                if (length == 0) return true;
                _idatBytes += length;
                if (_idatBytes > MaxIdatBytes) return false;
                if (_idatOffset < 0)
                {
                    _idatOffset = offset;
                    _idatLength = length;
                    return true;
                }
                if (_joinedIdat == null)
                {
                    _joinedIdat = new MemoryStream((int)Math.Min(_file.Length, MaxIdatBytes));
                    _joinedIdat.Write(_file, _idatOffset, _idatLength);
                }
                _joinedIdat.Write(_file, offset, length);
                return true;
            }

            public Stream OpenIdat()
            {
                if (_joinedIdat == null)
                    return new MemoryStream(_file, _idatOffset, _idatLength, writable: false);
                _joinedIdat.Position = 0;
                return _joinedIdat;
            }

            /// <summary>크기·색 형식·비트 깊이를 검사하고 행 크기를 정한다. rawLength = 압축을 푼 전체 길이(행마다 필터 바이트 1 + Stride).</summary>
            public bool TryMeasure(out int rawLength)
            {
                rawLength = 0;
                if (_idatBytes == 0 || Width <= 0 || Height <= 0 || Width > MaxDimension || Height > MaxDimension)
                    return false;
                if ((long)Width * Height > MaxPixels)
                    return false;

                int channels = ColorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 0 };
                if (channels == 0 || (ColorType == 3 && Palette == null))
                    return false;
                bool depthOk = ColorType switch
                {
                    0 => BitDepth is 1 or 2 or 4 or 8 or 16,
                    3 => BitDepth is 1 or 2 or 4 or 8,
                    _ => BitDepth is 8 or 16
                };
                if (!depthOk)
                    return false;

                int bitsPerPixel = channels * BitDepth;
                BytesPerPixel = Math.Max(1, bitsPerPixel / 8);
                Stride = (int)(((long)Width * bitsPerPixel + 7) / 8); // 최대 16384 × 64비트라 int를 넘지 않는다
                long total = (long)(Stride + 1) * Height;
                if (total > int.MaxValue) return false;
                rawLength = (int)total;
                return true;
            }

            public void Dispose() => _joinedIdat?.Dispose();
        }

        /// <summary>IEND(또는 파일 끝)까지 청크를 읽는다. 지원하지 않거나 깨진 파일이면 false.</summary>
        private static bool ReadChunks(byte[] data, PngInfo png)
        {
            int pos = 8;
            bool sawIhdr = false;
            while (pos + 8 <= data.Length)
            {
                int len = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos));
                if (len < 0 || pos + 12L + len > data.Length) return false;
                uint type = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos + 4));
                int body = pos + 8;

                switch (type)
                {
                    case ChunkIhdr:
                        if (sawIhdr || len != 13 || !ReadHeader(data, body, png)) return false;
                        sawIhdr = true;
                        break;
                    case ChunkPlte:
                        if (!sawIhdr || png.Palette != null || len == 0 || len > 768 || (len % 3) != 0) return false;
                        png.Palette = data.AsSpan(body, len).ToArray();
                        break;
                    case ChunkTrns:
                        if (!sawIhdr || !ReadTransparency(data, body, len, png)) return false;
                        break;
                    case ChunkGama: // 표준(1/2.2 = 45455) 근처가 아니면 Unity와 색이 달라질 수 있어 폴백
                        if (len >= 4 && BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(body)) is < 45000 or > 46000) return false;
                        break;
                    case ChunkIdat:
                        if (!sawIhdr || !png.AddIdat(body, len)) return false;
                        break;
                    case ChunkIend:
                        return sawIhdr;
                }
                pos = body + len + 4; // CRC는 검사하지 않는다(깨진 데이터는 inflate·길이 검사에서 걸린다)
            }
            return sawIhdr;
        }

        private static bool ReadHeader(byte[] data, int body, PngInfo png)
        {
            png.Width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(body));
            png.Height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(body + 4));
            png.BitDepth = data[body + 8];
            png.ColorType = data[body + 9];
            return data[body + 10] == 0 && data[body + 11] == 0 // 압축·필터 방식
                && data[body + 12] == 0;                        // 인터레이스(Adam7) 미지원 → 폴백
        }

        private static bool ReadTransparency(byte[] data, int body, int len, PngInfo png)
        {
            if (png.ColorType == 3)
            {
                if (len > 256) return false;
                png.PaletteAlpha = data.AsSpan(body, len).ToArray();
            }
            else if (png.ColorType == 0 && len >= 2)
                png.KeyR = png.KeyG = png.KeyB = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(body));
            else if (png.ColorType == 2 && len >= 6)
            {
                png.KeyR = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(body));
                png.KeyG = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(body + 2));
                png.KeyB = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(body + 4));
            }
            return true;
        }

        private static bool Inflate(PngInfo png, byte[] raw, int rawLength)
        {
            using var z = new ZLibStream(png.OpenIdat(), CompressionMode.Decompress);
            int read = 0;
            while (read < rawLength)
            {
                int n = z.Read(raw, read, rawLength - read);
                if (n <= 0) return false; // 데이터 부족 = 손상
                read += n;
            }
            return true;
        }

        /// <summary>행마다 걸린 필터를 제자리에서 푼다. 모르는 필터면 false.</summary>
        private static bool Unfilter(byte[] raw, PngInfo png)
        {
            int stride = png.Stride, bpp = png.BytesPerPixel;
            for (int y = 0; y < png.Height; y++)
            {
                int rowStart = y * (stride + 1);
                int cur = rowStart + 1;
                int prev = cur - (stride + 1); // y == 0이면 쓰지 않는다
                switch (raw[rowStart])
                {
                    case 0:
                        break;
                    case 1:
                        UnfilterSub(raw, cur, stride, bpp);
                        break;
                    case 2: // Up
                        if (y > 0)
                            for (int i = 0; i < stride; i++)
                                raw[cur + i] = (byte)(raw[cur + i] + raw[prev + i]);
                        break;
                    case 3:
                        UnfilterAverage(raw, cur, prev, stride, bpp, y == 0);
                        break;
                    case 4:
                        if (y == 0) UnfilterSub(raw, cur, stride, bpp); // 윗줄이 없으면 Paeth는 Sub와 같다
                        else UnfilterPaeth(raw, cur, prev, stride, bpp);
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        private static void UnfilterSub(byte[] raw, int cur, int stride, int bpp)
        {
            for (int i = bpp; i < stride; i++)
                raw[cur + i] = (byte)(raw[cur + i] + raw[cur + i - bpp]);
        }

        // 첫 행과 왼쪽 끝 픽셀 분기를 루프 밖으로 분리해 바이트당 분기를 없앤다
        private static void UnfilterAverage(byte[] raw, int cur, int prev, int stride, int bpp, bool firstRow)
        {
            if (firstRow)
            {
                for (int i = bpp; i < stride; i++)
                    raw[cur + i] = (byte)(raw[cur + i] + (raw[cur + i - bpp] >> 1));
                return;
            }
            int headEnd = Math.Min(bpp, stride);
            for (int i = 0; i < headEnd; i++)
                raw[cur + i] = (byte)(raw[cur + i] + (raw[prev + i] >> 1));
            for (int i = bpp; i < stride; i++)
                raw[cur + i] = (byte)(raw[cur + i] + ((raw[cur + i - bpp] + raw[prev + i]) >> 1));
        }

        private static void UnfilterPaeth(byte[] raw, int cur, int prev, int stride, int bpp)
        {
            int headEnd = Math.Min(bpp, stride);
            for (int i = 0; i < headEnd; i++)
                raw[cur + i] = (byte)(raw[cur + i] + raw[prev + i]);
            for (int i = bpp; i < stride; i++)
            {
                int a = raw[cur + i - bpp];
                int b = raw[prev + i];
                int c = raw[prev + i - bpp];
                // p = a + b - c → p - a = b - c, p - b = a - c, p - c = (b - c) + (a - c)
                int da = b - c, db = a - c;
                int pa = Math.Abs(da), pb = Math.Abs(db), pc = Math.Abs(da + db);
                int pred = (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
                raw[cur + i] = (byte)(raw[cur + i] + pred);
            }
        }

        /// <summary>RGBA32로 바꾸면서 위아래를 뒤집는다(Unity 원시 텍스처는 아래 행부터). 팔레트 색인이 범위를 벗어나면 null.</summary>
        private static byte[] ToRgba(byte[] raw, PngInfo png)
        {
            int width = png.Width, height = png.Height;
            byte[] rgba = new byte[(long)width * height * 4];
            bool copyRows = png.ColorType == 6 && png.BitDepth == 8;
            bool plainRgb24 = png.ColorType == 2 && png.BitDepth == 8 && png.KeyR < 0;
            for (int y = 0; y < height; y++)
            {
                int src = y * (png.Stride + 1) + 1;
                int dst = (height - 1 - y) * width * 4;
                if (copyRows)
                    Buffer.BlockCopy(raw, src, rgba, dst, width * 4);
                else if (plainRgb24)
                    WriteRgb24Row(raw, src, rgba, dst, width);
                else if (!WriteRow(raw, src, rgba, dst, png))
                    return null;
            }
            return rgba;
        }

        private static void WriteRgb24Row(byte[] raw, int src, byte[] rgba, int dst, int width)
        {
            for (int x = 0; x < width; x++, src += 3, dst += 4)
            {
                rgba[dst] = raw[src];
                rgba[dst + 1] = raw[src + 1];
                rgba[dst + 2] = raw[src + 2];
                rgba[dst + 3] = 255;
            }
        }

        private static bool WriteRow(byte[] raw, int src, byte[] rgba, int dst, PngInfo png)
        {
            int width = png.Width, bitDepth = png.BitDepth, colorType = png.ColorType;
            int keyR = png.KeyR, keyG = png.KeyG, keyB = png.KeyB;
            byte[] palette = png.Palette, paletteAlpha = png.PaletteAlpha;
            for (int x = 0; x < width; x++, dst += 4)
            {
                byte r, g, b, a = 255;
                switch (colorType)
                {
                    case 6: // 16-bit RGBA (8-bit은 행 복사 고속 경로로 처리됨)
                        {
                            int o = src + x * 8;
                            r = raw[o]; g = raw[o + 2]; b = raw[o + 4]; a = raw[o + 6];
                        }
                        break;
                    case 2:
                        if (bitDepth == 8)
                        {
                            int o = src + x * 3; r = raw[o]; g = raw[o + 1]; b = raw[o + 2];
                            if (keyR >= 0 && r == keyR && g == keyG && b == keyB) a = 0;
                        }
                        else
                        {
                            int o = src + x * 6;
                            int r16 = (raw[o] << 8) | raw[o + 1], g16 = (raw[o + 2] << 8) | raw[o + 3], b16 = (raw[o + 4] << 8) | raw[o + 5];
                            r = raw[o]; g = raw[o + 2]; b = raw[o + 4];
                            if (keyR >= 0 && r16 == keyR && g16 == keyG && b16 == keyB) a = 0;
                        }
                        break;
                    case 4:
                        if (bitDepth == 8) { int o = src + x * 2; r = g = b = raw[o]; a = raw[o + 1]; }
                        else { int o = src + x * 4; r = g = b = raw[o]; a = raw[o + 2]; }
                        break;
                    case 0:
                        {
                            int v = Sample(raw, src, x, bitDepth);
                            if (keyR >= 0 && v == keyR) a = 0;
                            r = g = b = ScaleTo8(v, bitDepth);
                        }
                        break;
                    default: // 3 팔레트
                        {
                            int idx = Sample(raw, src, x, bitDepth);
                            if (idx * 3 + 2 >= palette.Length) return false;
                            r = palette[idx * 3]; g = palette[idx * 3 + 1]; b = palette[idx * 3 + 2];
                            if (paletteAlpha != null && idx < paletteAlpha.Length) a = paletteAlpha[idx];
                        }
                        break;
                }
                rgba[dst] = r; rgba[dst + 1] = g; rgba[dst + 2] = b; rgba[dst + 3] = a;
            }
            return true;
        }

        // 한 행 안에서 x번째 샘플(1/2/4/8/16비트) 원래 값
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Sample(byte[] raw, int rowStart, int x, int bitDepth)
        {
            switch (bitDepth)
            {
                case 8: return raw[rowStart + x];
                case 16: return (raw[rowStart + x * 2] << 8) | raw[rowStart + x * 2 + 1];
                default:
                    {
                        int bitPos = x * bitDepth;
                        int bt = raw[rowStart + (bitPos >> 3)];
                        int shift = 8 - bitDepth - (bitPos & 7);
                        return (bt >> shift) & ((1 << bitDepth) - 1);
                    }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte ScaleTo8(int v, int bitDepth) => bitDepth switch
        {
            1 => (byte)(v * 255),
            2 => (byte)(v * 85),
            4 => (byte)(v * 17),
            16 => (byte)(v >> 8),
            _ => (byte)v
        };
    }
}
