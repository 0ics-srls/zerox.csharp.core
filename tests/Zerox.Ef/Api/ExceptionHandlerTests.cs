using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zerox.Ef.Domain;

namespace Zerox.Ef.Api.Tests;

// An application answers an exception in its own way with the platform's IExceptionHandler: the error middleware asks
// the registered ones first, and answers what they leave.
public class ExceptionHandlerTests
{
    private const int RetryAfterSeconds = 30;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private class StorageBusyException() : Exception("The bucket does not answer.");

    private class StorageBusyHandler : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            if (exception is not StorageBusyException)
                return ValueTask.FromResult(false);
            httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            httpContext.Response.Headers.RetryAfter = $"{RetryAfterSeconds}";
            return ValueTask.FromResult(true);
        }
    }

    // Writes down its name and the exception it is asked about, then does what the test says.
    private class Asked(string name, ConcurrentQueue<string> log, Func<HttpContext, bool> handle) : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            log.Enqueue($"{name}: {exception.Message}");
            return ValueTask.FromResult(handle(httpContext));
        }
    }

    private static bool Leave(HttpContext context) => false;

    private static bool AnswerUnprocessable(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return true;
    }

    private static Task<TestHost> StartAsync(params IExceptionHandler[] handlers) => TestHost.StartAsync(Map, services =>
    {
        foreach (var handler in handlers)
            services.AddSingleton(handler);
    });

    private static void Map(WebApplication app)
    {
        app.MapGet("/busy", IResult () => throw new StorageBusyException());
        app.MapGet("/invalid", IResult () => throw new InvalidRequestException("wrong"));
        app.MapGet("/boom", IResult () => throw new InvalidOperationException("boom"));
        app.MapGet("/started", async (HttpContext context) =>
        {
            await context.Response.WriteAsync("partial");
            await context.Response.Body.FlushAsync();
            throw new InvalidOperationException("after the start");
        });
    }

    [Fact]
    public async Task Should_AnswerAsTheApplicationSays_WhenItsHandlerHandlesTheException()
    {
        await using var host = await TestHost.StartAsync(Map, services => services.AddExceptionHandler<StorageBusyHandler>());

        var response = await host.Client.GetAsync("/busy", Ct);

        (response.StatusCode, response.Headers.RetryAfter?.Delta).Should().Be((HttpStatusCode.ServiceUnavailable, TimeSpan.FromSeconds(RetryAfterSeconds)));
    }

    [Fact]
    public async Task Should_AnswerAsTheApplicationSays_WhenItsHandlerHandlesAnExceptionTheLibraryKnows()
    {
        await using var host = await StartAsync(new Asked("own", new(), AnswerUnprocessable));

        var response = await host.Client.GetAsync("/invalid", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Should_AnswerAsTheLibrary_WhenEveryHandlerLeavesTheException()
    {
        var log = new ConcurrentQueue<string>();
        await using var host = await StartAsync(new Asked("first", log, Leave), new Asked("second", log, Leave));

        var response = await host.Client.GetAsync("/boom", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        log.Should().Equal("first: boom", "second: boom");
    }

    [Fact]
    public async Task Should_NotAskTheNextHandler_WhenOneHandlesTheException()
    {
        var log = new ConcurrentQueue<string>();
        await using var host = await StartAsync(new Asked("first", log, AnswerUnprocessable), new Asked("second", log, Leave));

        await host.Client.GetAsync("/boom", Ct);

        log.Should().Equal("first: boom");
    }

    [Fact]
    public async Task Should_Answer500AndLogBothFailures_WhenAHandlerThrows()
    {
        await using var host = await StartAsync(new Asked("own", new(), _ => throw new InvalidOperationException("the handler is broken")));

        var response = await host.Client.GetAsync("/boom", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        host.Logs.Entries.Where(e => e.Level == LogLevel.Error).Select(e => e.Message)
            .Should().Equal("The application's exception handler failed", "Unhandled exception");
    }

    [Fact]
    public async Task Should_AskTheHandlersOnlyWhileAnAnswerCanBeWritten()
    {
        var log = new ConcurrentQueue<string>();
        await using var host = await StartAsync(new Asked("own", log, Leave));

        var started = () => host.Client.GetAsync("/started", Ct);
        await started.Should().ThrowAsync<HttpRequestException>();   // cut: the middleware is done with it
        await host.Client.GetAsync("/boom", Ct);

        log.Should().Equal("own: boom");
    }
}
