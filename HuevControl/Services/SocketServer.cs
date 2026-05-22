using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HuevControl.Models;

namespace HuevControl.Services
{
    public sealed class SocketServer : IDisposable
    {
        private readonly object clientsLock = new object();
        private readonly List<TcpClient> clients = new List<TcpClient>();
        private TcpListener listener;
        private CancellationTokenSource cancellationTokenSource;

        public event EventHandler<string> StatusChanged;

        public bool IsRunning { get; private set; }

        public void Start(int port)
        {
            if (IsRunning)
            {
                return;
            }

            cancellationTokenSource = new CancellationTokenSource();
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            IsRunning = true;

            OnStatusChanged("Servidor TCP escuchando en puerto " + port + ".");
            Task.Run(() => AcceptClientsAsync(cancellationTokenSource.Token));
        }

        public void Stop()
        {
            if (!IsRunning)
            {
                return;
            }

            IsRunning = false;

            try
            {
                cancellationTokenSource?.Cancel();
                listener?.Stop();

                lock (clientsLock)
                {
                    foreach (TcpClient client in clients)
                    {
                        client.Close();
                    }

                    clients.Clear();
                }

                OnStatusChanged("Servidor TCP detenido.");
            }
            catch (Exception ex)
            {
                OnStatusChanged("Error al detener servidor: " + ex.Message);
            }
        }

        public void Broadcast(EggMeasurement measurement)
        {
            if (measurement == null || !IsRunning)
            {
                return;
            }

            byte[] payload = Encoding.UTF8.GetBytes(measurement.ToWireMessage() + Environment.NewLine);
            List<TcpClient> disconnectedClients = new List<TcpClient>();

            lock (clientsLock)
            {
                foreach (TcpClient client in clients)
                {
                    try
                    {
                        if (!client.Connected)
                        {
                            disconnectedClients.Add(client);
                            continue;
                        }

                        NetworkStream stream = client.GetStream();
                        stream.Write(payload, 0, payload.Length);
                        stream.Flush();
                    }
                    catch (IOException)
                    {
                        disconnectedClients.Add(client);
                    }
                    catch (SocketException)
                    {
                        disconnectedClients.Add(client);
                    }
                    catch (ObjectDisposedException)
                    {
                        disconnectedClients.Add(client);
                    }
                }

                foreach (TcpClient client in disconnectedClients)
                {
                    clients.Remove(client);
                    client.Close();
                }
            }

            if (disconnectedClients.Count > 0)
            {
                OnStatusChanged("Clientes desconectados removidos: " + disconnectedClients.Count + ".");
            }
        }

        public void Dispose()
        {
            Stop();
            cancellationTokenSource?.Dispose();
        }

        private async Task AcceptClientsAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    client.NoDelay = true;

                    lock (clientsLock)
                    {
                        clients.Add(client);
                    }

                    OnStatusChanged("Cliente conectado. Total: " + GetClientCount() + ".");
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        OnStatusChanged("Error aceptando cliente TCP.");
                    }
                }
                catch (Exception ex)
                {
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        OnStatusChanged("Error del servidor TCP: " + ex.Message);
                    }
                }
            }
        }

        private int GetClientCount()
        {
            lock (clientsLock)
            {
                return clients.Count;
            }
        }

        private void OnStatusChanged(string status)
        {
            StatusChanged?.Invoke(this, status);
        }
    }
}
