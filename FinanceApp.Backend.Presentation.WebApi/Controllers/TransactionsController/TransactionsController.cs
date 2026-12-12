using System.Security.Claims;
using System.Text.Json;
using Asp.Versioning;
using FinanceApp.Backend.Application.Abstraction.Clients;
using FinanceApp.Backend.Application.Abstraction.Repositories;
using FinanceApp.Backend.Application.Abstraction.Services;
using FinanceApp.Backend.Application.Dtos.AIAnalytics;
using FinanceApp.Backend.Application.Dtos.RabbitMQDtos;
using FinanceApp.Backend.Application.Dtos.TransactionDtos;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.CreateTransaction;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.DeleteTransaction;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.ImportPdf;
using FinanceApp.Backend.Application.TransactionApi.TransactionCommands.UpdateTransaction;
using FinanceApp.Backend.Application.TransactionApi.TransactionQueries.GetAllTransaction;
using FinanceApp.Backend.Application.TransactionApi.TransactionQueries.GetTransactionById;
using FinanceApp.Backend.Application.TransactionApi.TransactionQueries.GetTransactionCursorPage;
using FinanceApp.Backend.Application.TransactionApi.TransactionQueries.GetTransactionSum;
using FinanceApp.Backend.Domain.Entities;
using FinanceApp.Backend.Domain.Options;
using FinanceApp.Backend.Presentation.WebApi.Controllers.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FinanceApp.Backend.Presentation.WebApi.Controllers.TransactionsController;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[ApiController]
[Produces("application/json")]
public class TransactionsController : ControllerBase
{
  private readonly IMediator _mediator;
  private readonly IPdfImportStatusStore _importStatuses;
  private readonly IAIAnalyticsClient _aiAnalyticsClient;
  private readonly IPurchasePlanJobStore _purchasePlanJobs;
  private readonly IRabbitMqClient _rabbitMqClient;
  private readonly RabbitMqSettings _rabbitMqSettings;
  private readonly IUserRepository _users;
  private readonly IRepository<SavedPurchasePlan> _savedPurchasePlans;
  private readonly IUnitOfWork _unitOfWork;

  public TransactionsController(IMediator mediator, IPdfImportStatusStore importStatuses, IAIAnalyticsClient aiAnalyticsClient,
    IPurchasePlanJobStore purchasePlanJobs, IRabbitMqClient rabbitMqClient, IOptions<RabbitMqSettings> rabbitMqSettings,
    IUserRepository users, IRepository<SavedPurchasePlan> savedPurchasePlans, IUnitOfWork unitOfWork)
  {
    _mediator = mediator;
    _importStatuses = importStatuses;
    _aiAnalyticsClient = aiAnalyticsClient;
    _purchasePlanJobs = purchasePlanJobs;
    _rabbitMqClient = rabbitMqClient;
    _rabbitMqSettings = rabbitMqSettings.Value;
    _users = users;
    _savedPurchasePlans = savedPurchasePlans;
    _unitOfWork = unitOfWork;
  }

  [HttpPost("monthly-insights")]
  public async Task<ActionResult<MonthlyInsightsResponseDto>> GetMonthlyInsights(
    [FromBody] MonthlyInsightsRequestDto request,
    CancellationToken cancellationToken)
  {
    var authorization = Request.Headers["Authorization"].ToString();
    var accessToken = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
      ? authorization[7..].Trim()
      : Request.Cookies["Token"];

    if (string.IsNullOrWhiteSpace(accessToken))
    {
      return Unauthorized();
    }

    try
    {
      var response = await _aiAnalyticsClient.GenerateMonthlyInsightsAsync(request, accessToken, cancellationToken);
      return Ok(response);
    }
    catch (HttpRequestException)
    {
      return StatusCode(StatusCodes.Status502BadGateway, new { message = "Monthly AI insights are temporarily unavailable." });
    }
  }

