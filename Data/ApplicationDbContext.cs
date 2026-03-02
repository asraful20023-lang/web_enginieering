using MealWeb.Models;
using MealWeb.Order;
using MealWeb.Setting;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MealWeb.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext()
        {
        }

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        public DbSet<Group> Groups { get; set; }
        public DbSet<GroupMember> GroupMembers { get; set; }
        public DbSet<MealOrder> MealOrders { get; set; }
        public DbSet<MealOrderSettings> MealOrderSettings { get; set; }
        public DbSet<AppSetting> AppSettings { get; set; }
        public DbSet<Meal> Meals { get; set; }
        public DbSet<MealHistory> MealHistories { get; set; }
        public DbSet<ReceivedMeal> ReceivedMeals { get; set; }
        public DbSet<DeliveredMeal> DeliveredMeals { get; set; }


        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            //1
            builder.Entity<GroupMember>()
                .HasKey(gm => new { gm.GroupId, gm.UserId });
            //2
            builder.Entity<GroupMember>()
                .HasOne(gm => gm.Group)
                .WithMany(g => g.Members)
                .HasForeignKey(gm => gm.GroupId)
                .OnDelete(DeleteBehavior.Restrict);


            //3. User -> GroupMembers (no cascade)
            builder.Entity<GroupMember>()
                .HasOne(gm => gm.User)
                .WithMany()
                .HasForeignKey(gm => gm.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            //4
            builder.Entity<GroupMember>()
                .HasIndex(gm => gm.UserId)
                .IsUnique()
                .HasFilter("[IsApproved] = 1");
            //5.
            builder.Entity<Group>()
                .HasOne(g => g.Admin)
                .WithMany()
                .HasForeignKey(g => g.AdminId)
                .OnDelete(DeleteBehavior.Restrict);


            builder.Entity<Meal>()
               .Property(m => m.Cost)
               .HasColumnType("decimal(18,2)");

            builder.Entity<MealHistory>()
                .Property(h => h.Cost)
                .HasColumnType("decimal(18,2)");

            //6
            builder.Entity<MealHistory>()
                .HasOne(h => h.User)
                .WithMany()
                .HasForeignKey(h => h.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            //7
            //builder.Entity<MealHistory>()
            //    .HasOne(h => h.Group)
            //    .WithMany()
            //    .HasForeignKey(h => h.GroupId)
            //    .OnDelete(DeleteBehavior.Restrict);

            //8. Meal (current day) -> User: avoid cascade (optional but safer)
            //builder.Entity<Meal>()
            //    .HasOne<ApplicationUser>() // if needed adjust generics; or .HasOne(m=>m.User)
            //    .WithMany()
            //    .HasForeignKey(m => m.UserId)
            //    .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Meal>()
               .HasOne(m => m.User)
               .WithMany()
               .HasForeignKey(m => m.UserId)
               .OnDelete(DeleteBehavior.Restrict);

            //9
            builder.Entity<MealHistory>()
                .Property(h => h.Cost)
                .HasColumnType("decimal(18,2)");

            //10. and in OnModelCreating add unique index per user+date so admin can't duplicate records
            builder.Entity<ReceivedMeal>()
                .HasIndex(r => new { r.UserId, r.Date })
                .IsUnique();


           
        }

    }
}