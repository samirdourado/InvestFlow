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

    [HttpGet]
    public ActionResult<List<Asset>> GetAll() => Ok(_service.GetAll());

    [HttpGet("{ticker}")]
    public ActionResult<Asset> GetByTicker(string ticker)
    {
        var asset = _service.FindByTicker(ticker);
        if (asset is null) return NotFound();
        return Ok(asset);
    }
}