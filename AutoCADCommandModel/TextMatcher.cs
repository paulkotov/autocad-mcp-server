using System;
using System.Text;

namespace AutoCADCommandModel
{
    public enum TextMatchMode
    {
        Contains,
        WholeWord,
        Exact
    }

    /// <summary>
    /// Compares drawing text with a query after normalizing dashes and whitespace, so a
    /// query typed from a PDF ("-0,700") finds text drawn with a minus sign ("−0,700").
    /// </summary>
    public sealed class TextMatcher
    {
        private readonly string _query;
        private readonly TextMatchMode _mode;
        private readonly StringComparison _comparison;

        public TextMatcher(string query, TextMatchMode mode, bool matchCase)
        {
            if (query == null)
            {
                throw new ArgumentNullException(nameof(query));
            }

            _query = Normalize(query);
            _mode = mode;
            _comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        }

        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            var builder = new StringBuilder(text.Length);
            var pendingSpace = false;
            foreach (var original in text)
            {
                var character = MapDash(original);
                if (char.IsWhiteSpace(character))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }

                builder.Append(character);
            }

            return builder.ToString();
        }

        public bool IsMatch(string text)
        {
            if (_query.Length == 0)
            {
                return false;
            }

            var normalized = Normalize(text);
            switch (_mode)
            {
                case TextMatchMode.Exact:
                    return string.Equals(normalized, _query, _comparison);
                case TextMatchMode.WholeWord:
                    return ContainsWholeWord(normalized);
                default:
                    return normalized.IndexOf(_query, _comparison) >= 0;
            }
        }

        private bool ContainsWholeWord(string text)
        {
            var start = 0;
            while (start <= text.Length - _query.Length)
            {
                var index = text.IndexOf(_query, start, _comparison);
                if (index < 0)
                {
                    return false;
                }

                var end = index + _query.Length;
                var leftOk = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
                var rightOk = end == text.Length || !char.IsLetterOrDigit(text[end]);
                if (leftOk && rightOk)
                {
                    return true;
                }

                start = index + 1;
            }

            return false;
        }

        private static char MapDash(char character)
        {
            switch (character)
            {
                case '‐': // hyphen
                case '‑': // non-breaking hyphen
                case '‒': // figure dash
                case '–': // en dash
                case '—': // em dash
                case '−': // minus sign
                    return '-';
                case ' ': // no-break space
                case ' ': // narrow no-break space
                    return ' ';
                default:
                    return character;
            }
        }
    }
}
