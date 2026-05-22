using System;
using System.Globalization;
using System.Text.RegularExpressions;
using HuevControl.Models;

namespace HuevControl.Services
{
    public static class EggMessageParser
    {
        private static readonly Regex MessagePattern = new Regex(
            @"^\s*PESO:(?<peso>\d+(?:[.,]\d+)?);CATEGORIA:(?<categoria>[^;]+);COLOR:(?<color>[^;\r\n]+)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static bool TryParse(string rawMessage, out EggMeasurement measurement, out string error)
        {
            measurement = null;
            error = null;

            if (string.IsNullOrWhiteSpace(rawMessage))
            {
                error = "Mensaje vacio.";
                return false;
            }

            Match match = MessagePattern.Match(rawMessage);
            if (!match.Success)
            {
                error = "Formato invalido. Use PESO:XX.X;CATEGORIA:XXX;COLOR:XXX";
                return false;
            }

            string weightText = match.Groups["peso"].Value.Replace(',', '.');
            string category = match.Groups["categoria"].Value.Trim();
            string color = match.Groups["color"].Value.Trim();

            if (!decimal.TryParse(weightText, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal weight))
            {
                error = "Peso invalido.";
                return false;
            }

            if (weight <= 0)
            {
                error = "El peso debe ser mayor que cero.";
                return false;
            }

            if (category.Length == 0 || color.Length == 0)
            {
                error = "Categoria y color son obligatorios.";
                return false;
            }

            measurement = new EggMeasurement(weight, category, color, DateTime.Now);
            return true;
        }
    }
}
