namespace BoostingHaven.DTOs
{
    public class AdminDTOs
    {
       
        public record AssignBoosterRequest(string PlayerId, string? Notes);

        public record UpdateStatusRequest(string NewStatus, string? Notes);

        public record ApproveOrderRequest(string? Remarks);

        public record AdminRemarkRequest(string Remark);

        public record UpdateBoosterStatusRequest(string Status, decimal? CommissionRate, bool? IsAvailable);
    }
}

