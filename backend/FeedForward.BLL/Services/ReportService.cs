using FeedForward.BLL.DTOs.Accounts;
using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Reports;
using FeedForward.BLL.Errors;
using FeedForward.BLL.Interfaces;
using FeedForward.DAL.Entities;
using FeedForward.DAL.Enums;
using FeedForward.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FeedForward.BLL.Services;

// BR-09, FR-23, FR-24 (T15, T16, T17).
public class ReportService : IReportService
{
    public static readonly TimeSpan ReportWindow = TimeSpan.FromHours(24);

    private readonly IReportRepository _reportRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IHandoverProofRepository _proofRepository;
    private readonly IOrderService _orderService;
    private readonly IPaymentService _paymentService;
    private readonly IPayoutService _payoutService;
    private readonly IAccountReviewService _accountReviewService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ReportService> _logger;

    public ReportService(
        IReportRepository reportRepository,
        IOrderRepository orderRepository,
        IHandoverProofRepository proofRepository,
        IOrderService orderService,
        IPaymentService paymentService,
        IPayoutService payoutService,
        IAccountReviewService accountReviewService,
        INotificationService notificationService,
        ILogger<ReportService> logger)
    {
        _reportRepository = reportRepository;
        _orderRepository = orderRepository;
        _proofRepository = proofRepository;
        _orderService = orderService;
        _paymentService = paymentService;
        _payoutService = payoutService;
        _accountReviewService = accountReviewService;
        _notificationService = notificationService;
        _logger = logger;
    }

    // Only the order's donor, a Delivered donor purchase, within 24 h of the photo becoming visible, once.
    public async Task<ServiceResult<ReportResponse>> CreateAsync(int donorId, int orderId, CreateReportRequest request)
    {
        var order = await _orderRepository.GetWithDetailsAsync(orderId);
        if (order == null || order.DonorId != donorId || order.Source != OrderSource.DonorPurchase)
            return ServiceResult<ReportResponse>.NotFound();
        if (await _reportRepository.ExistsForOrderAsync(orderId))
            return ServiceResult<ReportResponse>.Conflict(ErrorCodes.ReportAlreadyExists);
        if (order.Status != OrderStatus.Delivered)
            return ServiceResult<ReportResponse>.Conflict(ErrorCodes.InvalidState);

        var proof = await _proofRepository.GetVisibleForOrderAsync(orderId);
        var now = DateTimeOffset.UtcNow;
        var visibleSince = proof == null ? (DateTimeOffset?)null : proof.ReviewedAt ?? proof.TakenAt;
        if (visibleSince == null || now > visibleSince.Value + ReportWindow)
            return ServiceResult<ReportResponse>.Conflict(ErrorCodes.ReportWindowClosed);

        _orderService.ChangeStatus(order, OrderStatus.UnderReview, now);
        var report = new Report
        {
            OrderId = orderId,
            DonorId = donorId,
            Donor = order.Donor!,
            Reason = request.Reason!.Trim(),
            Status = ReportStatus.Pending,
            CreatedAt = now
        };
        _reportRepository.Add(report);
        await _notificationService.AddForAdminsAsync(NotificationType.ReportReceived, orderId);
        try
        {
            await _reportRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ServiceResult<ReportResponse>.Conflict(ErrorCodes.ReportAlreadyExists);
        }

        return ServiceResult<ReportResponse>.Success(ToResponse(report));
    }

    public async Task<PagedResult<ReportResponse>> ListAsync(ListReportsRequest request)
    {
        var page = await _reportRepository.GetPageAsync(request.Status, request.Page, request.PageSize);
        return PagedResult<ReportResponse>.From(page, request.PageSize, ToResponse);
    }

    public async Task<ServiceResult<ReportResponse>> DecideAsync(int adminId, int reportId, DecideReportRequest request)
    {
        var report = await _reportRepository.GetWithOrderAsync(reportId);
        if (report == null)
            return ServiceResult<ReportResponse>.NotFound();
        if (report.Status != ReportStatus.Pending)
            return ServiceResult<ReportResponse>.Conflict(ErrorCodes.InvalidState);

        var order = (await _orderRepository.GetWithDetailsAsync(report.OrderId))!;
        var now = DateTimeOffset.UtcNow;
        var confirmed = request.Status == ReportStatus.Confirmed;

        var changed = _orderService.ChangeStatus(order, confirmed ? OrderStatus.Failed : OrderStatus.Delivered, now);
        if (!changed.Succeeded)
            return ServiceResult<ReportResponse>.From(changed);

        report.Status = request.Status!.Value;
        report.AdminNote = string.IsNullOrWhiteSpace(request.AdminNote) ? null : request.AdminNote.Trim();
        report.SuspendProvider = confirmed && request.SuspendProvider;
        report.ReviewedByAdminId = adminId;
        report.ReviewedAt = now;

        var delivery = order.Deliveries.Where(d => d.Status == DeliveryStatus.Completed).OrderByDescending(d => d.AttemptNo).FirstOrDefault();
        if (confirmed && delivery != null)
        {
            delivery.Status = DeliveryStatus.Failed;
            delivery.FailureReason = "Report confirmed by the administrator";
            // BR-21: the provider is not paid for a confirmed report.
            await _payoutService.CancelProviderPayoutAsync(delivery.Id);
            // Owner decision 2026-12-16: the meals were handed over, so the provider loses the order's points.
            await _payoutService.AddProviderPenaltyAsync(order, delivery, now);
        }

        _notificationService.Add(report.DonorId, NotificationType.ReportDecided, order.Id);
        if (confirmed && order.TrackDelivery)
            _notificationService.Add(report.DonorId, NotificationType.OrderFailed, order.Id);
        await _reportRepository.SaveChangesAsync();

        if (confirmed)
        {
            if (!(await _paymentService.RefundOrderAsync(order.Id)).Succeeded)
                _logger.LogWarning("Refund of order {OrderId} will be retried by the timer.", order.Id);

            if (report.SuspendProvider && delivery != null)
                await _accountReviewService.UpdateStatusAsync(adminId, delivery.Provider.UserId,
                    new UpdateAccountStatusRequest { Status = ApprovalStatus.Suspended, ReviewNote = $"Report on order {order.Id} confirmed" });
        }

        return ServiceResult<ReportResponse>.Success(ToResponse(report));
    }

    private static ReportResponse ToResponse(Report report) => new()
    {
        Id = report.Id,
        OrderId = report.OrderId,
        DonorName = report.Donor?.Name ?? string.Empty,
        Reason = report.Reason,
        Status = report.Status,
        AdminNote = report.AdminNote,
        SuspendProvider = report.SuspendProvider,
        CreatedAt = report.CreatedAt,
        ReviewedAt = report.ReviewedAt
    };
}
