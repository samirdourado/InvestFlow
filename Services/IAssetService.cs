using InvestFlow.Models;

namespace InvestFlow.Services;

public interface IAssetService
{
    List<Asset> GetAll();
    Asset? FindByTicker(string ticker);    
}