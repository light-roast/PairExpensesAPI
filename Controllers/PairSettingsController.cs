using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Auth;
using PairExpensesAPI.Data;

namespace PairExpensesAPI.Controllers;

[ApiController]
[Route("api/pair-settings/split")]
[Authorize(Roles = "pair1, pair2")]
public sealed class PairSettingsController(DataContext db) : ControllerBase
{
    public sealed record SplitRequest([Range(1, int.MaxValue)] int UserId, [Required, Range(0, 100)] int? Percentage);

    [HttpGet]
    public async Task<IActionResult> GetSplit(CancellationToken cancellation)
    {
        var pair = this.GetCallerPair();
        if (pair is null) return Forbid();

        var split = await db.PairSettings.AsNoTracking()
            .Where(setting => setting.PairRole == pair)
            .Select(setting => new { setting.UserId, setting.Percentage })
            .SingleOrDefaultAsync(cancellation);
        return split is null ? NoContent() : Ok(split);
    }

    [HttpPut]
    public async Task<IActionResult> SaveSplit(SplitRequest request, CancellationToken cancellation)
    {
        var pair = this.GetCallerPair();
        if (pair is null) return Forbid();
        var percentage = request.Percentage!.Value;

        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO PairSettings (PairRole, UserId, Percentage)
            SELECT {pair}, Id, {percentage} FROM Users
            WHERE Id = {request.UserId} AND PairRole = {pair}
            ON CONFLICT (PairRole) DO UPDATE SET
                UserId = excluded.UserId, Percentage = excluded.Percentage
            """, cancellation);
        return changed == 0 ? Forbid() : NoContent();
    }
}
