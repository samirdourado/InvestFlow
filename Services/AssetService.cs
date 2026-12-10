using InvestFlow.Data;
using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace InvestFlow.Services;

public class AssetService : IAssetService
{
    private readonly AppDbContext _context;

    // O DbContext também chega por injeção de dependência
    public AssetService(AppDbContext context) => _context = context;

    public Task<List<Asset>> GetAllAsync() =>
        _context.Assets
            .AsNoTracking()
            .OrderBy(a => a.Ticker)
            .ToListAsync();

    public Task<Asset?> FindByTickerAsync(string ticker)
    {
        var normalized = ticker.Trim().ToUpperInvariant();
        return _context.Assets
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Ticker == normalized);
    }
}