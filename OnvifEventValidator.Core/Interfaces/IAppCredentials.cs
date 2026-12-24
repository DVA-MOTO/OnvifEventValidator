using System;
using System.Security;

namespace OnvifEventValidator.Core.Interfaces
{
    /// <summary>
    /// Contract for secure camera credentials handling with unmanaged memory management.
    /// </summary>
    public interface IAppCredentials : IDisposable
    {
        string Username { get; }
        SecureString SecurePassword { get; }
        SecureString Password => SecurePassword;
    }
}