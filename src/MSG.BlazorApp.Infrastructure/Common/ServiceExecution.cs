using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Common;

namespace MSG.BlazorApp.Infrastructure.Common;

public static class ServiceExecution
{
    private const string GenericFailureMessage = "An unexpected error occurred. Please try again.";

    public static ServiceResult<T> LogAndFail<T>(ILogger logger, Exception ex, string operationName)
    {
        logger.LogError(ex, "Unhandled exception in {Operation}", operationName);
        return ServiceResult<T>.Fail(GenericFailureMessage);
    }

    public static ServiceResult LogAndFail(ILogger logger, Exception ex, string operationName)
    {
        logger.LogError(ex, "Unhandled exception in {Operation}", operationName);
        return ServiceResult.Fail(GenericFailureMessage);
    }
}
