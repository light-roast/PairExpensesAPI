using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Auth;
using PairExpensesAPI.Data;
using PairExpensesAPI.Entities;
using PairExpensesAPI.Services;
using PairXpensesAPI.Services;

namespace PairExpensesAPI.Controllers;

[ApiController]
[Authorize(Roles = "pair1, pair2")]
[Route("api/months")]
public class MonthsController(DataContext db, IReportService reports) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private IQueryable<ClosedMonth> History => db.ClosedMonths.Where(m => m.PairRole == this.GetCallerPair());

    [HttpGet]
    public IActionResult List()
    {
        var current = AccountingMonth.Current;
        var earliest = AccountingMonth.Key(current.AddMonths(-6));
        var closed = History.Where(m => string.Compare(m.Month, earliest) >= 0)
            .OrderByDescending(m => m.Month)
            .Select(m => new { m.Month, m.ClosedAtUtc }).ToList();
        return Ok(new { current = AccountingMonth.Key(current), earliest, closed });
    }

    [HttpGet("{month}")]
    public IActionResult Detail(string month)
    {
        var closed = History.SingleOrDefault(m => m.Month == month);
        if (closed == null) return NotFound();
        var retained = string.CompareOrdinal(month, AccountingMonth.Key(AccountingMonth.Current.AddMonths(-6))) >= 0;
        if (!retained) return NotFound();
        return Ok(new {
            closed.Month, closed.ClosedAtUtc,
            report = JsonSerializer.Deserialize<ReportRes>(closed.ReportJson, Json),
            entries = closed.EntriesJson != null
                ? JsonSerializer.Deserialize<JsonElement>(closed.EntriesJson) : (JsonElement?)null
        });
    }

    [HttpGet("{month}/snapshot")]
    public IActionResult Snapshot(string month, [FromQuery] int percentageA) =>
        ReadOrClose(month, percentageA, close: false);

    [HttpPost("{month}/close")]
    public IActionResult Close(string month, [FromQuery] int percentageA) =>
        ReadOrClose(month, percentageA, close: true);

    private IActionResult ReadOrClose(string month, int percentageA, bool close)
    {
        if (!Request.Query.ContainsKey("percentageA") || percentageA is < 0 or > 100)
            return BadRequest("Choose a split between 0 and 100.");
        var current = AccountingMonth.Current;
        if (!AccountingMonth.TryParse(month, out var start) || start > current || (close && start == current) || start < current.AddMonths(-6))
            return BadRequest("Choose an eligible month within the retention window.");

        var pair = this.GetCallerPair()!;
        using var transaction = db.Database.BeginTransaction();
        if (History.Any(m => m.Month == month)) return Conflict("Month already closed.");
        db.MonthStart = start;
        var report = reports.GenerateReport(pair, percentageA);
        if (report == null) return NotFound();
        var ids = db.Users.Where(u => u.PairRole == pair).Select(u => u.Id);
        var payments = db.Payments.Where(p => ids.Contains(p.UserId));
        var debts = db.Debts.Where(d => ids.Contains(d.UserId));
        var entries = new { payments = payments.OrderBy(p => p.Id).ToList(), debts = debts.OrderBy(d => d.Id).ToList() };

        var savedSplit = db.PairSettings.SingleOrDefault(s => s.PairRole == pair);
        var fingerprint = JsonSerializer.SerializeToUtf8Bytes(new { pair, month, report, entries, savedSplit }, Json);
        var version = Convert.ToHexString(SHA256.HashData(fingerprint));
        if (!close) return Ok(new { report, entries, version });
        if (Request.Headers.IfMatch.ToString() != $"\"{version}\"")
            return StatusCode(StatusCodes.Status412PreconditionFailed, "Review the current settlement before closing.");

        db.ClosedMonths.Add(new ClosedMonth {
            PairRole = pair, Month = month, ClosedAtUtc = DateTime.UtcNow,
            ReportJson = JsonSerializer.Serialize(report, Json),
            EntriesJson = JsonSerializer.Serialize(entries, Json)
        });
        db.SaveChanges();
        payments.ExecuteDelete();
        debts.ExecuteDelete();
        transaction.Commit();
        return NoContent();
    }
}
