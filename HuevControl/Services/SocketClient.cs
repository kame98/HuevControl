using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HuevControl.Models;

namespace HuevControl.Services
{
    public sealed class SocketClient : IDisposable
    {
        private TcpClient tcpClient;
        private CancellationTokenSource cancellationTokenSource;

        public event EventHandler<EggMeasurement> MeasurementReceived;

        public event EventHandler<string> StatusChanged;

        public bool IsConnected => tcpClient != null && tcpClient.Connected;

        public async Task ConnectAsync(string host, int port)
        {
            Disconnect();

            cancellationTokenSource = new CancellationTokenSource();
            tcpClient = new TcpClient
            {
                NoDelay = true
            };

            await tcpClient.ConnectAsync(host, port).ConfigureAwait(false);
            OnStatusChanged("Cliente conectado a " + host + ":" + port + ".");
            _ = Task.Run(() => ReadLoopAsync(cancellationTokenSource.Token));
        }

        public void Disconnect()
        {
            try
            {
                cancellationTokenSource?.Cancel();
                tcpClient?.Close();
                OnStatusChanged("Cliente desconectado.");
            }
            catch (Exception ex)
            {
                OnStatusChanged("Error al desconectar cliente: " + ex.Message);
            }
            finally
            {
                tcpClient = null;
                cancellationTokenSource?.Dispose();
                cancellationTokenSource = null;
            }
        }

        public void Dispose()
        {
            Disconnect();
        }

        private async Task ReadLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                using (NetworkStream networkStream = tcpClient.GetStream())
                using (StreamReader reader = new StreamReader(networkStream, Encoding.UTF8))
                {
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        string line = await reader.ReadLineAsync().ConfigureAwait(false);
                        if (line == null)
                        {
                            break;
                        }

                        if (EggMessageParser.TryParse(line, out EggMeasurement measurement, out string error))
                        {
                            MeasurementReceived?.Invoke(this, measurement);
                        }
                        else
                        {
                            OnStatusChanged("Mensaje TCP descartado: " + error);
                        }
                    }
                }
            }
            catch (ObjectDisposedException)
            {
            }
            catch (IOException ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    OnStatusChanged("Conexion TCP interrumpida: " + ex.Message);
                }
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    OnStatusChanged("Error del cliente TCP: " + ex.Message);
                }
            }
            finally
            {
                OnStatusChanged("Lectura TCP finalizada.");
            }
        }

        private void OnStatusChanged(string status)
        {
            StatusChanged?.Invoke(this, status);
        }
    }
}
