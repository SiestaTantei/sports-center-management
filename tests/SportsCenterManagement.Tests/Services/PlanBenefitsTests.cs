using System.Text.Json;
using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class PlanBenefitsTests
{
    private readonly IMembershipPlanRepository _planRepo = Substitute.For<IMembershipPlanRepository>();

    private MembershipService CreateService() => new(
        _planRepo, Substitute.For<ISubscriptionRepository>(), Substitute.For<IPaymentRepository>(),
        Substitute.For<IUserRepository>(), Substitute.For<IAuditLogRepository>());

    private static string[] Parse(string json) => JsonSerializer.Deserialize<string[]>(json)!;

    [Fact]
    public void Normalize_TrimsAndDropsBlankAndDuplicateLines()
    {
        var (json, error) = PlanBenefits.Normalize(["  Khăn tập miễn phí ", "", "   ", "khăn tập miễn phí", "Tủ đồ VIP"]);

        error.Should().BeNull();
        Parse(json!).Should().Equal("Khăn tập miễn phí", "Tủ đồ VIP");
    }

    [Fact]
    public void Normalize_Null_IsEmptyArray() =>
        PlanBenefits.Normalize(null).Json.Should().Be("[]");

    [Fact]
    public void Normalize_RejectsTooManyOrTooLongLines()
    {
        PlanBenefits.Normalize(Enumerable.Range(1, 7).Select(i => $"Quyền lợi {i}")).Error.Should().Contain("Tối đa 6");
        PlanBenefits.Normalize([new string('x', 101)]).Error.Should().Contain("100 ký tự");
    }

    [Fact]
    public async Task CreatePlan_SavesBenefits()
    {
        MembershipPlan? saved = null;
        await _planRepo.AddAsync(Arg.Do<MembershipPlan>(p => saved = p), Arg.Any<CancellationToken>());

        var result = await CreateService().CreatePlanAsync(new CreatePlanRequest
        {
            Code = "test-2k", Name = "Gói test", DurationDays = 1, Price = 2000,
            Benefits = ["Tham gia tất cả bộ môn của trung tâm"],
        });

        result.IsSuccess.Should().BeTrue();
        Parse(saved!.Benefits).Should().Equal("Tham gia tất cả bộ môn của trung tâm");
        Parse(result.Data!.Benefits).Should().Equal("Tham gia tất cả bộ môn của trung tâm");
    }

    [Fact]
    public async Task CreatePlan_TooLongBenefit_IsValidationError()
    {
        var result = await CreateService().CreatePlanAsync(new CreatePlanRequest
        {
            Code = "X", Name = "Gói", DurationDays = 30, Price = 1, Benefits = [new string('x', 150)],
        });

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _planRepo.DidNotReceive().AddAsync(Arg.Any<MembershipPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdatePlan_NullBenefits_KeepsExisting_EmptyArray_Clears()
    {
        var plan = new MembershipPlan { Id = 3, Code = "GOLD-3M", Name = "Gói Vàng", DurationDays = 90, Benefits = """["Cũ"]""" };
        _planRepo.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(plan);
        var svc = CreateService();

        await svc.UpdatePlanAsync(3, new UpdatePlanRequest { Price = 3_000_000 });
        Parse(plan.Benefits).Should().Equal("Cũ");

        await svc.UpdatePlanAsync(3, new UpdatePlanRequest { Benefits = ["Mới 1", "Mới 2"] });
        Parse(plan.Benefits).Should().Equal("Mới 1", "Mới 2");

        await svc.UpdatePlanAsync(3, new UpdatePlanRequest { Benefits = [] });
        Parse(plan.Benefits).Should().BeEmpty();
    }
}
