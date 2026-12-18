using Microsoft.AspNetCore.Mvc;
using Uplift.API.DTOs;
using Uplift.API.Services;

namespace Uplift.API.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(DashboardService service, PathService path) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<DashboardResponse> GetAsync(CancellationToken token) => service.GetAsync(token);

    [HttpPut("path")]
    public async Task<IActionResult> SavePathAsync(PriorityRequest request, CancellationToken token) =>
        await path.SaveAsync(request, token) ? NoContent() :
            Problem(statusCode: 409, detail: "The repayment order changed. Refresh before saving.");
}
