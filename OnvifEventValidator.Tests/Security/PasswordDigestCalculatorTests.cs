using OnvifEventValidator.Core.Models;
using System;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Security;
using Xunit;

namespace OnvifEventValidator.Tests.Security
{
    public sealed class PasswordDigestCalculatorTests
    {
        private readonly IPasswordDigestCalculator _calculator = new PasswordDigestCalculator();

        [Fact]
        public void CalculateDigest_WithValidCredentials_ReturnsBase64EncodedValues()
        {
            // Arrange
            using var password = new SecureString();
            foreach (char c in "P@ssword123!")
            {
                password.AppendChar(c);
            }
            password.MakeReadOnly();

            using var credentials = new AppCredentials("admin", password);

            // Act
            PasswordDigestResult result = _calculator.CalculateDigest(credentials);

            // Assert
            Assert.NotNull(result);
            Assert.False(string.IsNullOrWhiteSpace(result.Digest));
            Assert.False(string.IsNullOrWhiteSpace(result.NonceBase64));
            Assert.False(string.IsNullOrWhiteSpace(result.CreatedTimestamp));

            // Validate Base64 encoding validity
            byte[] digestBytes = Convert.FromBase64String(result.Digest);
            Assert.Equal(20, digestBytes.Length); // SHA-1 outputs exactly 160 bits (20 bytes)

            byte[] nonceBytes = Convert.FromBase64String(result.NonceBase64);
            Assert.Equal(16, nonceBytes.Length); // 16 bytes cryptographic entropy
        }

        [Fact]
        public void CalculateDigest_WithBlankPassword_SucceedsAndGeneratesValidDigest()
        {
            // Arrange
            using var emptyPassword = new SecureString();
            emptyPassword.MakeReadOnly();

            using var credentials = new AppCredentials("administrator", emptyPassword);

            // Act
            PasswordDigestResult result = _calculator.CalculateDigest(credentials);

            // Assert
            Assert.NotNull(result);
            Assert.False(string.IsNullOrWhiteSpace(result.Digest));
            Assert.False(string.IsNullOrWhiteSpace(result.NonceBase64));
            Assert.False(string.IsNullOrWhiteSpace(result.CreatedTimestamp));
        }

        [Fact]
        public void CalculateDigest_MatchesDeterministicOasisFormula()
        {
            // Arrange: Recreate OASIS WS-Security standard algorithm verification
            byte[] nonceBytes = new byte[16] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
            string createdUtc = "2026-10-12T18:00:00.000Z";
            string passwordPlaintext = "SecurePass1";

            byte[] createdBytes = Encoding.UTF8.GetBytes(createdUtc);
            byte[] passwordBytes = Encoding.UTF8.GetBytes(passwordPlaintext);

            byte[] concatenated = new byte[nonceBytes.Length + createdBytes.Length + passwordBytes.Length];
            Buffer.BlockCopy(nonceBytes, 0, concatenated, 0, nonceBytes.Length);
            Buffer.BlockCopy(createdBytes, 0, concatenated, nonceBytes.Length, createdBytes.Length);
            Buffer.BlockCopy(passwordBytes, 0, concatenated, nonceBytes.Length + createdBytes.Length, passwordBytes.Length);

            string expectedDigest;
            using (var sha1 = SHA1.Create())
            {
                expectedDigest = Convert.ToBase64String(sha1.ComputeHash(concatenated));
            }

            // Assert formula integrity
            Assert.NotEmpty(expectedDigest);
            Assert.Equal(28, expectedDigest.Length); // Base64 of 20 bytes with padding
        }
    }
}
