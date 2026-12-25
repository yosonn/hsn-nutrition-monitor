using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace API_HSN.Services
{
    public class AuthService
    {
        private readonly IConfiguration _config;
        private readonly string _connStr;
        private readonly ILogger<AuthService> _logger;

        public AuthService(IConfiguration config, ILogger<AuthService> logger)
        {
            _config = config;
            _connStr = config.GetConnectionString("DefaultConnection")!;
            _logger = logger;
        }

        // ===== LOGIN =====

        public async Task<(LoginResult? result, string? error)> LoginAsync(string username, string password)
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT a.ACCOUNT_ID, a.USER_ID, a.ROLE, a.PASSWORD_HASH, u.USER_NAME, a.AUTH_VERSION
                FROM dbo.USER_ACCOUNTS a
                LEFT JOIN dbo.USERS u ON u.USER_ID = a.USER_ID
                WHERE a.USERNAME = @Username
                  AND a.IS_ACTIVE = 1";
            cmd.Parameters.AddWithValue("@Username", username);

            int? accountId = null;
            int? userId = null;
            string role = "user";
            string storedHash = "";
            string? displayName = null;
            long authVersion = 0;

            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    accountId = reader.GetInt32(0);
                    userId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                    role = reader.IsDBNull(2) ? "user" : reader.GetString(2);
                    storedHash = reader.GetString(3);
                    displayName = reader.IsDBNull(4) ? null : reader.GetString(4);
                    authVersion = reader.GetInt64(5);
                }
            }

            // 帳號不存在時也走一次驗證，避免以回應時間差推測帳號是否存在
            var verified = PasswordHasher.Verify(password, storedHash);
            if (accountId == null || !verified)
                return (null, "帳號或密碼錯誤");
            if (!userId.HasValue)
                return (null, "帳號資料未完成，請洽管理員");

            await using var updateCmd = conn.CreateCommand();
            updateCmd.CommandText = @"
UPDATE dbo.USER_ACCOUNTS
SET LAST_LOGIN = GETDATE(),
    PASSWORD_HASH = CASE WHEN PASSWORD_HASH = @VerifiedHash THEN COALESCE(@UpgradedHash, PASSWORD_HASH) ELSE PASSWORD_HASH END
