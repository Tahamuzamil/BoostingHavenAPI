using BoostingHaven.Data;
using BoostingHaven.DTOs;
using BoostingHaven.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using static BoostingHaven.DTOs.PlayersDTOs;

namespace BoostingHaven.Controllers
{
    [ApiController]
    [Authorize(Roles = "Player,Admin")]
    [Route("api/[controller]")]
    public class PlayerController : ControllerBase
    {
        private readonly BoostingHavenDbContext _db;
        private readonly ILogger<PlayerController> _logger;

        public PlayerController(BoostingHavenDbContext db, ILogger<PlayerController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // Token se current user ka ID aur role (MapInboundClaims = false hai)
        private string CurrentUserId => User.FindFirstValue("sub") ?? string.Empty;
        private bool IsAdmin => User.IsInRole("Admin");

        // 1. Available Open Orders that any approved Booster can claim
        [HttpGet("available-orders")]
        public async Task<IActionResult> GetAvailableOrders()
        {
            var orders = await _db.Orders
                .AsNoTracking()
                .Where(o => (o.Status == "Pending" || o.Status == "Open") && o.AssignedPlayerId == null)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new
                {
                    orderId = o.OrderId,
                    orderNumber = o.OrderNumber,
                    serviceName = o.ServiceName,
                    platform = o.Platform,
                    price = o.PriceSnapshot,
                    gamerTag = o.GamerTag,
                    contactMethod = o.ContactMethod,
                    createdAt = o.CreatedAt
                })
                .ToListAsync();

            return Ok(orders);
        }

        // 2. Orders assigned to a specific booster (sirf apne, Admin kisi ke bhi)
        [HttpGet("my-orders/{playerId}")]
        public async Task<IActionResult> GetMyOrders(string playerId)
        {
            if (!IsAdmin && playerId != CurrentUserId) return Forbid();

            var orders = await _db.Orders
                .AsNoTracking()
                .Where(o => o.AssignedPlayerId == playerId)
                .OrderByDescending(o => o.UpdatedAt)
                .Select(o => new
                {
                    orderId = o.OrderId,
                    orderNumber = o.OrderNumber,
                    serviceName = o.ServiceName,
                    platform = o.Platform,
                    price = o.PriceSnapshot,
                    status = o.Status,
                    currentScore = o.CurrentScore,
                    progress = o.ProgressPercentage,
                    vpnLocation = o.BoosterVpnLocation,
                    gamerTag = o.GamerTag,
                    assignedAt = o.AssignedAt,
                    completedAt = o.CompletedAt,
                    proofs = o.Proofs.Select(p => new
                    {
                        proofId = p.ProofId,
                        fileName = p.FileName,
                        fileUrl = p.FileUrl,
                        approved = p.AdminApproved,
                        uploadedAt = p.UploadedAt
                    }),
                    matchLogs = o.MatchLogs.OrderByDescending(m => m.LoggedAt).Select(m => new
                    {
                        matchNumber = m.MatchNumber,
                        result = m.Result,
                        scoreLabel = m.MatchScoreLabel,
                        comment = m.BoosterComment,
                        loggedAt = m.LoggedAt
                    })
                })
                .ToListAsync();

            return Ok(orders);
        }

        // 3. Claim Order (sirf approved Player)
        [Authorize(Roles = "Player")]
        [HttpPost("claim")]
        public async Task<IActionResult> ClaimOrder([FromBody] ClaimOrderRequest req)
        {
            var playerId = CurrentUserId;

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == req.OrderId);
            if (order == null)
            {
                return NotFound("Order not found.");
            }

            if (order.AssignedPlayerId != null)
            {
                return BadRequest("This order has already been claimed by another booster.");
            }

            if (order.Status != "Pending" && order.Status != "Open")
            {
                return BadRequest($"This order cannot be claimed (status: {order.Status}).");
            }

            var player = await _db.Users.FirstOrDefaultAsync(u => u.UserId == playerId);
            var proProfile = await _db.PlayerProfiles.FirstOrDefaultAsync(p => p.UserId == playerId);

            if (proProfile == null || proProfile.ApplicationStatus != "Approved")
            {
                return StatusCode(403, new { message = "Your booster profile is not approved yet." });
            }

            var oldStatus = order.Status;

            order.AssignedPlayerId = playerId;
            order.Status = "InProgress";
            order.AssignedAt = DateTime.UtcNow;
            order.StartedAt = DateTime.UtcNow;
            order.UpdatedAt = DateTime.UtcNow;
            order.BoosterVpnLocation = req.VpnLocation ?? proProfile.VpnResidentialCountry ?? "United Kingdom (Residential)";
            order.CurrentScore = $"Booster {proProfile.ProNickname ?? player?.DisplayName ?? "Assigned"} Connected & Playing Match 1";

            proProfile.ActiveOrdersCount += 1;

