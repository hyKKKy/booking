using booking.Common;
using booking.Data;
using booking.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using booking.Infrastructure;
using booking.Services.Audit;
using booking.Services.Auth;
using booking.Services.Email;
using booking.Services.Inventory;
using booking.Services.Payments;
using booking.Services.Photos;
using booking.Services.Reviews;
using booking.Services.Rooms;
using booking.Services.Bookings;
using booking.Services.Pricing;
using booking.Services.Properties;
using booking.Services.Search;
using booking.Services.Storage;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is not set. Use user secrets or the ConnectionStrings__DefaultConnection environment variable.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddScoped<IEmailConfirmationService, EmailConfirmationService>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<IAuditLog, AuditLog>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddEmail();
builder.Services.AddFileStorage();
builder.Services.AddSingleton<ImageProcessor>();
builder.Services.AddScoped<IPhotoService, PhotoService>();

// Registered before AddIdentityCore, which would otherwise add Identity's own hasher.
builder.Services.AddScoped<IPasswordHasher<User>, BcryptPasswordHasher>();
builder.Services.AddIdentityCore<User>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.User.AllowedUserNameCharacters = string.Empty; // the user name is the email
        // Password rules live in RegisterDto; Identity must not add its own.
        options.Password.RequiredLength = UserLimits.PasswordMin;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredUniqueChars = 1;
        // LoginService does the counting itself; these keep Identity's own lockout calls consistent with it.
        options.Lockout.MaxFailedAccessAttempts = AuthLimits.MaxFailedLogins;
        options.Lockout.DefaultLockoutTimeSpan = AuthLimits.LockoutDuration;
    })
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddScoped<IPricingService, PricingService>();
builder.Services.AddScoped<IPriceOverrideService, PriceOverrideService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IInvitationService, InvitationService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<BookingOptions>()
    .BindConfiguration(BookingOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddHostedService<HoldExpiryService>();
builder.Services.AddOptions<PaymentOptions>()
    .BindConfiguration(PaymentOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate<IHostEnvironment>(
        (options, environment) => !environment.IsProduction() || options.AllowFakeProvider,
        "There is no real payment provider yet. Set Payments:AllowFakeProvider to run without taking money.")
    .ValidateOnStart();
builder.Services.AddSingleton<FakePaymentGateway>();
builder.Services.AddSingleton<IPaymentGateway>(services => services.GetRequiredService<FakePaymentGateway>());
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddHostedService<RefundService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});


builder.Services.AddTrustedProxies(builder.Configuration);
builder.Services.AddApiRateLimiting();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new TrimmingStringConverter());
});

var app = builder.Build();

// Fails at start, not on the first request that needs a token. HS256 needs a key of at least 256 bits.
if (Encoding.UTF8.GetByteCount(app.Configuration["Jwt:Key"] ?? "") < 32)
{
    throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 bytes.");
}

// Opt-in: applies pending EF migrations before the first request. Meant for the local Docker setup,
// where nothing else runs "dotnet ef database update". Off by default.
if (builder.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
// First, so that everything after it sees the client's address and not the proxy's.
app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Booking API");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();   // first "who are you": validate the token
app.UseAuthorization();    // then "what are you allowed to do": check permissions
app.UseRateLimiter();      // after authentication, so the booking limit can count per user

app.MapControllers();

app.Run();

// Makes the entry point visible to WebApplicationFactory in the integration tests.
public partial class Program;
