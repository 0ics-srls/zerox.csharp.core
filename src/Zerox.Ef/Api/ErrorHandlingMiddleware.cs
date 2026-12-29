using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Zerox.Ef.Db;
using Zerox.Ef.Domain;

namespace Zerox.Ef.Api;

// The top of every request: every exception ends here and none goes further, so a web process never
// dies of one request. The application's own handlers (the platform's IExceptionHandler) are asked first,
// in the order they were registered; what they leave is answered here. What nobody expected is logged as
// an error with its stack and becomes the 500 the client gets; it is never hidden. A conflict on the
// optimistic lock is an expected event (409, a warning); a request that cannot be executed is the client's
// mistake (400 with the reason); a client that went away is nobody's error. Every answer is a ProblemDetails
// written by the platform's service (AddZeroxProblemDetails adds the code). When the response has already
// started nothing more can be written: the connection is aborted.
internal class ErrorHandlingMiddleware(
    RequestDelegate next, IProblemDetailsService problems, IEnumerable<IExceptionHandler> handlers, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context).ConfigureAwait(false);
            // A boundary forgotten open swallowed its saves: said now, while the client can still be told, not at the end of the scope.
            await ZeroxSessionScope.ThrowIfOpenAsync(context.RequestServices).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (IsClientGone(context))
        {
            LogClientGone();
        }
        catch (Exception failure)
        {
            if (!await IsHandledByTheApplicationAsync(context, failure).ConfigureAwait(false))
                await AnswerAsync(context, failure).ConfigureAwait(false);
        }
    }

    // Nobody is asked once the response has started: no answer can be written any more. A handler that fails is
    // an error of its own, logged; the request's exception then gets the library's answer.
    private async Task<bool> IsHandledByTheApplicationAsync(HttpContext context, Exception failure)
    {
        if (context.Response.HasStarted)
            return false;
        try
        {
            foreach (var handler in handlers)
                if (await handler.TryHandleAsync(context, failure, context.RequestAborted).ConfigureAwait(false))
                    return true;
            return false;
        }
        catch (OperationCanceledException) when (IsClientGone(context))
        {
            LogClientGone();
            return true;   // nobody waits for an answer
        }
        catch (Exception broken)
        {
            logger.LogError(broken, "The application's exception handler failed");
            return false;
        }
    }

    private Task AnswerAsync(HttpContext context, Exception failure)
    {
        switch (failure)
        {
            case StaleVersionException:
            case DbUpdateConcurrencyException conflict when OptimisticLockConflict.Is(conflict):
                logger.LogWarning(failure, "Optimistic lock conflict");
                return WriteAsync(context, StatusCodes.Status409Conflict, "The row was changed by another user.");
            case InvalidRequestException:
                return WriteAsync(context, StatusCodes.Status400BadRequest, failure.Message);
            default:
                logger.LogError(failure, "Unhandled exception");
                return WriteAsync(context, StatusCodes.Status500InternalServerError, "An unexpected error occurred.");
        }
    }

    private static bool IsClientGone(HttpContext context) => context.RequestAborted.IsCancellationRequested;

    private void LogClientGone() => logger.LogInformation("Request aborted by the client");

    // Written by the platform's ProblemDetails service with the HTTP JSON options (AddZeroxJson). After
    // the start of the response the status cannot change: the client gets a cut response, never a wrong one.
    private async Task WriteAsync(HttpContext context, int status, string detail)
    {
        if (context.Response.HasStarted)
        {
            context.Abort();
            return;
        }
        context.Response.StatusCode = status;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detail },
        }).ConfigureAwait(false);
    }
}
