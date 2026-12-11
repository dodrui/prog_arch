using HotdogSales.Domain;

namespace HotdogSales.Application;

public interface ICatalogReader
{
    Task<CatalogSnapshot?> ReadAsync(Guid versionId, CancellationToken ct);
}

public interface ISaleRepository
{
    Task<StoredSale?> FindAsync(Guid operationId, CancellationToken ct);
    Task<RegistrationResultWithHash> InsertIfAbsentAsync(StoredSale sale, CancellationToken ct);
}

public sealed record RegistrationResultWithHash(StoredSale Sale, bool IsNew);

public interface IOperatorAssignmentReader
{
    Task<bool> IsAssignedAsync(Guid employeeId, Guid kioskId, CancellationToken ct);
}

public sealed record LoginEmployee(Guid Id, string Login, string PasswordHash, string Role);

public interface IEmployeeLoginReader
{
    Task<LoginEmployee?> FindByLoginAsync(string login, CancellationToken ct);
}

public interface IOperatorAccess
{
    Task<bool> CanSellAsync(Guid employeeId, Guid kioskId, CancellationToken ct);
}
