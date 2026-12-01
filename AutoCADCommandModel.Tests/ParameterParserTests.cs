using AutoCADCommandModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace AutoCADCommandModel.Tests
{
    public class ParameterParserTests
    {
        [Fact]
        public void ParsesLineAndAllowsIdenticalEndpoints()
        {
            var line = LineParameters.Parse(JObject.Parse(@"{ ""start"": { ""x"": 1, ""y"": 2 }, ""end"": { ""x"": 1, ""y"": 2 } }"));

            Assert.Equal(1, line.Start.X);
            Assert.Equal(2, line.Start.Y);
            Assert.Equal(0, line.Start.Z);
            Assert.Equal(1, line.End.X);
            Assert.Null(line.Layer);
        }

        [Fact]
        public void RejectsEmptyLayerAndNonPositiveRadius()
        {
            var emptyLayer = JObject.Parse(@"{ ""center"": { ""x"": 0, ""y"": 0, ""z"": 1 }, ""radius"": 2, ""layer"": ""  "" }");
            Assert.Throws<InvalidParamsException>(() => CircleParameters.Parse(emptyLayer));

            var zero = JObject.Parse(@"{ ""center"": { ""x"": 0, ""y"": 0 }, ""radius"": 0 }");
            Assert.Throws<InvalidParamsException>(() => CircleParameters.Parse(zero));
        }

        [Fact]
        public void ParsesTextAndAllowsEmptyString()
        {
            var text = TextParameters.Parse(JObject.Parse(@"{ ""position"": { ""x"": 3, ""y"": 4, ""z"": 5 }, ""text"": """", ""height"": 2.5 }"));

            Assert.Equal("", text.Text);
            Assert.Equal(2.5, text.Height);
            Assert.Equal(5, text.Position.Z);
        }

        [Fact]
        public void RejectsNonPositiveTextHeight()
        {
            var json = JObject.Parse(@"{ ""position"": { ""x"": 0, ""y"": 0 }, ""text"": ""A"", ""height"": -1 }");
            Assert.Throws<InvalidParamsException>(() => TextParameters.Parse(json));
        }

        [Fact]
        public void ParsesHandleAndRequiresOneProperty()
        {
            var parsed = EntityPropertiesParameters.Parse(JObject.Parse(@"{ ""handle"": ""0x1a2b"", ""colorIndex"": 256 }"));

            Assert.Equal("1A2B", parsed.Handle);
            Assert.Equal(256, parsed.ColorIndex);
            Assert.Null(parsed.Layer);
            Assert.Null(parsed.Linetype);
        }

        [Fact]
        public void RejectsBadHandleFractionalColorAndMissingProperty()
        {
            Assert.Throws<InvalidParamsException>(() => EntityPropertiesParameters.Parse(JObject.Parse(@"{ ""handle"": ""zz"", ""layer"": ""0"" }")));
            Assert.Throws<InvalidParamsException>(() => EntityPropertiesParameters.Parse(JObject.Parse(@"{ ""handle"": ""10"", ""colorIndex"": 1.5 }")));
            Assert.Throws<InvalidParamsException>(() => EntityPropertiesParameters.Parse(JObject.Parse(@"{ ""handle"": ""10"", ""colorIndex"": 257 }")));
            Assert.Throws<InvalidParamsException>(() => EntityPropertiesParameters.Parse(JObject.Parse(@"{ ""handle"": ""10"" }")));
        }

        [Fact]
        public void ParsesOpenPolylineWithoutCheckingDirection()
        {
            var parsed = PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 5, ""y"": 5 }, { ""x"": 1, ""y"": 2 } ], ""closed"": null }"));

            Assert.False(parsed.Closed);
            Assert.Null(parsed.Layer);
            Assert.Equal(2, parsed.Points.Count);
            Assert.Equal(5, parsed.Points[0].X);
            Assert.Equal(5, parsed.Points[0].Y);
            Assert.Equal(0, parsed.Points[0].Z);
            Assert.Equal(1, parsed.Points[1].X);
            Assert.Equal(0, parsed.Points[1].Z);
        }

        [Fact]
        public void ParsesClockwiseClosedPolyline()
        {
            var parsed = PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0, ""z"": 4 }, { ""x"": 0, ""y"": 10, ""z"": 4 }, { ""x"": 10, ""y"": 0, ""z"": 4 } ], ""closed"": true, ""layer"": ""Plate"" }"));

            Assert.True(parsed.Closed);
            Assert.Equal("Plate", parsed.Layer);
            Assert.Equal(4, parsed.Points[0].Z);
            Assert.Equal(10, parsed.Points[1].Y);

            var withDuplicate = PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 10 }, { ""x"": 10, ""y"": 0 } ], ""closed"": true }"));
            Assert.Equal(4, withDuplicate.Points.Count);
        }

        [Fact]
        public void AllowsIdenticalNeighborPointsOnOpenPolyline()
        {
            var parsed = PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 1, ""y"": 2 }, { ""x"": 1, ""y"": 2 } ] }"));

            Assert.Equal(2, parsed.Points.Count);
            Assert.False(parsed.Closed);
        }

        [Fact]
        public void RejectsMalformedPolylinePoints()
        {
            var missing = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse("{}")));
            Assert.Equal("'points' is required.", missing.Message);

            var notArray = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(@"{ ""points"": {} }")));
            Assert.Equal("'points' must be an array.", notArray.Message);

            var notPoint = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(@"{ ""points"": [1] }")));
            Assert.Equal("'points[0]' must be an object with x and y.", notPoint.Message);
        }

        [Fact]
        public void RejectsPolylineCountZAndClosedType()
        {
            var open = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 } ] }")));
            Assert.Equal("'points' must contain at least 2 points.", open.Message);

            var twoClosed = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 1 } ], ""closed"": true }")));
            Assert.Equal("'points' must contain at least 3 points when closed.", twoClosed.Message);

            var oneClosed = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 } ], ""closed"": true }")));
            Assert.Equal("'points' must contain at least 3 points when closed.", oneClosed.Message);

            var z = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0, ""z"": 1 }, { ""x"": 0, ""y"": 10, ""z"": 2 }, { ""x"": 10, ""y"": 0, ""z"": 1 } ], ""closed"": true }")));
            Assert.Equal("'points[1].z' must match the elevation of the first point.", z.Message);

            var closedType = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 10 }, { ""x"": 10, ""y"": 0 } ], ""closed"": ""yes"" }")));
            Assert.Equal("'closed' must be a boolean.", closedType.Message);
        }

        [Fact]
        public void RejectsClosedPolylineThatIsNotClockwiseFromLowerLeft()
        {
            var counter = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 10, ""y"": 0 }, { ""x"": 0, ""y"": 10 } ], ""closed"": true }")));
            Assert.Equal("'points' must run clockwise.", counter.Message);

            var startedHigh = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 10 }, { ""x"": 10, ""y"": 0 }, { ""x"": 0, ""y"": 0 } ], ""closed"": true }")));
            Assert.Equal("'points' must start at the lower-left corner.", startedHigh.Message);

            var flat = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 5 }, { ""x"": 0, ""y"": 10 } ], ""closed"": true }")));
            Assert.Equal("'points' must run clockwise.", flat.Message);

            var counterAndHigh = Assert.Throws<InvalidParamsException>(() => PolylineParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 10, ""y"": 0 }, { ""x"": 0, ""y"": 10 }, { ""x"": 0, ""y"": 0 } ], ""closed"": true }")));
            Assert.Equal("'points' must start at the lower-left corner.", counterAndHigh.Message);
        }

        [Fact]
        public void BuildsRectangleCornersClockwiseFromLowerLeft()
        {
            var rectangle = RectangleParameters.Parse(JObject.Parse(
                @"{ ""origin"": { ""x"": 10, ""y"": 20 }, ""width"": 5, ""height"": 7 }"));
            var corners = rectangle.Vertices();

            Assert.Null(rectangle.Layer);
            Assert.Equal(4, corners.Count);
            Assert.Equal(10, corners[0].X);
            Assert.Equal(20, corners[0].Y);
            Assert.Equal(0, corners[0].Z);
            Assert.Equal(10, corners[1].X);
            Assert.Equal(27, corners[1].Y);
            Assert.Equal(15, corners[2].X);
            Assert.Equal(27, corners[2].Y);
            Assert.Equal(15, corners[3].X);
            Assert.Equal(20, corners[3].Y);
            Assert.Equal(0, corners[3].Z);
        }

        [Fact]
        public void CopiesOriginZOntoEveryRectangleCorner()
        {
            var rectangle = RectangleParameters.Parse(JObject.Parse(
                @"{ ""origin"": { ""x"": 1, ""y"": 2, ""z"": 4 }, ""width"": 3, ""height"": 5, ""layer"": ""Plate"" }"));
            var corners = rectangle.Vertices();

            Assert.Equal("Plate", rectangle.Layer);
            Assert.Equal(3, rectangle.Width);
            Assert.Equal(5, rectangle.Height);
            Assert.Equal(1, corners[0].X);
            Assert.Equal(2, corners[0].Y);
            Assert.Equal(1, corners[1].X);
            Assert.Equal(7, corners[1].Y);
            Assert.Equal(4, corners[2].X);
            Assert.Equal(7, corners[2].Y);
            Assert.Equal(4, corners[3].X);
            Assert.Equal(2, corners[3].Y);
            Assert.All(corners, corner => Assert.Equal(4, corner.Z));
        }

        [Fact]
        public void RejectsNonPositiveRectangleSize()
        {
            var width = Assert.Throws<InvalidParamsException>(() => RectangleParameters.Parse(JObject.Parse(
                @"{ ""origin"": { ""x"": 0, ""y"": 0 }, ""width"": 0, ""height"": 1 }")));
            Assert.Equal("'width' must be greater than 0.", width.Message);

            var height = Assert.Throws<InvalidParamsException>(() => RectangleParameters.Parse(JObject.Parse(
                @"{ ""origin"": { ""x"": 0, ""y"": 0 }, ""width"": 1, ""height"": -4 }")));
            Assert.Equal("'height' must be greater than 0.", height.Message);

            var missingWidth = Assert.Throws<InvalidParamsException>(() => RectangleParameters.Parse(JObject.Parse(
                @"{ ""origin"": { ""x"": 0, ""y"": 0 }, ""height"": 1 }")));
            Assert.Equal("'width' is required.", missingWidth.Message);

            var missingOrigin = Assert.Throws<InvalidParamsException>(() => RectangleParameters.Parse(JObject.Parse(
                @"{ ""width"": 1, ""height"": 1 }")));
            Assert.Equal("'origin' is required.", missingOrigin.Message);
        }

        [Fact]
        public void BuildsBlockLocalGeometryFromLowerLeft()
        {
            var block = BlockParameters.Parse(JObject.Parse(@"
            {
              ""points"": [
                { ""x"": 100, ""y"": 200, ""z"": 4 },
                { ""x"": 100, ""y"": 210, ""z"": 4 },
                { ""x"": 110, ""y"": 210, ""z"": 4 },
                { ""x"": 110, ""y"": 200, ""z"": 4 }
              ],
              ""closed"": true,
              ""text"": ""Plate"",
              ""height"": 2.5,
              ""layer"": ""Labels""
            }"));

            Assert.Equal("Plate", block.Name);
            Assert.Equal(2.5, block.Height);
            Assert.True(block.Contour.Closed);
            Assert.Equal("Labels", block.Contour.Layer);
            Assert.Equal(100, block.BasePoint.X);
            Assert.Equal(200, block.BasePoint.Y);
            Assert.Equal(4, block.BasePoint.Z);
            Assert.Equal(0, block.LocalPoints[0].X);
            Assert.Equal(0, block.LocalPoints[0].Y);
            Assert.Equal(0, block.LocalPoints[1].X);
            Assert.Equal(10, block.LocalPoints[1].Y);
            Assert.Equal(10, block.LocalPoints[2].X);
            Assert.Equal(10, block.LocalPoints[2].Y);
            Assert.Equal(10, block.LocalPoints[3].X);
            Assert.Equal(0, block.LocalPoints[3].Y);
            Assert.All(block.LocalPoints, point => Assert.Equal(0, point.Z));
            Assert.Equal(5, block.LocalTextPosition.X);
            Assert.Equal(5, block.LocalTextPosition.Y);
            Assert.Equal(0, block.LocalTextPosition.Z);
        }

        [Fact]
        public void UsesLowerLeftVertexAsOpenBlockBase()
        {
            var block = BlockParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 5, ""y"": 1 }, { ""x"": 0, ""y"": 0 } ], ""text"": ""Mark"", ""height"": 1 }"));

            Assert.Equal(0, block.BasePoint.X);
            Assert.Equal(0, block.BasePoint.Y);
            Assert.Equal(5, block.LocalPoints[0].X);
            Assert.Equal(1, block.LocalPoints[0].Y);
            Assert.Equal(0, block.LocalPoints[1].X);
            Assert.Equal(2.5, block.LocalTextPosition.X);
            Assert.Equal(0.5, block.LocalTextPosition.Y);
        }

        [Fact]
        public void RejectsInvalidBlockTextAndCounterClockwiseContour()
        {
            var slash = Assert.Throws<InvalidParamsException>(() => BlockParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 1 } ], ""text"": ""A/B"", ""height"": 1 }")));
            Assert.Equal("'text' must be a valid block name.", slash.Message);

            var blank = Assert.Throws<InvalidParamsException>(() => BlockParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 1 } ], ""text"": ""  "", ""height"": 1 }")));
            Assert.Equal("'text' must be a valid block name.", blank.Message);

            var height = Assert.Throws<InvalidParamsException>(() => BlockParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 0, ""y"": 1 } ], ""text"": ""A"", ""height"": 0 }")));
            Assert.Equal("'height' must be greater than 0.", height.Message);

            var counter = Assert.Throws<InvalidParamsException>(() => BlockParameters.Parse(JObject.Parse(
                @"{ ""points"": [ { ""x"": 0, ""y"": 0 }, { ""x"": 10, ""y"": 0 }, { ""x"": 0, ""y"": 10 } ], ""closed"": true, ""text"": ""A"", ""height"": 1 }")));
            Assert.Equal("'points' must run clockwise.", counter.Message);
        }
    }
}
