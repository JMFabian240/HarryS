namespace Harrys.Api.Common.Idempotency;

public sealed class ClaveIdempotencia
{
    public long Id { get; set; }

    public long UsuarioId { get; set; }

    public required string Endpoint { get; set; }

    public Guid ClaveUuid { get; set; }

    public required string RequestHash { get; set; }

    public short StatusCode { get; set; }

    public required string ResponseJson { get; set; }

    public DateTimeOffset ExpiraEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }
}
