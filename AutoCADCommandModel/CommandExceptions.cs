using System;

namespace AutoCADCommandModel
{
    public abstract class CommandException : Exception
    {
        public abstract int ErrorCode { get; }

        protected CommandException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    public sealed class CommandNotFoundException : CommandException
    {
        public CommandNotFoundException(string method)
            : base($"Unknown method '{method}'.")
        {
            Method = method;
        }

        public override int ErrorCode => JsonRpcErrorCodes.MethodNotFound;

        public string Method { get; }
    }

    public sealed class InvalidParamsException : CommandException
    {
        public InvalidParamsException(string message, Exception inner = null) : base(message, inner)
        {
        }

        public override int ErrorCode => JsonRpcErrorCodes.InvalidParams;
    }

    public sealed class NoActiveDocumentException : CommandException
    {
        public NoActiveDocumentException() : base("No active AutoCAD document.")
        {
        }

        public override int ErrorCode => JsonRpcErrorCodes.NoActiveDocument;
    }

    public sealed class AutoCadCommandException : CommandException
    {
        public AutoCadCommandException(string message, Exception inner = null) : base(message, inner)
        {
        }

        public override int ErrorCode => JsonRpcErrorCodes.AutoCadApiError;
    }
}
