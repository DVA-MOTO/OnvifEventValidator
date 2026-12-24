using System;
using System.Text.RegularExpressions;

namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Represents an ONVIF device identified on the network with sanitized vendor and model metadata.
    /// </summary>
    public sealed class DiscoveredDevice
    {
        private static readonly Regex IoNoiseRegex = new(
            @"\b(digital\s*(output|input)|camera\s*\d*\s*output|relay(\s*\d*)?|input(\s*\d*)?|output(\s*\d*)?|aux(\s*\d*)?)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public string ServiceAddress { get; init; } = string.Empty;
        public string BaseUrl { get; init; } = string.Empty;
        public string IpAddress { get; init; } = string.Empty;
        public int Port { get; init; } = 80;
        public string Manufacturer { get; init; } = string.Empty;
        public string Model { get; init; } = string.Empty;
        public string FirmwareVersion { get; init; } = string.Empty;
        public string SerialNumber { get; init; } = string.Empty;

        /// <summary>
        /// Gets the clean, professional display label stripped of digital IO and relay channel noise.
        /// </summary>
        public string DisplayLabel
        {
            get
            {
                string cleanMake = ResolveManufacturer(Manufacturer, Model);
                string cleanModel = CleanModelIdentifier(Model, cleanMake);

                if (!string.IsNullOrWhiteSpace(cleanMake) && !string.IsNullOrWhiteSpace(cleanModel))
                {
                    return $"{cleanMake} {cleanModel} ({IpAddress})";
                }

                if (!string.IsNullOrWhiteSpace(cleanModel))
                {
                    return $"{cleanModel} ({IpAddress})";
                }

                if (!string.IsNullOrWhiteSpace(cleanMake))
                {
                    return $"{cleanMake} Camera ({IpAddress})";
                }

                return $"ONVIF Camera ({IpAddress})";
            }
        }

        private static string ResolveManufacturer(string rawManufacturer, string rawModel)
        {
            string candidate = (rawManufacturer ?? string.Empty).Trim();
            if (IoNoiseRegex.IsMatch(candidate))
            {
                candidate = string.Empty;
            }

            string combined = $"{candidate} {rawModel}";

            if (combined.Contains("-H4A-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("-H5A-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("-H3-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("-H4M-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("-H5M-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("-H5SL-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Avigilon", StringComparison.OrdinalIgnoreCase))
            {
                return "Avigilon";
            }

            if (combined.Contains("Axis", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(rawModel ?? string.Empty, @"^[MPQFB]\d{4}", RegexOptions.IgnoreCase))
            {
                return "Axis";
            }

            if (combined.Contains("Hanwha", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("Techwin", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("XNV-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("QNV-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("PNV-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("XNO-", StringComparison.OrdinalIgnoreCase))
            {
                return "Hanwha";
            }

            if (combined.Contains("Hikvision", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("DS-2CD", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("DS-2DF", StringComparison.OrdinalIgnoreCase))
            {
                return "Hikvision";
            }

            if (combined.Contains("Dahua", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("IPC-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("DH-", StringComparison.OrdinalIgnoreCase))
            {
                return "Dahua";
            }

            if (combined.Contains("Bosch", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("NBN-", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("NDN-", StringComparison.OrdinalIgnoreCase))
            {
                return "Bosch";
            }

            return candidate;
        }

        private static string CleanModelIdentifier(string rawModel, string resolvedMake)
        {
            if (string.IsNullOrWhiteSpace(rawModel)) return string.Empty;

            string cleaned = rawModel.Trim();

            if (!string.IsNullOrWhiteSpace(resolvedMake) &&
                cleaned.StartsWith(resolvedMake, StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(resolvedMake.Length).TrimStart(' ', '-', '_');
            }

            cleaned = IoNoiseRegex.Replace(cleaned, string.Empty).Trim(' ', '-', '_');

            return cleaned;
        }
    }
}