using AutoCADCommandModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace AutoCADCommandModel.Tests
{
    public class ReplaceEntityTests
    {
        [Fact]
        public void ParsesHandlesAndStripsHexPrefix()
        {
            var parsed = ReplaceEntityParameters.Parse(JObject.Parse(
                @"{ ""sourceHandle"": ""0x1a2b"", ""replacementHandle"": ""ff"", ""extra"": 1 }"));

            Assert.Equal("1A2B", parsed.SourceHandle);
            Assert.Equal("FF", parsed.ReplacementHandle);
        }

        [Fact]
        public void RejectsMissingBadAndIdenticalHandles()
        {
            var missingSource = JObject.Parse(@"{ ""replacementHandle"": ""10"" }");
            var missingReplacement = JObject.Parse(@"{ ""sourceHandle"": ""10"" }");
            var badHex = JObject.Parse(@"{ ""sourceHandle"": ""10"", ""replacementHandle"": ""zz"" }");
            var same = JObject.Parse(@"{ ""sourceHandle"": ""aa"", ""replacementHandle"": ""0xAA"" }");

            var sourceError = Assert.Throws<InvalidParamsException>(() => ReplaceEntityParameters.Parse(missingSource));
            var replacementError = Assert.Throws<InvalidParamsException>(() => ReplaceEntityParameters.Parse(missingReplacement));
            var hexError = Assert.Throws<InvalidParamsException>(() => ReplaceEntityParameters.Parse(badHex));
            var sameError = Assert.Throws<InvalidParamsException>(() => ReplaceEntityParameters.Parse(same));

            Assert.Equal("'sourceHandle' must be a hex string.", sourceError.Message);
            Assert.Equal("'replacementHandle' must be a hex string.", replacementError.Message);
            Assert.Equal("'replacementHandle' must be a hex string.", hexError.Message);
            Assert.Equal("'replacementHandle' must differ from 'sourceHandle'.", sameError.Message);
        }

        [Fact]
        public void PlacesFiveAnchorsOnAKnownBox()
        {
            var min = new Xyz(0, 0, 1);
            var max = new Xyz(10, 4, 5);

            var lowerLeft = ReplaceAnchorPoint.At(min, max, ReplaceAnchor.LowerLeft);
            var lowerRight = ReplaceAnchorPoint.At(min, max, ReplaceAnchor.LowerRight);
            var upperLeft = ReplaceAnchorPoint.At(min, max, ReplaceAnchor.UpperLeft);
            var upperRight = ReplaceAnchorPoint.At(min, max, ReplaceAnchor.UpperRight);
            var center = ReplaceAnchorPoint.At(min, max, ReplaceAnchor.Center);

            Assert.Equal(new Xyz(0, 0, 1), lowerLeft);
            Assert.Equal(new Xyz(10, 0, 1), lowerRight);
            Assert.Equal(new Xyz(0, 4, 1), upperLeft);
            Assert.Equal(new Xyz(10, 4, 1), upperRight);
            Assert.Equal(new Xyz(5, 2, 3), center);
        }
    }
}
