using AutoCADCommandModel;
using Xunit;

namespace AutoCADCommandModel.Tests
{
    public class CommandRegistryTests
    {
        [Fact]
        public void SkipsBrokenEntriesAndLeavesExistingBuiltins()
        {
            var registry = new CommandRegistry();
            registry.Register(new FakeCommand("autocad.ping"));

            const string json = @"{
              ""commands"": [
                null,
                { ""enabled"": false, ""method"": ""off"", ""assemblyPath"": ""A.dll"", ""className"": ""A.B"" },
                { ""enabled"": true },
                { ""enabled"": true, ""method"": ""autocad.extra"", ""assemblyPath"": ""Extra.dll"", ""className"": ""Extra.Command"" }
              ]
            }";

            var parsed = CommandRegistryFileParser.Parse(json);

            Assert.True(registry.TryGet("autocad.ping", out _));
            Assert.Equal(2, parsed.Issues.Count);
            Assert.Single(parsed.Entries);
            Assert.Equal("Extra.dll", parsed.Entries[0].AssemblyPath);
            Assert.Equal("Extra.Command", parsed.Entries[0].ClassName);
        }

        [Fact]
        public void BrokenFileDoesNotClearBuiltins()
        {
            var registry = new CommandRegistry();
            registry.Register(new FakeCommand("autocad.getVersion"));

            var parsed = CommandRegistryFileParser.Parse("{");

            Assert.True(registry.TryGet("autocad.getVersion", out _));
            Assert.Empty(parsed.Entries);
            Assert.Single(parsed.Issues);
        }

        private sealed class FakeCommand : IRegisteredCommand
        {
            public FakeCommand(string method)
            {
                Method = method;
            }

            public string Method { get; }
            public bool RequiresDocument => false;
            public bool MutatesDocument => false;
        }
    }
}
