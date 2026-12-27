using Fms.Shared.Http;

namespace Fms.Labs.Models;

internal static class LabRules
{
    internal static readonly Refusal Missing = Refusal.Missing;
    internal static readonly Refusal SelfReview = new(403, "Bạn là người đặt nên người khác phải duyệt.");
    internal static readonly Refusal Stopped = new(409, "Phòng này đang ngừng dùng.");
    internal static readonly Refusal Past = new(409, "Ngày sử dụng đã qua.");
    internal static Refusal TooSmall(int capacity) => new(400, $"Phòng chỉ có {capacity} chỗ.");
    internal static readonly Refusal BookingState = new(409, "Trạng thái lịch đặt phòng không cho phép thao tác này.");
    internal static readonly Refusal ReportState = new(409, "Trạng thái phiếu báo hỏng không cho phép thao tác này.");

    internal static bool CanManage(LabScope scope) => scope.Role == "Admin";
    internal static bool CanBook(LabScope scope) => scope.Role is "Lecturer" or "DepartmentHead" or "Secretary";
    /// <summary>Admin IT keeps the rooms and the equipment. What people use them for is not their business.</summary>
    internal static bool SeesUse(LabScope scope) => scope.Role != "Admin";
    internal static bool CanReport(LabScope scope) => SeesUse(scope);
    internal static bool CanHandle(LabScope scope) => scope.Role == "Secretary";
    internal static bool CanDecide(LabScope scope) => scope.Role is "Secretary" or "ViceDean";
    internal static bool CanChangeBooking(LabScope scope, Guid author) => scope.Role == "Secretary" || CanBook(scope) && scope.Person == author;
    internal static bool MayEdit(string status) => status == "PENDING";
    internal static bool MayCancel(string status, DateOnly day, DateOnly today) => status is "PENDING" or "APPROVED" && day >= today;
    internal static bool MayStart(string status) => status == "NEW";
    internal static bool MayFinish(string status) => status == "IN_PROGRESS";

    internal const string DecidableBooking = "(b.status='PENDING' AND b.booked_by<>@person AND @mayDecide)";
    internal const string Approvers = "(a.role='Secretary' OR (a.role='ViceDean' AND a.portfolio='facilities'))";
    internal static bool IsCondition(string? condition) => condition is "WORKING" or "BROKEN";
}
