using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zerox.Ef.Core;

namespace Zerox.Ef.Db.Tests;

// The repository of one entity that changes one operation: the application writes that one and nothing else.
public class StockedItems(IDbContext db) : Repository<Item>(db)
{
    public override IQueryable<Item> Query(bool tracked = false) => base.Query(tracked).Where(i => i.Quantity > 0);

    public override Task AddAsync(Item entity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.Name = entity.Name.Trim();
        return base.AddAsync(entity, ct);
    }
}

// The application's own repository of every entity.
public class AppRepository<T>(IDbContext db) : Repository<T>(db) where T : class, IEntity;

// A repository the application registers is the one everybody gets: by injection and from the factory.
public class DerivedRepositoryTests : IAsyncLifetime
{
    private TestDb? _database;

    private TestDb Db => _database ?? throw new InvalidOperationException("InitializeAsync has not run.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Two items: "pen" in stock, "ink" out of stock.
    public async ValueTask InitializeAsync()
    {
        _database = await TestDb.CreateAsync();
        await using var seed = Db.NewContext();
        seed.Items.AddRange(new Item { Name = "pen", Quantity = 5 }, new Item { Name = "ink", Quantity = 0 });
        await seed.SaveChangesAsync(Ct);
    }

    public async ValueTask DisposeAsync() => await Db.DisposeAsync();

    private IServiceCollection Library(IServiceCollection services) => services.AddZeroxDb<TestDbContext>(o => Db.Use(o));

    private ServiceProvider WithStockedItems() =>
        Library(new ServiceCollection()).AddScoped<IRepository<Item>, StockedItems>().BuildServiceProvider();

    [Fact]
    public async Task Should_ReadThroughTheDerivedRepository_WhenItIsRegisteredForOneEntity()
    {
        await using var provider = WithStockedItems();
        await using var scope = provider.CreateAsyncScope();

        var names = await scope.ServiceProvider.GetRequiredService<IRepository<Item>>().Query().Select(i => i.Name).ToListAsync(Ct);

        names.Should().Equal("pen");
    }

    [Fact]
    public async Task Should_LeaveTheOtherEntitiesOnTheLibrarysRepository_WhenOneIsDerived()
    {
        await using var provider = WithStockedItems();
        await using var scope = provider.CreateAsyncScope();

        var boxes = scope.ServiceProvider.GetRequiredService<IRepository<Box>>();

        boxes.Should().BeOfType<Repository<Box>>();
    }

    [Fact]
    public async Task Should_GiveTheDerivedRepository_WhenTheFactoryIsAskedForItsEntity()
    {
        await using var provider = WithStockedItems();
        await using var scope = provider.CreateAsyncScope();

        var items = scope.ServiceProvider.GetRequiredService<IRepositoryFactory>().For<Item>();

        items.Should().BeOfType<StockedItems>().And.BeSameAs(scope.ServiceProvider.GetRequiredService<IRepository<Item>>());
    }

    [Fact]
    public async Task Should_UseTheDerivedRepositoryForEveryEntity_WhenItIsRegisteredBeforeAddZeroxDb()
    {
        await using var provider = Library(new ServiceCollection().AddScoped(typeof(IRepository<>), typeof(AppRepository<>))).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var boxes = scope.ServiceProvider.GetRequiredService<IRepository<Box>>();

        boxes.Should().BeOfType<AppRepository<Box>>();
    }

    [Fact]
    public async Task Should_UseTheDerivedRepositoryForEveryEntity_WhenItIsRegisteredAfterAddZeroxDb()
    {
        await using var provider = Library(new ServiceCollection()).AddScoped(typeof(IRepository<>), typeof(AppRepository<>)).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var boxes = scope.ServiceProvider.GetRequiredService<IRepository<Box>>();

        boxes.Should().BeOfType<AppRepository<Box>>();
    }

    [Fact]
    public async Task Should_WriteOnlyOnApply_WhenTheDerivedRepositorySavesInsideAUnitOfWork()
    {
        await using var provider = WithStockedItems();
        await using var scope = provider.CreateAsyncScope();
        var items = scope.ServiceProvider.GetRequiredService<IRepository<Item>>();

        await using var work = items.OpenUnitOfWork();
        await items.AddAsync(new Item { Name = " cap ", Quantity = 1 }, Ct);
        var swallowed = (Saved: await items.SaveChangesAsync(Ct), Stored: await StoredAsync("cap"));
        var written = (Saved: await work.ApplyAsync(Ct), Stored: await StoredAsync("cap"));

        (swallowed, written).Should().Be(((0, 0), (1, 1)));
    }

    // How many rows with that name the database holds, read by a context of its own.
    private async Task<int> StoredAsync(string name)
    {
        await using var check = Db.NewContext();
        return await check.Items.CountAsync(i => i.Name == name, Ct);
    }
}
