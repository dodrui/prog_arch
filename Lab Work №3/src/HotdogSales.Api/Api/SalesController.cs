using System.Security.Claims;
using HotdogSales.Application;
using HotdogSales.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotdogSales.Api;

[ApiController]
[Route("api/sales")]
[Authorize(Roles = "Operator")]
public sealed class SalesController(SalesService sales, IOperatorAccess access) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SaleReceipt>> RegisterAsync(RegisterSaleCommand command, CancellationToken ct)
    {
        var operatorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await access.CanSellAsync(operatorId, command.KioskId, ct))
            return Forbid();
        try
        {
            var result = await sales.RegisterAsync(command, operatorId, ct);
            return StatusCode(result.IsNew ? 201 : 200, result.Receipt);
        }
        catch (SaleValidationException ex)
        {
            return Problem(statusCode: 400, title: "Продажа не зарегистрирована", detail: ex.Message);
        }
        catch (IdempotencyConflictException ex)
        {
            return Problem(statusCode: 409, title: "Конфликт ID операции", detail: ex.Message);
        }
    }
}
