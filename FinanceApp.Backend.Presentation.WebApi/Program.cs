using FinanceApp.Backend.Application;
using FinanceApp.Backend.Application.Hubs;
using FinanceApp.Backend.Infrastructure;
using FinanceApp.Backend.Infrastructure.EntityFramework.Context;
using FinanceApp.Backend.Presentation.WebApi.Demo;
using FinanceApp.Backend.Presentation.WebApi.Extensions;
using FinanceApp.Backend.Presentation.WebApi.HealthChecks;
using FinanceApp.Backend.Presentation.WebApi.Mcp;
using FinanceApp.Backend.Presentation.WebApi.Middlewares;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.SetupApi(builder.Configuration);
builder.AddSwagger();

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<FinanceMcpTools>();

if (builder.Environment.IsTesting())
{
  builder.Services.AddInfrastructureTesting();
}
else
{
  builder.Services.AddInfrastructure(builder.Configuration);
}

builder.Services.AddLogging(config =>
                            {
                              config.AddSimpleConsole(options =>
                                                      {
                                                        options.IncludeScopes = false;
                                                        options.SingleLine = true;
                                                        options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
                                                      });
                              config.AddDebug();
                            });

// Add OpenTelemetry AFTER logging is configured
builder.AddOpenTelemetryConfiguration();


var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
  var dbContext = scope.ServiceProvider.GetRequiredService<FinanceAppDbContext>();
  var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

  if (app.Environment.IsTesting())
  {
    await dbContext.Database.EnsureCreatedAsync();
  }
  else
  {
    logger.LogInformation("Applying pending database migrations...");
    await dbContext.Database.MigrateAsync();
    logger.LogInformation("Database migrations applied successfully.");
  }
  await DemoData.SeedAsync(dbContext);
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseApi(builder.Configuration);
app.UseSwaggerConfiguration();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
  Predicate = check => check.Tags.Contains("liveness")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
  Predicate = check => check.Tags.Contains("readiness")
});

app.MapHealthChecks("/health/startup", new HealthCheckOptions
{
  Predicate = check => check.Tags.Contains("startup")
});

app.MapPost("/api/v{version:apiVersion}/wakeup", async (IServiceProvider services) =>
{
  using var scope = services.CreateScope();
  var serviceWakeup = scope.ServiceProvider.GetRequiredService<ServiceWakeup>();
  var result = await serviceWakeup.WakeupAsync();
  if (result)
  {
    return Results.Ok("Services are awake");
  }
  return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapHub<NotificationHub>("/notificationHub")
   .RequireAuthorization()
   .RequireCors("AllowAllOrigins");

app.MapMcp("/api/v1/mcp")
   .RequireAuthorization();

app.Run();

public partial class Program { }
