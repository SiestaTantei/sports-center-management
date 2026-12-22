using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Payments;

namespace SportsCenterManagement.Tests.Services;

public sealed class PayOsPaymentTests
{
    // Khoá + chữ ký mẫu công khai trong tài liệu payOS (không phải khoá thật).
    private const string DocsChecksumKey = "1a54716c8f0efb2744fb28b6e38b25da7f67a925d98bc1c18bd8faaecadd7675";
    private const string DocsSignature   = "412e915d2871504ed31be63c8f62a149a4410d34c4c42affc9006ef9917eaa03";

    private const long PaymentId = 42;
    private const long MemberId  = 7;

    private readonly IUnitOfWork               _uow          = Substitute.For<IUnitOfWork>();
    private readonly IPaymentRepository        _paymentRepo  = Substitute.For<IPaymentRepository>();
    private readonly IPaymentEventRepository   _paymentEventRepo = Substitute.For<IPaymentEventRepository>();
    private readonly IInvoiceRepository        _invoiceRepo  = Substitute.For<IInvoiceRepository>();
    private readonly ISubscriptionRepository   _subRepo      = Substitute.For<ISubscriptionRepository>();
    private readonly IMembershipPlanRepository _planRepo     = Substitute.For<IMembershipPlanRepository>();
    private readonly IUserRepository           _userRepo     = Substitute.For<IUserRepository>();
    private readonly IAuditLogRepository       _auditRepo    = Substitute.For<IAuditLogRepository>();
    private readonly INotificationRepository   _notifRepo    = Substitute.For<INotificationRepository>();

    private readonly MembershipPlan _plan = new() { Id = 2, Code = "M1", Name = "Gói 30 ngày", DurationDays = 30, Price = 500_000, IsActive = true };
    private readonly Subscription _sub;
    private readonly Payment _payment;

    public PayOsPaymentTests()
    {
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<IUnitOfWorkTransaction>());

        var member = new User
        {
            Id = MemberId, FullName = "Nguyễn Thảo Vy", Status = UserStatus.Active,
            Role = new Role { Id = 4, Code = RoleCodes.Member, Name = "Member" },
            MemberProfile = new MemberProfile { UserId = MemberId, MemberCode = "MEM0007" },
        };
        _sub = new Subscription
        {
            Id = 9, MemberId = MemberId, PlanId = _plan.Id, Plan = _plan, Status = SubscriptionStatus.PendingPayment,
            StartDate = VietnamClock.Today, EndDate = VietnamClock.Today.AddDays(29),
        };
        _payment = new Payment
        {
            Id = PaymentId, PaymentCode = "PAY-202612-0042", SubscriptionId = _sub.Id, Subscription = _sub,
            MemberId = MemberId, Member = member, Amount = 500_000, PaymentMethod = PaymentMethod.OnlineGateway,
            Status = PaymentStatus.Pending, CreatedAt = DateTimeOffset.UtcNow,
        };

