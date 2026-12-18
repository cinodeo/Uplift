using Microsoft.AspNetCore.Mvc;
using Uplift.API.DTOs;
using Uplift.API.Services;

namespace Uplift.API.Controllers;

[ApiController]
[Route("api/debts/{debtId}/payments")]
public class PaymentsController(PaymentService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaymentSummary>> GetAsync(Guid debtId, CancellationToken token) =>
        await service.GetAsync(debtId, token) is { } summary ? Ok(summary) : NotFound();

    [HttpPost]
    public async Task<ActionResult<PaymentSummary>> RecordAsync(
        Guid debtId, PaymentRequest request, CancellationToken token)
    {
        var result = await service.RecordAsync(debtId, request, token);
        if (result.DuplicateSequence is int sequence)
            return Problem(statusCode: 409, detail: result.Conflict,
                extensions: new Dictionary<string, object?> { ["duplicateSequence"] = sequence });
        if (result.Conflict != null) return Problem(statusCode: 409, detail: result.Conflict);
        return result.Summary is null ? NotFound() : Ok(result.Summary);
    }
}
