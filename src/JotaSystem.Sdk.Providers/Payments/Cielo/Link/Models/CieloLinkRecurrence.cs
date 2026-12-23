using System.Text.Json.Serialization;

namespace JotaSystem.Sdk.Providers.Payments.Cielo.Link.Models
{
    /// <summary>Situacao de uma recorrencia criada por um link do tipo <c>Recurrent</c>.</summary>
    public enum CieloLinkRecurrenceStatusEnum
    {
        Pending = 0,
        Active = 1,

        /// <summary>A ultima cobranca foi negada. A Cielo ainda pode refazer a tentativa.</summary>
        Denied = 2,

        DeactivatedByUser = 3,
        Finished = 4,
        ExpiredCard = 5,
        MaxAttemptsReached = 6,
        WaitingReconciliation = 7
    }

    /// <summary>Recorrencia do Link de Pagamento (<c>GET /api/public/v1/RecurrentPayment/{id}</c>).</summary>
    public class CieloLinkRecurrence
    {
        /// <summary>Identificador enviado nas notificacoes e exigido na desativacao.</summary>
        public string? PagadorRecurrentPaymentId { get; set; }

        [JsonPropertyName("recurrentPaymentStatusEnum")]
        public int? StatusCode { get; set; }

        [JsonPropertyName("recurrentPaymentStatusDescription")]
        public string? StatusDescription { get; set; }

        public bool? IsRecurrentPaymentExpired { get; set; }

        /// <summary>Datas sem fuso, como a Cielo devolve (ex.: <c>2026-02-05T00:00:00</c>).</summary>
        public string? StartDate { get; set; }
        public string? EndDate { get; set; }
        public string? NextPaymentDate { get; set; }

        /// <summary>Pedidos ja gerados pela recorrencia, inclusive o primeiro.</summary>
        public List<CieloLinkRecurrenceCharge> History { get; set; } = [];

        [JsonIgnore]
        public CieloLinkRecurrenceStatusEnum? Status =>
            StatusCode is { } code && Enum.IsDefined((CieloLinkRecurrenceStatusEnum)code)
                ? (CieloLinkRecurrenceStatusEnum)code
                : null;

        /// <summary>
        /// Indica que a Cielo nao fara novas cobrancas. A situacao negada fica de fora: ela ainda
        /// admite novas tentativas automaticas.
        /// </summary>
        [JsonIgnore]
        public bool IsOver => Status is CieloLinkRecurrenceStatusEnum.DeactivatedByUser
            or CieloLinkRecurrenceStatusEnum.Finished
            or CieloLinkRecurrenceStatusEnum.ExpiredCard
            or CieloLinkRecurrenceStatusEnum.MaxAttemptsReached;

        /// <summary>Corpo original devolvido pela Cielo, preservado para auditoria.</summary>
        [JsonIgnore]
        public string? RawPayload { get; set; }
    }

    /// <summary>
    /// Pedido gerado por um ciclo da recorrencia. O historico nao traz o valor, e o status dele pode estar
    /// atrasado: para dar baixa, consulte o pedido por <see cref="OrderNumber"/>.
    /// </summary>
    public class CieloLinkRecurrenceCharge
    {
        /// <summary>Numero do pedido no Checkout Cielo (<c>checkout_cielo_order_number</c>).</summary>
        public string? OrderNumber { get; set; }

        /// <summary>Numero do pedido informado pela loja.</summary>
        public string? MerchantOrderNumber { get; set; }

        /// <summary>Criacao do pedido, sem fuso.</summary>
        public string? CreatedDate { get; set; }

        [JsonConverter(typeof(CieloLinkStatusConverter))]
        public CieloLinkStatusEnum? PaymentStatus { get; set; }

        public string? PaymentStatusDescription { get; set; }
    }
}
