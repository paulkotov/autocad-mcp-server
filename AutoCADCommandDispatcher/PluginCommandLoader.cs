using System.Reflection;
using AutoCADCommandModel;

namespace AutoCADCommandDispatcher
{
    public static class PluginCommandLoader
    {
        public static void LoadEnabled(
            CommandRegistry registry,
            string commandsDirectory,
            IReadOnlyList<CommandRegistryEntry> entries,
            Action<string> onError)
        {
            foreach (var entry in entries)
            {
                try
                {
                    registry.Register(Instantiate(entry, commandsDirectory));
                }
                catch (Exception ex)
                {
                    var label = string.IsNullOrWhiteSpace(entry.Method) ? entry.ClassName : entry.Method;
                    onError?.Invoke($"Failed to load plugin command '{label}': {ex.Message}");
                }
            }
        }

        private static IAutoCadCommand Instantiate(CommandRegistryEntry entry, string commandsDirectory)
        {
            if (string.IsNullOrWhiteSpace(entry.AssemblyPath))
            {
                throw new InvalidOperationException("assemblyPath is required.");
            }

            if (string.IsNullOrWhiteSpace(entry.ClassName))
            {
                throw new InvalidOperationException("className is required.");
            }

            var assemblyPath = Path.IsPathRooted(entry.AssemblyPath)
                ? entry.AssemblyPath
                : Path.GetFullPath(Path.Combine(commandsDirectory, entry.AssemblyPath));
            if (!File.Exists(assemblyPath))
            {
                throw new FileNotFoundException($"Plugin assembly not found: '{assemblyPath}'.");
            }

            var assembly = Assembly.LoadFrom(assemblyPath);
            var type = assembly.GetType(entry.ClassName, throwOnError: false)
                ?? throw new TypeLoadException($"Type '{entry.ClassName}' not found in '{assemblyPath}'.");
            if (!typeof(IAutoCadCommand).IsAssignableFrom(type))
            {
                throw new InvalidOperationException($"Type '{entry.ClassName}' does not implement IAutoCadCommand.");
            }

            if (!(Activator.CreateInstance(type) is IAutoCadCommand command))
            {
                throw new InvalidOperationException($"Failed to instantiate '{entry.ClassName}'.");
            }

            if (!string.IsNullOrWhiteSpace(entry.Method)
                && !string.Equals(entry.Method, command.Method, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Registry method '{entry.Method}' does not match command.Method '{command.Method}'.");
            }

            return command;
        }
    }
}
