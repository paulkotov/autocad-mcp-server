using AutoCADCommandModel;
using Xunit;

namespace AutoCADCommandModel.Tests
{
    public class CommandExceptionMapTests
    {
        [Fact]
        public void MapsCommandExceptionsToJsonRpcCodes()
        {
            Assert.Equal(JsonRpcErrorCodes.MethodNotFound, CommandExceptionMap.ToErrorCode(new CommandNotFoundException("autocad.ping")));
            Assert.Equal(JsonRpcErrorCodes.InvalidParams, CommandExceptionMap.ToErrorCode(new InvalidParamsException("bad")));
            Assert.Equal(JsonRpcErrorCodes.NoActiveDocument, CommandExceptionMap.ToErrorCode(new NoActiveDocumentException()));
            Assert.Equal(JsonRpcErrorCodes.AutoCadApiError, CommandExceptionMap.ToErrorCode(new AutoCadCommandException("api")));
        }

        [Fact]
        public void MapsUnknownExceptionsToInternalError()
        {
            Assert.Equal(JsonRpcErrorCodes.InternalError, CommandExceptionMap.ToErrorCode(new System.InvalidOperationException("boom")));
        }
    }
}
