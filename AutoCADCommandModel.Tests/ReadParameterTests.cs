using AutoCADCommandModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace AutoCADCommandModel.Tests
{
    public class ReadParameterTests
    {
        [Fact]
        public void QueryEntitiesDefaultsToCurrentSpaceAndFirstPage()
        {
            var parsed = QueryEntitiesParameters.Parse(new JObject());

            Assert.Null(parsed.Layout);
            Assert.Null(parsed.Bounds);
            Assert.Null(parsed.Text);
            Assert.Equal(Paging.DefaultLimit, parsed.Limit);
            Assert.Equal(0, parsed.Offset);
            Assert.True(parsed.MatchesType("LINE"));
            Assert.True(parsed.MatchesLayer("0"));
        }

        [Fact]
        public void QueryEntitiesAcceptsNullParameters()
        {
            var parsed = QueryEntitiesParameters.Parse(JValue.CreateNull());

            Assert.Null(parsed.Layout);
        }

        [Fact]
        public void QueryEntitiesFiltersTypesAndLayersIgnoringCase()
        {
            var parsed = QueryEntitiesParameters.Parse(JObject.Parse(
                @"{ ""layout"": ""*"", ""types"": [""text"", ""MText""], ""layers"": [""Оси""], ""limit"": 5, ""offset"": 10 }"));

            Assert.Equal("*", parsed.Layout);
            Assert.True(LayoutSelector.IsAll(parsed.Layout));
            Assert.True(parsed.MatchesType("TEXT"));
            Assert.True(parsed.MatchesType("MTEXT"));
            Assert.False(parsed.MatchesType("LINE"));
            Assert.True(parsed.MatchesLayer("ОСИ"));
            Assert.False(parsed.MatchesLayer("0"));
            Assert.Equal(5, parsed.Limit);
            Assert.Equal(10, parsed.Offset);
        }

        [Theory]
        [InlineData(@"{ ""limit"": 0 }")]
        [InlineData(@"{ ""limit"": 1001 }")]
        [InlineData(@"{ ""limit"": 2.5 }")]
        [InlineData(@"{ ""offset"": -1 }")]
        [InlineData(@"{ ""types"": [] }")]
        [InlineData(@"{ ""types"": [""""] }")]
        [InlineData(@"{ ""layers"": ""0"" }")]
        [InlineData(@"{ ""layout"": "" "" }")]
        [InlineData(@"{ ""textContains"": """" }")]
        [InlineData(@"{ ""bounds"": { ""min"": { ""x"": 5, ""y"": 0 }, ""max"": { ""x"": 1, ""y"": 1 } } }")]
        [InlineData(@"{ ""bounds"": { ""min"": { ""x"": 0, ""y"": 0 } } }")]
        public void QueryEntitiesRejectsBadValues(string json)
        {
            Assert.Throws<InvalidParamsException>(() => QueryEntitiesParameters.Parse(JObject.Parse(json)));
        }

        [Fact]
        public void QueryEntitiesParsesBoundsAndText()
        {
            var parsed = QueryEntitiesParameters.Parse(JObject.Parse(
                @"{ ""bounds"": { ""min"": { ""x"": 0, ""y"": 0 }, ""max"": { ""x"": 10, ""y"": 20 } }, ""textContains"": ""4-4"" }"));

            Assert.Equal(10, parsed.Bounds.MaxX);
            Assert.Equal(20, parsed.Bounds.MaxY);
            Assert.True(parsed.Text.IsMatch("Разрез 4–4"));
        }

        [Fact]
        public void BoundsIntersectIncludingTouchingEdges()
        {
            var box = new Bounds2d(0, 0, 10, 10);

            Assert.True(box.Intersects(new Bounds2d(5, 5, 15, 15)));
            Assert.True(box.Intersects(new Bounds2d(10, 0, 20, 10)));
            Assert.True(box.Intersects(new Bounds2d(2, 2, 3, 3)));
            Assert.False(box.Intersects(new Bounds2d(10.001, 0, 20, 10)));
            Assert.False(box.Intersects(null));
        }

        [Fact]
        public void GetEntityNormalizesHandle()
        {
            Assert.Equal("2F1A", EntityHandleParameters.Parse(JObject.Parse(@"{ ""handle"": ""0x2f1a"" }")).Handle);
            Assert.Throws<InvalidParamsException>(() => EntityHandleParameters.Parse(JObject.Parse(@"{ ""handle"": ""xyz"" }")));
            Assert.Throws<InvalidParamsException>(() => EntityHandleParameters.Parse(new JObject()));
        }

        [Fact]
        public void FindTextDefaultsToAllLayoutsContainsAndBlockContents()
        {
            var parsed = FindTextParameters.Parse(JObject.Parse(@"{ ""query"": ""13"" }"));

            Assert.Equal("*", parsed.Layout);
            Assert.True(parsed.IncludeBlockContents);
            Assert.Equal(Paging.DefaultLimit, parsed.Limit);
            Assert.True(parsed.Matcher.IsMatch("113"));
        }

        [Fact]
        public void FindTextHonoursOptions()
        {
            var parsed = FindTextParameters.Parse(JObject.Parse(
                @"{ ""query"": ""13"", ""match"": ""exact"", ""layout"": ""Лист5"", ""includeBlockContents"": false, ""limit"": 3 }"));

            Assert.Equal("Лист5", parsed.Layout);
            Assert.False(parsed.IncludeBlockContents);
            Assert.Equal(3, parsed.Limit);
            Assert.True(parsed.Matcher.IsMatch(" 13 "));
            Assert.False(parsed.Matcher.IsMatch("113"));
        }

        [Theory]
        [InlineData(@"{ }")]
        [InlineData(@"{ ""query"": ""   "" }")]
        [InlineData(@"{ ""query"": 13 }")]
        [InlineData(@"{ ""query"": ""a"", ""match"": ""regex"" }")]
        [InlineData(@"{ ""query"": ""a"", ""matchCase"": ""yes"" }")]
        [InlineData(@"{ ""query"": ""a"", ""offset"": 1, ""limit"": 0 }")]
        public void FindTextRejectsBadValues(string json)
        {
            Assert.Throws<InvalidParamsException>(() => FindTextParameters.Parse(JObject.Parse(json)));
        }
    }

    public class TextMatcherTests
    {
        [Fact]
        public void NormalizesDashesAndWhitespace()
        {
            Assert.Equal("-0,700", TextMatcher.Normalize("−0,700"));
            Assert.Equal("4 - 4", TextMatcher.Normalize("  4 –\t4 \r\n"));
            Assert.Equal("", TextMatcher.Normalize(null));
        }

        [Fact]
        public void ContainsIgnoresCaseUnlessAsked()
        {
            Assert.True(new TextMatcher("пм2-1", TextMatchMode.Contains, false).IsMatch("Плита Пм2-1"));
            Assert.False(new TextMatcher("пм2-1", TextMatchMode.Contains, true).IsMatch("Плита Пм2-1"));
        }

        [Fact]
        public void WholeWordNeedsNonAlphanumericNeighbours()
        {
            var matcher = new TextMatcher("4", TextMatchMode.WholeWord, false);

            Assert.True(matcher.IsMatch("4 - 4"));
            Assert.True(matcher.IsMatch("4"));
            Assert.False(matcher.IsMatch("400"));
            Assert.False(matcher.IsMatch("Д4"));
            Assert.True(new TextMatcher("Б", TextMatchMode.WholeWord, false).IsMatch("АБ Б"));
        }

        [Fact]
        public void ExactComparesWholeNormalizedText()
        {
            var matcher = new TextMatcher("-0,700", TextMatchMode.Exact, false);

            Assert.True(matcher.IsMatch("−0,700"));
            Assert.False(matcher.IsMatch("-0,7000"));
        }
    }
}
