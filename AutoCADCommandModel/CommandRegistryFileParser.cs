using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace AutoCADCommandModel
{
    public sealed class CommandRegistryEntry
    {
        [JsonProperty("method")]
        public string Method { get; set; }

        [JsonProperty("assemblyPath")]
        public string AssemblyPath { get; set; }

        [JsonProperty("className")]
        public string ClassName { get; set; }

        [JsonProperty("enabled")]
        public bool Enabled { get; set; }
    }

    public sealed class CommandRegistryFile
    {
        [JsonProperty("commands")]
        public CommandRegistryEntry[] Commands { get; set; } = new CommandRegistryEntry[0];
    }

    public sealed class RegistryParseIssue
    {
        public RegistryParseIssue(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }

    public sealed class RegistryParseResult
    {
        public RegistryParseResult(
            IReadOnlyList<CommandRegistryEntry> entries,
            IReadOnlyList<RegistryParseIssue> issues)
        {
            Entries = entries;
            Issues = issues;
        }

        public IReadOnlyList<CommandRegistryEntry> Entries { get; }
        public IReadOnlyList<RegistryParseIssue> Issues { get; }
    }

    public static class CommandRegistryFileParser
    {
        public static RegistryParseResult Parse(string json)
        {
            CommandRegistryFile file;
            try
            {
                file = JsonConvert.DeserializeObject<CommandRegistryFile>(json);
            }
            catch (Exception ex)
            {
                return new RegistryParseResult(
                    new CommandRegistryEntry[0],
                    new[] { new RegistryParseIssue(ex.Message) });
            }

            var entries = new List<CommandRegistryEntry>();
            var issues = new List<RegistryParseIssue>();
            var commands = file?.Commands ?? new CommandRegistryEntry[0];
            for (var i = 0; i < commands.Length; i++)
            {
                var entry = commands[i];
                if (entry == null)
                {
                    issues.Add(new RegistryParseIssue($"Command entry {i} is missing."));
                    continue;
                }

                if (!entry.Enabled)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.AssemblyPath) || string.IsNullOrWhiteSpace(entry.ClassName))
                {
                    var label = string.IsNullOrWhiteSpace(entry.Method) ? $"entry {i}" : entry.Method;
                    issues.Add(new RegistryParseIssue($"Command '{label}' is missing assemblyPath or className."));
                    continue;
                }

                entries.Add(entry);
            }

            return new RegistryParseResult(entries, issues);
        }
    }
}
