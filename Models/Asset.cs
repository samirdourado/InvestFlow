namespace InvestFlow.Models;

public class Asset
{
    public int Id { get; set; }
    public string Ticker { get; set; } = string.Empty; 
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Price { get; set; }
}