namespace Libreria.Servicio.Productos.Domain.Entities;

public sealed class HistoricoCosto
{
    public decimal CostoAdquisicion { get; set; }
    public DateTime? FechaVencimiento { get; set; }
    public decimal? TipoCambioUsd { get; set; }
    private string _motivo = string.Empty;

    public string Motivo
    {
        get => _motivo;
        set => _motivo = Texto.Normalizar(value);
    }
    public DateTime FechaVigencia { get; set; }
    public int UsuarioCreacionId { get; set; }
}