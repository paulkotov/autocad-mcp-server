using AutoCADCommandModel;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandDispatcher
{
    public interface IAutoCadCommand : IRegisteredCommand
    {
        object Execute(CommandContext context, JToken parameters);
    }
}
