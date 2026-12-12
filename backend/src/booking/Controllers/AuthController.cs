using System.Security.Claims;
using booking.Data;
using booking.DTOs.Auth;
using booking.Entities;
using booking.Infrastructure;
using booking.Services.Auth;
using Microsoft.AspNetCore.Authorization;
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

        private readonly AppDbContext _context;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;

        public AuthController(AppDbContext context, IPasswordHasher passwordHasher, ITokenService tokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
        }

        private static UserDto ToDto(User user)
        {
            return new UserDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role
            };
        }

        // Emails are compared in lower case, because PostgreSQL text comparison is case-sensitive.
        private static string NormalizeEmail(string email) => email.ToLowerInvariant();

        [HttpPost("register")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Register(RegisterDto dto, CancellationToken cancellationToken)
        {
            var email = NormalizeEmail(dto.Email);

            bool emailTaken = await _context.Users.AnyAsync(u => u.Email == email, cancellationToken);
            if (emailTaken)
            {
                return Problem(detail: EmailTaken, statusCode: StatusCodes.Status409Conflict);
            }

            User user = new User
            {
                Name = dto.Name,
                Email = email,
                PasswordHash = _passwordHasher.Hash(dto.Password)
            };
            _context.Users.Add(user);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Two registrations with the same email passed the check above together.
                return Problem(detail: EmailTaken, statusCode: StatusCodes.Status409Conflict);
            }

            // The new user reads their own profile at /me once signed in.
            return CreatedAtAction(nameof(Me), null, ToDto(user));
        }

        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login(LoginDto dto, CancellationToken cancellationToken)
        {
            var email = NormalizeEmail(dto.Email);
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

            if (user == null)
            {
                _passwordHasher.SpendVerificationTime(dto.Password);
                return Unauthorized(InvalidCredentials);
            }

            if (!_passwordHasher.Verify(dto.Password, user.PasswordHash))
            {
                return Unauthorized(InvalidCredentials);
            }

            string token = _tokenService.GenerateToken(user);
            return Ok(new { Token = token });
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

            var user = await _context.Users.FindAsync([userId], cancellationToken);
            if (user == null)
            {
                return NotFound();
            }

            return Ok(ToDto(user));
        }
    }
}
