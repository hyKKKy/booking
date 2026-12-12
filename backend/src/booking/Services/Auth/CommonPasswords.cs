namespace booking.Services.Auth
{
    // The passwords attackers try first. The list is embedded in the assembly, so no external
    // service sees a password and the check cannot be unavailable. See Resources/ for its source.
    public static class CommonPasswords
    {
        private const string ResourceName = "common-passwords.txt";

        private static readonly Lazy<HashSet<string>> List = new(Load);

        // Ignoring case: "Password123" is no harder to guess than "password123".
        public static bool Contains(string password) => List.Value.Contains(password);

        private static HashSet<string> Load()
        {
            using var stream = typeof(CommonPasswords).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
            using var reader = new StreamReader(stream);

            var passwords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.ReadLine() is { } line)
            {
                passwords.Add(line);
            }

            return passwords;
        }
    }
}
