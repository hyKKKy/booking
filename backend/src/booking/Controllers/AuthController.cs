using System.Security.Claims;
using booking.Data;
using booking.DTOs.Auth;
using booking.Entities;
using booking.Infrastructure;
using booking.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace booking.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private const string InvalidCredentials = "Invalid email or password.";
        private const string EmailTaken = "Email is already taken.";
        private const string InvalidRefreshToken = "Invalid refresh token.";

        private readonly UserManager<User> _userManager;
        private readonly ILoginService _loginService;
        private readonly ITokenService _tokenService;
        private readonly IRefreshTokenService _refreshTokens;
        private readonly IEmailConfirmationService _confirmations;
        private readonly IPasswordService _passwords;
        private readonly AppDbContext _context;

        public AuthController(
            UserManager<User> userManager,
            ILoginService loginService,
            ITokenService tokenService,
            IRefreshTokenService refreshTokens,
            IEmailConfirmationService confirmations,
            IPasswordService passwords,
            AppDbContext context)
        {
            _userManager = userManager;
            _loginService = loginService;
            _tokenService = tokenService;
            _refreshTokens = refreshTokens;
            _confirmations = confirmations;
            _passwords = passwords;
            _context = context;
        }

        private static UserDto ToDto(User user)
        {
            return new UserDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email!,
                EmailConfirmed = user.EmailConfirmed,
                Role = user.Role
            };
        }

        // Emails are compared in lower case, because PostgreSQL text comparison is case-sensitive.
        private static string NormalizeEmail(string email) => email.ToLowerInvariant();

        private TokenDto Tokens(User user, string refreshToken) => new()
        {
            AccessToken = _tokenService.GenerateToken(user),
            RefreshToken = refreshToken,
            ExpiresIn = (int)AuthLimits.AccessTokenLifetime.TotalSeconds
        };

        [HttpPost("register")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Register(RegisterDto dto, CancellationToken cancellationToken)
        {
            var email = NormalizeEmail(dto.Email);
            User user = new User
            {
                Name = dto.Name,
                Email = email,
                UserName = email
            };

            // The account and the email that confirms it are saved together.
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            IdentityResult result;
            try
            {
                result = await _userManager.CreateAsync(user, dto.Password);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Two registrations with the same email passed Identity's check together.
                return Problem(detail: EmailTaken, statusCode: StatusCodes.Status409Conflict);
            }

            if (!result.Succeeded)
            {
                if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                        or nameof(IdentityErrorDescriber.DuplicateUserName)))
                {
                    return Problem(detail: EmailTaken, statusCode: StatusCodes.Status409Conflict);
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(error.Code, error.Description);
                }

                return ValidationProblem(ModelState);
            }

            // If the address is at its daily limit, the account is still made and can ask for the link later.
            await _confirmations.IssueAsync(user.Id, email, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // The new user reads their own profile at /me once signed in.
            return CreatedAtAction(nameof(Me), null, ToDto(user));
        }

        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType<TokenDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login(LoginDto dto, CancellationToken cancellationToken)
        {
            var user = await _loginService.CheckCredentialsAsync(NormalizeEmail(dto.Email), dto.Password, cancellationToken);
            if (user == null)
            {
                return Unauthorized(InvalidCredentials);
            }

            var refreshToken = await _refreshTokens.IssueAsync(user, cancellationToken);
            return refreshToken == null ? Unauthorized(InvalidCredentials) : Ok(Tokens(user, refreshToken));
        }

        [HttpPost("refresh")]
        [EnableRateLimiting(RateLimitPolicies.Session)]
        [ProducesResponseType<TokenDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Refresh(RefreshDto dto, CancellationToken cancellationToken)
        {
            var rotation = await _refreshTokens.RotateAsync(dto.RefreshToken, cancellationToken);
            if (rotation == null)
            {
                return Unauthorized(InvalidRefreshToken);
            }

            return Ok(Tokens(rotation.User, rotation.RefreshToken));
        }

        // Needs no access token: the client may sign out after it has expired.
        [HttpPost("logout")]
        [EnableRateLimiting(RateLimitPolicies.Session)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Logout(RefreshDto dto, CancellationToken cancellationToken)
        {
            await _refreshTokens.RevokeAsync(dto.RefreshToken, cancellationToken);
            return NoContent();
        }

        [Authorize]
        [HttpPost("logout-all")]
        [EnableRateLimiting(RateLimitPolicies.Session)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return Unauthorized();
            }

            await _refreshTokens.RevokeAllAsync(userId, cancellationToken);
            return NoContent();
        }

        [Authorize]
        [HttpPost("email-confirmation")]
        [EnableRateLimiting(RateLimitPolicies.Email)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> SendConfirmation(CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _confirmations.ResendAsync(actor.UserId, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        // Needs a signed-in user as well as the link: otherwise whoever registered someone else's address
        // would get it confirmed as soon as its owner clicked the email.
        [Authorize]
        [HttpPost("email-confirmation/confirm")]
        [EnableRateLimiting(RateLimitPolicies.Session)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ConfirmEmail(ConfirmEmailDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _confirmations.ConfirmAsync(actor.UserId, dto.Token, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        // Answers the same for every address, registered or not.
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimitPolicies.Email)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto, CancellationToken cancellationToken)
        {
            await _passwords.RequestResetAsync(NormalizeEmail(dto.Email), cancellationToken);
            return NoContent();
        }

        // The link alone is the proof: the owner of the mailbox may not be signed in.
        [HttpPost("reset-password")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ResetPassword(ResetPasswordDto dto, CancellationToken cancellationToken)
        {
            var result = await _passwords.ResetAsync(dto.Token, dto.NewPassword, cancellationToken);
            return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
        }

        // Ends every session, then starts a new one for the caller, who stays signed in.
        [Authorize]
        [HttpPost("change-password")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType<TokenDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto dto, CancellationToken cancellationToken)
        {
            var actor = this.GetActor();
            if (actor == null)
            {
                return Unauthorized();
            }

            var result = await _passwords.ChangeAsync(
                actor.UserId, dto.CurrentPassword, dto.NewPassword, cancellationToken);
            if (!result.IsSuccess)
            {
                return this.ToProblem(result.Error!);
            }

            var user = await _userManager.FindByIdAsync(actor.UserId.ToString());
            if (user == null)
            {
                return Unauthorized();
            }

            var refreshToken = await _refreshTokens.IssueAsync(user, cancellationToken);
            return refreshToken == null ? Unauthorized() : Ok(Tokens(user, refreshToken));
        }

        [Authorize]
        [HttpGet("me")]
        [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Me(CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return NotFound();
            }

            return Ok(ToDto(user));
        }
    }
}
