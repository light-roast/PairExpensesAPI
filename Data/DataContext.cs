using Microsoft.EntityFrameworkCore;
using PairXpensesAPI;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace PairExpensesAPI.Data
{
	public class DataContext : DbContext
	{
		public DbSet<PairExpensesAPI.Entities.MobileSession> MobileSessions => Set<PairExpensesAPI.Entities.MobileSession>();
		public DbSet<PairExpensesAPI.Entities.PairSetting> PairSettings => Set<PairExpensesAPI.Entities.PairSetting>();
		public DbSet<PairExpensesAPI.Entities.ClosedMonth> ClosedMonths => Set<PairExpensesAPI.Entities.ClosedMonth>();
        public DateTime MonthStart { get; set; } = Services.AccountingMonth.Current;
        public DateTime MonthEnd => MonthStart.AddMonths(1);

        public DbSet<User> Users { get; set; } = null!;
		public DbSet<Debt> Debts { get; set; } = null!;
		public DbSet<Payment> Payments { get; set; } = null!;

		public DataContext(DbContextOptions<DataContext> options) : base(options)
		{
		}

		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
		{
			if (!optionsBuilder.IsConfigured)
				optionsBuilder.UseSqlite("Data Source=Database.db");
		}
        



        protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<Payment>().HasQueryFilter(p => p.CreateDate >= MonthStart && p.CreateDate < MonthEnd);
            modelBuilder.Entity<Debt>().HasQueryFilter(d => d.CreateDate >= MonthStart && d.CreateDate < MonthEnd);
            modelBuilder
				.Entity<User>()
				.HasData(
					new User { Id = 1, Name = "Cody1", Username="codyone", Password="default_diffindb", PairRole="pair1" },
					new User { Id = 2, Name = "Cody2", Username = "codytwo", Password = "default_diffindb", PairRole = "pair1" },
                    new User { Id = 3, Name = "Daniel", Username = "lightroast", Password = "default_diffindb", PairRole = "pair2" },
                    new User { Id = 4, Name = "Mari", Username = "maritza.30.r", Password = "default_diffindb", PairRole = "pair2" }
                );
		}
	}
}