using CampusLost.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusLost.Data;

/// <summary>
/// Seeds default roles, campus categories, campus locations, configured demo users,
/// and sample lost/found reports on initial startup.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;

        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await dbContext.Database.MigrateAsync();

        // 1. Seed Roles
        string[] roles = ["Admin", "Student"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Seed Categories
        if (!await dbContext.Categories.AnyAsync())
        {
            dbContext.Categories.AddRange(
                new Category { Name = "Electronics", Description = "Phones, laptops, earphones, chargers, calculators" },
                new Category { Name = "ID Cards & Documents", Description = "Student ID cards, library cards, notebooks, folders" },
                new Category { Name = "Bags & Backpacks", Description = "Backpacks, laptop sleeves, sling bags, pouches" },
                new Category { Name = "Books & Stationery", Description = "Textbooks, lab manuals, pens, geometry kits" },
                new Category { Name = "Keys & Accessories", Description = "Hostel keys, bike keys, keychains, lanyards" },
                new Category { Name = "Water Bottles & Personal Items", Description = "Insulated flasks, lunch boxes, umbrellas" },
                new Category { Name = "Wallets & Watches", Description = "Wallets, cardholders, wristwatches, spectacles" },
                new Category { Name = "Other", Description = "Any other personal campus belonging" }
            );
            await dbContext.SaveChangesAsync();
        }

        // 3. Seed Locations
        if (!await dbContext.Locations.AnyAsync())
        {
            dbContext.Locations.AddRange(
                new Location { Name = "Central Library", BuildingCode = "LIB" },
                new Location { Name = "Engineering Block A", BuildingCode = "ENG-A" },
                new Location { Name = "Engineering Block B", BuildingCode = "ENG-B" },
                new Location { Name = "Student Union & Cafeteria", BuildingCode = "CAF" },
                new Location { Name = "Science Lab Complex", BuildingCode = "SCI" },
                new Location { Name = "Main Auditorium", BuildingCode = "AUD" },
                new Location { Name = "Computer Center", BuildingCode = "CC" },
                new Location { Name = "Sports Complex", BuildingCode = "SPT" },
                new Location { Name = "Main Campus Gate", BuildingCode = "GATE-1" }
            );
            await dbContext.SaveChangesAsync();
        }

        // 4. Seed Admin user from configuration (no credentials hardcoded in C#)
        var adminEmail = configuration["SeedData:AdminEmail"];
        var adminPassword = configuration["SeedData:AdminPassword"];
        ApplicationUser? adminUser = null;

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "Campus Lost & Found Administrator",
                    Department = "Student Affairs Office",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(adminUser, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
                else
                {
                    logger.LogWarning("Failed to seed admin user: {Errors}",
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }
        else
        {
            logger.LogWarning("SeedData:AdminEmail or SeedData:AdminPassword is not configured. Skipping admin seeding.");
        }

        // 5. Seed demo Student user from configuration
        var studentEmail = configuration["SeedData:StudentEmail"];
        var studentPassword = configuration["SeedData:StudentPassword"];
        ApplicationUser? studentUser = null;

        if (!string.IsNullOrWhiteSpace(studentEmail) && !string.IsNullOrWhiteSpace(studentPassword))
        {
            studentUser = await userManager.FindByEmailAsync(studentEmail);
            if (studentUser == null)
            {
                studentUser = new ApplicationUser
                {
                    UserName = studentEmail,
                    Email = studentEmail,
                    FullName = "Arjun Mehta",
                    StudentIdNumber = "CS2024-0142",
                    Department = "Computer Science",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(studentUser, studentPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(studentUser, "Student");
                }
                else
                {
                    logger.LogWarning("Failed to seed student user: {Errors}",
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        // 6. Seed realistic campus sample items if the Items table is currently empty
        if (!await dbContext.Items.AnyAsync() && studentUser != null)
        {
            var categories = await dbContext.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
            var locations = await dbContext.Locations.ToDictionaryAsync(l => l.Name, l => l.Id);
            var now = DateTime.UtcNow;

            var sampleItems = new List<Item>
            {
                new()
                {
                    UserId = studentUser.Id,
                    ItemName = "Navy Canvas Backpack",
                    Description = "Navy blue college backpack with padded laptop compartment and a silver zipper pull. Left near the second-floor reading tables.",
                    CategoryId = categories["Bags & Backpacks"],
                    LocationId = locations["Central Library"],
                    ItemType = "Lost",
                    ImagePath = "/images/samples/backpack.jpg",
                    IncidentDate = now.AddDays(-2),
                    ReportedDate = now.AddDays(-2),
                    Status = "Active",
                    CreatedAt = now.AddDays(-2)
                },
                new()
                {
                    UserId = adminUser?.Id ?? studentUser.Id,
                    ItemName = "Black Wireless Earphones Case",
                    Description = "Matte black charging case with both wireless earbuds inside, found on a bench outside the engineering lecture hall.",
                    CategoryId = categories["Electronics"],
                    LocationId = locations["Engineering Block A"],
                    ItemType = "Found",
                    ImagePath = "/images/samples/earphones.jpg",
                    IncidentDate = now.AddDays(-1),
                    ReportedDate = now.AddDays(-1),
                    Status = "Active",
                    CreatedAt = now.AddDays(-1)
                },
                new()
                {
                    UserId = studentUser.Id,
                    ItemName = "Stainless Steel Water Bottle",
                    Description = "Matte dark-blue insulated water bottle (750 ml) left beside the cafeteria vending area after afternoon break.",
                    CategoryId = categories["Water Bottles & Personal Items"],
                    LocationId = locations["Student Union & Cafeteria"],
                    ItemType = "Found",
                    ImagePath = "/images/samples/water-bottle.jpg",
                    IncidentDate = now.AddDays(-1),
                    ReportedDate = now.AddDays(-1),
                    Status = "Active",
                    CreatedAt = now.AddDays(-1)
                },
                new()
                {
                    UserId = adminUser?.Id ?? studentUser.Id,
                    ItemName = "Casio Scientific Calculator fx-991EX",
                    Description = "Black and silver scientific calculator in a slide-on protective cover, found on desk 14 after the physics quiz.",
                    CategoryId = categories["Electronics"],
                    LocationId = locations["Science Lab Complex"],
                    ItemType = "Found",
                    ImagePath = "/images/samples/calculator.jpg",
                    IncidentDate = now.AddDays(-3),
                    ReportedDate = now.AddDays(-3),
                    Status = "Active",
                    CreatedAt = now.AddDays(-3)
                },
                new()
                {
                    UserId = studentUser.Id,
                    ItemName = "Leather Bifold Wallet",
                    Description = "Dark brown leather wallet containing a metro pass and a few receipts. Dropped near the auditorium entrance stairs.",
                    CategoryId = categories["Wallets & Watches"],
                    LocationId = locations["Main Auditorium"],
                    ItemType = "Lost",
                    ImagePath = "/images/samples/wallet.jpg",
                    IncidentDate = now.AddDays(-2),
                    ReportedDate = now.AddDays(-2),
                    Status = "Active",
                    CreatedAt = now.AddDays(-2)
                },
                new()
                {
                    UserId = adminUser?.Id ?? studentUser.Id,
                    ItemName = "Hostel Room Keys on Blue Lanyard",
                    Description = "Set of two brass keys attached to a small silver ring and campus blue lanyard, handed in at the Computer Center desk.",
                    CategoryId = categories["Keys & Accessories"],
                    LocationId = locations["Computer Center"],
                    ItemType = "Found",
                    ImagePath = "/images/samples/keys.jpg",
                    IncidentDate = now.AddDays(-1),
                    ReportedDate = now.AddDays(-1),
                    Status = "Active",
                    CreatedAt = now.AddDays(-1)
                },
                new()
                {
                    UserId = studentUser.Id,
                    ItemName = "Algorithms Textbook & Spiral Notebook",
                    Description = "Hardcover Data Structures and Algorithms textbook with sticky notes on chapter 4, missing from Engineering Block B.",
                    CategoryId = categories["Books & Stationery"],
                    LocationId = locations["Engineering Block B"],
                    ItemType = "Lost",
                    ImagePath = "/images/samples/books.jpg",
                    IncidentDate = now.AddDays(-4),
                    ReportedDate = now.AddDays(-4),
                    Status = "Active",
                    CreatedAt = now.AddDays(-4)
                },
                new()
                {
                    UserId = adminUser?.Id ?? studentUser.Id,
                    ItemName = "Student Campus ID Card",
                    Description = "University ID card in a clear plastic holder found near the Main Campus Gate security desk.",
                    CategoryId = categories["ID Cards & Documents"],
                    LocationId = locations["Main Campus Gate"],
                    ItemType = "Found",
                    ImagePath = "/images/samples/id-card.jpg",
                    IncidentDate = now.AddDays(-1),
                    ReportedDate = now.AddDays(-1),
                    Status = "Active",
                    CreatedAt = now.AddDays(-1)
                }
            };

            dbContext.Items.AddRange(sampleItems);
            await dbContext.SaveChangesAsync();

            dbContext.Notifications.Add(new Notification
            {
                UserId = studentUser.Id,
                Message = "Welcome to CampusLost! Report a lost or found belonging to receive automatic match alerts.",
                IsRead = false,
                CreatedAt = now
            });
            await dbContext.SaveChangesAsync();
        }
    }
}
