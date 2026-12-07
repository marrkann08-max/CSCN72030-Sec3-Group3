using System.Security.Cryptography;
using Watershield.Core.History;

namespace Watershield.Core.Security;

public enum UserRole
{
    Operator,
    Dispatcher,
    FieldCrew,
    Administrator
}

public enum Permission
{
    Dashboard,
    Devices,
    Map,
    Alarms,
    Control,
    Acknowledge,
    History,
    ManageUsers,
    ApproveRecommendation,
    ManageSettings
}

public sealed record UserSession(
    string Username, UserRole Role)
{
    public bool Allows(Permission permission) =>
        permission switch
        {
            Permission.Dashboard or Permission.Devices
                or Permission.Map or Permission.Alarms => true,

            Permission.Control or Permission.Acknowledge =>
                Role is UserRole.Operator
                    or UserRole.Dispatcher
                    or UserRole.Administrator,

            Permission.History or Permission.ManageUsers or Permission.ManageSettings =>
                Role == UserRole.Administrator,

            Permission.ApproveRecommendation =>
                Role is UserRole.Dispatcher
                    or UserRole.Administrator,

            _ => false
        };
}

public static class Passwords
{
    private const int Iterations = 600000;

    public static string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password)
            || password.Length < 12
            || password.Length > 256)
            throw new ArgumentException(
                "Use a password between 12 and 256 characters.");

        byte[] salt = RandomNumberGenerator.GetBytes(16);

        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password, salt, Iterations,
            HashAlgorithmName.SHA256, 32);

        return $"{Iterations}."
            + $"{Convert.ToBase64String(salt)}."
            + $"{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(
        string password, string stored)
    {
        if (password.Length > 256)
            return false;

        try
        {
            string[] parts = stored.Split('.');

            if (parts.Length != 3
                || !int.TryParse(parts[0], out int rounds)
                || rounds is < 100000 or > 2000000)
                return false;

            byte[] salt =
                Convert.FromBase64String(parts[1]);

            byte[] expected =
                Convert.FromBase64String(parts[2]);

            if (salt.Length != 16 || expected.Length != 32)
                return false;

            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, rounds,
                HashAlgorithmName.SHA256, 32);

            return CryptographicOperations.FixedTimeEquals(
                actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class AuthService
{
    private readonly IEventRepository repository;
    private readonly EventLogger logger;
    private readonly SemaphoreSlim gate = new(1, 1);

    public UserSession? Current { get; private set; }

    public AuthService(
        IEventRepository repository, EventLogger logger)
    {
        this.repository = repository;
        this.logger = logger;
    }

    public Task<bool> NeedsSetupAsync() => Task.Run(() =>
    {
        repository.Initialize();
        return !repository.HasUsers();
    });

    public async Task<bool> LoginAsync(
        string username, string password)
    {
        await gate.WaitAsync();

        try
        {
            Current = null;

            return await Task.Run(() =>
            {
                StoredUser? user =
                    repository.FindUser(username.Trim());

                bool valid =
                    user is not null
                    && Passwords.Verify(
                        password, user.PasswordHash)
                    && Enum.TryParse<UserRole>(
                        user.Role, out var parsed)
                    && Enum.IsDefined(parsed);

                if (valid)
                    Current = new UserSession(
                        user!.Username,
                        Enum.Parse<UserRole>(user.Role));

                logger.Log(
                    "Authentication", "Audit",
                    valid ? "Info" : "Warning",
                    username.Trim(),
                    valid ? "Login succeeded" : "Login failed");

                return valid;
            });
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task BootstrapAsync(
        string username, string password)
    {
        ValidateUsername(username);

        await Task.Run(() =>
        {
            bool created = repository.TryBootstrap(
                new StoredUser(
                    username.Trim(),
                    Passwords.Hash(password),
                    UserRole.Administrator.ToString()));

            if (!created)
                throw new InvalidOperationException(
                    "An account already exists. "
                    + "Sign in instead.");

            logger.Log(
                "Authentication", "Audit", "Info",
                username.Trim(),
                "Initial Administrator created");
        });
    }

    public async Task CreateUserAsync(
        string username, string password, UserRole role)
    {
        Require(Permission.ManageUsers);
        ValidateUsername(username);

        if (!Enum.IsDefined(role))
            throw new ArgumentException(
                "Select a valid role.");

        string actor = Current!.Username;

        await Task.Run(() =>
        {
            Require(Permission.ManageUsers);

            repository.AddUser(new StoredUser(
                username.Trim(),
                Passwords.Hash(password),
                role.ToString()));

            logger.Log(
                "Authentication", "Audit", "Info",
                actor, "User created",
                new
                {
                    Username = username.Trim(),
                    Role = role.ToString()
                });
        });
    }

    public bool Can(
        string username, Permission permission) =>
        Current?.Username == username
        && Current.Allows(permission);

    public void Require(Permission permission)
    {
        if (Current?.Allows(permission) != true)
            throw new UnauthorizedAccessException(
                "Your role cannot perform this action.");
    }

    public void Logout()
    {
        string user = Current?.Username ?? "Unknown";
        Current = null;

        logger.Log(
            "Authentication", "Audit", "Info",
            user, "Logout");
    }

    private static void ValidateUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username)
            || username.Trim().Length > 64)
            throw new ArgumentException(
                "Enter a username of 1 to 64 characters.");
    }
}
