using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Data;
using PairExpensesAPI.Auth;

namespace PairExpensesAPI.Services;

public static class AccountingMonth
{
    public static DateTime Today => DateTime.UtcNow.AddHours(-5).Date;
    public static DateTime Current => Today.AddDays(1 - Today.Day);
    public static string Key(DateTime date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static bool TryParse(string? value, out DateTime date) =>
        DateTime.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}

// Scope all legacy entry and report routes, including ID lookups. A SQLite write
// transaction serializes edits with closing, so a late entry cannot miss the snapshot.
public class OpenMonthAttribute : ActionFilterAttribute
{
    private static void SelectMonth(ActionExecutingContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<DataContext>();
        var query = context.HttpContext.Request.Query;
        if (query.ContainsKey("month"))
        {
            if (!AccountingMonth.TryParse(query["month"], out var month) ||
                month < AccountingMonth.Current.AddMonths(-6) || month > AccountingMonth.Current)
            {
                context.Result = new BadRequestObjectResult("Choose a month in the retention window.");
                return;
            }
            db.MonthStart = month;
        }
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        SelectMonth(context);
        if (context.Result != null) return;
        var db = context.HttpContext.RequestServices.GetRequiredService<DataContext>();
        var pair = ((ControllerBase)context.Controller).GetCallerPair();
        var month = AccountingMonth.Key(db.MonthStart);
        var write = !HttpMethods.IsGet(context.HttpContext.Request.Method);
        using var transaction = write ? db.Database.BeginTransaction() : null;
        if (db.ClosedMonths.Any(m => m.PairRole == pair && m.Month == month))
        {
            context.Result = new ConflictObjectResult("This month is closed. Open it in history.");
            return;
        }
        var result = await next();
        if (result.Exception == null) transaction?.Commit();
    }
}
