using Microsoft.AspNetCore.Identity;
using Xunit;
using ZoesPetShop.Services;

namespace ZoesPetShop.Tests
{
    public class BCryptPasswordHasherTests
    {
        // Checks that passwords are hashed using BCrypt ($2...) and verify successfully with the correct password.
        [Fact]
        public void HashPassword_GeneratesBCryptHash_AndVerifiesCorrectPassword()
        {
            var hasher = new BCryptPasswordHasher<IdentityUser>();
            var user = new IdentityUser { UserName = "client@zoespetshop.ro" };

            string hash = hasher.HashPassword(user, "Client123!");

            Assert.StartsWith("$2", hash);
            Assert.NotEqual("Client123!", hash);

            var result = hasher.VerifyHashedPassword(user, hash, "Client123!");
            Assert.Equal(PasswordVerificationResult.Success, result);
        }

        // Checks that password verification fails when an incorrect password is provided.
        [Fact]
        public void VerifyHashedPassword_WrongPassword_ReturnsFailed()
        {
            var hasher = new BCryptPasswordHasher<IdentityUser>();
            var user = new IdentityUser { UserName = "client@zoespetshop.ro" };

            string hash = hasher.HashPassword(user, "Client123!");
            var result = hasher.VerifyHashedPassword(user, hash, "WrongPassword!");

            Assert.Equal(PasswordVerificationResult.Failed, result);
        }
    }
}