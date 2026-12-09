using System.IO;
using Newtonsoft.Json;

namespace AutoCADConnector.Utils
{
    public static class PathManager
    {
        public static string GetAppDataDirectoryPath()
        {
            return Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
        }

        public static string GetCommandsDirectoryPath()
        {
            var commandsDirectory = Path.Combine(GetAppDataDirectoryPath(), "Commands");
            Directory.CreateDirectory(commandsDirectory);
            return commandsDirectory;
        }

        public static string GetLogsDirectoryPath()
        {
            var logsDirectory = Path.Combine(GetAppDataDirectoryPath(), "Logs");
            Directory.CreateDirectory(logsDirectory);
            return logsDirectory;
        }

        public static string GetCommandRegistryFilePath()
        {
            var registryFilePath = Path.Combine(GetCommandsDirectoryPath(), "commandRegistry.json");
            if (!File.Exists(registryFilePath))
            {
                var defaultRegistry = new
                {
                    commands = new object[]
                    {
                        new
                        {
                            method = "autocad.example",
                            assemblyPath = "ExamplePlugin.dll",
                            className = "ExamplePlugin.ExampleCommand",
                            enabled = false
                        }
                    }
                };
                File.WriteAllText(registryFilePath, JsonConvert.SerializeObject(defaultRegistry, Formatting.Indented));
            }

            return registryFilePath;
        }
    }
}
