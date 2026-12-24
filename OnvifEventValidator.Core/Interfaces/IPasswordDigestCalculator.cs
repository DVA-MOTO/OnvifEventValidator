using System;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    /// <summary>
    /// Computes OASIS WS-Security PasswordDigest with camera clock skew compensation.
    /// </summary>
    public interface IPasswordDigestCalculator
    {
        PasswordDigestResult CalculateDigest(IAppCredentials credentials, TimeSpan clockOffset = default);
    }
}