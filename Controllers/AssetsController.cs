using InvestFlow.Models;
using InvestFlow.Services;
using Microsoft.AspNetCore.Mvc;

namespace InvestFlow.Controllers;
[ApiController]
[Route("assets")]
public class AssetsController : ControllerBase
{
    private readonly IAssetService _service;

    public AssetsController(IAssetService service) => _service = service;

       // GET /assets
    [HttpGet]
    public async Task<ActionResult<List<Asset>>> GetAll() =>
        Ok(await _service.GetAllAsync());

    // GET /assets/MXRF11
    [HttpGet("{ticker}")]
    public async Task<ActionResult<Asset>> GetByTicker(string ticker)
    {
        var asset = await _service.FindByTickerAsync(ticker);
        if (asset is null) return NotFound();
        return Ok(asset);
    }
}