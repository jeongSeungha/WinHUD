using System.Globalization;
using System.Text.Json;

namespace WinHud.Experiments.Assistant.Local;

/// <summary>
/// Gemma 4의 인자 표기를 읽는다: {키:값,…}. 키는 따옴표가 없고, 문자열은 &lt;|"|&gt;로 감싼다.
/// JSON처럼 "…"로 감싼 문자열도 받는다(모델이 가끔 그렇게 쓴다는 보고가 있다).
/// 값은 string, long, double, bool, null, Dictionary, List로 돌려준다.
/// </summary>
internal static class GemmaArguments
{
    public static bool TryParseObject(string text, out Dictionary<string, object?> result)
    {
        var reader = new Reader(text);
        try
        {
            result = reader.ReadObject();
            reader.SkipSpace();
            if (!reader.AtEnd)
            {
                throw new FormatException("trailing text");
            }

            return true;
        }
        catch (FormatException)
        {
            result = new Dictionary<string, object?>();
            return false;
        }
    }

    private sealed class Reader
    {
        private readonly string _text;
        private int _at;

        public Reader(string text) => _text = text;

        public bool AtEnd => _at >= _text.Length;

        public void SkipSpace()
        {
            while (!AtEnd && char.IsWhiteSpace(_text[_at]))
            {
                _at++;
            }
        }

        public Dictionary<string, object?> ReadObject()
        {
            Expect('{');
            var map = new Dictionary<string, object?>();
            SkipSpace();
            if (Peek('}'))
            {
                _at++;
                return map;
            }

            while (true)
            {
                SkipSpace();
                var key = ReadKey();
                Expect(':');
                map[key] = ReadValue();
                SkipSpace();
                if (Peek(','))
                {
                    _at++;
                    continue;
                }

                Expect('}');
                return map;
            }
        }

        private List<object?> ReadArray()
        {
            Expect('[');
            var list = new List<object?>();
            SkipSpace();
            if (Peek(']'))
            {
                _at++;
                return list;
            }

            while (true)
            {
                list.Add(ReadValue());
                SkipSpace();
                if (Peek(','))
                {
                    _at++;
                    continue;
                }

                Expect(']');
                return list;
            }
        }

        private object? ReadValue()
        {
            SkipSpace();
            if (Starts(GemmaFormat.Quote))
            {
                return ReadQuoted();
            }

            if (Peek('"'))
            {
                return ReadJsonString();
            }

            if (Peek('{'))
            {
                return ReadObject();
            }

            if (Peek('['))
            {
                return ReadArray();
            }

            if (Word("true"))
            {
                return true;
            }

            if (Word("false"))
            {
                return false;
            }

            if (Word("null"))
            {
                return null;
            }

            return ReadNumber();
        }

        private string ReadKey()
        {
            if (Starts(GemmaFormat.Quote))
            {
                return ReadQuoted();
            }

            if (Peek('"'))
            {
                return ReadJsonString();
            }

            var start = _at;
            while (!AtEnd && (char.IsAsciiLetterOrDigit(_text[_at]) || _text[_at] == '_'))
            {
                _at++;
            }

            if (_at == start)
            {
                throw new FormatException("key expected");
            }

            return _text[start.._at];
        }

        private string ReadQuoted()
        {
            _at += GemmaFormat.Quote.Length;
            var end = _text.IndexOf(GemmaFormat.Quote, _at, StringComparison.Ordinal);
            if (end < 0)
            {
                throw new FormatException("unterminated string");
            }

            var value = _text[_at..end];
            _at = end + GemmaFormat.Quote.Length;
            return value;
        }

        private string ReadJsonString()
        {
            var start = _at;
            _at++;
            while (!AtEnd && _text[_at] != '"')
            {
                if (_text[_at] == '\\')
                {
                    _at++;
                }

                _at++;
            }

            if (AtEnd)
            {
                throw new FormatException("unterminated string");
            }

            _at++;
            try
            {
                return JsonSerializer.Deserialize<string>(_text[start.._at]) ?? "";
            }
            catch (JsonException error)
            {
                throw new FormatException(error.Message);
            }
        }

        private object ReadNumber()
        {
            var start = _at;
            while (!AtEnd && "+-0123456789.eE".Contains(_text[_at]))
            {
                _at++;
            }

            var token = _text[start.._at];
            if (long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
            {
                return whole;
            }

            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                return number;
            }

            throw new FormatException("value expected");
        }

        private bool Starts(string text) => _text.AsSpan(_at).StartsWith(text, StringComparison.Ordinal);

        private bool Word(string word)
        {
            if (!Starts(word))
            {
                return false;
            }

            _at += word.Length;
            return true;
        }

        private bool Peek(char c) => !AtEnd && _text[_at] == c;

        private void Expect(char c)
        {
            SkipSpace();
            if (!Peek(c))
            {
                throw new FormatException($"'{c}' expected");
            }

            _at++;
        }
    }
}