  [HttpPost("purchase-plan")]
  public async Task<IActionResult> GetPurchasePlan([FromBody] PurchasePlanRequestDto request,
    CancellationToken cancellationToken)
  {
    var currency = request.Currency?.ToUpperInvariant();
    if (string.IsNullOrWhiteSpace(request.Item) || request.Item.Length > 120 ||
        request.Price is <= 0 or > 999999999999.99m ||
        request.PurchaseDate < DateOnly.FromDateTime(DateTime.UtcNow) ||
        currency is not ("EUR" or "USD" or "GBP" or "HUF"))
    {
      return BadRequest(new { message = "Enter a valid item, price, currency, and future date." });
    }

    if (request.MinimumBalance is < 0 or > 999999999999.99m ||
        decimal.Round(request.MinimumBalance, 2) != request.MinimumBalance)
    {
      return BadRequest(new { message = "Enter a valid minimum balance in your account currency." });
    }

    var authorization = Request.Headers["Authorization"].ToString();
    var accessToken = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
      ? authorization[7..].Trim() : Request.Cookies["Token"];
    if (string.IsNullOrWhiteSpace(accessToken))
    {
      return Unauthorized();
    }

    var ownerEmail = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (string.IsNullOrWhiteSpace(ownerEmail))
    {
      return Unauthorized();
    }

    var correlationId = Guid.NewGuid();
    var normalizedRequest = request with { Currency = currency };
    await _purchasePlanJobs.CreateAsync(ownerEmail, correlationId, normalizedRequest, accessToken, cancellationToken);
    try
    {
      var queueMessage = new PurchasePlanQueueMessageDto(correlationId, ownerEmail);
      await _rabbitMqClient.PublishToQueueAsync(_rabbitMqSettings.PurchasePlanRequestQueue,
        JsonSerializer.Serialize(queueMessage), cancellationToken);
      return Accepted(new { correlationId });
    }
    catch (Exception)
    {
      await _purchasePlanJobs.SetStatusAsync(ownerEmail, correlationId, "failed",
        error: "Purchase planning could not be queued. Please try again.", clearSensitiveData: true, cancellationToken: cancellationToken);
      return StatusCode(StatusCodes.Status503ServiceUnavailable,
        new { message = "Purchase planning is temporarily unavailable." });
    }
  }

