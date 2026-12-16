using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ZoesPetShop.Data;
using ZoesPetShop.Models;
using ZoesPetShop.Services;

namespace ZoesPetShop.Tests
{
    public class OrderServiceTests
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

        private static async Task<(IdentityUser User, Address Address, Product Product)> SeedBasicScenarioAsync(
            ApplicationDbContext context,
            decimal price = 100.00m,
            int stock = 10)
        {
            var user = new IdentityUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = "testclient@zoespetshop.ro",
                NormalizedUserName = "TESTCLIENT@ZOESPETSHOP.RO",
                Email = "testclient@zoespetshop.ro",
                NormalizedEmail = "TESTCLIENT@ZOESPETSHOP.RO",
                EmailConfirmed = true
            };
            context.Users.Add(user);

            var category = new Category { Name = "Dog Care" };
            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var product = new Product
            {
                Name = "Hypoallergenic Dog Food",
                Description = "Premium grain-free formula",
                Price = price,
                Stock = stock,
                CategoryId = category.Id,
                ImageUrl = "/images/logo.png"
            };
            context.Products.Add(product);

            var address = new Address
            {
                UserId = user.Id,
                FullName = "Test Client",
                Phone = "0712345678",
                Street = "Str. Craiovei 10",
                City = "Craiova",
                PostalCode = "200100",
                IsDefault = true
            };
            context.Addresses.Add(address);
            await context.SaveChangesAsync();

