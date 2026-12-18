using Microsoft.AspNetCore.Mvc;
using Uplift.API.DTOs;
using Uplift.API.Services;

namespace Uplift.API.Controllers;

[ApiController]
[Route("api/garden")]
public class GardenController(GardenShop shop) : ControllerBase
{
    [HttpPut("items/{code}")]
    public async Task<IActionResult> UpdateAsync(string code, ShopRequest request, CancellationToken token) =>
        await shop.UpdateAsync(code, request.Action, token) switch
        {
            ShopResult.Success => NoContent(),
            ShopResult.UnknownItem => NotFound(),
            ShopResult.NotOwned => Problem(statusCode: 409, detail: "This accessory is not in your collection."),
            _ => Problem(statusCode: 409, detail: "You have insufficient garden coins for this accessory.")
        };
}
