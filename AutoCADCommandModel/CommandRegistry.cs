using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace AutoCADCommandModel
{
    public sealed class CommandRegistry
    {
        private readonly ConcurrentDictionary<string, IRegisteredCommand> _commands =
            new ConcurrentDictionary<string, IRegisteredCommand>(StringComparer.OrdinalIgnoreCase);

        public void Register(IRegisteredCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            if (string.IsNullOrWhiteSpace(command.Method))
            {
                throw new ArgumentException("Command.Method must be set.", nameof(command));
            }

            _commands[command.Method] = command;
        }

        public bool TryGet(string method, out IRegisteredCommand command)
        {
            command = null;
            return !string.IsNullOrEmpty(method) && _commands.TryGetValue(method, out command);
        }

        public IReadOnlyCollection<string> Methods => _commands.Keys.ToArray();
    }
}
