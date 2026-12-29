using Microsoft.Extensions.DependencyInjection;
using Zerox.Ef.Core;

namespace Zerox.Ef.Db;

// The repository registered for the entity, so an application's own is given here too. It receives the provider of its
// scope, the one class of the library that does: the entity is known only when it is asked. The repositories of a scope
// work on the SAME context: what one does, the other sees.
internal class RepositoryFactory(IServiceProvider scope) : IRepositoryFactory
{
    public IRepository<T> For<T>() where T : class, IEntity => scope.GetRequiredService<IRepository<T>>();
}
