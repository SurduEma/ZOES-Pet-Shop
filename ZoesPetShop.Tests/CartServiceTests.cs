using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZoesPetShop.Data;
using ZoesPetShop.Models;
using ZoesPetShop.Services;

namespace ZoesPetShop.Tests
{
    public class CartServiceTests
    {
        private sealed class TestDbScope : IDisposable
        {
            public SqliteConnection Connection { get; }
            public ApplicationDbContext Context { get; }

            public TestDbScope(SqliteConnection connection, ApplicationDbContext context)
            {
                Connection = connection;
                Context = context;
            }

            public void Dispose()
            {
                Context.Dispose();
                Connection.Dispose();
            }
        }

        private static TestDbScope CreateInMemorySqliteDb()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connection)
                .Options;

            var context = new ApplicationDbContext(options);
            context.Database.EnsureCreated();

            return new TestDbScope(connection, context);
        }

        private static async Task<(IdentityUser User, Product Product)> SeedUserAndProductAsync(
            ApplicationDbContext context,
            decimal price = 50.00m,
            int stock = 5)
        {
            var user = new IdentityUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = "cartuser@zoespetshop.ro",
                NormalizedUserName = "CARTUSER@ZOESPETSHOP.RO",
                Email = "cartuser@zoespetshop.ro",
                NormalizedEmail = "CARTUSER@ZOESPETSHOP.RO",
                EmailConfirmed = true
            };
            context.Users.Add(user);

            var category = new Category { Name = "Supplements" };
            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var product = new Product
            {
                Name = "Omega-3 Pet Oil",
                Description = "Skin and coat support",
                Price = price,
                Stock = stock,
                CategoryId = category.Id,
                ImageUrl = "/images/logo.png"
            };
            context.Products.Add(product);
            await context.SaveChangesAsync();

            return (user, product);
        }

        // Checks that adding a valid item stores it in the user's cart and computes the cart subtotal.
        [Fact]
        public async Task AddItemAsync_ValidQuantity_AddsItemAndComputesSubtotal()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, product) = await SeedUserAndProductAsync(db, price: 45.00m, stock: 5);

            var service = new CartService(db);
            var (success, error) = await service.AddItemAsync(user.Id, product.Id, 2);

            Assert.True(success);
            Assert.Null(error);

            var cart = await service.GetCartAsync(user.Id);
            Assert.Single(cart.Items);
            Assert.Equal(2, cart.Items[0].Quantity);
            Assert.Equal(90.00m, cart.Items.Sum(i => i.UnitPrice * i.Quantity));
        }

        // Checks that adding a quantity higher than available stock is rejected.
        [Fact]
        public async Task AddItemAsync_ExceedsStock_ReturnsError()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, product) = await SeedUserAndProductAsync(db, price: 45.00m, stock: 2);

            var service = new CartService(db);
            var (success, error) = await service.AddItemAsync(user.Id, product.Id, 3);

            Assert.False(success);
            Assert.Contains("available stock", error);
        }

        // Checks that updating quantity changes the stored amount and rejects values above stock.
        [Fact]
        public async Task UpdateQuantityAsync_ValidAndOverStock_BehavesCorrectly()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, product) = await SeedUserAndProductAsync(db, price: 30.00m, stock: 4);

            var service = new CartService(db);
            await service.AddItemAsync(user.Id, product.Id, 1);

            var validUpdate = await service.UpdateQuantityAsync(user.Id, product.Id, 3);
            Assert.True(validUpdate.Success);

            var overStockUpdate = await service.UpdateQuantityAsync(user.Id, product.Id, 10);
            Assert.False(overStockUpdate.Success);

            var cart = await service.GetCartAsync(user.Id);
            Assert.Equal(3, cart.Items[0].Quantity);
        }

        // Checks that removing an item deletes it from the user's persistent cart.
        [Fact]
        public async Task RemoveItemAsync_ExistingItem_RemovesFromCart()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, product) = await SeedUserAndProductAsync(db, price: 60.00m, stock: 5);

            var service = new CartService(db);
            await service.AddItemAsync(user.Id, product.Id, 2);
            await service.RemoveItemAsync(user.Id, product.Id);

            var cart = await service.GetCartAsync(user.Id);
            Assert.Empty(cart.Items);
        }

        // Checks that merging a guest cart combines quantities without exceeding product stock.
        [Fact]
        public async Task MergeGuestCartAsync_CapsMergedQuantityAtAvailableStock()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, product) = await SeedUserAndProductAsync(db, price: 40.00m, stock: 3);

            var service = new CartService(db);
            await service.AddItemAsync(user.Id, product.Id, 2);

            var guestCart = new Dictionary<int, int> { [product.Id] = 2 };
            await service.MergeGuestCartAsync(user.Id, guestCart);

            var cart = await service.GetCartAsync(user.Id);
            Assert.Single(cart.Items);
            Assert.Equal(3, cart.Items[0].Quantity);
        }
    }
}