using InvestFlow.Models;

namespace InvestFlow.Services;

public interface IAssetService
{
    Task<List<Asset>> GetAllAsync();
    Task<Asset?> FindByTickerAsync(string ticker);
}