            return (user, address, product);
        }

        // Checks that order subtotal, delivery fee, and final total are calculated accurately.
        [Fact]
        public void CalculateTotals_ComputesSubtotalDeliveryAndTotalCorrectly()
        {
            var items = new List<(decimal UnitPrice, int Quantity)>
            {
                (49.50m, 2),
                (120.00m, 1)
            };

            var (subtotal, deliveryCost, total) = OrderService.CalculateTotals(items, 19.99m);

            Assert.Equal(219.00m, subtotal);
            Assert.Equal(19.99m, deliveryCost);
            Assert.Equal(238.99m, total);
        }

        // Checks that valid delivery codes (standard, express, locker) return the right shipping cost.
        [Theory]
        [InlineData("standard", 19.99)]
        [InlineData("express", 34.99)]
        [InlineData("locker", 12.99)]
        public void DeliveryOptions_GetByCode_ReturnsValidOption(string code, decimal expectedCost)
        {
            var option = DeliveryOptions.GetByCode(code);

            Assert.NotNull(option);
            Assert.Equal(expectedCost, option!.Cost);
        }

        // Checks that an unknown delivery code returns null.
        [Fact]
        public void DeliveryOptions_GetByCode_InvalidCodeReturnsNull()
        {
            Assert.Null(DeliveryOptions.GetByCode("invalid-method"));
        }

        // Checks that a valid cart creates a New order with server-side totals and does not deduct stock yet.
        [Fact]
        public async Task CreateOrderFromCartAsync_ValidCart_CreatesNewOrderWithServerTotals()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 75.00m, stock: 5);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 2
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (success, order, error) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "express");

            Assert.True(success);
            Assert.Null(error);
            Assert.NotNull(order);
            Assert.Equal(OrderStatus.New, order!.Status);
            Assert.False(order.StockDeducted);
            Assert.Equal(150.00m, order.Subtotal);
            Assert.Equal(34.99m, order.DeliveryCost);
            Assert.Equal(184.99m, order.Total);
            Assert.Single(order.Items);
        }

        // Checks that order creation fails when the requested quantity exceeds available stock.
        [Fact]
        public async Task CreateOrderFromCartAsync_InsufficientStock_FailsWithError()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 50.00m, stock: 1);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 3
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (success, order, error) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");

            Assert.False(success);
            Assert.Null(order);
            Assert.Contains("Insufficient stock", error);
        }

        // Checks that confirming payment marks the order as Paid, deducts product stock, and clears the cart.
        [Fact]
        public async Task ConfirmPaymentAsync_DeductsStock_MarksPaid_AndClearsCart()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 100.00m, stock: 10);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 3
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (_, order, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");

            var (paid, error) = await service.ConfirmPaymentAsync(order!.Id, "pi_test_12345");

            Assert.True(paid);
            Assert.Null(error);

            var updatedOrder = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
            var updatedProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
            var remainingCartItems = await db.CartItems.CountAsync(c => c.UserId == user.Id);

            Assert.Equal(OrderStatus.Paid, updatedOrder.Status);
            Assert.True(updatedOrder.StockDeducted);
            Assert.Equal("pi_test_12345", updatedOrder.StripePaymentIntentId);
            Assert.Equal(7, updatedProduct.Stock);
            Assert.Equal(0, remainingCartItems);
        }

        // Checks that receiving the same payment webhook twice does not deduct stock a second time.
        [Fact]
        public async Task ConfirmPaymentAsync_DuplicateWebhook_IsIdempotent_DoesNotDoubleDeductStock()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 80.00m, stock: 5);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 2
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (_, order, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "locker");

            var firstCall = await service.ConfirmPaymentAsync(order!.Id, "pi_dup_1");
            var secondCall = await service.ConfirmPaymentAsync(order.Id, "pi_dup_1");

            Assert.True(firstCall.Success);
            Assert.True(secondCall.Success);

            var updatedProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
            Assert.Equal(3, updatedProduct.Stock);
        }

        // Checks that overselling is prevented when two orders compete for the last unit in stock.
        [Fact]
        public async Task ConfirmPaymentAsync_LastItemOrderedTwice_PreventsOverselling()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 120.00m, stock: 1);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 1
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (_, order1, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");
            var (_, order2, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");

            var firstPayment = await service.ConfirmPaymentAsync(order1!.Id, "pi_first");
            var secondPayment = await service.ConfirmPaymentAsync(order2!.Id, "pi_second");

            Assert.True(firstPayment.Success);
            Assert.False(secondPayment.Success);

            var reloadedProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
            var reloadedOrder2 = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order2.Id);

            Assert.Equal(0, reloadedProduct.Stock);
            Assert.Equal(OrderStatus.Cancelled, reloadedOrder2.Status);
        }

        // Checks that cancelling a paid order sets status to Cancelled and restores product stock.
        [Fact]
        public async Task CancelOrderAsync_AfterPayment_RestoresStock()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 60.00m, stock: 4);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 2
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (_, order, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");
            await service.ConfirmPaymentAsync(order!.Id, "pi_cancel_test");

            var (cancelled, error) = await service.CancelOrderAsync(order.Id);

            Assert.True(cancelled);
            Assert.Null(error);

            var reloadedOrder = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
            var reloadedProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);

            Assert.Equal(OrderStatus.Cancelled, reloadedOrder.Status);
            Assert.False(reloadedOrder.StockDeducted);
            Assert.Equal(4, reloadedProduct.Stock);
        }

        // Checks that a failed payment marks the order as Unpaid without changing product stock.
        [Fact]
        public async Task MarkPaymentFailedAsync_SetsOrderUnpaid_WithoutChangingStock()
        {
            using var setup = CreateInMemorySqliteDb();
            var db = setup.Context;
            var (user, address, product) = await SeedBasicScenarioAsync(db, price: 90.00m, stock: 6);

            db.CartItems.Add(new CartItem
            {
                UserId = user.Id,
                ProductId = product.Id,
                Quantity = 2
            });
            await db.SaveChangesAsync();

            var service = new OrderService(db);
            var (_, order, _) = await service.CreateOrderFromCartAsync(user.Id, address.Id, "standard");

            bool marked = await service.MarkPaymentFailedAsync(order!.Id);

            Assert.True(marked);

            var reloadedOrder = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
            var reloadedProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);

            Assert.Equal(OrderStatus.Unpaid, reloadedOrder.Status);
            Assert.Equal(6, reloadedProduct.Stock);
        }
    }
}