  [HttpGet("purchase-plan/{correlationId:guid}")]
  [ProducesResponseType(typeof(PurchasePlanJobStatusDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public async Task<ActionResult<PurchasePlanJobStatusDto>> GetPurchasePlanStatus(
    [FromRoute] Guid correlationId, CancellationToken cancellationToken)
  {
    var ownerEmail = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (string.IsNullOrWhiteSpace(ownerEmail))
    {
      return Unauthorized();
    }

    var job = await _purchasePlanJobs.GetAsync(ownerEmail, correlationId, cancellationToken);
    if (job is null)
    {
      return NotFound();
    }
    return Ok(new PurchasePlanJobStatusDto(job.CorrelationId, job.Status, job.Result, job.Error, job.UpdatedAt));
  }

  [HttpGet("purchase-plan/saved")]
  [ProducesResponseType(typeof(List<SavedPurchasePlanDto>), StatusCodes.Status200OK)]
  public async Task<ActionResult<List<SavedPurchasePlanDto>>> GetSavedPurchasePlans(CancellationToken cancellationToken)
  {
    var user = await GetCurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var plans = await _savedPurchasePlans.GetAllAsync(plan => plan.UserId == user.Id, noTracking: true,
      cancellationToken);
    return Ok(plans.OrderByDescending(plan => plan.Created)
      .Select(plan => new SavedPurchasePlanDto(
        plan.Id,
        plan.SourceCorrelationId,
        plan.PlanJson,
        plan.Created)).ToList());
  }

  [HttpPost("purchase-plan/{correlationId:guid}/save")]
  [ProducesResponseType(typeof(SavedPurchasePlanDto), StatusCodes.Status201Created)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status409Conflict)]
  public async Task<ActionResult<SavedPurchasePlanDto>> SavePurchasePlan(
    [FromRoute] Guid correlationId, CancellationToken cancellationToken)
  {
    var user = await GetCurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var ownerEmail = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    var job = await _purchasePlanJobs.GetAsync(ownerEmail, correlationId, cancellationToken);
    if (job is null)
    {
      return NotFound();
    }

    if (!string.Equals(job.Status, "completed", StringComparison.OrdinalIgnoreCase) ||
        string.IsNullOrWhiteSpace(job.Result))
    {
      return Conflict(new { message = "Only completed purchase plans can be saved." });
    }

    var existing = await _savedPurchasePlans.GetSingleOrDefaultAsync(
      plan => plan.UserId == user.Id && plan.SourceCorrelationId == correlationId,
      cancellationToken: cancellationToken);
    if (existing is not null)
    {
      return Ok(new SavedPurchasePlanDto(
        existing.Id,
        existing.SourceCorrelationId,
        existing.PlanJson,
        existing.Created));
    }

    var savedPlan = new SavedPurchasePlan(user.Id, correlationId, job.Result);
    await _savedPurchasePlans.CreateAsync(savedPlan, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    var response = new SavedPurchasePlanDto(
      savedPlan.Id,
      savedPlan.SourceCorrelationId,
      savedPlan.PlanJson,
      savedPlan.Created);
    return StatusCode(StatusCodes.Status201Created, response);
  }

  [HttpDelete("purchase-plan/saved/{id:guid}")]
  [ProducesResponseType(StatusCodes.Status204NoContent)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public async Task<IActionResult> DeleteSavedPurchasePlan([FromRoute] Guid id,
    CancellationToken cancellationToken)
  {
    var user = await GetCurrentUserAsync(cancellationToken);
    if (user is null)
    {
      return Unauthorized();
    }

    var savedPlan = await _savedPurchasePlans.GetSingleOrDefaultAsync(
      plan => plan.Id == id && plan.UserId == user.Id, cancellationToken: cancellationToken);
    if (savedPlan is null)
    {
      return NotFound();
    }

    _savedPurchasePlans.Delete(savedPlan);
    await _unitOfWork.SaveChangesAsync(cancellationToken);
    return NoContent();
  }

  private Task<User?> GetCurrentUserAsync(CancellationToken cancellationToken)
  {
    var ownerEmail = User.FindFirstValue(ClaimTypes.NameIdentifier);
    return string.IsNullOrWhiteSpace(ownerEmail)
      ? Task.FromResult<User?>(null)
      : _users.GetUserByEmailAsync(ownerEmail, noTracking: true, cancellationToken: cancellationToken);
  }

  [HttpGet("summary")]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(List<GetTransactionDto>), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<List<GetTransactionDto>>> GetTransactionsSummary(CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new GetTransactionSumQuery(cancellationToken));
    return this.GetResult(result);
  }

  [HttpGet]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(List<GetTransactionDto>), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<List<GetTransactionDto>>> GetTransactions(CancellationToken cancellationToken, TransactionFilter? transactionFilter = null)
  {
    var result = await _mediator.Send(new GetAllTransactionQuery(cancellationToken, transactionFilter));
    return this.GetResult(result);
  }

  [HttpGet("page")]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(TransactionCursorPageDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<TransactionCursorPageDto>> GetTransactionsPage(
    CancellationToken cancellationToken,
    [FromQuery] int pageSize = 50,
    [FromQuery] string? cursor = null,
    [FromQuery] TransactionFilter? transactionFilter = null)
  {
    var result = await _mediator.Send(new GetTransactionCursorPageQuery(pageSize, cursor, transactionFilter, cancellationToken));
    return this.GetResult(result);
  }

  [HttpGet("{id}")]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(GetTransactionDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<GetTransactionDto>> GetTransactions([FromRoute] Guid id, CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new GetTransactionByIdQuery(id, cancellationToken));
    return this.GetResult(result);
  }

  [HttpPost]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(GetTransactionDto), StatusCodes.Status201Created)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<GetTransactionDto>> CreateTransaction([FromBody] CreateTransactionDto createTransactionDto, CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new CreateTransactionCommand(createTransactionDto, cancellationToken));
    return this.GetResult(result, StatusCodes.Status201Created);
  }

  [HttpPut("{id}")]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(typeof(GetTransactionDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult<GetTransactionDto>> UpdateTransaction([FromRoute] Guid id, [FromBody] UpdateTransactionDto updateTransactionDto, CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new UpdateTransactionCommand(id, updateTransactionDto, cancellationToken));
    return this.GetResult(result);
  }

  [HttpDelete("{id}")]
  [Produces("application/json")]
  [Consumes("application/json")]
  [ProducesResponseType(StatusCodes.Status204NoContent)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<ActionResult> DeleteTransaction([FromRoute] Guid id, CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new DeleteTransactionCommand(id, cancellationToken));
    return this.GetResult(result, StatusCodes.Status204NoContent);
  }

  [HttpPost("import")]
  [Produces("application/json")]
  [Consumes("multipart/form-data")]
  [ProducesResponseType(StatusCodes.Status202Accepted)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status500InternalServerError)]
  public async Task<IActionResult> ImportTransactions([FromForm] UploadPdfFileDto uploadPdfFileDto, CancellationToken cancellationToken)
  {
    var result = await _mediator.Send(new ImportPdfCommand(uploadPdfFileDto), cancellationToken);
    return this.GetResult(result, StatusCodes.Status202Accepted);
  }

  [HttpGet("import/{correlationId:guid}/status")]
  [ProducesResponseType(typeof(PdfImportStatusDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public async Task<ActionResult<PdfImportStatusDto>> GetPdfImportStatus(
    [FromRoute] Guid correlationId, CancellationToken cancellationToken)
  {
    var ownerEmail = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (string.IsNullOrWhiteSpace(ownerEmail))
    {
      return Unauthorized();
    }

    var status = await _importStatuses.GetAsync(ownerEmail, correlationId, cancellationToken);
    return status is null ? NotFound() : Ok(status);
  }
}
