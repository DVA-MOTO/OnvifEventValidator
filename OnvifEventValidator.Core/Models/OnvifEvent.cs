using System.Collections.Generic;

namespace OnvifEventValidator.Core.Models
{
    public sealed class OnvifEvent
    {
        public DateTimeUtc Timestamp { get; init; } = DateTimeUtc.UtcNow;
        public string LocalTimeDisplay => Timestamp.Value.ToLocalTime().ToString("yyyy-MM-dd hh:mm:ss tt");
        public string Topic { get; init; } = string.Empty;
        public string PropertyOperation { get; init; } = "Unspecified";
        public string SourceName { get; init; } = string.Empty;
        public string SourceValue { get; init; } = string.Empty;
        public string StateName { get; init; } = string.Empty;
        public string StateValue { get; init; } = string.Empty;
        public IReadOnlyDictionary<string, string> SourceItems { get; init; } = new Dictionary<string, string>();
        public IReadOnlyDictionary<string, string> DataItems { get; init; } = new Dictionary<string, string>();
        public string UnityCompatibility { get; init; } = "Unknown";
        public string ConformanceNotes { get; init; } = string.Empty;
        public string RawXmlPayload { get; init; } = string.Empty;

        public static OnvifEvent Create(
            DateTimeUtc timestamp,
            string topic,
            string sourceName,
            string sourceValue,
            string stateName,
            string stateValue,
            string rawXml,
            string propertyOperation = "Unspecified",
            string unityCompatibility = "Conformant",
            string conformanceNotes = "")
        {
            return new OnvifEvent
            {
                Timestamp = timestamp,
                Topic = topic,
                PropertyOperation = propertyOperation,
                SourceName = sourceName,
                SourceValue = sourceValue,
                StateName = stateName,
                StateValue = stateValue,
                UnityCompatibility = unityCompatibility,
                ConformanceNotes = conformanceNotes,
                RawXmlPayload = rawXml
            };
        }
    }
}
