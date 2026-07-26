using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WebAppBuilder.Designer.Core.UserManagement.Model;

namespace WebAppBuilder.Designer.Core.UserManagement
{
    public class WebAppBuilderDesignerDbContext : DbContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<UserProject> UserProjects { get; set; }

        public WebAppBuilderDesignerDbContext() { }

        public WebAppBuilderDesignerDbContext(DbContextOptions<WebAppBuilderDesignerDbContext> options)
            : base(options)
        {
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                var configuration = new ConfigurationBuilder()
                   .AddJsonFile(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"), true)
                   .Build();

                optionsBuilder.UseSqlServer(configuration.GetConnectionString(nameof(WebAppBuilderDesignerDbContext)));
            }

            base.OnConfiguring(optionsBuilder);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserProject>().HasKey(up => new { up.UserId, up.ProjectId });
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            SetDateTimesForChangedEntities();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            SetDateTimesForChangedEntities();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void SetDateTimesForChangedEntities()
        {
            var dateTime = DateTimeOffset.Now;

            var entityEntries = ChangeTracker.Entries().Where(entry => (entry.State == EntityState.Added || entry.State == EntityState.Modified) && entry.Entity is EntityBase);

            foreach (var entityEntry in entityEntries.ToArray())
            {
                if (entityEntry.State == EntityState.Added)
                {
                    entityEntry.Property(nameof(EntityBase.Created)).CurrentValue = dateTime;
                }
                else if (entityEntry.State == EntityState.Modified)
                {
                    entityEntry.Property(nameof(EntityBase.LastModified)).CurrentValue = dateTime;
                }
            }
        }
    }

    public abstract class EntityBase
    {
        public int Id { get; set; }

        public DateTimeOffset Created { get; set; }

        public DateTimeOffset? LastModified { get; set; }
    }

    public class EntityNotFoundException<TEntity> : Exception
        where TEntity : EntityBase
    {
        public EntityNotFoundException(int id)
            : base($"'{typeof(TEntity).Name}' not found by id {id}")
        {
        }

        public EntityNotFoundException(string identifier)
            : base($"'{typeof(TEntity).Name}' not found: '{identifier}'")
        {
        }
    }
}
