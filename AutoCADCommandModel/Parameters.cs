using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandModel
{
    public sealed class LineParameters
    {
        public LineParameters(Xyz start, Xyz end, string layer)
        {
            Start = start;
            End = end;
            Layer = layer;
        }

        public Xyz Start { get; }
        public Xyz End { get; }
        public string Layer { get; }

        public static LineParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            if (obj["start"] == null)
            {
                throw new InvalidParamsException("'start' is required.");
            }

            if (obj["end"] == null)
            {
                throw new InvalidParamsException("'end' is required.");
            }

            return new LineParameters(
                JsonValues.RequirePoint(obj["start"], "start"),
                JsonValues.RequirePoint(obj["end"], "end"),
                JsonValues.OptionalName(obj, "layer"));
        }
    }

    public sealed class CircleParameters
    {
        public CircleParameters(Xyz center, double radius, string layer)
        {
            Center = center;
            Radius = radius;
            Layer = layer;
        }

        public Xyz Center { get; }
        public double Radius { get; }
        public string Layer { get; }

        public static CircleParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            if (obj["center"] == null)
            {
                throw new InvalidParamsException("'center' is required.");
            }

            if (obj["radius"] == null)
            {
                throw new InvalidParamsException("'radius' is required.");
            }

            return new CircleParameters(
                JsonValues.RequirePoint(obj["center"], "center"),
                JsonValues.RequirePositive(obj["radius"], "radius"),
                JsonValues.OptionalName(obj, "layer"));
        }
    }

    public sealed class TextParameters
    {
        public TextParameters(Xyz position, string text, double height, string layer)
        {
            Position = position;
            Text = text;
            Height = height;
            Layer = layer;
        }

        public Xyz Position { get; }
        public string Text { get; }
        public double Height { get; }
        public string Layer { get; }

        public static TextParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            if (obj["position"] == null)
            {
                throw new InvalidParamsException("'position' is required.");
            }

            if (obj["text"] == null)
            {
                throw new InvalidParamsException("'text' is required.");
            }

            if (obj["height"] == null)
            {
                throw new InvalidParamsException("'height' is required.");
            }

            return new TextParameters(
                JsonValues.RequirePoint(obj["position"], "position"),
                JsonValues.RequireString(obj["text"], "text"),
                JsonValues.RequirePositive(obj["height"], "height"),
                JsonValues.OptionalName(obj, "layer"));
        }
    }

    public sealed class EntityPropertiesParameters
    {
        public EntityPropertiesParameters(string handle, string layer, int? colorIndex, string linetype)
        {
            Handle = handle;
            Layer = layer;
            ColorIndex = colorIndex;
            Linetype = linetype;
        }

        public string Handle { get; }
        public string Layer { get; }
        public int? ColorIndex { get; }
        public string Linetype { get; }

        public static EntityPropertiesParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var handle = JsonValues.RequireHandle(obj["handle"]);
            var layer = JsonValues.OptionalName(obj, "layer");
            int? colorIndex = null;
            var colorToken = obj["colorIndex"];
            if (colorToken != null && colorToken.Type != JTokenType.Null)
            {
                colorIndex = JsonValues.RequireColorIndex(colorToken);
            }

            var linetype = JsonValues.OptionalName(obj, "linetype");
            if (layer == null && colorIndex == null && linetype == null)
            {
                throw new InvalidParamsException("At least one of 'layer', 'colorIndex', or 'linetype' is required.");
            }

            return new EntityPropertiesParameters(handle, layer, colorIndex, linetype);
        }
    }

    public sealed class PolylineParameters
    {
        public PolylineParameters(IReadOnlyList<Xyz> points, bool closed, string layer)
        {
            Points = points;
            Closed = closed;
            Layer = layer;
        }

        public IReadOnlyList<Xyz> Points { get; }
        public bool Closed { get; }
        public string Layer { get; }

        public static PolylineParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var points = JsonValues.RequirePointArray(obj["points"], "points");
            var closed = JsonValues.OptionalBool(obj, "closed");
            if (closed && points.Count < 3)
            {
                throw new InvalidParamsException("'points' must contain at least 3 points when closed.");
            }

            if (points.Count < 2)
            {
                throw new InvalidParamsException("'points' must contain at least 2 points.");
            }

            var elevation = points[0].Z;
            for (var i = 1; i < points.Count; i++)
            {
                if (points[i].Z != elevation)
                {
                    throw new InvalidParamsException($"'points[{i}].z' must match the elevation of the first point.");
                }
            }

            if (closed)
            {
                EnsureClockwiseFromLowerLeft(points);
            }

            return new PolylineParameters(points, closed, JsonValues.OptionalName(obj, "layer"));
        }

        private static void EnsureClockwiseFromLowerLeft(IReadOnlyList<Xyz> points)
        {
            var cornerX = points[0].X;
            var cornerY = points[0].Y;
            for (var i = 1; i < points.Count; i++)
            {
                var point = points[i];
                if (point.Y < cornerY || (point.Y == cornerY && point.X < cornerX))
                {
                    cornerX = point.X;
                    cornerY = point.Y;
                }
            }

            if (points[0].X != cornerX || points[0].Y != cornerY)
            {
                throw new InvalidParamsException("'points' must start at the lower-left corner.");
            }

            double sum = 0;
            for (var i = 0; i < points.Count; i++)
            {
                var next = points[(i + 1) % points.Count];
                sum += points[i].X * next.Y - next.X * points[i].Y;
            }

            if (!(sum < 0))
            {
                throw new InvalidParamsException("'points' must run clockwise.");
            }
        }
    }

    public sealed class RectangleParameters
    {
        public RectangleParameters(Xyz origin, double width, double height, string layer)
        {
            Origin = origin;
            Width = width;
            Height = height;
            Layer = layer;
        }

        public Xyz Origin { get; }
        public double Width { get; }
        public double Height { get; }
        public string Layer { get; }

        public IReadOnlyList<Xyz> Vertices()
        {
            return new[]
            {
                Origin,
                new Xyz(Origin.X, Origin.Y + Height, Origin.Z),
                new Xyz(Origin.X + Width, Origin.Y + Height, Origin.Z),
                new Xyz(Origin.X + Width, Origin.Y, Origin.Z)
            };
        }

        public static RectangleParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var originToken = obj["origin"];
            if (originToken == null || originToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'origin' is required.");
            }

            var widthToken = obj["width"];
            if (widthToken == null || widthToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'width' is required.");
            }

            var heightToken = obj["height"];
            if (heightToken == null || heightToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'height' is required.");
            }

            return new RectangleParameters(
                JsonValues.RequirePoint(originToken, "origin"),
                JsonValues.RequirePositive(widthToken, "width"),
                JsonValues.RequirePositive(heightToken, "height"),
                JsonValues.OptionalName(obj, "layer"));
        }
    }

    public sealed class BlockParameters
    {
        private static readonly char[] InvalidBlockNameCharacters =
        {
            '\\', '/', ':', '*', '?', '"', '<', '>', '|', ';', ',', '=', '`'
        };

        public BlockParameters(PolylineParameters contour, string text, double height)
        {
            Contour = contour;
            Text = text;
            Height = height;
            BasePoint = LowerLeft(contour.Points);
            var center = BoundsCenter(contour.Points);
            LocalPoints = ShiftToOrigin(contour.Points, BasePoint);
            LocalTextPosition = new Xyz(center.X - BasePoint.X, center.Y - BasePoint.Y, 0);
        }

        public PolylineParameters Contour { get; }
        public string Text { get; }
        public string Name => Text;
        public double Height { get; }
        public Xyz BasePoint { get; }
        public IReadOnlyList<Xyz> LocalPoints { get; }
        public Xyz LocalTextPosition { get; }

        public static BlockParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var contour = PolylineParameters.Parse(parameters);
            var textToken = obj["text"];
            if (textToken == null || textToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'text' is required.");
            }

            var text = JsonValues.RequireString(textToken, "text");
            if (string.IsNullOrWhiteSpace(text)
                || text.Length > 255
                || text.IndexOfAny(InvalidBlockNameCharacters) >= 0
                || HasControlCharacter(text))
            {
                throw new InvalidParamsException("'text' must be a valid block name.");
            }

            var heightToken = obj["height"];
            if (heightToken == null || heightToken.Type == JTokenType.Null)
            {
                throw new InvalidParamsException("'height' is required.");
            }

            return new BlockParameters(contour, text, JsonValues.RequirePositive(heightToken, "height"));
        }

        private static bool HasControlCharacter(string text)
        {
            foreach (var character in text)
            {
                if (char.IsControl(character))
                {
                    return true;
                }
            }

            return false;
        }

        private static Xyz LowerLeft(IReadOnlyList<Xyz> points)
        {
            var corner = points[0];
            for (var i = 1; i < points.Count; i++)
            {
                var point = points[i];
                if (point.Y < corner.Y || (point.Y == corner.Y && point.X < corner.X))
                {
                    corner = point;
                }
            }

            return corner;
        }

        private static Xyz BoundsCenter(IReadOnlyList<Xyz> points)
        {
            var minX = points[0].X;
            var maxX = points[0].X;
            var minY = points[0].Y;
            var maxY = points[0].Y;
            for (var i = 1; i < points.Count; i++)
            {
                var point = points[i];
                if (point.X < minX)
                {
                    minX = point.X;
                }

                if (point.X > maxX)
                {
                    maxX = point.X;
                }

                if (point.Y < minY)
                {
                    minY = point.Y;
                }

                if (point.Y > maxY)
                {
                    maxY = point.Y;
                }
            }

            return new Xyz((minX + maxX) / 2, (minY + maxY) / 2, points[0].Z);
        }

        private static IReadOnlyList<Xyz> ShiftToOrigin(IReadOnlyList<Xyz> points, Xyz origin)
        {
            var local = new Xyz[points.Count];
            for (var i = 0; i < points.Count; i++)
            {
                local[i] = new Xyz(points[i].X - origin.X, points[i].Y - origin.Y, 0);
            }

            return local;
        }
    }
}
