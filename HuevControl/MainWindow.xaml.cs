using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using HuevControl.Models;
using HuevControl.Services;
using HuevControl.Views;

namespace HuevControl
{
    /// <summary>
    /// Logica de interaccion para MainWindow.xaml.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly SerialCommunication serialCommunication = new SerialCommunication();
        private readonly SocketServer socketServer = new SocketServer();
        private readonly SocketClient socketClient = new SocketClient();
        private readonly HuevosApiClient apiClient = new HuevosApiClient();
        private readonly Queue<string> logEntries = new Queue<string>();
        private readonly DispatcherTimer reportTimer;
        private int processedEggs;
        private bool isReportLoading;

        public MainWindow()
        {
            InitializeComponent();
            WireEvents();
            LoadSerialPorts();
            AddLog("Aplicacion iniciada.");

            reportTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            reportTimer.Tick += async (s, e) => await RefreshReportAsync();
            reportTimer.Start();

            Loaded += async (s, e) => await RefreshReportAsync();
        }

        protected override void OnClosed(EventArgs e)
        {
            reportTimer?.Stop();
            serialCommunication.Dispose();
            socketClient.Dispose();
            socketServer.Dispose();
            apiClient.Dispose();
            base.OnClosed(e);
        }

        private void WireEvents()
        {
            serialCommunication.MeasurementReceived += SerialCommunication_MeasurementReceived;
            serialCommunication.StatusChanged += Component_StatusChanged;
            serialCommunication.InvalidMessageReceived += Component_StatusChanged;

            socketServer.StatusChanged += Component_StatusChanged;

            socketClient.MeasurementReceived += SocketClient_MeasurementReceived;
            socketClient.StatusChanged += Component_StatusChanged;
        }

        private void LoadSerialPorts()
        {
            string currentText = SerialPortComboBox.Text;
            SerialPortComboBox.Items.Clear();

            foreach (string portName in SerialCommunication.GetAvailablePorts())
            {
                SerialPortComboBox.Items.Add(portName);
            }

            if (SerialPortComboBox.Items.Count > 0)
            {
                SerialPortComboBox.SelectedIndex = 0;
            }
            else
            {
                SerialPortComboBox.Text = string.IsNullOrWhiteSpace(currentText) ? "COM3" : currentText;
            }
        }

        private void SerialButton_Click(object sender, RoutedEventArgs e)
        {
            if (serialCommunication.IsOpen)
            {
                serialCommunication.Close();
                SerialButton.Content = "Abrir serial";
                UpdateConnectionStatus();
                return;
            }

            try
            {
                string portName = SerialPortComboBox.Text.Trim();
                int baudRate = ParsePositiveInteger(BaudRateTextBox.Text, 9600);
                serialCommunication.Open(portName, baudRate);
                SerialButton.Content = "Cerrar serial";
                UpdateConnectionStatus();
            }
            catch (Exception ex)
            {
                AddLog("No se pudo abrir el puerto serial: " + ex.Message);
            }
        }

        private void RefreshPortsButton_Click(object sender, RoutedEventArgs e)
        {
            LoadSerialPorts();
            AddLog("Lista de puertos seriales actualizada.");
        }

        private void ServerButton_Click(object sender, RoutedEventArgs e)
        {
            if (socketServer.IsRunning)
            {
                socketServer.Stop();
                ServerButton.Content = "Iniciar servidor";
                UpdateConnectionStatus();
                return;
            }

            try
            {
                int port = ParseTcpPort(PortTextBox.Text, 5050);
                socketServer.Start(port);
                ServerButton.Content = "Detener servidor";
                UpdateConnectionStatus();
            }
            catch (Exception ex)
            {
                AddLog("No se pudo iniciar el servidor TCP: " + ex.Message);
            }
        }

        private async void ClientButton_Click(object sender, RoutedEventArgs e)
        {
            if (socketClient.IsConnected)
            {
                socketClient.Disconnect();
                ClientButton.Content = "Conectar cliente";
                UpdateConnectionStatus();
                return;
            }

            try
            {
                string host = HostTextBox.Text.Trim();
                int port = ParseTcpPort(PortTextBox.Text, 5050);
                ClientButton.IsEnabled = false;
                await socketClient.ConnectAsync(host, port);
                ClientButton.Content = "Desconectar cliente";
                UpdateConnectionStatus();
            }
            catch (Exception ex)
            {
                AddLog("No se pudo conectar el cliente TCP: " + ex.Message);
            }
            finally
            {
                ClientButton.IsEnabled = true;
            }
        }

        private void TestMessageButton_Click(object sender, RoutedEventArgs e)
        {
            EggMeasurement sample = new EggMeasurement(62.4m, "A", "Blanco", DateTime.Now);
            socketServer.Broadcast(sample);
            AddLog("Mensaje de prueba enviado: " + sample.ToWireMessage());
        }

