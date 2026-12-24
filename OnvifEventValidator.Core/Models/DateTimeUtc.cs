using System;

namespace OnvifEventValidator.Core.Models
{
    /// <summary>
    /// Strongly-typed UTC timestamp value object enforcing ISO 8601 UTC semantics.
    /// </summary>
    public readonly record struct DateTimeUtc
    {
        public DateTime Value { get; }

        public DateTimeUtc(DateTime value)
        {
            Value = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        }

        public static DateTimeUtc FromDateTime(DateTime dateTime) => new(dateTime);
        public static DateTimeUtc UtcNow => new(DateTime.UtcNow);

        public static implicit operator DateTimeUtc(DateTime dateTime) => new(dateTime);
        public static implicit operator DateTime(DateTimeUtc dateTimeUtc) => dateTimeUtc.Value;

        public override string ToString() => Value.ToString("yyyy-MM-dd HH:mm:ss UTC");
    }
}