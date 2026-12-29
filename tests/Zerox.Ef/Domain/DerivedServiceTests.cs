using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zerox.Ef.Core;

namespace Zerox.Ef.Domain.Tests;

// What an entity's service says of its own: the fields an update writes, the outcome of a failure it knows.
public class DerivedServiceTests : IAsyncLifetime
{
    private const string NoSuchBox = "The box does not exist.";
    private const int StoredQuantity = 5;

    private TestDb? _database;
    private int _boxId;
    private int _itemId;

    private TestDb Db => _database ?? throw new InvalidOperationException("InitializeAsync has not run.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDb.CreateAsync();
        await using var seed = Db.NewContext();
        var item = new Item { Name = "pen", Quantity = StoredQuantity, Box = new Box { Label = "box", Opened = new DateOnly(2026, 1, 1) } };
        seed.Items.Add(item);
        await seed.SaveChangesAsync(Ct);
        (_itemId, _boxId) = (item.Id, item.BoxId);
    }

    public async ValueTask DisposeAsync() => await Db.DisposeAsync();

    // Only the name of an item changes after its creation.
    public class RenamedOnly(IRepository<Item> repository) : EntityService<Item>(repository)
    {
        protected override IReadOnlyCollection<string> EditableFields => [nameof(Item.Name)];
    }

    // An item refused by the database is one put in a box that does not exist.
    public class BoxedItems(IRepository<Item> repository) : EntityService<Item>(repository)
    {
        protected override OpResult<TResult> OutcomeOf<TResult>(Exception failure) =>
            failure is DbUpdateException and not DbUpdateConcurrencyException ? OpResult.Conflict<TResult>(NoSuchBox) : base.OutcomeOf<TResult>(failure);

        public Task<OpResult<Item>> FailAsync(Exception failure, CancellationToken ct) => RunAsync(_ => Task.FromException<OpResult<Item>>(failure), ct);
    }

    private static BoxedItems BoxedItemsOf(AsyncServiceScope scope) => new(scope.ServiceProvider.GetRequiredService<IRepository<Item>>());

    [Fact]
    public async Task Should_WriteOnlyTheNamedFields_WhenTheServiceNarrowsTheEditableFields()
    {
        await using var scope = Db.NewScope();
        var service = new RenamedOnly(scope.ServiceProvider.GetRequiredService<IRepository<Item>>());

        var result = await service.UpdateAsync(new Item { Id = _itemId, Name = "pencil", Quantity = 99, BoxId = _boxId }, Ct);

        result.Status.Should().Be(OpStatus.Ok);
        await using var check = Db.NewContext();
        var stored = await check.Items.AsNoTracking().SingleAsync(i => i.Id == _itemId, Ct);
        (stored.Name, stored.Quantity).Should().Be(("pencil", StoredQuantity));
    }

    [Fact]
    public async Task Should_AnswerItsOwnStatus_WhenTheServiceTranslatesAFailedSave()
    {
        await using var scope = Db.NewScope();

        var result = await BoxedItemsOf(scope).CreateAsync(new Item { Name = "ink", BoxId = _boxId + 1 }, Ct);

        (result.Status, result.Reason).Should().Be((OpStatus.Conflict, NoSuchBox));
    }

    [Fact]
    public async Task Should_KeepTheBaseTranslation_WhenTheServiceTranslatesOnlyItsOwnFailure()
    {
        await using var scope = Db.NewScope();

        var result = await BoxedItemsOf(scope).FailAsync(new InvalidRequestException("The field 'Nope' does not exist."), Ct);

        (result.Status, result.Reason).Should().Be((OpStatus.Invalid, "The field 'Nope' does not exist."));
    }

    [Fact]
    public async Task Should_AnswerFaultedWithTheException_WhenTheServiceLeavesTheFailureToTheBase()
    {
        await using var scope = Db.NewScope();
        var failure = new InvalidOperationException("boom");

        var result = await BoxedItemsOf(scope).FailAsync(failure, Ct);

        result.Status.Should().Be(OpStatus.Faulted);
        result.Exception.Should().BeSameAs(failure);
    }
}
