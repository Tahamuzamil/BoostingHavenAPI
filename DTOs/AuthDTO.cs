namespace BoostingHaven.DTOs
{
    public class AuthDTO
    {

 public record LoginDto(string Email, string? Password);

        public record RegisterDto(
            string Name,
            string Email,
            string? Password,
            string? Category,
            string? AvatarUrl,
            string? RankProofPictureUrl,
            string? PlatformSpecialty,
            string? CompetitiveRankTier);
    }


}
