using InvestFlow.Models;

namespace InvestFlow.Services;

public class AssetService : IAssetService
{
    private static readonly List<Asset> _assets =
    [
        new("MXRF11", "Maxi Renda FII", "REIT", 9.85m),
        new("HGLG11", "CSHG Logística FII", "REIT", 158.40m),
        new("PETR4", "Petrobras PN", "Stock", 37.20m),
        new("ITSA4", "Itausa PN", "Stock", 10.95m),
    ];

    public List<Asset> GetAll() => _assets;

    public Asset? FindByTicker(string ticker) =>    
        _assets.FirstOrDefault(a =>
            string.Equals(a.Ticker, ticker, StringComparison.OrdinalIgnoreCase));
    
}