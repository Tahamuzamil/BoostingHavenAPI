namespace BoostingHaven.DTOs
{
    public class OrderDTOs
    {
       
        public record CreateSessionRequest(
            string ServiceId,
            string ServiceName,
            decimal Price,
            string Platform,
            string TargetChannel);

        // UserId abhi bhi yahan hai taake frontend na toote, lekin server isko ignore karta hai.
        // Logged-in user ka ID token (sub) se aata hai.
        public record CreateFullOrderDto(
            string? OrderNumber,
            string? UserId,
            string ServiceId,
            string ServiceName,
            decimal Price,
            string? Platform,
            string? ContactMethod,
            string? PaymentMethod,
            string? CustomerName,
            string? CustomerEmail,
            string? GamerTag,
            string? Credentials,
            string? DiscordUserId,
            string? WhatsAppReference,
            Dictionary<string, string>? Requirements);

        public record CreateWhatsAppOrderDto(
            string OrderReference,
            string ServiceId,
            string ServiceName,
            decimal Price,
            string Platform,
            string? CustomerName,
            string? CustomerEmail);

        public record CreateDiscordOrderDto(
            string OrderReference,
            string ServiceId,
            string ServiceName,
            decimal Price,
            string Platform,
            string? GamerTag,
            string? DiscordUserId);

        // Sender ID aur role ab body se nahi, token se aate hain
        public record SendMessageDto(string MessageText, bool IsAdminOnly = false);
    }
}

