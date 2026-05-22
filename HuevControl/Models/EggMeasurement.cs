using System;
using System.Globalization;

namespace HuevControl.Models
{
    public sealed class EggMeasurement
    {
        public EggMeasurement(decimal weight, string category, string color, DateTime timestamp)
        {
            Weight = weight;
            Category = category;
            Color = color;
            Timestamp = timestamp;
        }

        public decimal Weight { get; }

        public string Category { get; }

        public string Color { get; }

        public DateTime Timestamp { get; }

        public string ToWireMessage()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "PESO:{0:0.0};CATEGORIA:{1};COLOR:{2}",
                Weight,
                Category,
                Color);
        }
    }
}
