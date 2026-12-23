using JotaSystem.Sdk.Core.CrossCutting.Providers.Enum;
using JotaSystem.Sdk.Core.CrossCutting.Providers.Models;
using JotaSystem.Sdk.Providers.Payments;
using JotaSystem.Sdk.Providers.Payments.Cielo;
using JotaSystem.Sdk.Providers.Payments.Cielo.Link;
using JotaSystem.Sdk.Providers.Payments.Cielo.Link.Models;
using System.Net;
using static JotaSystem.Sdk.Providers.Tests.Providers.CieloProviderTests;

namespace JotaSystem.Sdk.Providers.Tests.Providers
{
    public class CieloPaymentLinkTests
    {
        private const string LinkId = "0d4e2f4c-1d0e-4a4a-9a54-0f3f2b0d4b11";

        [Fact]
        public async Task CreateAsync_Should_Create_The_Payment_Link_And_Return_The_Short_Url()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""
                {
                    "id": "{{LinkId}}",
                    "shortUrl": "https://cielolink.com.br/abc123",
                    "orderNumber": "PED00012",
                    "type": "Payment",
                    "price": 15700,
                    "expirationDate": "2026-09-30"
                }
                """, HttpStatusCode.Created));
            var provider = CreateGateway(handler);

            var result = await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Pending, result.Status);
            Assert.Equal(LinkId, result.TransactionId);
            Assert.Equal("https://cielolink.com.br/abc123", result.PaymentUrl!.ToString());
            Assert.Equal(157.00m, result.Amount);
            Assert.Equal(new DateTimeOffset(2026, 9, 30, 0, 0, 0, TimeSpan.Zero), result.ExpiresAt);

            var token = handler.Requests[0];
            Assert.EndsWith("/api/public/v2/token", token.Url);

            var creation = handler.Requests[1];
            Assert.EndsWith("/api/public/v1/products/", creation.Url);
            Assert.Contains("\"orderNumber\":\"PED00012\"", creation.Content);
            Assert.Contains("\"name\":\"Pedido PED-00012\"", creation.Content);
            Assert.Contains("\"price\":15700", creation.Content);
            Assert.Contains("\"maxNumberOfInstallments\":3", creation.Content);
            Assert.Contains("\"type\":\"WithoutShipping\"", creation.Content);
        }

        [Fact]
        public async Task CreateAsync_Should_Turn_The_Link_Into_A_Subscription_When_There_Is_Recurrence()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}""",
                    HttpStatusCode.Created));
            var provider = CreateGateway(handler);

            await provider.CreateAsync(
                CreateRequest(
                    CieloMethodCodes.PaymentLink,
                    recurrence: new PaymentRecurrence(
                        PaymentRecurrenceIntervalEnum.Quarterly,
                        EndDate: new DateOnly(2027, 3, 31))),
                TestContext.Current.CancellationToken);

            var creation = handler.Requests[1].Content;
            Assert.Contains("\"type\":\"Recurrent\"", creation);
            Assert.Contains("\"interval\":\"Quarterly\"", creation);
            Assert.Contains("\"endDate\":\"2027-03-31\"", creation);
            Assert.DoesNotContain("maxNumberOfInstallments", creation);
        }

        [Fact]
        public async Task CreateAsync_Should_Send_The_Payment_Types_As_Objects()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}""",
                    HttpStatusCode.Created));
            var provider = CreateGateway(handler, options =>
            {
                options.LinkPaymentTypes.Add(CieloLinkPaymentTypes.CreditCard);
                options.LinkPaymentTypes.Add(CieloLinkPaymentTypes.Pix);
            });

            await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            var creation = handler.Requests[1].Content;
            Assert.Contains("""
                "paymentTypes":[{"type":"CreditCard"},{"type":"Pix"}]
                """.Trim(), creation);
            Assert.DoesNotContain("wallets", creation);
        }

        [Fact]
        public async Task CreateAsync_Should_Report_What_Cielo_Answered_When_The_Response_Cannot_Be_Read()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("<html><body>Sessao expirada</body></html>", HttpStatusCode.OK));
            var provider = CreateGateway(handler);

            var result = await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Contains("Sessao expirada", result.Message);
        }

        [Fact]
        public async Task CreateAsync_Should_Accept_The_Token_Serialized_By_Newtonsoft()
        {
            // O Checkout Cielo devolve "$id" e ja mandou numero como texto neste corpo.
            var handler = new RecordingHttpMessageHandler(
                CreateResponse("""
                {"$id":"1","access_token":"link-access-token","token_type":"bearer","expires_in":"1199"}
                """),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}""",
                    HttpStatusCode.Created));
            var provider = CreateGateway(handler);

            var result = await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(LinkId, result.TransactionId);
        }

        [Fact]
        public async Task CreateAsync_Should_Report_An_Empty_Body_From_The_Token_Endpoint()
        {
            var handler = new RecordingHttpMessageHandler(CreateResponse(string.Empty));
            var provider = CreateGateway(handler);

            var result = await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Contains("corpo vazio", result.Message);
            Assert.Contains("autenticar", result.Message);
        }

        [Fact]
        public async Task CreateAsync_Should_Reduce_The_Soft_Descriptor_To_What_Cielo_Accepts()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}""",
                    HttpStatusCode.Created));
            var provider = CreateGateway(handler, options => options.SoftDescriptor = "Laser Liné Estética");

            await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.Contains("\"softDescriptor\":\"LaserLineEste\"", handler.Requests[1].Content);
        }

        [Fact]
        public async Task CreateAsync_Should_Fail_Without_The_Payment_Link_Credentials()
        {
            var handler = new RecordingHttpMessageHandler();
            var provider = CreateGateway(handler, options => options.DefaultLinkCredentials = null);

            var result = await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Contains("Link de Pagamento", result.Message);
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task GetAsync_Should_Read_The_Status_Of_The_Order_Generated_By_The_Link()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""
                {
                    "productId": "{{LinkId}}",
                    "orders": [
                        {
                            "orderNumber": "1e7e0b9f8c",
                            "createdDate": "2026-09-12 10:00:00",
                            "payment": { "price": 15700, "status": "Paid", "tid": "1124060407175" }
                        }
                    ]
                }
                """));
            var provider = CreateGateway(handler);

            var result = await provider.GetAsync(
                new PaymentProviderQuery("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Paid, result.Status);
            Assert.Equal(LinkId, result.TransactionId);
            Assert.Equal(157.00m, result.Amount);
            Assert.EndsWith($"/api/public/v1/products/{LinkId}/payments", handler.Requests[1].Url);
        }

        [Fact]
        public async Task GetAsync_Should_Keep_The_Charge_Pending_While_Nobody_Paid_The_Link()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"productId":"{{LinkId}}","orders":[]}"""),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}"""));
            var provider = CreateGateway(handler);

            var result = await provider.GetAsync(
                new PaymentProviderQuery("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Pending, result.Status);
            Assert.Equal("https://cielolink.com.br/abc123", result.PaymentUrl!.ToString());
        }

        [Fact]
        public async Task CancelAsync_Should_Delete_The_Link_When_There_Is_No_Order()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"productId":"{{LinkId}}","orders":[]}"""),
                CreateResponse(string.Empty));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
            Assert.Equal(HttpMethod.Delete, handler.Requests[2].Method);
            Assert.EndsWith($"/api/public/v1/products/{LinkId}", handler.Requests[2].Url);
        }

        // Em produção a Cielo responde 404 sem corpo ao listar os pagamentos de um link que ninguém abriu.
        [Fact]
        public async Task CancelAsync_Should_Delete_The_Link_When_The_Payments_Listing_Returns_Not_Found()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse(string.Empty, HttpStatusCode.NotFound),
                CreateResponse(string.Empty));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
            Assert.Equal(HttpMethod.Delete, handler.Requests[2].Method);
        }

        [Fact]
        public async Task CancelAsync_Should_Cancel_When_The_Link_No_Longer_Exists()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse(string.Empty, HttpStatusCode.NotFound),
                CreateResponse(string.Empty, HttpStatusCode.NotFound));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
        }

        [Fact]
        public async Task GetAsync_Should_Keep_The_Charge_Pending_When_The_Payments_Listing_Returns_Not_Found()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse(string.Empty, HttpStatusCode.NotFound),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}"""));
            var provider = CreateGateway(handler);

            var result = await provider.GetAsync(
                new PaymentProviderQuery("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Pending, result.Status);
        }

        [Theory]
        [InlineData("NotFinalized")]
        [InlineData("Pending")]
        [InlineData("Denied")]
        public async Task CancelAsync_Should_Delete_The_Link_Instead_Of_Voiding_An_Unpaid_Order(string status)
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""
                {
                    "productId": "{{LinkId}}",
                    "orders": [
                        {
                            "checkoutCieloOrderNumber": "9f1c2d",
                            "payment": { "price": 200, "status": "{{status}}", "paymentMethodType": "Pix" }
                        }
                    ]
                }
                """),
                CreateResponse(string.Empty));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
            Assert.Equal(HttpMethod.Delete, handler.Requests[2].Method);
            Assert.EndsWith($"/api/public/v1/products/{LinkId}", handler.Requests[2].Url);
        }

        [Fact]
        public async Task CancelAsync_Should_Cancel_When_The_Closed_Link_Cannot_Be_Deleted_And_Nothing_Was_Paid()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""
                {
                    "productId": "{{LinkId}}",
                    "orders": [
                        { "checkoutCieloOrderNumber": "9f1c2d", "payment": { "price": 200, "status": "NotFinalized" } }
                    ]
                }
                """),
                CreateResponse("""{"Message":"Product not available"}""", HttpStatusCode.BadRequest));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
            Assert.DoesNotContain(handler.Requests, x => x.Url.EndsWith("/void", StringComparison.Ordinal));
        }

        [Fact]
        public async Task CancelAsync_Should_Void_The_Checkout_Order_When_The_Link_Was_Paid()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""
                {
                    "productId": "{{LinkId}}",
                    "orders": [
                        {
                            "checkoutCieloOrderNumber": "9f1c2d",
                            "payment": { "price": 15700, "status": "Paid" }
                        }
                    ]
                }
                """),
                CreateResponse("""{"success":true,"status":2,"returnCode":"6","returnMessage":"Operation Successful"}"""));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", LinkId, MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Cancelled, result.Status);
            Assert.Equal(HttpMethod.Put, handler.Requests[2].Method);
            Assert.EndsWith("/api/public/v2/orders/9f1c2d/void", handler.Requests[2].Url);
        }

        [Fact]
        public async Task ParseWebhookAsync_Should_Read_The_Form_Notification_And_Confirm_It_On_Cielo()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""
                {
                    "orderNumber": "PED00012",
                    "payment": { "price": 15700, "status": "Paid", "tid": "1124060407175" }
                }
                """));
            var provider = CreateGateway(handler);

            var payload = $"checkout_cielo_order_number=9f1c2d&order_number=PED00012&product_id={LinkId}" +
                          "&amount=15700&payment_status=1&payment_method_type=1" +
                          "&created_date=12-09-2026+10%3A15%3A00";

            var webhookEvent = await provider.ParseWebhookAsync(
                new PaymentWebhookRequest("cielo", payload, new Dictionary<string, string>()),
                TestContext.Current.CancellationToken);

            Assert.Equal(LinkId, webhookEvent.TransactionId);
            Assert.Equal(PaymentProviderStatusEnum.Paid, webhookEvent.Status);
            Assert.Equal("payment.paid", webhookEvent.EventType);
            Assert.Equal(157.00m, webhookEvent.Amount);
            Assert.Equal(new DateTimeOffset(2026, 9, 12, 10, 15, 0, TimeSpan.Zero), webhookEvent.OccurredAt);
            Assert.Equal("9f1c2d", webhookEvent.Metadata!["checkout_cielo_order_number"]);
            Assert.Equal("true", webhookEvent.Metadata["confirmed_by_query"]);
        }

        [Fact]
        public async Task ParseWebhookAsync_Should_Read_The_Status_Change_Post_Without_The_Link_Id()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""
                {
                    "orderNumber": "SOHSVSRG",
                    "payment": { "price": 500, "status": "Paid", "tid": "27633842045OSAINCR4C" }
                }
                """));
            var provider = CreateGateway(handler);

            var payload = "meucheckout_order_number=ebed2e7a490b48cbab7c&amount=500&order_number=SOHSVSRG"
                          + "&payment_status=2&test_transaction=False&brand=Undefined&nsu=158001"
                          + "&authorization_code=851456&pagador_recurrent_payment_id=00000000-0000-0000-0000-000000000000";

            var webhookEvent = await provider.ParseWebhookAsync(
                new PaymentWebhookRequest("cielo", payload, new Dictionary<string, string>()),
                TestContext.Current.CancellationToken);

            Assert.Equal("ebed2e7a490b48cbab7c", webhookEvent.TransactionId);
            Assert.Equal(PaymentProviderStatusEnum.Paid, webhookEvent.Status);
            Assert.Equal("SOHSVSRG", webhookEvent.Metadata!["order_number"]);
        }

        [Fact]
        public async Task ParseWebhookAsync_Should_Fall_Back_To_The_Notification_When_The_Query_Fails()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""{"Message":"Order not found"}""", HttpStatusCode.BadRequest));
            var provider = CreateGateway(handler);

            var payload = $"checkout_cielo_order_number=9f1c2d&product_id={LinkId}&amount=15700&payment_status=3";

            var webhookEvent = await provider.ParseWebhookAsync(
                new PaymentWebhookRequest("cielo", payload, new Dictionary<string, string>()),
                TestContext.Current.CancellationToken);

            Assert.Equal(PaymentProviderStatusEnum.Failed, webhookEvent.Status);
            Assert.Equal("false", webhookEvent.Metadata!["confirmed_by_query"]);
        }

        [Fact]
        public void TryParse_Should_Read_The_Notification_In_Json()
        {
            var notification = CieloLinkNotification.TryParse("""
            {
                "checkout_cielo_order_number": "9f1c2d",
                "product_id": "link-id",
                "amount": 15700,
                "payment_status": 2,
                "test_transaction": true
            }
            """);

            Assert.NotNull(notification);
            Assert.Equal("9f1c2d", notification.CheckoutCieloOrderNumber);
            Assert.Equal("link-id", notification.ProductId);
            Assert.Equal(15700, notification.Amount);
            Assert.Equal(CieloLinkStatusEnum.Paid, notification.PaymentStatus);
            Assert.True(notification.IsTest);
        }

        [Fact]
        public void TryParse_Should_Read_The_Status_Change_Post_With_The_Legacy_Order_Number()
        {
            var notification = CieloLinkNotification.TryParse(
                "meucheckout_order_number=ebed2e7a490b48cbab7c&amount=500&order_number=SOHSVSRG&payment_status=2"
                + "&test_transaction=False&brand=Undefined&nsu=158001&authorization_code=851456");

            Assert.NotNull(notification);
            Assert.Equal("ebed2e7a490b48cbab7c", notification!.CheckoutCieloOrderNumber);
            Assert.Equal("SOHSVSRG", notification.OrderNumber);
            Assert.Equal(500, notification.Amount);
        }

        [Fact]
        public void TryParse_Should_Ignore_A_Payload_From_The_Ecommerce_Api()
        {
            var notification = CieloLinkNotification.TryParse("""{"PaymentId":"payment-id","ChangeType":1}""");

            Assert.Null(notification);
        }

        [Fact]
        public async Task CreateAsync_Should_Restrict_The_Subscription_To_Credit_Card_Without_Shipping()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse($$"""{"id":"{{LinkId}}","shortUrl":"https://cielolink.com.br/abc123"}""",
                    HttpStatusCode.Created));
            var provider = CreateGateway(handler, options =>
            {
                options.LinkShippingType = CieloLinkShippingTypes.Free;
                options.LinkPaymentTypes.Add(CieloLinkPaymentTypes.Pix);
            });

            await provider.CreateAsync(
                CreateRequest(CieloMethodCodes.PaymentLink, new PaymentRecurrence(PaymentRecurrenceIntervalEnum.Monthly)),
                TestContext.Current.CancellationToken);

            var creation = handler.Requests[1].Content;
            Assert.Contains("\"shipping\":{\"type\":\"WithoutShipping\"}", creation);
            Assert.Contains("\"paymentTypes\":[{\"type\":\"CreditCard\"}]", creation);
            Assert.DoesNotContain("wallets", creation);
        }

        [Fact]
        public async Task GetAsync_Should_Query_The_Order_When_The_Reference_Points_To_It()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""{"orderNumber":"SOHSVSRG","payment":{"price":500,"status":"Paid"}}"""));
            var provider = CreateGateway(handler);

            var result = await provider.GetAsync(
                new PaymentProviderQuery("cielo", CieloLinkReferences.ForOrder("9f1c2d"), MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(PaymentProviderStatusEnum.Paid, result.Status);
            Assert.Equal("order:9f1c2d", result.TransactionId);
            Assert.Equal("9f1c2d", result.Metadata!["checkout_cielo_order_number"]);
            Assert.EndsWith("/api/public/v2/orders/9f1c2d", handler.Requests[1].Url);
        }

        [Fact]
        public async Task CancelAsync_Should_Void_Only_The_Order_The_Reference_Points_To()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""{"payment":{"price":500,"status":"Paid"}}"""),
                CreateResponse("""{"success":true,"returnCode":"6"}"""));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", CieloLinkReferences.ForOrder("9f1c2d"), MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(3, handler.Requests.Count);
            Assert.EndsWith("/api/public/v2/orders/9f1c2d/void", handler.Requests[2].Url);
        }

        [Fact]
        public async Task CancelAsync_Should_Not_Report_Success_When_The_Order_Cannot_Be_Read()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""{"Message":"Order not found"}""", HttpStatusCode.NotFound));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", CieloLinkReferences.ForOrder("9f1c2d"), MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
        }

        [Fact]
        public async Task CancelAsync_Should_Not_Void_An_Order_That_Was_Denied()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""{"payment":{"price":500,"status":"Denied"}}"""));
            var provider = CreateGateway(handler);

            var result = await provider.CancelAsync(
                new PaymentProviderOperation("cielo", CieloLinkReferences.ForOrder("9f1c2d"), MethodCode: CieloMethodCodes.PaymentLink),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(2, handler.Requests.Count);
        }

        [Fact]
        public async Task GetLinkRecurrenceAsync_Should_Read_The_Status_And_The_History()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("""
                {
                    "$id": "1", "id": "202",
                    "pagadorRecurrentPaymentId": "0207ce76-8144-48dc-8b17-876465bc3a6d",
                    "recurrentPaymentStatus": "1", "recurrentPaymentStatusEnum": 1,
                    "recurrentPaymentStatusDescription": "Ativa",
                    "isRecurrentPaymentExpired": false, "day": 10, "amount": 4000.0,
                    "startDate": "2024-02-05T15:05:44.423", "endDate": "2026-03-30T00:00:00",
                    "nextPaymentDate": "2026-02-05T00:00:00", "item": { "$ref": "2" },
                    "history": [
                        { "$id": "3", "orderId": "c748ef42-d1e7-4db3-9633-8d057bf874b0",
                          "orderNumber": "8245e94dcf4c4de3906118e38f376822", "merchantOrderNumber": "12345",
                          "createdDate": "2024-02-05T15:05:44.457", "paymentStatus": 7,
                          "paymentStatusDescription": "Autorizado" }
                    ]
                }
                """));
            var gateway = (ICieloRecurrenceGateway)CreateGateway(handler);

            var response = await gateway.GetLinkRecurrenceAsync(
                "0207ce76-8144-48dc-8b17-876465bc3a6d", context: null, TestContext.Current.CancellationToken);

            Assert.True(response.Success);
            Assert.Equal(CieloLinkRecurrenceStatusEnum.Active, response.Data!.Status);
            Assert.False(response.Data.IsOver);
            var charge = Assert.Single(response.Data.History);
            Assert.Equal("8245e94dcf4c4de3906118e38f376822", charge.OrderNumber);
            Assert.Equal(CieloLinkStatusEnum.Authorized, charge.PaymentStatus);
            Assert.EndsWith("/api/public/v1/RecurrentPayment/0207ce76-8144-48dc-8b17-876465bc3a6d", handler.Requests[1].Url);
        }

        [Theory]
        [InlineData(1, false)]
        [InlineData(2, false)]
        [InlineData(3, true)]
        [InlineData(4, true)]
        [InlineData(5, true)]
        [InlineData(6, true)]
        [InlineData(7, false)]
        [InlineData(99, false)]
        public void Recurrence_Should_Only_Be_Over_When_Cielo_Will_Not_Charge_Again(int statusCode, bool expected) =>
            Assert.Equal(expected, new CieloLinkRecurrence { StatusCode = statusCode }.IsOver);

        [Fact]
        public async Task DeactivateLinkRecurrenceAsync_Should_Use_The_Link_Api()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("\"Recurrent Payment - recurrence-1 Desactivated Successfully\""));
            var gateway = (ICieloRecurrenceGateway)CreateGateway(handler);

            var result = await gateway.DeactivateLinkRecurrenceAsync(
                " recurrence-1 ", context: null, TestContext.Current.CancellationToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpMethod.Delete, handler.Requests[1].Method);
            Assert.EndsWith("/api/public/v1/RecurrentPayment/Deactivate/recurrence-1", handler.Requests[1].Url);
        }

        [Fact]
        public async Task DeactivateLinkRecurrenceAsync_Should_Report_The_Refusal()
        {
            var handler = new RecordingHttpMessageHandler(
                CreateTokenResponse(),
                CreateResponse("{}", HttpStatusCode.BadRequest));
            var gateway = (ICieloRecurrenceGateway)CreateGateway(handler);

            var result = await gateway.DeactivateLinkRecurrenceAsync(
                "recurrence-1", context: null, TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
        }

        [Theory]
        [InlineData("pagador_recurrent_payment_id=0207ce76-8144-48dc-8b17-876465bc3a6d", "0207ce76-8144-48dc-8b17-876465bc3a6d")]
        [InlineData("recurrent_payment_id=0207ce76-8144-48dc-8b17-876465bc3a6d", "0207ce76-8144-48dc-8b17-876465bc3a6d")]
        [InlineData("pagador_recurrent_payment_id=00000000-0000-0000-0000-000000000000", null)]
        [InlineData("nsu=1", null)]
        public void TryParse_Should_Read_The_Recurrence_Id_And_Ignore_The_Empty_One(string field, string? expected) =>
            Assert.Equal(expected,
                CieloLinkNotification.TryParse($"checkout_cielo_order_number=9f1c2d&{field}")!.RecurrentPaymentId);

        [Theory]
        [InlineData("05-02-2024+15%3A05%3A44")]
        [InlineData("05%2F02%2F2024+15%3A05%3A44")]
        public void TryParse_Should_Read_Both_Date_Formats(string value) =>
            Assert.Equal(new DateTimeOffset(2024, 2, 5, 15, 5, 44, TimeSpan.Zero),
                CieloLinkNotification.TryParse($"checkout_cielo_order_number=9f1c2d&created_date={value}")!.CreatedDate);

        private static IPaymentGatewayProvider CreateGateway(
            HttpMessageHandler handler,
            Action<CieloOptions>? configure = null)
        {
            var options = new CieloOptions
            {
                DefaultCredentials = CreateCredentials(),
                DefaultLinkCredentials = new CieloLinkCredentials
                {
                    ClientId = "link-client-id",
                    ClientSecret = "link-client-secret"
                }
            };
            configure?.Invoke(options);

            var httpClientFactory = new TestHttpClientFactory(new HttpClient(handler));
            var authTokenCache = new CieloAuthTokenCache();
            var cieloProvider = new CieloProvider(httpClientFactory, options, authTokenCache);
            var linkProvider = new CieloLinkProvider(httpClientFactory, options, authTokenCache);
            return new CieloPaymentGatewayProvider(cieloProvider, linkProvider, options);
        }

        private static HttpResponseMessage CreateTokenResponse() =>
            CreateResponse("""{"access_token":"link-access-token","token_type":"bearer","expires_in":1199}""");

        private static PaymentProviderRequest CreateRequest(
            string methodCode,
            PaymentRecurrence? recurrence = null) =>
            new(
                "cielo",
                "idempotency-key",
                "PED-00012",
                157.00m,
                "BRL",
                methodCode,
                3,
                new PaymentCustomer("Aline de Souza", "123.456.789-09", "aline@email.com"),
                ExpiresAt: new DateTimeOffset(2026, 9, 30, 0, 0, 0, TimeSpan.Zero),
                Recurrence: recurrence);
    }
}
