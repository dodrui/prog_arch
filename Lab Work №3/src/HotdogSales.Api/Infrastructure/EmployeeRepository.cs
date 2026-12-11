using HotdogSales.Application;
using Microsoft.EntityFrameworkCore;

namespace HotdogSales.Infrastructure;

public sealed class EmployeeRepository(SalesDbContext db) : IOperatorAssignmentReader, IEmployeeLoginReader
{
    public Task<bool> IsAssignedAsync(Guid employeeId, Guid kioskId, CancellationToken ct) =>
        db.OperatorKiosks.AsNoTracking().AnyAsync(x => x.EmployeeId == employeeId && x.KioskId == kioskId, ct);

    public Task<LoginEmployee?> FindByLoginAsync(string login, CancellationToken ct) =>
        db.Employees.AsNoTracking().Where(x => x.Login == login)
            .Select(x => new LoginEmployee(x.Id, x.Login, x.PasswordHash, x.Role)).SingleOrDefaultAsync(ct);
}