            _db.OrderAuditLogs.Add(new OrderAuditLog
            {
                OrderId = order.OrderId,
                ActorUserId = playerId,
                ActorRole = "Player",
                ActionType = "Claimed",
                OldStatus = oldStatus,
                NewStatus = "InProgress",
                Description = $"Order #{order.OrderNumber} claimed by booster {proProfile.ProNickname ?? player?.DisplayName}.",
                Timestamp = DateTime.UtcNow
            });

            _db.OrderStatusHistory.Add(new OrderStatusHistory
            {
                OrderId = order.OrderId,
                PreviousStatus = oldStatus,
                NewStatus = "InProgress",
                ChangedByUserId = playerId,
                ChangedAt = DateTime.UtcNow,
                Notes = $"Order claimed by booster {proProfile.ProNickname ?? player?.DisplayName}."
            });

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Order #{order.OrderNumber} successfully claimed!",
                orderId = order.OrderId,
                orderNumber = order.OrderNumber,
                status = order.Status,
                currentScore = order.CurrentScore
            });
        }

        // 4. Update Match Progress (assigned player ya Admin)
        [HttpPost("update-progress")]
        public async Task<IActionResult> UpdateProgress([FromBody] UpdateProgressRequest req)
        {
            var playerId = CurrentUserId;

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == req.OrderId);
            if (order == null) return NotFound("Order not found.");

            // Role token se check hota hai, DB ke user se ya body se nahi
            if (!IsAdmin && order.AssignedPlayerId != playerId)
            {
                return StatusCode(403, new { message = "You are not assigned to this order." });
            }

            if (order.Status != "InProgress")
            {
                return BadRequest($"Progress can only be updated while order is InProgress (status: {order.Status}).");
            }

            if (req.MatchesWon < 0 || req.MatchesLost < 0)
            {
                return BadRequest("Matches won/lost cannot be negative.");
            }

            var progress = Math.Clamp(req.ProgressPercentage, 0, 100);

            order.CurrentScore = req.MatchScoreLabel;
            order.ProgressPercentage = progress;
            order.UpdatedAt = DateTime.UtcNow;

            _db.OrderMatchLogs.Add(new OrderMatchLog
            {
                OrderId = order.OrderId,
                PlayerId = playerId,
                MatchNumber = req.MatchesWon + req.MatchesLost,
                Result = req.MatchesWon > 0 ? "Win" : "InProgress",
                MatchScoreLabel = req.MatchScoreLabel,
                CurrentTotalWins = req.MatchesWon,
                CurrentTotalLosses = req.MatchesLost,
                ProgressPercentage = progress,
                BoosterComment = req.BoosterComment,
                VpnCity = req.VpnCity,
                LoggedAt = DateTime.UtcNow
            });

            _db.OrderAuditLogs.Add(new OrderAuditLog
            {
                OrderId = order.OrderId,
                ActorUserId = playerId,
                ActorRole = IsAdmin ? "Admin" : "Player",
                ActionType = "ProgressUpdated",
                OldStatus = order.Status,
                NewStatus = order.Status,
                Description = $"Match progress logged: {req.MatchScoreLabel} ({progress}%)",
                Timestamp = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = "Progress updated successfully.",
                currentScore = order.CurrentScore,
                progress = order.ProgressPercentage
            });
        }

        // 5. Complete Order & Attach Proof (assigned player ya Admin)
        [HttpPost("complete")]
        public async Task<IActionResult> CompleteOrder([FromBody] CompleteOrderRequest req)
        {
            var playerId = CurrentUserId;

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == req.OrderId);
            if (order == null) return NotFound("Order not found.");

            if (!IsAdmin && order.AssignedPlayerId != playerId)
            {
                return StatusCode(403, new { message = "You are not assigned to this order." });
            }

            if (order.Status != "InProgress")
            {
                return BadRequest($"Only an InProgress order can be completed (status: {order.Status}).");
            }

            if (string.IsNullOrWhiteSpace(req.ProofFileUrl) || string.IsNullOrWhiteSpace(req.ProofFileName))
            {
                return BadRequest("Proof file name and URL are required.");
            }

            var oldStatus = order.Status;

            order.Status = "UnderReview";
            order.ProgressPercentage = 100;
            order.CurrentScore = "Service 100% Completed • Proof Attached • Pending Admin Verification";
            order.UpdatedAt = DateTime.UtcNow;

            _db.OrderProofs.Add(new OrderProof
            {
                OrderId = order.OrderId,
                UploadedByUserId = playerId,
                ProofType = "Screenshot",
                FileName = req.ProofFileName,
                FileUrl = req.ProofFileUrl,
                Notes = req.ProofNotes ?? "Final match result screenshot proof",
                AdminApproved = false,
                UploadedAt = DateTime.UtcNow
            });

            // Earning hamesha assigned booster ki banti hai (Admin complete kare tab bhi)
            var earningPlayerId = order.AssignedPlayerId ?? playerId;

            var existingEarning = await _db.PlayerEarnings.FirstOrDefaultAsync(e => e.OrderId == order.OrderId);
            if (existingEarning == null)
            {
                var profile = await _db.PlayerProfiles.FirstOrDefaultAsync(p => p.UserId == earningPlayerId);
                var commissionRate = profile?.CommissionRate ?? 70.0m;
                var payout = Math.Round(order.PriceSnapshot * (commissionRate / 100m), 2);

                _db.PlayerEarnings.Add(new PlayerEarning
                {
                    PlayerId = earningPlayerId,
                    OrderId = order.OrderId,
                    OrderPriceSnapshot = order.PriceSnapshot,
                    CommissionRate = commissionRate,
                    PlayerPayoutAmount = payout,
                    PlatformFeeAmount = order.PriceSnapshot - payout,
                    PayoutStatus = "Pending",
                    CreatedAt = DateTime.UtcNow
                });
            }

            _db.OrderAuditLogs.Add(new OrderAuditLog
            {
                OrderId = order.OrderId,
                ActorUserId = playerId,
                ActorRole = IsAdmin ? "Admin" : "Player",
                ActionType = "ProofUploaded",
                OldStatus = oldStatus,
                NewStatus = "UnderReview",
                Description = $"Order completed by booster. Proof attached: {req.ProofFileName}.",
                Timestamp = DateTime.UtcNow
            });

            _db.OrderStatusHistory.Add(new OrderStatusHistory
            {
                OrderId = order.OrderId,
                PreviousStatus = oldStatus,
                NewStatus = "UnderReview",
                ChangedByUserId = playerId,
                ChangedAt = DateTime.UtcNow,
                Notes = "Order submitted for admin review with proof."
            });

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = "Order marked complete and submitted for admin review.",
                orderId = order.OrderId,
                status = order.Status
            });
        }

        // 6. Booster Profile & Earnings Summary (sirf apni, Admin kisi ki bhi)
        [HttpGet("earnings/{playerId}")]
        public async Task<IActionResult> GetPlayerEarnings(string playerId)
        {
            if (!IsAdmin && playerId != CurrentUserId) return Forbid();

            var profile = await _db.PlayerProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == playerId);
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == playerId);
            var earnings = await _db.PlayerEarnings
                .AsNoTracking()
                .Where(e => e.PlayerId == playerId)
                .Include(e => e.Order)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync();

            var totalEarned = earnings
                .Where(e => e.PayoutStatus == "Paid" || e.PayoutStatus == "Approved")
                .Sum(e => e.PlayerPayoutAmount);
            var pendingPayout = earnings
                .Where(e => e.PayoutStatus == "Pending")
                .Sum(e => e.PlayerPayoutAmount);

            return Ok(new
            {
                proNickname = profile?.ProNickname ?? user?.DisplayName ?? "Verified Pro",
                avatarUrl = profile?.AvatarUrl ?? user?.AvatarUrl,
                rankProofPictureUrl = profile?.RankProofPictureUrl,
                tier = profile?.CompetitiveRankTier ?? "Top 200 Global",
                winRate = profile?.WinRatePercentage ?? 98.5m,
                totalEarned,
                pendingPayout,
                commissionRate = profile?.CommissionRate ?? 70.0m,
                earningsList = earnings.Select(e => new
                {
                    orderNumber = e.Order?.OrderNumber,
                    service = e.Order?.ServiceName,
                    orderAmount = e.OrderPriceSnapshot,
                    payout = e.PlayerPayoutAmount,
                    status = e.PayoutStatus,
                    createdAt = e.CreatedAt
                })
            });
        }

        // 7. Update Player Avatar and Rank Proof Pictures (sirf apni)
        [HttpPost("update-pictures")]
        public async Task<IActionResult> UpdatePictures([FromBody] UpdateProfilePicturesRequest req)
        {
            var playerId = CurrentUserId;

            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == playerId);
            if (user == null) return NotFound("Player not found.");

            if (!string.IsNullOrWhiteSpace(req.AvatarUrl)) user.AvatarUrl = req.AvatarUrl;

            var profile = await _db.PlayerProfiles.FirstOrDefaultAsync(p => p.UserId == playerId);
            if (profile != null)
            {
                if (!string.IsNullOrWhiteSpace(req.AvatarUrl)) profile.AvatarUrl = req.AvatarUrl;
                if (!string.IsNullOrWhiteSpace(req.RankProofPictureUrl)) profile.RankProofPictureUrl = req.RankProofPictureUrl;
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = "Player pictures updated successfully.",
                avatarUrl = user.AvatarUrl,
                rankProofPictureUrl = profile?.RankProofPictureUrl
            });
        }
    }
}