        private void SerialCommunication_MeasurementReceived(object sender, EggMeasurement measurement)
        {
            socketServer.Broadcast(measurement);
            Dispatcher.Invoke(() => AddLog("Serial valido: " + measurement.ToWireMessage()));
        }

        private void SocketClient_MeasurementReceived(object sender, EggMeasurement measurement)
        {
            Dispatcher.Invoke(() =>
            {
                processedEggs++;
                WeightText.Text = measurement.Weight.ToString("0.0", CultureInfo.InvariantCulture);
                CategoryText.Text = measurement.Category;
                ColorText.Text = measurement.Color;
                CounterText.Text = processedEggs.ToString(CultureInfo.InvariantCulture);
                LastUpdateText.Text = measurement.Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                AddLog("Dato recibido por cliente: " + measurement.ToWireMessage());
                UpdateConnectionStatus();
            });

            _ = RegisterMeasurementAsync(measurement);
        }

        private async Task RegisterMeasurementAsync(EggMeasurement measurement)
        {
            HuevoCreateDto dto;
            try
            {
                dto = HuevosApiClient.FromMeasurement(measurement);
            }
            catch (InvalidOperationException ex)
            {
                Dispatcher.Invoke(() => AddLog("Medicion descartada: " + ex.Message));
                return;
            }

            try
            {
                HuevoDto creado = await apiClient.CreateAsync(dto);
                Dispatcher.Invoke(() => AddLog(
                    "Registrado en API: Id=" + creado.Id +
                    " Peso=" + dto.Peso.Value.ToString("0.00", CultureInfo.InvariantCulture) + "g" +
                    " " + creado.Categoria + "/" + creado.Color));
                await RefreshReportAsync();
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => AddLog("Fallo registro en API: " + ex.Message));
            }
        }

        private async void RefreshReportButton_Click(object sender, RoutedEventArgs e)
        {
            await RefreshReportAsync();
        }

        private void HuevosRegistradosButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var ventana = new HuevosRegistradosWindow(apiClient)
                {
                    Owner = this
                };
                ventana.Show();
            }
            catch (Exception ex)
            {
                AddLog("No se pudo abrir Huevos Registrados: " + ex.Message);
            }
        }

        private async Task RefreshReportAsync()
        {
            if (isReportLoading) return;
            isReportLoading = true;
            try
            {
                HuevoStatsDto stats = await apiClient.GetStatsAsync();
                Dispatcher.Invoke(() =>
                {
                    var categorias = Ordenar(stats.PorCategoria);
                    var colores = Ordenar(stats.PorColor);

                    ReportTotalText.Text = stats.Total.ToString(CultureInfo.InvariantCulture);
                    ReportPesoPromText.Text = stats.Total == 0
                        ? "--"
                        : stats.PesoPromedio.ToString("0.0", CultureInfo.InvariantCulture);

                    ReportCategoriaItems.ItemsSource = categorias;
                    ReportColorItems.ItemsSource = colores;

                    ReportCategoriaEmpty.Visibility = categorias.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    ReportColorEmpty.Visibility = colores.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                    ReportStatusText.Text = "Actualizado " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    ReportStatusText.Text = "Error: " + ex.Message;
                });
            }
            finally
            {
                isReportLoading = false;
            }
        }

        private static List<KeyValuePair<string, int>> Ordenar(Dictionary<string, int> data)
        {
            if (data == null) return new List<KeyValuePair<string, int>>();
            return data.OrderByDescending(p => p.Value).ThenBy(p => p.Key).ToList();
        }

        private void Component_StatusChanged(object sender, string status)
        {
            Dispatcher.Invoke(() =>
            {
                AddLog(status);
                UpdateConnectionStatus();
            });
        }

        private static int ParsePositiveInteger(string text, int defaultValue)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0)
            {
                return value;
            }

            return defaultValue;
        }

        private static int ParseTcpPort(string text, int defaultValue)
        {
            int value = ParsePositiveInteger(text, defaultValue);
            return value <= 65535 ? value : defaultValue;
        }

        private void UpdateConnectionStatus()
        {
            if (socketClient.IsConnected)
            {
                ConnectionStatusText.Text = "Cliente conectado";
                ConnectionIndicator.Fill = new SolidColorBrush(Color.FromRgb(34, 197, 94));
            }
            else if (socketServer.IsRunning)
            {
                ConnectionStatusText.Text = "Servidor activo";
                ConnectionIndicator.Fill = new SolidColorBrush(Color.FromRgb(37, 99, 235));
            }
            else if (serialCommunication.IsOpen)
            {
                ConnectionStatusText.Text = "Serial activo";
                ConnectionIndicator.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
            }
            else
            {
                ConnectionStatusText.Text = "Sistema listo";
                ConnectionIndicator.Fill = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            }
        }

        private void AddLog(string message)
        {
            string entry = "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] " + message;
            logEntries.Enqueue(entry);

            while (logEntries.Count > 80)
            {
                logEntries.Dequeue();
            }

            LogTextBlock.Text = string.Join(Environment.NewLine, logEntries.ToArray());
        }
    }
}
