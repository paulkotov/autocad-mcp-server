using Newtonsoft.Json.Linq;

namespace AutoCADCommandModel
{
    public sealed class ReplaceEntityParameters
    {
        public ReplaceEntityParameters(string sourceHandle, string replacementHandle)
        {
            SourceHandle = sourceHandle;
            ReplacementHandle = replacementHandle;
        }

        public string SourceHandle { get; }
        public string ReplacementHandle { get; }

        public static ReplaceEntityParameters Parse(JToken parameters)
        {
            var obj = JsonValues.RequireObject(parameters);
            var source = JsonValues.RequireHandle(obj["sourceHandle"], "sourceHandle");
            var replacement = JsonValues.RequireHandle(obj["replacementHandle"], "replacementHandle");
            if (source == replacement)
            {
                throw new InvalidParamsException("'replacementHandle' must differ from 'sourceHandle'.");
            }

            return new ReplaceEntityParameters(source, replacement);
        }
    }
}
