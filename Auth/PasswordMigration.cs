using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Data;
using PairXpensesAPI;

namespace PairExpensesAPI.Auth;

internal static class PasswordMigration
{
    internal const string HashPrefix = "identity:";
    private const string SeedPassword = "default_diffindb";

    internal static async Task<int> RunAsync(string path)
    {
        try
        {
            var connection = new SqliteConnectionStringBuilder
            {
                DataSource = Path.GetFullPath(path),
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false
            };
            var options = new DbContextOptionsBuilder<DataContext>()
                .UseSqlite(connection.ToString()).Options;
            await using var db = new DataContext(options);
            await db.Database.OpenConnectionAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA secure_delete = ON;");

            var hasher = new PasswordHasher<User>();
            var hashedCount = 0;
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                var users = await db.Users.OrderBy(user => user.Id).ToListAsync();
                var hashed = users.Where(user => user.Password?.StartsWith(HashPrefix, StringComparison.Ordinal) == true).ToList();
                var legacy = users.Except(hashed).Where(user => !string.IsNullOrEmpty(user.Password)).ToList();
                var disabled = users.Where(user => string.IsNullOrEmpty(user.Password)).ToHashSet();

                foreach (var group in legacy.GroupBy(user => user.Password, StringComparer.Ordinal))
                {
                    var password = group.Key!;
                    var matches = hashed.Where(user => hasher.VerifyHashedPassword(user,
                        user.Password![HashPrefix.Length..], password) != PasswordVerificationResult.Failed).ToList();
                    if (password == SeedPassword || group.Count() > 1 || matches.Count > 0)
                        disabled.UnionWith(group.Concat(matches));
                }

                foreach (var user in legacy.Except(disabled))
                {
                    user.Password = HashPrefix + hasher.HashPassword(user, user.Password!);
                    hashedCount++;
                }

                foreach (var user in disabled)
                    user.Password = null;

                if (disabled.Count > 0)
                {
                    var ids = disabled.Select(user => user.Id).ToArray();
                    await db.MobileSessions.Where(session => ids.Contains(session.UserId)).ExecuteDeleteAsync();
                }

                await db.SaveChangesAsync();
                await transaction.CommitAsync();

                Console.WriteLine($"Passwords converted: {hashedCount}. Enabled accounts: {users.Count - disabled.Count}.");
                Console.WriteLine($"Disabled user IDs: {string.Join(", ", disabled.Select(user => user.Id).Order())}.");
            }

            // Rebuild the offline file to remove old plaintext from unused database pages.
            await db.Database.ExecuteSqlRawAsync("VACUUM;");
            await using var checkpoint = db.Database.GetDbConnection().CreateCommand();
            checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            await using var result = await checkpoint.ExecuteReaderAsync();
            if (!await result.ReadAsync() || result.GetInt32(0) != 0)
                throw new InvalidOperationException("Could not checkpoint the database.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Password migration did not finish ({error.GetType().Name}). Use the offline backup to retry.");
            return 1;
        }
    }
}
