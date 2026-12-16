using DwccWorkOrderSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<AppUser> Users { get; set; }
        public DbSet<Location> Locations { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<WorkOrder> WorkOrders { get; set; }
        public DbSet<WorkOrderHistory> WorkOrderHistories { get; set; }
        public DbSet<Feedback> Feedbacks { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<Location>().HasIndex(l => l.Name).IsUnique();
            modelBuilder.Entity<Category>().HasIndex(c => c.Name).IsUnique();

            modelBuilder.Entity<WorkOrder>(entity =>
            {
                entity.HasIndex(w => w.Number).IsUnique();
                entity.HasIndex(w => w.Status);
                entity.Property(w => w.HoursSpent).HasPrecision(6, 2);
                entity.Property(w => w.Version).IsConcurrencyToken();

                // Restrict: records that are already used cannot be deleted by accident.
                entity.HasOne(w => w.Requester).WithMany()
                      .HasForeignKey(w => w.RequesterId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(w => w.AssignedStaff).WithMany()
                      .HasForeignKey(w => w.AssignedStaffId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(w => w.Category).WithMany()
                      .HasForeignKey(w => w.CategoryId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(w => w.Location).WithMany()
                      .HasForeignKey(w => w.LocationId).OnDelete(DeleteBehavior.Restrict);
            });

            // One feedback per work order
            modelBuilder.Entity<Feedback>().HasIndex(f => f.WorkOrderId).IsUnique();
            modelBuilder.Entity<Notification>().HasIndex(n => new { n.UserId, n.IsRead });
        }
    }
}
