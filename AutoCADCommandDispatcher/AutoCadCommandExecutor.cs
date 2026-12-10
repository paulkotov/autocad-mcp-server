using AutoCADCommandModel;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandDispatcher
{
    public sealed class AutoCadCommandExecutor
    {
        private readonly CommandRegistry _registry;

        public AutoCadCommandExecutor(CommandRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public object Execute(CommandContext context, string method, JToken parameters)
        {
            if (!_registry.TryGet(method, out var registered) || !(registered is IAutoCadCommand command))
            {
                throw new CommandNotFoundException(method ?? string.Empty);
            }

            var document = context?.Document;
            if ((command.RequiresDocument || command.MutatesDocument) && document == null)
            {
                throw new NoActiveDocumentException();
            }

            if (!command.RequiresDocument && !command.MutatesDocument)
            {
                return Invoke(command, context, parameters);
            }

            // Commands reach their transaction through TransactionManager.TopTransaction.
            // An OpenCloseTransaction is not tracked by the TransactionManager, so reads
            // need a regular transaction too. Dispose aborts it when Commit is not reached.
            using (document.LockDocument())
            using (var transaction = document.Database.TransactionManager.StartTransaction())
            {
                var result = Invoke(command, context, parameters);
                transaction.Commit();
                return result;
            }
        }

        private static object Invoke(IAutoCadCommand command, CommandContext context, JToken parameters)
        {
            try
            {
                return command.Execute(context, parameters);
            }
            catch (CommandException)
            {
                throw;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw new AutoCadCommandException(
                    $"AutoCAD API error while executing '{command.Method}': {ex.Message}",
                    ex);
            }
        }
    }
}
