namespace BoostingHaven.DTOs
{
    public class PlayersDTOs
    {

        
        // PlayerId ab body me nahi, token (sub) se aata hai
        public record ClaimOrderRequest(string OrderId, string? VpnLocation);

        public record UpdateProgressRequest(
            string OrderId,
            string MatchScoreLabel,
            int ProgressPercentage,
            int MatchesWon,
            int MatchesLost,
            string? BoosterComment,
            string? VpnCity);

        public record CompleteOrderRequest(
            string OrderId,
            string ProofFileName,
            string ProofFileUrl,
            string? ProofNotes);

        public record UpdateProfilePicturesRequest(
            string? AvatarUrl,
            string? RankProofPictureUrl);
    }
}

