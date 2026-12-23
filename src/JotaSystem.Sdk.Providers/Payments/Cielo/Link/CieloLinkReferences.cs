namespace JotaSystem.Sdk.Providers.Payments.Cielo.Link
{
    /// <summary>
    /// Referencia de uma cobranca do Link de Pagamento no contrato de gateway. Normalmente ela e o
    /// identificador do link, mas um link recorrente gera um pedido do Checkout por mes: para consultar ou
    /// estornar um mes especifico, a referencia passa a apontar para o pedido dele.
    /// </summary>
    public static class CieloLinkReferences
    {
        private const string OrderPrefix = "order:";

        /// <summary>Monta a referencia de um pedido a partir do <c>checkout_cielo_order_number</c>.</summary>
        public static string ForOrder(string checkoutOrderNumber)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(checkoutOrderNumber);
            return $"{OrderPrefix}{checkoutOrderNumber.Trim()}";
        }

        /// <summary>Le o numero do pedido quando a referencia aponta para um pedido, e nao para o link.</summary>
        public static bool TryReadOrder(string? reference, out string checkoutOrderNumber)
        {
            checkoutOrderNumber = string.Empty;
            var trimmed = reference?.Trim();
            if (trimmed is null || !trimmed.StartsWith(OrderPrefix, StringComparison.OrdinalIgnoreCase))
                return false;

            checkoutOrderNumber = trimmed[OrderPrefix.Length..];
            return checkoutOrderNumber.Length > 0;
        }
    }
}
