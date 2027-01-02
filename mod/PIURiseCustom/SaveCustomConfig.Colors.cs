using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PIURiseCustom
{
    // 키뷰어 색 읽기: 색 이름, #RRGGBB(AA), R,G,B(,A)
    internal static partial class SaveCustomConfig
    {
        private static Color ParseColor(string key, string raw, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            string s = raw.Trim();
            if (TryParseNamedColor(s, out Color named)) return named;
            if (TryParseHexColor(s, out Color hexColor)) return hexColor;
            if (TryParseRgbColor(s, out Color rgbColor)) return rgbColor;
            return Invalid(key, raw, fallback);
        }

        // 값은 숫자로만 둔다. 정적 초기화에서 게임의 Color 생성자를 부르다 실패하면 설정 클래스 전체를 못 쓰게 된다.
        private static readonly Dictionary<string, (float R, float G, float B, float A)> NamedColors = BuildNamedColors();

        private static Dictionary<string, (float R, float G, float B, float A)> BuildNamedColors()
        {
            var colors = new Dictionary<string, (float, float, float, float)>(StringComparer.OrdinalIgnoreCase);
            void Add(string korean, string english, float r, float g, float b, float a) => colors[korean] = colors[english] = (r, g, b, a);
            Add("시안", "cyan", 0f, 1f, 1f, 0.85f);
            Add("마젠타", "magenta", 1f, 0f, 1f, 0.85f);
            Add("노랑", "yellow", 1f, 0.92f, 0.016f, 0.85f);
            Add("빨강", "red", 1f, 0.2f, 0.2f, 0.85f);
            Add("파랑", "blue", 0.2f, 0.45f, 1f, 0.85f);
            Add("초록", "green", 0.2f, 0.9f, 0.35f, 0.85f);
            Add("흰색", "white", 1f, 1f, 1f, 0.9f);
            Add("검정", "black", 0.08f, 0.08f, 0.08f, 0.85f);
            Add("주황", "orange", 1f, 0.55f, 0.1f, 0.85f);
            Add("보라", "purple", 0.65f, 0.25f, 1f, 0.85f);
            Add("분홍", "pink", 1f, 0.4f, 0.7f, 0.85f);
            Add("하늘", "sky", 0.35f, 0.8f, 1f, 0.85f);
            Add("민트", "mint", 0.25f, 0.95f, 0.75f, 0.85f);
            return colors;
        }

        private static bool TryParseNamedColor(string s, out Color color)
        {
            bool known = NamedColors.TryGetValue(s, out var c);
            color = known ? new Color(c.R, c.G, c.B, c.A) : default;
            return known;
        }

        private static bool TryParseHexByte(ReadOnlySpan<char> hex, int start, out byte value) =>
            byte.TryParse(hex.Slice(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

        private static bool TryParseHexColor(string s, out Color color)
        {
            color = default;
            // #RRGGBB 또는 #RRGGBBAA (NumberStyles.HexNumber의 공백 허용 오인 방지를 위해 전 문자 16진수 확인)
            if (s.Length == 0 || s[0] != '#')
                return false;
            ReadOnlySpan<char> hex = s.AsSpan(1);
            if (!IsAllHex(hex) || (hex.Length != 6 && hex.Length != 8))
                return false;
            if (!TryParseHexByte(hex, 0, out byte r) ||
                !TryParseHexByte(hex, 2, out byte g) ||
                !TryParseHexByte(hex, 4, out byte b))
                return false;
            byte a = 255;
            if (hex.Length == 8 && !TryParseHexByte(hex, 6, out a))
                return false;
            color = new Color(r / 255f, g / 255f, b / 255f, a / 255f);
            return true;
        }

        /// <summary>R,G,B 또는 R,G,B,A (0..255 또는 0..1). "255,64,0,0.9"처럼 불투명도만 0..1로 적어도 된다.</summary>
        private static bool TryParseRgbColor(string s, out Color color)
        {
            color = default;
            string[] parts = s.Split(',');
            if (parts.Length is not (3 or 4)) return false;

            Span<float> v = stackalloc float[4] { 0f, 0f, 0f, 1f };
            bool scale255 = false;
            for (int i = 0; i < parts.Length; i++)
            {
                // 쉼표가 성분 구분자이므로 ToNumberText 대신 ToHalfWidth만 적용해 전각 숫자·소수점(２５５,６４,０,０．９)을 허용한다
                if (!float.TryParse(TextNormalizer.ToHalfWidth(parts[i]).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || !float.IsFinite(v[i]))
                    return false;
                scale255 |= v[i] > 1f;
            }
            float div = scale255 ? 255f : 1f;
            color = new Color(
                Math.Clamp(v[0] / div, 0f, 1f),
                Math.Clamp(v[1] / div, 0f, 1f),
                Math.Clamp(v[2] / div, 0f, 1f),
                Math.Clamp(v[3] > 1f ? v[3] / 255f : v[3], 0f, 1f));
            return true;
        }

        private static bool IsAllHex(ReadOnlySpan<char> hex)
        {
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
                if (!ok) return false;
            }
            return hex.Length > 0;
        }
    }
}
