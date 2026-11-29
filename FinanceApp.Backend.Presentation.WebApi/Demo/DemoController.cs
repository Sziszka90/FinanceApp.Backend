using System.Data;
using Asp.Versioning;
using FinanceApp.Backend.Application.AuthApi.AuthCommands.SetToken;
using FinanceApp.Backend.Application.Services;
using FinanceApp.Backend.Domain.Enums;
using FinanceApp.Backend.Infrastructure.EntityFramework.Context;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Backend.Presentation.WebApi.Demo;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/demo")]
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DemoController(FinanceAppDbContext db, ITokenService tokens, IMediator mediator) : ControllerBase
{
  [HttpPost("login")]
  public async Task<IActionResult> Login(CancellationToken cancellationToken)
  {
    // Reset from canonical demo data before every sign-in. Serialize concurrent resets.
    var executionStrategy = db.Database.CreateExecutionStrategy();
    await executionStrategy.ExecuteAsync(async () =>
    {
      await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
      await DemoData.SeedAsync(db, cancellationToken);
      await transaction.CommitAsync(cancellationToken);
    });

    var token = await tokens.GenerateTokenAsync(DemoData.EMAIL, TokenType.Login);
    if (!token.IsSuccess)
    {
      return StatusCode(503, new { message = "Demo sign-in is unavailable." });
    }

    var refresh = await tokens.GenerateRefreshTokenAsync(DemoData.EMAIL);
    if (!refresh.IsSuccess)
    {
      return StatusCode(503, new { message = "Demo sign-in is unavailable." });
    }

    await mediator.Send(new SetTokenCommand(token.Data!, refresh.Data!, cancellationToken), cancellationToken);
    return Ok(new { userName = "FinanceApp Demo", isDemo = true });
  }

}
