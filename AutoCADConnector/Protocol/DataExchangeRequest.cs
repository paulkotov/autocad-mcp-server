using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AutoCADConnector.Protocol
{
    public sealed class DataExchangeRequest
    {
        [JsonProperty("jsonrpc")]
        public string ProtocolVersion { get; set; } = "2.0";

        [JsonProperty("id")]
        public JToken Id { get; set; }

        [JsonProperty("method")]
        public string Method { get; set; }

        [JsonProperty("params")]
        public JToken Params { get; set; }

        [JsonIgnore]
        public bool IsNotification => Id == null || Id.Type == JTokenType.Null;
    }
}
