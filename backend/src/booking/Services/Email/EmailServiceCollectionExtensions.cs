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
                    (options, environment) => !environment.IsProduction()
                        || (options.Security != SmtpSecurity.None
                            && options.WebBaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)),
                    "In production Email:Security cannot be None and Email:WebBaseUrl must use https.")
                .ValidateOnStart();
            services.AddSingleton<IEmailTransport, SmtpEmailTransport>();
            services.AddScoped<IEmailOutbox, EmailOutbox>();
            services.AddHostedService<EmailSenderService>();
            return services;
        }
    }
}
