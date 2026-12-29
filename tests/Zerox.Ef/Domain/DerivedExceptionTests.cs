using Microsoft.Extensions.DependencyInjection;
using Zerox.Ef.Core;

namespace Zerox.Ef.Domain.Tests;

// A refusal of the application is a refusal of the library: it needs no catch of its own.
public class DerivedExceptionTests : IAsyncLifetime
{
    private TestDb? _database;

    private TestDb Db => _database ?? throw new InvalidOperationException("InitializeAsync has not run.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await TestDb.CreateAsync();

    public async ValueTask DisposeAsync() => await Db.DisposeAsync();

    private class ClosedPeriodException(string period) : InvalidRequestException($"The period {period} is closed.");

    private class ItemService(IRepository<Item> repository) : EntityService<Item>(repository)
    {
        public Task<OpResult<Item>> PostAsync(string period, CancellationToken ct) =>
            RunAsync<Item>(_ => throw new ClosedPeriodException(period), ct);
    }

    [Fact]
    public async Task Should_AnswerInvalidWithTheReason_WhenTheOperationThrowsADerivedInvalidRequest()
    {
        await using var scope = Db.NewScope();
        var service = new ItemService(scope.ServiceProvider.GetRequiredService<IRepository<Item>>());

        var result = await service.PostAsync("2026-11", Ct);

        (result.Status, result.Reason).Should().Be((OpStatus.Invalid, "The period 2026-11 is closed."));
    }
}
