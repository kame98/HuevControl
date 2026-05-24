using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using HuevControl.Models;
using HuevControl.Services;

namespace HuevControl.Views
{
    public partial class HuevosRegistradosWindow : Window
    {
        private readonly HuevosApiClient apiClient;

        public HuevosRegistradosWindow(HuevosApiClient apiClient)
        {
            InitializeComponent();
            this.apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
            Loaded += async (s, e) => await LoadAsync();
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            StatusText.Text = "Cargando registros...";
            try
            {
                List<HuevoDto> huevos = await apiClient.GetAllAsync();
                var filas = huevos.Select(HuevoRow.FromDto).ToList();
                HuevosGrid.ItemsSource = filas;
                TotalCountText.Text = filas.Count.ToString(CultureInfo.InvariantCulture);
                LastUpdateText.Text = "Actualizado " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                StatusText.Text = filas.Count == 0
                    ? "No hay huevos registrados aun."
                    : "Mostrando " + filas.Count + " registro(s).";
            }
            catch (Exception ex)
            {
                HuevosGrid.ItemsSource = null;
                TotalCountText.Text = "--";
                StatusText.Text = "Error al cargar: " + ex.Message;
            }
        }

        private sealed class HuevoRow
        {
            public int Id { get; set; }
            public string PesoFormateado { get; set; }
            public string Categoria { get; set; }
            public string Color { get; set; }
            public string FechaFormateada { get; set; }

            public static HuevoRow FromDto(HuevoDto dto)
            {
                return new HuevoRow
                {
                    Id = dto.Id,
                    PesoFormateado = dto.Peso.HasValue
                        ? dto.Peso.Value.ToString("0.00", CultureInfo.InvariantCulture) + " g"
                        : "--",
                    Categoria = string.IsNullOrWhiteSpace(dto.Categoria) ? "--" : dto.Categoria,
                    Color = string.IsNullOrWhiteSpace(dto.Color) ? "--" : dto.Color,
                    FechaFormateada = dto.FechaIngreso.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)
                };
            }
        }
    }
}
