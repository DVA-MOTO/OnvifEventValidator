namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Represents the computed OASIS WS-Security UsernameToken PasswordDigest elements.
    /// </summary>
    public sealed class PasswordDigestResult
    {
        public string Digest { get; init; } = string.Empty;
        public string NonceBase64 { get; init; } = string.Empty;
        public string CreatedTimestamp { get; init; } = string.Empty;
    }
}