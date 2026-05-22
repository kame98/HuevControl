using System;
using System.IO.Ports;
using HuevControl.Models;

namespace HuevControl.Services
{
    public sealed class SerialCommunication : IDisposable
    {
        private readonly object syncRoot = new object();
        private SerialPort serialPort;

        public event EventHandler<EggMeasurement> MeasurementReceived;

        public event EventHandler<string> StatusChanged;

        public event EventHandler<string> InvalidMessageReceived;

        public bool IsOpen
        {
            get
            {
                lock (syncRoot)
                {
                    return serialPort != null && serialPort.IsOpen;
                }
            }
        }

        public static string[] GetAvailablePorts()
        {
            return SerialPort.GetPortNames();
        }

        public void Open(string portName, int baudRate)
        {
            if (string.IsNullOrWhiteSpace(portName))
            {
                throw new ArgumentException("Debe seleccionar un puerto serial.", nameof(portName));
            }

            Close();

            SerialPort port = new SerialPort(portName, baudRate)
            {
                NewLine = "\n",
                ReadTimeout = 1000,
                WriteTimeout = 1000,
                DtrEnable = true,
                RtsEnable = true
            };

            port.DataReceived += SerialPortOnDataReceived;
            port.ErrorReceived += SerialPortOnErrorReceived;

            lock (syncRoot)
            {
                serialPort = port;
                serialPort.Open();
            }

            OnStatusChanged("Serial conectado en " + portName + " a " + baudRate + " baudios.");
        }

        public void Close()
        {
            SerialPort portToClose = null;

            lock (syncRoot)
            {
                if (serialPort != null)
                {
                    portToClose = serialPort;
                    serialPort = null;
                }
            }

            if (portToClose == null)
            {
                return;
            }

            try
            {
                portToClose.DataReceived -= SerialPortOnDataReceived;
                portToClose.ErrorReceived -= SerialPortOnErrorReceived;

                if (portToClose.IsOpen)
                {
                    portToClose.Close();
                }

                portToClose.Dispose();
                OnStatusChanged("Serial desconectado.");
            }
            catch (Exception ex)
            {
                OnStatusChanged("Error al cerrar serial: " + ex.Message);
            }
        }

        public void Dispose()
        {
            Close();
        }

        private void SerialPortOnDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            SerialPort currentPort = sender as SerialPort;
            if (currentPort == null)
            {
                return;
            }

            try
            {
                while (currentPort.IsOpen && currentPort.BytesToRead > 0)
                {
                    string line = currentPort.ReadLine();
                    ProcessLine(line);
                }
            }
            catch (TimeoutException)
            {
                OnStatusChanged("Tiempo de lectura serial agotado.");
            }
            catch (InvalidOperationException ex)
            {
                OnStatusChanged("Serial no disponible: " + ex.Message);
            }
            catch (Exception ex)
            {
                OnStatusChanged("Error de lectura serial: " + ex.Message);
            }
        }

        private void SerialPortOnErrorReceived(object sender, SerialErrorReceivedEventArgs e)
        {
            OnStatusChanged("Error serial: " + e.EventType);
        }

        private void ProcessLine(string line)
        {
            if (EggMessageParser.TryParse(line, out EggMeasurement measurement, out string error))
            {
                MeasurementReceived?.Invoke(this, measurement);
            }
            else
            {
                InvalidMessageReceived?.Invoke(this, error + " Entrada: " + line);
            }
        }

        private void OnStatusChanged(string status)
        {
            StatusChanged?.Invoke(this, status);
        }
    }
}
