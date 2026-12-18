using Microsoft.AspNetCore.Mvc;
using Uplift.API.DTOs;
using Uplift.API.Services;

namespace Uplift.API.Controllers;

[ApiController]
[Route("api/debts")]
public class DebtsController(DebtService service) : ControllerBase
{
    [HttpGet]
    public Task<IEnumerable<DebtResponse>> ListAsync(CancellationToken token) =>
        service.ListAsync(token);

    [HttpGet("{id}", Name = "GetDebt")]
    public async Task<ActionResult<DebtResponse>> GetAsync(Guid id, CancellationToken token) =>
        await service.GetAsync(id, token) is { } debt ? Ok(debt) : NotFound();

    [HttpPost]
    public async Task<IActionResult> CreateAsync(DebtRequest request, CancellationToken token)
    {
        var debt = await service.CreateAsync(request, token);
        return CreatedAtRoute("GetDebt", new { debt.Id }, debt);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateAsync(Guid id, DebtRequest request, CancellationToken token) =>
        await service.UpdateAsync(id, request, token) ? NoContent() : NotFound();

    [HttpPut("{id}/creditor")]
    public async Task<IActionResult> RenameAsync(
        Guid id, CreditorNameRequest request, CancellationToken token) =>
        await service.RenameAsync(id, request, token) ? NoContent() : NotFound();

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken token) =>
        await service.DeleteAsync(id, token) ? NoContent() : NotFound();
}