        _paymentRepo.GetByIdAsync(PaymentId, Arg.Any<CancellationToken>()).Returns(_payment);
        _paymentRepo.GetByIdForUpdateAsync(PaymentId, Arg.Any<CancellationToken>()).Returns(_payment);
        _paymentRepo.GetByIdWithDetailsAsync(PaymentId, Arg.Any<CancellationToken>()).Returns(_payment);
        _subRepo.GetByIdForUpdateAsync(_sub.Id, Arg.Any<CancellationToken>()).Returns(_sub);
        _planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(_plan);
        _userRepo.GetByIdWithProfileAsync(MemberId, Arg.Any<CancellationToken>()).Returns(member);
    }

    private PaymentService CreateService(HttpMessageHandler? http = null)
    {
        var options = new PaymentOptions
        {
            Gateway = PaymentOptions.GatewayPayOs,
            PayOs = new PayOsOptions { ClientId = "cid", ApiKey = "key", ChecksumKey = DocsChecksumKey, BaseUrl = "https://payos.test" },
        };
        var gateway = new PayOsPaymentGateway(
            new HttpClient(http ?? new StubHandler(_ => throw new InvalidOperationException("Không được gọi payOS"))),
            options, NullLogger<PayOsPaymentGateway>.Instance);
        return new PaymentService(_uow, _paymentRepo, _paymentEventRepo, _invoiceRepo, _subRepo, _planRepo, _userRepo,
            _auditRepo, gateway, _notifRepo, options,
            Substitute.For<IClassBookingRepository>(), Substitute.For<IClassSessionRepository>());
    }

    private static JsonObject DocsSampleData() => new()
    {
        ["orderCode"] = 123, ["amount"] = 3000, ["description"] = "VQRIO123", ["accountNumber"] = "12345678",
        ["reference"] = "TF230204212323", ["transactionDateTime"] = "2023-02-04 18:25:00", ["currency"] = "VND",
        ["paymentLinkId"] = "124c33293c43417ab7879e14c8d9eb18", ["code"] = "00", ["desc"] = "Thành công",
        ["counterAccountBankId"] = "", ["counterAccountBankName"] = "", ["counterAccountName"] = "",
        ["counterAccountNumber"] = "", ["virtualAccountName"] = "", ["virtualAccountNumber"] = "",
    };

    private static JsonElement SignedWebhook(JsonObject data, string? signature = null)
    {
        var dataEl = JsonDocument.Parse(data.ToJsonString()).RootElement;
        var body = new JsonObject
        {
            ["code"] = "00", ["desc"] = "success", ["success"] = true,
            ["data"] = JsonNode.Parse(data.ToJsonString()),
            ["signature"] = signature ?? PayOsSignature.ForWebhookData(DocsChecksumKey, dataEl),
        };
        return JsonDocument.Parse(body.ToJsonString()).RootElement;
    }

    /// <summary>Đơn đã được hệ thống tạo link payOS (gateway_ref đã lưu) — giống luồng checkout thật.</summary>
    private long IssuedOrderCode()
    {
        var orderCode = PayOsOrderCode.Create(PaymentId, DateTimeOffset.UtcNow);
        _payment.GatewayRef = PayOsOrderCode.ToGatewayRef(orderCode);
        return orderCode;
    }

    private static JsonObject PaidData(long orderCode, long amount)
    {
        var d = DocsSampleData();
        d["orderCode"] = orderCode;
        d["amount"] = amount;
        return d;
    }

    // ── Chữ ký ──────────────────────────────────────────────────────────────

    [Fact]
    public void Signature_MatchesPayOsDocsSample()
    {
        var data = JsonDocument.Parse(DocsSampleData().ToJsonString()).RootElement;

        PayOsSignature.ForWebhookData(DocsChecksumKey, data).Should().Be(DocsSignature);
        PayOsSignature.VerifyWebhookData(DocsChecksumKey, data, DocsSignature.ToUpperInvariant()).Should().BeTrue();
    }

    [Fact]
    public void Signature_RejectsTamperedAmount()
    {
        var d = DocsSampleData();
        d["amount"] = 3_000_000;
        var data = JsonDocument.Parse(d.ToJsonString()).RootElement;

        PayOsSignature.VerifyWebhookData(DocsChecksumKey, data, DocsSignature).Should().BeFalse();
    }

    [Fact]
    public void OrderCode_RoundTripsPaymentId_AndIsUniquePerSecond()
    {
        var t = DateTimeOffset.FromUnixTimeSeconds(1_765_000_123);
        var a = PayOsOrderCode.Create(PaymentId, t);
        var b = PayOsOrderCode.Create(PaymentId, t.AddSeconds(1));

        PayOsOrderCode.ToPaymentId(a).Should().Be(PaymentId);
        b.Should().NotBe(a);
        PayOsOrderCode.TryParseGatewayRef(PayOsOrderCode.ToGatewayRef(a), out var parsed).Should().BeTrue();
        parsed.Should().Be(a);
        PayOsOrderCode.TryParseGatewayRef("MOCK-123", out _).Should().BeFalse();
    }

    // ── Webhook ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Webhook_InvalidSignature_IsRejected()
    {
        var result = await CreateService().HandlePayOsWebhookAsync(
            SignedWebhook(PaidData(PayOsOrderCode.Create(PaymentId, DateTimeOffset.UtcNow), 500_000), signature: new string('0', 64)));

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.GatewaySignatureInvalid);
        _payment.Status.Should().Be(PaymentStatus.Pending);
    }

    [Fact]
    public async Task Webhook_PayOsTestPing_OrderCode123_IsAcknowledgedWithoutChanges()
    {
        var result = await CreateService().HandlePayOsWebhookAsync(SignedWebhook(DocsSampleData()));

        result.IsSuccess.Should().BeTrue();     // controller trả 200 ⇒ payOS chấp nhận URL webhook
        result.Data.Should().BeFalse();
        await _uow.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Webhook_PaidFullAmount_ActivatesSubscriptionAndIssuesInvoice()
    {
        var orderCode = IssuedOrderCode();

        var result = await CreateService().HandlePayOsWebhookAsync(SignedWebhook(PaidData(orderCode, 500_000)));

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeTrue();
        _payment.Status.Should().Be(PaymentStatus.Paid);
        _payment.GatewayRef.Should().Be($"PAYOS-{orderCode}");
        _payment.Note.Should().Contain("TF230204212323");
        _sub.Status.Should().Be(SubscriptionStatus.Active);
        await _invoiceRepo.Received(1).AddAsync(Arg.Is<Invoice>(i => i.PaymentId == PaymentId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Webhook_SentTwice_IsIdempotent()
    {
        var body = SignedWebhook(PaidData(IssuedOrderCode(), 500_000));
        var svc = CreateService();

        await svc.HandlePayOsWebhookAsync(body);
        var second = await svc.HandlePayOsWebhookAsync(body);

        second.IsSuccess.Should().BeTrue();
        await _invoiceRepo.Received(1).AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Webhook_AmountTooLow_DoesNotActivate_AndIsAudited()
    {
        var result = await CreateService().HandlePayOsWebhookAsync(
            SignedWebhook(PaidData(IssuedOrderCode(), 100_000)));

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeFalse();
        _payment.Status.Should().Be(PaymentStatus.Pending);
        await _auditRepo.Received(1).LogAsync(null, "PAYOS_PAID_NOT_APPLIED", nameof(Payment), PaymentId.ToString(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Webhook_ForLinkNotCreatedByThisDatabase_IsIgnored()
    {
        // Dùng chung kênh payOS: máy khác (DB khác) tạo link cho payment cùng Id 42.
        _payment.GatewayRef = PayOsOrderCode.ToGatewayRef(PayOsOrderCode.Create(PaymentId, DateTimeOffset.FromUnixTimeSeconds(1_765_000_100)));
        var foreignOrderCode = PayOsOrderCode.Create(PaymentId, DateTimeOffset.FromUnixTimeSeconds(1_765_000_200));

        var result = await CreateService().HandlePayOsWebhookAsync(SignedWebhook(PaidData(foreignOrderCode, 500_000)));

        result.IsSuccess.Should().BeTrue();     // vẫn 200 cho payOS
        result.Data.Should().BeFalse();
        _payment.Status.Should().Be(PaymentStatus.Pending);
        await _uow.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _auditRepo.DidNotReceive().LogAsync(Arg.Any<long?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    // ── Dự phòng khi không có webhook (localhost): hỏi trạng thái lúc màn hình khách poll ──

    [Fact]
    public async Task GetById_PendingPayOsOrder_ConfirmsWhenPayOsReportsPaid()
    {
        var orderCode = PayOsOrderCode.Create(PaymentId, DateTimeOffset.FromUnixTimeSeconds(1_765_000_001));
        _payment.GatewayRef = PayOsOrderCode.ToGatewayRef(orderCode);
        string? calledUrl = null;
        var http = new StubHandler(req =>
        {
            calledUrl = req.RequestUri!.ToString();
            return Json($$$"""{"code":"00","desc":"success","data":{"orderCode":{{{orderCode}}},"amount":500000,"amountPaid":500000,"status":"PAID"}}""");
        });

        var result = await CreateService(http).GetByIdAsync(PaymentId, MemberId, RoleCodes.Member);

        calledUrl.Should().Be($"https://payos.test/v2/payment-requests/{orderCode}");
        result.Data!.Status.Should().Be(PaymentStatus.Paid);
        _sub.Status.Should().Be(SubscriptionStatus.Active);
    }

    [Fact]
    public async Task GetById_PayOsStillPending_LeavesOrderPending()
    {
        _payment.GatewayRef = PayOsOrderCode.ToGatewayRef(PayOsOrderCode.Create(PaymentId, DateTimeOffset.FromUnixTimeSeconds(1_765_000_002)));
        var http = new StubHandler(_ =>
            Json("""{"code":"00","desc":"success","data":{"orderCode":1,"amount":500000,"amountPaid":0,"status":"PENDING"}}"""));

        var result = await CreateService(http).GetByIdAsync(PaymentId, MemberId, RoleCodes.Member);

        result.Data!.Status.Should().Be(PaymentStatus.Pending);
        await _uow.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    // ── Lịch sử mua hàng của Member (bộ lọc & phân quyền timeline) ───────────

    [Fact]
    public async Task GetMyPayments_PassesMemberFiltersAndDateBounds()
    {
        var from = new DateOnly(2026, 12, 1);
        var to   = new DateOnly(2026, 12, 20);
        _paymentRepo.GetPagedAsync(
            MemberId, "PAY-202612", PaymentStatus.Paid, PaymentMethod.OnlineGateway,
            VietnamClock.StartOfDay(from), VietnamClock.StartOfDay(to.AddDays(1)),
            1, 10, Arg.Any<CancellationToken>())
            .Returns(([_payment], 1));

        var result = await CreateService().GetMyPaymentsAsync(MemberId, new()
        {
            Code          = "PAY-202612",
            Status        = PaymentStatus.Paid,
            PaymentMethod = PaymentMethod.OnlineGateway,
            From          = from,
            To            = to,
            Page          = 1,
            PageSize      = 10,
        });

        result.IsSuccess.Should().BeTrue();
        result.Data!.Items.Should().HaveCount(1);
        result.Data.Items[0].PaymentCode.Should().Be(_payment.PaymentCode);
    }

    [Fact]
    public async Task GetTimeline_MemberCanViewOwnOrder_ButForbiddenForOtherMembersOrder()
    {
        _paymentEventRepo.GetByPaymentIdAsync(PaymentId, Arg.Any<CancellationToken>()).Returns(
        [
            new PaymentEvent { Id = 1, PaymentId = PaymentId, Status = PaymentStatus.Pending, Action = "CREATED", CreatedAt = DateTimeOffset.UtcNow },
        ]);

        var own = await CreateService().GetTimelineByIdAsync(PaymentId, MemberId, RoleCodes.Member);
        own.IsSuccess.Should().BeTrue();
        own.Data!.Events.Should().ContainSingle(e => e.Action == "CREATED");

        var other = await CreateService().GetTimelineByIdAsync(PaymentId, MemberId + 99, RoleCodes.Member);
        other.IsSuccess.Should().BeFalse();
        other.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }
}
