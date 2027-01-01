using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandModel
{
    public static class Paging
    {
        public const int DefaultLimit = 100;
        public const int MaxLimit = 1000;

        public static int ParseLimit(JObject obj)
        {
            var token = obj["limit"];
            if (token == null || token.Type == JTokenType.Null)
            {
                return DefaultLimit;
            }

            if (token.Type != JTokenType.Integer)
            {
                throw new InvalidParamsException($"'limit' must be an integer from 1 to {MaxLimit}.");
            }

            var value = token.Value<long>();
            if (value < 1 || value > MaxLimit)
            {
                throw new InvalidParamsException($"'limit' must be an integer from 1 to {MaxLimit}.");
            }

            return (int)value;
        }

        public static int ParseOffset(JObject obj)
        {
            var token = obj["offset"];
            if (token == null || token.Type == JTokenType.Null)
            {
                return 0;
            }

            if (token.Type != JTokenType.Integer)
            {
                throw new InvalidParamsException("'offset' must be a non-negative integer.");
            }

            var value = token.Value<long>();
            if (value < 0 || value > int.MaxValue)
            {
                throw new InvalidParamsException("'offset' must be a non-negative integer.");
            }

            return (int)value;
        }
    }

    /// <summary>Axis-aligned rectangle in the XY plane. Touching edges count as intersecting.</summary>
    public sealed class Bounds2d
    {
        public Bounds2d(double minX, double minY, double maxX, double maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public double MinX { get; }
        public double MinY { get; }
        public double MaxX { get; }
        public double MaxY { get; }

        public bool Intersects(Bounds2d other)
        {
            return other != null
                && MinX <= other.MaxX && other.MinX <= MaxX
                && MinY <= other.MaxY && other.MinY <= MaxY;
        }

        public static Bounds2d Parse(JToken token, string name)
        {
            if (!(token is JObject obj))
            {
                throw new InvalidParamsException($"'{name}' must be an object with min and max.");
            }

            var min = JsonValues.RequirePoint(obj["min"], name + ".min");
            var max = JsonValues.RequirePoint(obj["max"], name + ".max");
            if (min.X > max.X || min.Y > max.Y)
            {
                throw new InvalidParamsException($"'{name}.min' must not exceed '{name}.max'.");
            }

            return new Bounds2d(min.X, min.Y, max.X, max.Y);
        }
    }

    /// <summary>Layout selector: null means the current space, "*" every layout and model space.</summary>
    public static class LayoutSelector
    {
        public const string All = "*";
        public const string Model = "Model";

        public static string Parse(JObject obj, string defaultValue)
        {
            return JsonValues.OptionalName(obj, "layout")?.Trim() ?? defaultValue;
        }

        public static bool IsAll(string layout)
        {
            return layout == All;
        }
    }

    public sealed class QueryEntitiesParameters
    {
        private readonly HashSet<string> _types;
        private readonly HashSet<string> _layers;

        public QueryEntitiesParameters(
            string layout,
            IReadOnlyCollection<string> types,
            IReadOnlyCollection<string> layers,
            Bounds2d bounds,
            TextMatcher text,
            int limit,
            int offset)
        {
            Layout = layout;
            _types = types == null ? null : new HashSet<string>(types, StringComparer.OrdinalIgnoreCase);
            _layers = layers == null ? null : new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            Bounds = bounds;
            Text = text;
            Limit = limit;
            Offset = offset;
        }

        /// <summary>Null for the current space.</summary>
        public string Layout { get; }
        public Bounds2d Bounds { get; }
        public TextMatcher Text { get; }
        public int Limit { get; }
        public int Offset { get; }

        public bool MatchesType(string dxfName)
        {
            return _types == null || _types.Contains(dxfName ?? "");
        }

        public bool MatchesLayer(string layer)
        {
            return _layers == null || _layers.Contains(layer ?? "");
        }

        public static QueryEntitiesParameters Parse(JToken parameters)
        {
            var obj = parameters == null || parameters.Type == JTokenType.Null
                ? new JObject()
                : JsonValues.RequireObject(parameters);

            var boundsToken = obj["bounds"];
            var bounds = boundsToken == null || boundsToken.Type == JTokenType.Null
                ? null
                : Bounds2d.Parse(boundsToken, "bounds");

            var textContains = JsonValues.OptionalName(obj, "textContains");
            var matcher = textContains == null
                ? null
                : new TextMatcher(textContains, TextMatchMode.Contains, matchCase: false);

            return new QueryEntitiesParameters(
                LayoutSelector.Parse(obj, null),
                JsonValues.OptionalNameArray(obj, "types"),
                JsonValues.OptionalNameArray(obj, "layers"),
                bounds,
                matcher,
                Paging.ParseLimit(obj),
                Paging.ParseOffset(obj));
        }
    }

    public sealed class EntityHandleParameters
    {
        public EntityHandleParameters(string handle)
        {
            Handle = handle;
        }

        public string Handle { get; }

        public static EntityHandleParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            return new EntityHandleParameters(JsonValues.RequireHandle(obj["handle"]));
        }
    }

    public sealed class FindTextParameters
    {
        public const int MaxBlockDepth = 5;

        public FindTextParameters(string query, TextMatcher matcher, string layout, bool includeBlockContents, int limit)
        {
            Query = query;
            Matcher = matcher;
            Layout = layout;
            IncludeBlockContents = includeBlockContents;
            Limit = limit;
        }

        public string Query { get; }
        public TextMatcher Matcher { get; }
        public string Layout { get; }
        public bool IncludeBlockContents { get; }
        public int Limit { get; }

        public static FindTextParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var queryToken = obj["query"];
            if (queryToken == null || queryToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'query' is required.");
            }

            var query = JsonValues.RequireString(queryToken, "query");
            if (TextMatcher.Normalize(query).Length == 0)
            {
                throw new InvalidParamsException("'query' must be a non-empty string.");
            }

            var mode = ParseMode(obj["match"]);
            var matchCase = JsonValues.OptionalBool(obj, "matchCase");
            var includeBlockContents = JsonValues.OptionalBool(obj, "includeBlockContents", true);

            return new FindTextParameters(
                query,
                new TextMatcher(query, mode, matchCase),
                LayoutSelector.Parse(obj, LayoutSelector.All),
                includeBlockContents,
                Paging.ParseLimit(obj));
        }

        private static TextMatchMode ParseMode(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
            {
                return TextMatchMode.Contains;
            }

            if (token.Type == JTokenType.String)
            {
                switch (token.Value<string>())
                {
                    case "contains":
                        return TextMatchMode.Contains;
                    case "wholeWord":
                        return TextMatchMode.WholeWord;
                    case "exact":
                        return TextMatchMode.Exact;
                }
            }

            throw new InvalidParamsException("'match' must be one of 'contains', 'wholeWord', 'exact'.");
        }
    }
}
