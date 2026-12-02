using System.Security.Cryptography;
using Microsoft.AspNetCore.RateLimiting;
using PairExpensesAPI.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Entities;

namespace PairExpensesAPI.Controllers;

public partial class AccountController
{
    private static readonly TimeSpan MobileIdleLimit = TimeSpan.FromDays(90);
    public record MobileRefresh(Guid SessionId, string RefreshToken, string NextToken);
    public record MobileLogout(Guid SessionId, string RefreshToken);

    [HttpPost("mobile/login")]
    [EnableRateLimiting("account-login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MobileLogin(LoginModel model, CancellationToken cancellation)
    {
        var user = Authenticate(model.Username, model.Password);
        if (user is null) return Unauthorized();

        var token = RandomNumberGenerator.GetBytes(32);
        var session = new MobileSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = Convert.ToHexString(SHA256.HashData(token)),
            ExpiresUtc = DateTime.UtcNow.Add(MobileIdleLimit)
        };
        var accessToken = GenerateJwt(user);
        _context.MobileSessions.Add(session);
        await _context.SaveChangesAsync(cancellation);
        return Ok(new { sessionId = session.Id, refreshToken = Convert.ToBase64String(token), accessToken });
    }

    [HttpPost("mobile/refresh")]
    [EnableRateLimiting("mobile-refresh")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MobileRefreshSession(MobileRefresh request, CancellationToken cancellation)
    {
        var current = HashToken(request.RefreshToken);
        var next = HashToken(request.NextToken);
        if (current is null || next is null || current == next) return BadRequest();

        var hasCandidate = await _context.MobileSessions.AnyAsync(s =>
            s.Id == request.SessionId && s.ExpiresUtc > DateTime.UtcNow
            && (s.TokenHash == current || s.PreviousTokenHash == current), cancellation);
        if (!hasCandidate) return Unauthorized();

        // SQLite reserves the writer before reading, so rotation and revocation are serialized.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellation);
        var session = await _context.MobileSessions.Include(s => s.User)
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellation);
        var now = DateTime.UtcNow;
        if (session is null || session.ExpiresUtc <= now
            || session.User.Password?.StartsWith(PasswordMigration.HashPrefix, StringComparison.Ordinal) != true)
            return Unauthorized();

        if (session.TokenHash == current)
        {
            session.PreviousTokenHash = current;
            session.TokenHash = next;
            session.ExpiresUtc = now.Add(MobileIdleLimit);
        }
        else if (session.PreviousTokenHash != current)
        {
            return Unauthorized();
        }
        else if (session.TokenHash != next)
        {
            // Two different successors for the same credential indicate reuse.
            _context.MobileSessions.Remove(session);
            await _context.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
            return Unauthorized();
        }

        // An identical retry after a lost response recovers the completed rotation.
        var accessToken = GenerateJwt(session.User);
        await _context.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return Ok(new { accessToken });
    }

    [HttpPost("mobile/logout")]
    public async Task<IActionResult> MobileSignOut(MobileLogout request, CancellationToken cancellation)
    {
        var hash = HashToken(request.RefreshToken);
        if (hash is null) return BadRequest();
        await _context.MobileSessions.Where(s => s.Id == request.SessionId && s.TokenHash == hash)
            .ExecuteDeleteAsync(cancellation);
        return NoContent();
    }

    private static string? HashToken(string? text)
    {
        Span<byte> token = stackalloc byte[32];
        return text?.Length == 44 && Convert.TryFromBase64String(text, token, out var length) && length == token.Length
            ? Convert.ToHexString(SHA256.HashData(token))
            : null;
    }
}
