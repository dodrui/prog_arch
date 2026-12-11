using HotdogSales.Application;

namespace HotdogSales.Infrastructure;

public sealed class AccessControl(IOperatorAssignmentReader assignments) : IOperatorAccess
{
    public Task<bool> CanSellAsync(Guid employeeId, Guid kioskId, CancellationToken ct) =>
        assignments.IsAssignedAsync(employeeId, kioskId, ct);
}
