using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Security
{
    public sealed class PasswordDigestCalculator : IPasswordDigestCalculator
    {
        public PasswordDigestResult CalculateDigest(IAppCredentials credentials, TimeSpan clockOffset = default)
        {
            if (credentials == null) throw new ArgumentNullException(nameof(credentials));

            byte[] nonceBytes = new byte[16];
            RandomNumberGenerator.Fill(nonceBytes);

            // Synchronize timestamp with camera's internal clock
            DateTime adjustedUtc = DateTime.UtcNow + clockOffset;
            string createdTimestamp = adjustedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
            byte[] createdBytes = Encoding.UTF8.GetBytes(createdTimestamp);

            byte[] passwordBytes = ConvertSecureStringToByteArray(credentials.SecurePassword);

            try
            {
                byte[] concatenated = new byte[nonceBytes.Length + createdBytes.Length + passwordBytes.Length];
                Buffer.BlockCopy(nonceBytes, 0, concatenated, 0, nonceBytes.Length);
                Buffer.BlockCopy(createdBytes, 0, concatenated, nonceBytes.Length, createdBytes.Length);
                Buffer.BlockCopy(passwordBytes, 0, concatenated, nonceBytes.Length + createdBytes.Length, passwordBytes.Length);

                byte[] hash = SHA1.HashData(concatenated);
                Array.Clear(concatenated, 0, concatenated.Length);

                return new PasswordDigestResult
                {
                    Digest = Convert.ToBase64String(hash),
                    NonceBase64 = Convert.ToBase64String(nonceBytes),
                    CreatedTimestamp = createdTimestamp
                };
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
            }
        }

        private static byte[] ConvertSecureStringToByteArray(SecureString secureString)
        {
            if (secureString == null || secureString.Length == 0) return Array.Empty<byte>();

            IntPtr bstrPtr = IntPtr.Zero;
            try
            {
                bstrPtr = Marshal.SecureStringToBSTR(secureString);
                int length = Marshal.ReadInt32(bstrPtr, -4);
                byte[] buffer = new byte[length];
                Marshal.Copy(bstrPtr, buffer, 0, length);
                return Encoding.Convert(Encoding.Unicode, Encoding.UTF8, buffer);
            }
            finally
            {
                if (bstrPtr != IntPtr.Zero)
                {
                    Marshal.ZeroFreeBSTR(bstrPtr);
                }
            }
        }
    }
}