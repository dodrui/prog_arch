using System.Security.Claims;
using HotdogSales.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HotdogSales.Api;

[ApiController]
[Route("api/session")]
public sealed class SessionController(IEmployeeLoginReader employees) : ControllerBase
{
    public sealed record LoginRequest(string Login, string Password);

    [HttpPost]
    public async Task<IActionResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var employee = await employees.FindByLoginAsync(request.Login, ct);
        if (employee is null || new PasswordHasher<LoginEmployee>().VerifyHashedPassword(
            employee, employee.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized();
        var identity = new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, employee.Id.ToString()),
            new(ClaimTypes.Name, employee.Login),
            new(ClaimTypes.Role, employee.Role)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
        return Ok(new { employee.Id, employee.Login, employee.Role });
    }
}
