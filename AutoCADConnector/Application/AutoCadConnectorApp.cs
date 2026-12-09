using System.IO;
using AutoCADCommandDispatcher;
using AutoCADCommandDispatcher.Commands;
using AutoCADCommandModel;
using AutoCADConnector.Configuration;
using AutoCADConnector.Transport;
using AutoCADConnector.UI;
using AutoCADConnector.Utils;
using Autodesk.AutoCAD.Runtime;

[assembly: ExtensionApplication(typeof(AutoCADConnector.Application.AutoCadConnectorApp))]

namespace AutoCADConnector.Application
{
    public sealed class AutoCadConnectorApp : IExtensionApplication
    {
        private WebSocketClient _client;
        private IdleCommandQueue _queue;

        public void Initialize()
        {
            try
            {
                var settings = ConnectorSettings.Load();
                var registry = new CommandRegistry();
                BuiltinCommands.Register(registry);
                var registryPath = PathManager.GetCommandRegistryFilePath();
                var parsed = CommandRegistryFileParser.Parse(File.ReadAllText(registryPath));
                foreach (var issue in parsed.Issues)
                {
                    Logger.Warn(issue.Message);
                }

                PluginCommandLoader.LoadEnabled(
                    registry,
                    PathManager.GetCommandsDirectoryPath(),
                    parsed.Entries,
                    Logger.Warn);

                var executor = new AutoCadCommandExecutor(registry);
                _client = new WebSocketClient(settings);
                _queue = new IdleCommandQueue(executor, () => _client.IsListening, settings.ExecutionTimeout);
                _client.Attach(_queue);
                try
                {
                    ConnectionRibbon.BuildWhenReady(_client);
                }
                catch (System.Exception ex)
                {
                    Logger.Error("Failed to create the MCP ribbon.", ex);
                }

                _client.Start();
                Logger.Info("AutoCAD connector started. WebSocket connects on its own; listening is off until Connect.");
            }
            catch (System.Exception ex)
            {
                Logger.Error("AutoCAD connector failed to start.", ex);
            }
        }

        public void Terminate()
        {
            try
            {
                _client?.Stop();
                _queue?.Dispose();
            }
            catch (System.Exception ex)
            {
                Logger.Error("AutoCAD connector failed to stop.", ex);
            }
        }
    }
}
