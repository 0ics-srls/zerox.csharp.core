using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Zerox.Ef.Core;

namespace Zerox.Ef.Db;

/// <summary>
/// The port to a table, written once: it decides nothing and forwards to the context. An application derives it to
/// change an operation of an entity, overrides that operation alone, and registers the class as the
/// <see cref="IRepository{T}"/> of the entity: it is the one injected and the one <see cref="IRepositoryFactory"/>
/// gives. An override keeps what the contract promises.
/// </summary>
/// <typeparam name="T">The entity.</typeparam>
public class Repository<T> : IRepository<T> where T : class, IEntity
{
    /// <summary>
    /// The repository of the entity on the context of the scope.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context has no session rules (UseZeroxSession).</exception>
    public Repository(IDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        // Without the session nothing would swallow the saves inside a unit of work, silently.
        if (!DbContextOptionsBuilderExtensions.HasZeroxSession(db))
            throw new InvalidOperationException(
                "The context is not configured with UseZeroxSession(): the unit of work would not swallow the saves. " +
                "Register the context with AddZeroxDb, or build its options with UseZeroxSession().");
        Db = db;
    }

    /// <summary>
    /// The context of the scope, for the operations a derived repository changes.
    /// </summary>
    protected IDbContext Db { get; }

    /// <inheritdoc/>
    public virtual IQueryable<T> Query(bool tracked = false) => tracked ? Db.Set<T>() : Db.Set<T>().AsNoTracking();

    /// <inheritdoc/>
    public virtual IEnumerable<T> Local() => Db.Set<T>().Local;

    /// <inheritdoc/>
    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await Db.Set<T>().FindAsync([id], ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public virtual void Update(T entity, IReadOnlyCollection<string> fields)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(fields);
        var entry = Db.Set<T>().Attach(entity);
        foreach (var name in fields)
        {
            var property = entry.Metadata.FindProperty(name)
                ?? throw new ArgumentException($"{typeof(T).Name} has no property '{name}'.", nameof(fields));
            // The key identifies the row; what the database generates is the database's.
            if (!property.IsKey() && property.ValueGenerated == ValueGenerated.Never)
                entry.Property(name).IsModified = true;
        }
    }

    /// <inheritdoc/>
    public virtual bool TryDeleteById(int id, ulong? versionReadByClient)
    {
        var stub = Activator.CreateInstance<T>();
        stub.Id = id;
        if (RowVersion() is { } rowVersion)
        {
            if (versionReadByClient is not ulong version)
                throw new ArgumentException($"{typeof(T).Name} has a row version: give the version the client read.", nameof(versionReadByClient));
            if (!TryRowVersion(version, rowVersion.ClrType, out var value))
                return false;
            var property = rowVersion.PropertyInfo ?? throw new InvalidOperationException(
                $"{typeof(T).Name}.{rowVersion.Name} is a shadow row version: the version the client read is set on a property of the entity.");
            property.SetValue(stub, value);
        }
        Db.Set<T>().Remove(stub);
        return true;
    }

    /// <inheritdoc/>
    public virtual bool HasRowVersion => RowVersion() is not null;

    /// <inheritdoc/>
    public virtual async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Db.Set<T>().AddAsync(entity, ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public virtual Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default) =>
        Db.Set<T>().AddRangeAsync(entities, ct);

    /// <inheritdoc/>
    public virtual void Delete(T entity) => Db.Set<T>().Remove(entity);

    /// <inheritdoc/>
    public virtual void DeleteRange(IEnumerable<T> entities) => Db.Set<T>().RemoveRange(entities);

    /// <inheritdoc/>
    public virtual Task<int> SaveChangesAsync(CancellationToken ct = default) => Db.SaveChangesAsync(ct);

    /// <inheritdoc/>
    public virtual IUnitOfWork OpenUnitOfWork() => DbSession.Of(Db).OpenBoundary(Db);

    /// <inheritdoc/>
    public virtual async Task<IMassiveOpHandler<T>> OpenMassiveAsync(CancellationToken ct = default)
    {
        // A retrying provider refuses the first write inside a transaction opened outside its strategy: said here, at once.
        if (Db.Database.CreateExecutionStrategy().RetriesOnFailure)
            throw new InvalidOperationException("The provider retries failed commands, and refuses a transaction opened outside its execution strategy: use RunMassiveAsync.");
        return await DbSession.Of(Db).OpenMassiveAsync<T>(Db, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual Task<TResult> RunMassiveAsync<TResult>(Func<IMassiveOpHandler<T>, CancellationToken, Task<TResult>> work, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Db.Database.CreateExecutionStrategy().ExecuteAsync(
            async attempt =>
            {
                var massive = await DbSession.Of(Db).OpenMassiveAsync<T>(Db, attempt).ConfigureAwait(false);
                await using (massive.ConfigureAwait(false))
                {
                    var result = await work(massive, attempt).ConfigureAwait(false);
                    await massive.CommitAsync(attempt).ConfigureAwait(false);
                    return result;
                }
            },
            ct);
    }

    /// <inheritdoc/>
    public virtual void DetachAll()
    {
        foreach (var entry in Db.ChangeTracker.Entries<T>().ToList())
            entry.State = EntityState.Detached;
    }

    // A row version as EF defines it (IsRowVersion, [Timestamp]); IDbContext exposes no Model: the entity
    // type comes from the set.
    private IProperty? RowVersion() =>
        Db.Set<T>().EntityType.GetProperties()
            .SingleOrDefault(p => p.IsConcurrencyToken && p.ValueGenerated == ValueGenerated.OnAddOrUpdate);

    // A number from the client in the row version's own type (uint, ulong or long: ApplyOptimisticLock refuses
    // any other); one that does not fit was never a version of this row.
    private static bool TryRowVersion(ulong version, Type type, out object value)
    {
        value = version;
        if (type == typeof(uint))
        {
            if (version > uint.MaxValue)
                return false;
            value = (uint)version;
        }
        else if (type == typeof(long))
        {
            if (version > long.MaxValue)
                return false;
            value = (long)version;
        }
        return true;
    }
}
