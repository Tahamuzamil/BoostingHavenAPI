using BoostingHaven.Data;
using BoostingHaven.DTOs;
using BoostingHaven.Models;
using BoostingHaven.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using static BoostingHaven.DTOs.AuthDTO;

namespace BoostingHaven.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly BoostingHavenDbContext _db;
        private readonly ILogger<AuthController> _logger;
        private readonly IPasswordHasher<User> _hasher;
        private readonly IJwtTokenService _jwt;

        public AuthController(
            BoostingHavenDbContext db,
            ILogger<AuthController> logger,
            IPasswordHasher<User> hasher,
            IJwtTokenService jwt)
        {
            _db = db;
            _logger = logger;
            _hasher = hasher;
            _jwt = jwt;
        }

        [HttpGet("google-login")]
        public IActionResult GoogleLogin([FromQuery] string returnUrl = "/")
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(GoogleCallback), new { returnUrl })
            };
            return Challenge(properties, GoogleDefaults.AuthenticationScheme);
        }

        [HttpGet("google-callback")]
        public async Task<IActionResult> GoogleCallback([FromQuery] string returnUrl = "/")
        {
            var authenticateResult = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (!authenticateResult.Succeeded)
            {
                return BadRequest("Google authentication failed.");
            }

            var claims = authenticateResult.Principal.Identities.FirstOrDefault()?.Claims;
            var email = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
            var googleId = claims?.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
            var name = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value ?? "Google User";

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(googleId))
            {
                return BadRequest("Required claims not provided by Google.");
            }

            var user = await _db.Users
                .Include(u => u.ExternalAccounts)
                .FirstOrDefaultAsync(u => u.GoogleSubjectId == googleId || u.Email == email);

            if (user == null)
            {
                user = new User
                {
                    DisplayName = name,
                    Email = email,
                    GoogleSubjectId = googleId,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                user.ExternalAccounts.Add(new ExternalAccount
                {
                    Provider = "Google",
                    ProviderSubjectId = googleId,
                    LinkedAt = DateTime.UtcNow,
                });
                await _db.Users.AddAsync(user);
            }
            else
            {
                user.GoogleSubjectId = googleId;
                user.UpdatedAt = DateTime.UtcNow;

                if (!user.ExternalAccounts.Any(ea => ea.Provider == "Google" && ea.ProviderSubjectId == googleId))
                {
                    user.ExternalAccounts.Add(new ExternalAccount
                    {
                        Provider = "Google",
                        ProviderSubjectId = googleId,
                        LinkedAt = DateTime.UtcNow,
                    });
                }
            }

            await _db.SaveChangesAsync();

            _logger.LogInformation("User {Email} logged in with Google (Subject ID: {GoogleId}).", email, googleId);
            return Redirect(returnUrl);
        }

        [HttpGet("discord-login")]
        public IActionResult DiscordLogin([FromQuery] string returnUrl = "/")
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(DiscordCallback), new { returnUrl })
            };
            return Challenge(properties, "Discord");
        }

        [HttpGet("discord-callback")]
        public async Task<IActionResult> DiscordCallback([FromQuery] string returnUrl = "/")
        {
            var authenticateResult = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (!authenticateResult.Succeeded)
            {
                return BadRequest("Discord authentication failed.");
            }

            var claims = authenticateResult.Principal.Identities.FirstOrDefault()?.Claims;
            var discordId = claims?.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
            var email = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
            var name = claims?.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value ?? "Discord User";

            if (string.IsNullOrEmpty(discordId))
            {
                return BadRequest("Required Discord User ID claim was not returned.");
            }

            var user = await _db.Users
                .Include(u => u.ExternalAccounts)
                .FirstOrDefaultAsync(u => u.DiscordUserId == discordId || (email != null && u.Email == email));

            if (user == null)
            {
                user = new User
                {
                    DisplayName = name,
                    Email = email ?? $"{discordId}@discord.boostinghaven.internal",
                    DiscordUserId = discordId,
                    DiscordTag = name,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                user.ExternalAccounts.Add(new ExternalAccount
                {
                    Provider = "Discord",
                    ProviderSubjectId = discordId,
                    LinkedAt = DateTime.UtcNow,
                });
                await _db.Users.AddAsync(user);
            }
            else
            {
                user.DiscordUserId = discordId;
                user.DiscordTag = name;
                user.UpdatedAt = DateTime.UtcNow;

                if (!user.ExternalAccounts.Any(ea => ea.Provider == "Discord" && ea.ProviderSubjectId == discordId))
                {
                    user.ExternalAccounts.Add(new ExternalAccount
                    {
                        Provider = "Discord",
                        ProviderSubjectId = discordId,
                        LinkedAt = DateTime.UtcNow,
                    });
                }
            }

            await _db.SaveChangesAsync();

            _logger.LogInformation("User {Name} logged in with Discord (ID: {DiscordId}).", name, discordId);
            return Redirect(returnUrl);
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> GetCurrentUser()
        {
            // JWT me "sub" claim = UserId (MapInboundClaims = false hai)
            var userId = User.FindFirstValue("sub");
            if (string.IsNullOrEmpty(userId))
            {
                return Ok(new { isAuthenticated = false });
            }

            var dbUser = await _db.Users
                .Include(u => u.ExternalAccounts)
                .FirstOrDefaultAsync(u => u.UserId == userId);

            if (dbUser == null)
            {
                return Ok(new { isAuthenticated = false });
            }

            return Ok(new
            {
                isAuthenticated = true,
                userId = dbUser.UserId,
                displayName = dbUser.DisplayName,
                email = dbUser.Email,
                role = dbUser.Role,
                category = dbUser.Category ?? dbUser.Role ?? "Customer",
                avatarUrl = dbUser.AvatarUrl,
                discordUserId = dbUser.DiscordUserId,
                discordTag = dbUser.DiscordTag,
                linkedProviders = dbUser.ExternalAccounts.Select(ea => ea.Provider).ToList()
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest(new { message = "Email and password are required." });
            }

            var cleanEmail = dto.Email.Trim().ToLower();

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == cleanEmail);

            // Same message dono cases me, taake attacker ko pata na chale email exist karti hai ya nahi
            if (user == null || string.IsNullOrEmpty(user.PasswordHash))
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);
            if (result == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _hasher.HashPassword(user, dto.Password);
                await _db.SaveChangesAsync();
            }

            string userCat = user.Category ?? user.Role ?? "Customer";
            var token = _jwt.CreateToken(user.UserId, user.Email, user.Role ?? userCat);

            return Ok(new
            {
                success = true,
                token,
                user = new
                {
                    id = user.UserId,
                    name = user.DisplayName,
                    email = user.Email,
                    category = userCat,
                    role = user.Role ?? userCat,
                    avatarUrl = user.AvatarUrl,
                    discordTag = user.DiscordTag ?? $"{user.DisplayName}#BH"
                }
            });
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email))
            {
                return BadRequest(new { message = "Email is required." });
            }

            if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
            {
                return BadRequest(new { message = "Password must be at least 6 characters." });
            }

            var cleanEmail = dto.Email.Trim().ToLower();
            var exists = await _db.Users.AnyAsync(u => u.Email.ToLower() == cleanEmail);
            if (exists)
            {
                return Conflict(new { message = "An account with this email already exists." });
            }

            // Public register se sirf Customer ya Player ban sakta hai, Admin kabhi nahi
            string cat = "Customer";
            if (!string.IsNullOrWhiteSpace(dto.Category) &&
                (dto.Category.Equals("Player", StringComparison.OrdinalIgnoreCase) ||
                 dto.Category.Equals("P", StringComparison.OrdinalIgnoreCase)))
            {
                cat = "Player";
            }

            var newUser = new User
            {
                UserId = Guid.NewGuid().ToString(),
                DisplayName = !string.IsNullOrWhiteSpace(dto.Name) ? dto.Name : dto.Email.Split('@')[0],
                Email = dto.Email.Trim(),
                Role = cat,
                Category = cat,
                Status = "Active",
                AvatarUrl = dto.AvatarUrl,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            newUser.PasswordHash = _hasher.HashPassword(newUser, dto.Password);

            await _db.Users.AddAsync(newUser);

            if (cat == "Player")
            {
                var proProfile = new PlayerProfile
                {
                    UserId = newUser.UserId,
                    ProNickname = newUser.DisplayName,
                    PlatformSpecialty = dto.PlatformSpecialty ?? "PS5",
                    CompetitiveRankTier = dto.CompetitiveRankTier ?? "Top 200 Global",
                    WeekendLeagueAverageWins = 16,
                    WinRatePercentage = 98.5m,
                    ApplicationStatus = "Approved",
                    AvatarUrl = dto.AvatarUrl,
                    RankProofPictureUrl = dto.RankProofPictureUrl,
                    VpnResidentialCountry = "United Kingdom",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await _db.PlayerProfiles.AddAsync(proProfile);
            }

            await _db.SaveChangesAsync();

            var token = _jwt.CreateToken(newUser.UserId, newUser.Email, newUser.Role!);

            return Ok(new
            {
                success = true,
                token,
                user = new
                {
                    id = newUser.UserId,
                    name = newUser.DisplayName,
                    email = newUser.Email,
                    category = newUser.Category,
                    role = newUser.Role,
                    avatarUrl = newUser.AvatarUrl,
                    rankProofPictureUrl = dto.RankProofPictureUrl,
                    discordTag = $"{newUser.DisplayName}#BH"
                }
            });
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            // JWT stateless hota hai, asli logout frontend me token delete karne se hota hai
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Ok(new { message = "Logged out successfully" });
        }
    }
}