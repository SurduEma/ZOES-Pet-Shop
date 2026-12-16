using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Models;

namespace ZoesPetShop.Data
{
    public static class SeedData
    {
        public static async Task InitializeAsync(IServiceProvider services)
        {
            var db = services.GetRequiredService<ApplicationDbContext>();
            await SeedProductsAsync(db);
            await SeedRolesAndUsersAsync(services);
        }

        private static async Task SeedProductsAsync(ApplicationDbContext db)
        {
            if (await db.Products.AnyAsync())
            {
                Console.WriteLine("Products already exist.");
                return;
            }

            var categoryNames = new[]
            {
                "Premium & Hypoallergenic Food",
                "Specialized Nutrition & Supplements",
                "Hygiene & Specialized Care",
                "Toys & Premium Accessories"
            };

            string[][] productNames =
            {
                new[]
                {
                    "Hypoallergenic Salmon Dog Food",
                    "Limited Ingredient Lamb Food",
                    "Sensitive Skin Cat Food",
                    "Grain Free Turkey Formula",
                    "Single Protein Rabbit Food",
                    "Sensitive Digestion Puppy Food",
                    "Premium Duck Wet Food",
                    "Hypoallergenic Fish Cat Food"
                },
                new[]
                {
                    "Digestive Support Supplement",
                    "Omega 3 Skin and Coat Oil",
                    "Joint Support Chews",
                    "Probiotic Pet Supplement",
                    "Senior Pet Vitamin Complex",
                    "Sensitive Digestion Treats",
                    "Mobility Support Supplement",
                    "Premium Nutritional Paste"
                },
                new[]
                {
                    "Hypoallergenic Pet Shampoo",
                    "Sensitive Skin Conditioner",
                    "Dermatological Pet Shampoo",
                    "Gentle Ear Cleaning Solution",
                    "Paw Protection Balm",
                    "Fragrance Free Pet Wipes",
                    "Sensitive Skin Grooming Spray",
                    "Premium Grooming Brush"
                },
                new[]
                {
                    "Orthopedic Pet Bed",
                    "Interactive Puzzle Toy",
                    "Premium Adjustable Harness",
                    "Stainless Steel Feeding Bowl",
                    "Comfortable Training Leash",
                    "Interactive Cat Toy",
                    "Premium Scratching Post",
                    "Portable Pet Water Bottle"
                }
            };

            var descriptions = new[]
            {
                "Premium pet food with carefully selected ingredients for specific dietary needs.",
                "Specialized nutritional products designed to support everyday pet wellness.",
                "Gentle hygiene and care products for pets with specific grooming needs.",
                "High quality accessories designed for pet comfort and enrichment."
            };

            for (int i = 0; i < categoryNames.Length; i++)
            {
                var categoryName = categoryNames[i];

                var category = await db.Categories
                    .FirstOrDefaultAsync(c => c.Name == categoryName);

                if (category == null)
                {
                    category = new Category { Name = categoryName };
                    db.Categories.Add(category);
                    await db.SaveChangesAsync();
                }

                for (int j = 0; j < productNames[i].Length; j++)
                {
                    db.Products.Add(new Product
                    {
                        Name = productNames[i][j],
                        Description = descriptions[i],
                        Price = 49.90m + i * 20 + j * 10,
                        Stock = 10 + j,
                        ImageUrl = "/images/product.svg",
                        CategoryId = category.Id
                    });
                }
            }

            await db.SaveChangesAsync();
            Console.WriteLine($"Seed completed: {await db.Products.CountAsync()} products.");
        }

        private static async Task SeedRolesAndUsersAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();

            string[] roles = { "Admin", "Customer" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            const string adminEmail = "admin@zoespetshop.ro";
            if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                var admin = new IdentityUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(admin, "Admin123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "Admin");
                }
            }

            const string clientEmail = "client@zoespetshop.ro";
            if (await userManager.FindByEmailAsync(clientEmail) == null)
            {
                var client = new IdentityUser
                {
                    UserName = clientEmail,
                    Email = clientEmail,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(client, "Client123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(client, "Customer");
                }
            }
        }
    }
}