using System;
using System.Collections.Generic;
using System.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using HuevControl.Models;
using Newtonsoft.Json;

namespace HuevControl.Services
{
    public sealed class HuevosApiClient : IDisposable
    {
        private readonly HttpClient httpClient;
        private readonly JsonSerializerSettings jsonSettings;

        public HuevosApiClient()
        {
            string baseUrl = ConfigurationManager.AppSettings["ApiBaseUrl"];
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                baseUrl = "http://localhost:5000/";
            }
            if (!baseUrl.EndsWith("/"))
            {
                baseUrl += "/";
            }

            httpClient = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(10) };
            httpClient.DefaultRequestHeaders.Accept.Clear();
            httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            jsonSettings = new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            };
        }

        public Uri BaseAddress => httpClient.BaseAddress;

        public async Task<List<HuevoDto>> GetAllAsync()
        {
            var response = await httpClient.GetAsync("api/huevos").ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<List<HuevoDto>>(json) ?? new List<HuevoDto>();
        }

        public async Task<HuevoDto> CreateAsync(HuevoCreateDto dto)
        {
            string payload = JsonConvert.SerializeObject(dto, jsonSettings);
            using (var content = new StringContent(payload, Encoding.UTF8, "application/json"))
            {
                var response = await httpClient.PostAsync("api/huevos", content).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<HuevoDto>(json);
            }
        }

        public async Task<HuevoStatsDto> GetStatsAsync()
        {
            var response = await httpClient.GetAsync("api/huevos/stats").ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<HuevoStatsDto>(json) ?? new HuevoStatsDto();
        }

        public async Task DeleteAsync(int id)
        {
            var response = await httpClient.DeleteAsync("api/huevos/" + id).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }

        public void Dispose()
        {
            httpClient?.Dispose();
        }

        /// <summary>
        /// Convierte una lectura del Arduino al DTO que entiende el WebService.
        /// Valida que el color sea Blanco o Cafe y calcula la categoria (Jumbo / Normal / Pequeno)
        /// segun el peso. Lanza InvalidOperationException si la medicion no es valida.
        /// </summary>
        public static HuevoCreateDto FromMeasurement(EggMeasurement measurement)
        {
            if (measurement == null) throw new ArgumentNullException(nameof(measurement));

            string colorNormalizado = NormalizarColor(measurement.Color);
            if (colorNormalizado == null)
            {
                throw new InvalidOperationException(
                    "Color no reconocido: '" + measurement.Color + "'. Solo se acepta Blanco o Café.");
            }

            if (measurement.Weight <= 0m)
            {
                throw new InvalidOperationException(
                    "Peso invalido: " + measurement.Weight.ToString(System.Globalization.CultureInfo.InvariantCulture) + " g.");
            }

            string categoria = ClasificarCategoria(colorNormalizado, measurement.Weight);

            return new HuevoCreateDto
            {
                Peso = measurement.Weight,
                Categoria = categoria,
                Color = colorNormalizado
            };
        }

        /// <summary>
        /// Normaliza el color a "Blanco" o "Cafe". Acepta variantes con o sin tildes
        /// y mayusculas/minusculas. Devuelve null si no corresponde a ninguno.
        /// </summary>
        private static string NormalizarColor(string color)
        {
            if (string.IsNullOrWhiteSpace(color)) return null;

            string c = color.Trim().ToLowerInvariant()
                .Replace("á", "a")  // a con tilde
                .Replace("é", "e")  // e con tilde
                .Replace("í", "i")  // i con tilde
                .Replace("ó", "o")  // o con tilde
                .Replace("ú", "u"); // u con tilde

            if (c == "blanco") return "Blanco";
            if (c == "cafe") return "Café";   // "Cafeé" -> "Cafe" + "é" = "Café"
            return null;
        }

        /// <summary>
        /// Aplica la tabla de categorias:
        /// Blanco: peso >= 3.5 -> Jumbo; [2.3, 3.5) -> Normal; (0, 2.3) -> Pequeno.
        /// Cafe:   peso >= 2.4 -> Jumbo; [1.6, 2.4) -> Normal; (0, 1.6) -> Pequeno.
        /// </summary>
        private static string ClasificarCategoria(string colorNormalizado, decimal peso)
        {
            if (colorNormalizado == "Blanco")
            {
                if (peso >= 3.5m) return "Jumbo";
                if (peso >= 2.3m) return "Normal";
                return "Pequeño";   // Pequeño
            }

            // Cafe
            if (peso >= 2.4m) return "Jumbo";
            if (peso >= 1.6m) return "Normal";
            return "Pequeño";   // Pequeño
        }
    }
}
