using DwccWorkOrderSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Data
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

            if (!await db.Users.AnyAsync())
            {
                void Add(string username, string fullName, UserRole role, string password)
                {
                    var user = new AppUser
                    {
                        Username = username,
                        FullName = fullName,
                        Role = role,
                        CreatedAt = AppClock.Now
                    };
                    user.PasswordHash = hasher.HashPassword(user, password);
                    db.Users.Add(user);
                }

                Add("admin", "System Administrator", UserRole.Admin, "Admin@123");
            }

            if (!await db.Categories.AnyAsync())
            {
                foreach (var name in new[] { "Electrical", "Plumbing", "Carpentry", "Air Conditioning and Ventilation",
                                             "Painting", "Restroom Repair", "Grounds", "Other" })
                {
                    db.Categories.Add(new Category { Name = name });
                }
            }

            if (!await db.Locations.AnyAsync())
            {
                foreach (var name in new[] { "Main Building", "Laboratory Building", "Library",
                                             "Administration Office", "Gymnasium", "Campus Grounds" })
                {
                    db.Locations.Add(new Location { Name = name });
                }
            }

            await db.SaveChangesAsync();
        }
    }
}
