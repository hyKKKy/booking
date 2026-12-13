namespace booking.Services.Email
{
    public static class EmailServiceCollectionExtensions
    {
        public static IServiceCollection AddEmail(this IServiceCollection services)
        {
            services.AddOptions<EmailOptions>()
                .BindConfiguration(EmailOptions.SectionName)
                .ValidateDataAnnotations()
                .Validate<IHostEnvironment>(
                    (options, environment) => environment.IsDevelopment() || options.Security != SmtpSecurity.None,
                    "Email:Security can be None only in Development: the password and the links would travel in clear.")
                .Validate<IHostEnvironment>(
                    (options, environment) => !environment.IsProduction()
                        || options.WebBaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase),
                    "In production Email:WebBaseUrl must use https.")
                .ValidateOnStart();
            services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
            services.AddScoped<IEmailOutbox, EmailOutbox>();
            services.AddHostedService<EmailSenderService>();
            return services;
        }
    }
}