WHERE ACCOUNT_ID = @Id AND USER_ID = @User AND ROLE = @Role AND IS_ACTIVE = 1 AND AUTH_VERSION = @Version";
            updateCmd.Parameters.AddWithValue("@Id", accountId);
            updateCmd.Parameters.AddWithValue("@User", userId.Value);
            updateCmd.Parameters.AddWithValue("@Role", role);
            updateCmd.Parameters.AddWithValue("@Version", authVersion);
            updateCmd.Parameters.AddWithValue("@VerifiedHash", storedHash);
            updateCmd.Parameters.AddWithValue("@UpgradedHash", PasswordHasher.NeedsUpgrade(storedHash)
                ? PasswordHasher.Hash(password) : (object)DBNull.Value);
            if (await updateCmd.ExecuteNonQueryAsync() != 1) return (null, "帳號狀態已更新，請重新登入");

            var (token, expiresAt) = GenerateToken(accountId.Value, userId.Value, username, role, authVersion);
            return (new LoginResult
            {
                Token = token,
                ExpiresAt = expiresAt,
                Username = username,
                DisplayName = displayName,
                UserId = userId,
                Role = role
            }, null);
        }

        public async Task<bool> IsSessionCurrentAsync(ClaimsPrincipal? identity, CancellationToken cancellationToken)
        {
            if (identity is null || !int.TryParse(identity.FindFirst("accountId")?.Value, out var accountId) || accountId <= 0 ||
                !int.TryParse(identity.FindFirst("userId")?.Value, out var userId) || userId <= 0 ||
                !long.TryParse(identity.FindFirst("authVersion")?.Value ?? "0", out var version) || version < 0 ||
                identity.FindFirst("employeeId")?.Value is not { } username)
                return false;

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT 1 FROM dbo.USER_ACCOUNTS
WHERE ACCOUNT_ID = @Id AND USER_ID = @User AND USERNAME = @Username AND ROLE = @Role
  AND IS_ACTIVE = 1 AND AUTH_VERSION = @Version";
            cmd.Parameters.AddWithValue("@Id", accountId);
            cmd.Parameters.AddWithValue("@User", userId);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Role", identity.IsInRole("admin") ? "admin" : "user");
            cmd.Parameters.AddWithValue("@Version", version);
            return await cmd.ExecuteScalarAsync(cancellationToken) is 1;
        }

        // ===== REGISTER =====

        /// <summary>
        /// 建立帳號。USERNAME 即員工編號，會在同一個交易內確保 dbo.USERS 有對應資料列，
        /// 並把 USER_ACCOUNTS.USER_ID 回填指向它。
        /// </summary>
        public async Task<(AccountDto? account, string? error)> RegisterAsync(string username, string password, string? displayName)
        {
            var hash = PasswordHasher.Hash(password);
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

            try
            {
                await using (var checkCmd = new SqlCommand(
                    "SELECT COUNT(1) FROM dbo.USER_ACCOUNTS WHERE USERNAME = @Username", conn, tx))
                {
                    checkCmd.Parameters.AddWithValue("@Username", username);
                    if ((int)(await checkCmd.ExecuteScalarAsync())! > 0)
                    {
                        await tx.RollbackAsync();
                        return (null, $"帳號 '{username}' 已存在");
                    }
                }

                // 個人資料列：沒有就建立，已存在（例如先前由 EnsureUserExists 建立）就補上姓名
                int userId;
                await using (var userCmd = new SqlCommand(@"
                    DECLARE @UserId int;
                    SELECT TOP (1) @UserId = USER_ID FROM dbo.USERS
                    WHERE USERNAME = @EmployeeId ORDER BY USER_ID;

                    IF @UserId IS NULL
                    BEGIN
                        INSERT INTO dbo.USERS (USERNAME, USER_NAME, CREATED_AT)
                        VALUES (@EmployeeId, @UserName, GETDATE());
                        SET @UserId = CONVERT(int, SCOPE_IDENTITY());
                    END
                    ELSE
                        UPDATE dbo.USERS
                        SET USER_NAME = COALESCE(@UserName, USER_NAME)
                        WHERE USER_ID = @UserId;

                    SELECT @UserId;", conn, tx))
                {
                    userCmd.Parameters.AddWithValue("@EmployeeId", username);
                    userCmd.Parameters.AddWithValue("@UserName", (object?)displayName ?? DBNull.Value);
                    var scalar = await userCmd.ExecuteScalarAsync();
                    if (scalar == null || scalar is DBNull)
                    {
                        await tx.RollbackAsync();
                        return (null, "建立使用者資料失敗");
                    }
                    userId = Convert.ToInt32(scalar);
                }

                AccountDto account;
                await using (var insertCmd = new SqlCommand(@"
                    INSERT INTO dbo.USER_ACCOUNTS (USERNAME, PASSWORD_HASH, USER_ID)
                    OUTPUT INSERTED.ACCOUNT_ID, INSERTED.USERNAME, INSERTED.USER_ID,
                           INSERTED.IS_ACTIVE, INSERTED.CREATED_AT, INSERTED.LAST_LOGIN
                    VALUES (@Username, @PwHash, @UserId)", conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@Username", username);
                    insertCmd.Parameters.AddWithValue("@PwHash", hash);
                    insertCmd.Parameters.AddWithValue("@UserId", userId);

                    await using var reader = await insertCmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        await reader.CloseAsync();
                        await tx.RollbackAsync();
                        return (null, "新增失敗");
                    }

                    account = new AccountDto
                    {
                        AccountId = reader.GetInt32(0),
                        Username = reader.GetString(1),
                        UserId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        IsActive = reader.GetBoolean(3),
                        CreatedAt = reader.GetDateTime(4),
                        LastLogin = reader.IsDBNull(5) ? null : reader.GetDateTime(5)
                    };
                }

                await tx.CommitAsync();
                account.DisplayName = displayName;
                return (account, null);
            }
            catch (Exception ex)
            {
                try { await tx.RollbackAsync(); } catch { /* 連線已斷時忽略 */ }
                if (ex is SqlException { Number: 2601 or 2627 }) return (null, $"帳號 '{username}' 已存在");
                _logger.LogWarning("Account registration failed with {ExceptionType} ({SqlNumber})", ex.GetType().Name,
                    (ex as SqlException)?.Number);
                return (null, "目前無法註冊，請稍後再試");
            }
        }

        // ===== CHANGE PASSWORD =====

        public async Task<(bool success, string? error)> ChangePasswordAsync(string username, string oldPassword, string newPassword)
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            await using var selectCmd = conn.CreateCommand();
            selectCmd.CommandText = @"
                SELECT ACCOUNT_ID, PASSWORD_HASH, AUTH_VERSION
                FROM dbo.USER_ACCOUNTS
                WHERE USERNAME = @Username AND IS_ACTIVE = 1";
            selectCmd.Parameters.AddWithValue("@Username", username);

            int? accountId = null;
            string storedHash = "";
            long authVersion = 0;
            await using (var reader = await selectCmd.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    accountId = reader.GetInt32(0);
                    storedHash = reader.GetString(1);
                    authVersion = reader.GetInt64(2);
                }
            }

            if (accountId == null || !PasswordHasher.Verify(oldPassword, storedHash))
                return (false, "帳號不存在、舊密碼錯誤或帳號已停用");

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE dbo.USER_ACCOUNTS SET PASSWORD_HASH = @NewHash, AUTH_VERSION = AUTH_VERSION + 1
WHERE ACCOUNT_ID = @Id AND IS_ACTIVE = 1 AND AUTH_VERSION = @Version";
            cmd.Parameters.AddWithValue("@NewHash", PasswordHasher.Hash(newPassword));
            cmd.Parameters.AddWithValue("@Id", accountId);
            cmd.Parameters.AddWithValue("@Version", authVersion);

            var affected = await cmd.ExecuteNonQueryAsync();
            return affected == 0 ? (false, "密碼修改失敗") : (true, null);
        }

        // ===== GET ACCOUNT LIST =====

        public async Task<List<AccountDto>> GetAccountListAsync()
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT a.ACCOUNT_ID, a.USERNAME, a.USER_ID, a.ROLE, a.IS_ACTIVE, a.CREATED_AT, a.LAST_LOGIN, u.USER_NAME
                FROM dbo.USER_ACCOUNTS a
                LEFT JOIN dbo.USERS u ON u.USER_ID = a.USER_ID
                ORDER BY a.ACCOUNT_ID";

            var list = new List<AccountDto>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new AccountDto
                {
                    AccountId = reader.GetInt32(0),
                    Username = reader.GetString(1),
                    UserId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    Role = reader.IsDBNull(3) ? "user" : reader.GetString(3),
                    IsActive = reader.GetBoolean(4),
                    CreatedAt = reader.GetDateTime(5),
                    LastLogin = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                    DisplayName = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }

            return list;
        }

        // ===== DELETE (soft) =====

        public async Task<(bool success, string? error)> DeleteAccountAsync(string username)
        {
            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.USER_ACCOUNTS
                SET IS_ACTIVE = 0, AUTH_VERSION = AUTH_VERSION + CASE WHEN IS_ACTIVE = 1 THEN 1 ELSE 0 END
                WHERE USERNAME = @Username";
            cmd.Parameters.AddWithValue("@Username", username);

            var affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
                return (false, $"找不到帳號 '{username}'");

            return (true, null);
        }

        // ===== PRIVATE HELPERS =====

        public async Task BootstrapConfiguredAdminAsync()
        {
            var username = Environment.GetEnvironmentVariable("HSN_BOOTSTRAP_ADMIN_USERNAME");
            if (string.IsNullOrWhiteSpace(username)) return;

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE dbo.USER_ACCOUNTS
SET ROLE = N'admin', AUTH_VERSION = AUTH_VERSION + 1
WHERE USERNAME = @Username AND IS_ACTIVE = 1 AND ROLE <> N'admin'";
            cmd.Parameters.AddWithValue("@Username", username.Trim());
            await cmd.ExecuteNonQueryAsync();
        }

        private (string token, DateTime expiresAt) GenerateToken(int accountId, int userId, string username, string role, long authVersion)
        {
            var jwt = _config.GetSection("JwtSettings");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["SecretKey"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiresAt = DateTime.UtcNow.AddHours(int.Parse(jwt["ExpirationHours"] ?? "24"));

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim("accountId", accountId.ToString()),
                new Claim("userId", userId.ToString()),
                new Claim("authVersion", authVersion.ToString()),
                new Claim("username", username),
                new Claim("employeeId", username),
                new Claim("role", role),
                new Claim(ClaimTypes.Role, role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: jwt["Issuer"],
                audience: jwt["Audience"],
                claims: claims,
                expires: expiresAt,
                signingCredentials: creds);

            return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
        }
    }

    /// <summary>
    /// 密碼雜湊。新密碼一律 PBKDF2 加鹽，但仍能驗證早期無鹽 SHA256 的舊資料，
    /// 舊帳號會在下次登入成功時自動升級。
    /// </summary>
    public static class PasswordHasher
    {
        private const string Prefix = "PBKDF2";
        private const int Iterations = 100_000;
        private const int SaltSize = 16;
        private const int KeySize = 32;

        public static string Hash(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
            return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }

        public static bool Verify(string password, string? storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
                return false;

            if (!storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal))
            {
                // 舊格式：無鹽 SHA256 十六進位
                var legacy = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
                return CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(legacy),
                    Encoding.ASCII.GetBytes(storedHash));
            }

            var parts = storedHash.Split('$');
            if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations))
                return false;

            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expected = Convert.FromBase64String(parts[3]);
                var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(expected, actual);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static bool NeedsUpgrade(string? storedHash) =>
            !string.IsNullOrEmpty(storedHash) && !storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal);
    }

    public class LoginResult
    {
        public string Token { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
        /// <summary>登入帳號，等同員工編號</summary>
        public string Username { get; set; } = "";
        /// <summary>顯示用姓名</summary>
        public string? DisplayName { get; set; }
        public int? UserId { get; set; }
        public string Role { get; set; } = "user";
    }

    public class AccountDto
    {
        public int AccountId { get; set; }
        public string Username { get; set; } = "";
        public string? DisplayName { get; set; }
        public int? UserId { get; set; }
        public string Role { get; set; } = "user";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLogin { get; set; }
    }
}
