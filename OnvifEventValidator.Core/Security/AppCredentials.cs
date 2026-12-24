using System;
using System.Security;
using OnvifEventValidator.Core.Interfaces;

namespace OnvifEventValidator.Core.Security
{
    public sealed class AppCredentials : IAppCredentials
    {
        private bool _disposed;

        public string Username { get; }
        public SecureString SecurePassword { get; }

        public AppCredentials(string username, SecureString securePassword)
        {
            Username = username ?? throw new ArgumentNullException(nameof(username));
            if (securePassword == null) throw new ArgumentNullException(nameof(securePassword));

            SecurePassword = securePassword.Copy();
            SecurePassword.MakeReadOnly();
        }

        public AppCredentials Clone()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new AppCredentials(Username, SecurePassword);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SecurePassword.Dispose();
        }
    }
}
