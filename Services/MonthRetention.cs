using Microsoft.EntityFrameworkCore;
using PairExpensesAPI.Data;

namespace PairExpensesAPI.Services;

public sealed class MonthRetention(IServiceScopeFactory scopes, ILogger<MonthRetention> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DataContext>();
                var cutoff = AccountingMonth.Current.AddMonths(-6);
                var key = AccountingMonth.Key(cutoff);
                using var transaction = db.Database.BeginTransaction();
                db.Payments.IgnoreQueryFilters().Where(p => p.CreateDate < cutoff).ExecuteDelete();
                db.Debts.IgnoreQueryFilters().Where(d => d.CreateDate < cutoff).ExecuteDelete();
                db.ClosedMonths.Where(m => string.Compare(m.Month, key) < 0).ExecuteDelete();
                transaction.Commit();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Monthly retention failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
