using JotaSystem.Sdk.Core.CrossCutting.Providers.Models;
using JotaSystem.Sdk.Providers.Payments.Cielo.Link.Models;

namespace JotaSystem.Sdk.Providers.Payments.Cielo
{
    /// <summary>
    /// Controle da recorrencia agendada na Cielo usando as credenciais da integracao do tenant,
    /// resolvidas do mesmo jeito que nas cobrancas feitas pelo contrato de gateway.
    /// </summary>
    public interface ICieloRecurrenceGateway
    {
        /// <summary>
        /// Desativa a recorrencia: a Cielo para de gerar as cobrancas dos proximos ciclos.
        /// Desativar uma recorrencia ja desativada nao e erro.
        /// </summary>
        Task<PaymentProviderResult> DeactivateRecurrenceAsync(
            string recurrentPaymentId,
            PaymentProviderContext? context,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Desativa uma recorrencia criada pelo Link de Pagamento, que tem credenciais e endereco proprios.
        /// </summary>
        Task<PaymentProviderResult> DeactivateLinkRecurrenceAsync(
            string recurrentPaymentId,
            PaymentProviderContext? context,
            CancellationToken cancellationToken = default);

        /// <summary>Consulta uma recorrencia do Link de Pagamento e os pedidos que ela ja gerou.</summary>
        Task<ApiResponse<CieloLinkRecurrence>> GetLinkRecurrenceAsync(
            string recurrentPaymentId,
            PaymentProviderContext? context,
            CancellationToken cancellationToken = default);
    }
}
