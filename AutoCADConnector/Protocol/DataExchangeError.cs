using Newtonsoft.Json;

namespace AutoCADConnector.Protocol
{
    public sealed class DataExchangeError
    {
        public DataExchangeError(int code, string message, object data = null)
        {
            Code = code;
            Message = message;
            Data = data;
        }

        [JsonProperty("code")]
        public int Code { get; }

        [JsonProperty("message")]
        public string Message { get; }

        [JsonProperty("data", NullValueHandling = NullValueHandling.Ignore)]
        public object Data { get; }
    }
}
