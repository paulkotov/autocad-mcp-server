using System;

namespace AutoCADCommandModel
{
    public static class CommandExceptionMap
    {
        public static int ToErrorCode(Exception exception)
        {
            if (exception is CommandException command)
            {
                return command.ErrorCode;
            }

            return JsonRpcErrorCodes.InternalError;
        }
    }
}
