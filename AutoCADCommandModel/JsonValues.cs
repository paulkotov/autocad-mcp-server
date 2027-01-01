using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandModel
{
    public static class JsonValues
    {
        public static JObject RequireObject(JToken token)
        {
            if (token is JObject obj)
            {
                return obj;
            }

            throw new InvalidParamsException("Parameters must be an object.");
        }

        public static double RequireFinite(JToken token, string name)
        {
            if (token == null || token.Type == JTokenType.Null
                || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
            {
                throw new InvalidParamsException($"'{name}' must be a finite number.");
            }

            var value = token.Value<double>();
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new InvalidParamsException($"'{name}' must be a finite number.");
            }

            return value;
        }

        public static Xyz RequirePoint(JToken token, string name)
        {
            if (!(token is JObject obj))
            {
                throw new InvalidParamsException($"'{name}' must be an object with x and y.");
            }

            var x = RequireFinite(obj["x"], name + ".x");
            var y = RequireFinite(obj["y"], name + ".y");
            var zToken = obj["z"];
            var z = zToken == null || zToken.Type == JTokenType.Null
                ? 0d
                : RequireFinite(zToken, name + ".z");
            return new Xyz(x, y, z);
        }

        public static string OptionalName(JObject obj, string property)
        {
            var token = obj[property];
            if (token == null || token.Type == JTokenType.Null)
            {
                return null;
            }

            if (token.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.Value<string>()))
            {
                throw new InvalidParamsException($"'{property}' must be a non-empty string.");
            }

            return token.Value<string>();
        }

        public static string RequireHandle(JToken token)
        {
            return RequireHandle(token, "handle");
        }

        public static string RequireHandle(JToken token, string property)
        {
            if (token == null || token.Type != JTokenType.String)
            {
                throw new InvalidParamsException($"'{property}' must be a hex string.");
            }

            var text = token.Value<string>()?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                throw new InvalidParamsException($"'{property}' must be a hex string.");
            }

            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(2);
            }

            if (text.Length == 0
                || !ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
            {
                throw new InvalidParamsException($"'{property}' must be a hex string.");
            }

            return text.ToUpperInvariant();
        }

        public static int RequireColorIndex(JToken token)
        {
            if (token == null || token.Type != JTokenType.Integer)
            {
                throw new InvalidParamsException("'colorIndex' must be an integer from 0 to 256.");
            }

            var value = token.Value<int>();
            if (value < 0 || value > 256)
            {
                throw new InvalidParamsException("'colorIndex' must be an integer from 0 to 256.");
            }

            return value;
        }

        public static double RequirePositive(JToken token, string name)
        {
            var value = RequireFinite(token, name);
            if (value <= 0)
            {
                throw new InvalidParamsException($"'{name}' must be greater than 0.");
            }

            return value;
        }

        public static string RequireString(JToken token, string name)
        {
            if (token == null || token.Type != JTokenType.String)
            {
                throw new InvalidParamsException($"'{name}' must be a string.");
            }

            return token.Value<string>() ?? "";
        }

        public static IReadOnlyList<Xyz> RequirePointArray(JToken token, string name)
        {
            if (token == null || token.Type == JTokenType.Null)
            {
                throw new InvalidParamsException($"'{name}' is required.");
            }

            if (!(token is JArray array))
            {
                throw new InvalidParamsException($"'{name}' must be an array.");
            }

            var points = new List<Xyz>(array.Count);
            for (var i = 0; i < array.Count; i++)
            {
                points.Add(RequirePoint(array[i], name + "[" + i + "]"));
            }

            return points;
        }

        /// <summary>Null when absent. Otherwise a non-empty array of non-empty strings.</summary>
        public static IReadOnlyList<string> OptionalNameArray(JObject obj, string property)
        {
            var token = obj[property];
            if (token == null || token.Type == JTokenType.Null)
            {
                return null;
            }

            if (!(token is JArray array) || array.Count == 0)
            {
                throw new InvalidParamsException($"'{property}' must be a non-empty array of strings.");
            }

            var names = new List<string>(array.Count);
            for (var i = 0; i < array.Count; i++)
            {
                var item = array[i];
                if (item.Type != JTokenType.String || string.IsNullOrWhiteSpace(item.Value<string>()))
                {
                    throw new InvalidParamsException($"'{property}[{i}]' must be a non-empty string.");
                }

                names.Add(item.Value<string>().Trim());
            }

            return names;
        }

        public static bool OptionalBool(JObject obj, string property)
        {
            return OptionalBool(obj, property, false);
        }

        public static bool OptionalBool(JObject obj, string property, bool defaultValue)
        {
            var token = obj[property];
            if (token == null || token.Type == JTokenType.Null)
            {
                return defaultValue;
            }

            if (token.Type != JTokenType.Boolean)
            {
                throw new InvalidParamsException($"'{property}' must be a boolean.");
            }

            return token.Value<bool>();
        }
    }
}
