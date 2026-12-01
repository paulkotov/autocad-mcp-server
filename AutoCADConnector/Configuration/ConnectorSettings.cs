using System.IO;
using Newtonsoft.Json;

namespace AutoCADConnector.Configuration
{
    public sealed class ConnectorSettings
    {
        public string ServerUri { get; set; } = "ws://127.0.0.1:8081";
        public int ExecutionTimeoutMs { get; set; } = 60000;
        public int InitialBackoffMs { get; set; } = 1000;
        public int MaxBackoffMs { get; set; } = 30000;
        public int HeartbeatIntervalMs { get; set; } = 15000;

        [JsonIgnore]
        public Uri Uri => new Uri(ServerUri);

        [JsonIgnore]
        public TimeSpan ExecutionTimeout => TimeSpan.FromMilliseconds(ExecutionTimeoutMs);

        [JsonIgnore]
        public TimeSpan HeartbeatInterval => TimeSpan.FromMilliseconds(HeartbeatIntervalMs);

        public static ConnectorSettings Load()
        {
            var path = Path.Combine(Utils.PathManager.GetAppDataDirectoryPath(), "connectorSettings.json");
            try
            {
                if (File.Exists(path))
                {
                    return JsonConvert.DeserializeObject<ConnectorSettings>(File.ReadAllText(path))
                           ?? new ConnectorSettings();
                }

                var defaults = new ConnectorSettings();
                File.WriteAllText(path, JsonConvert.SerializeObject(defaults, Formatting.Indented));
                return defaults;
            }
            catch
            {
                return new ConnectorSettings();
            }
        }
    }
}
