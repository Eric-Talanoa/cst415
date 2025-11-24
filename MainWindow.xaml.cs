//*******************************************************
// MainWindow.xaml.cs
//
// Windows client for data transmitter. Connects to nameserver,
// looks up server port, and transmits data packets.
//
// Author: Eric Talanoa
//
// AI Usage: AI generated most or all of this file.
//
//*******************************************************

using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace DataTransmitterClient
{
    public partial class MainWindow : Window
    {
        private const int MAX_SERVICE_NAME_LEN = 50;
        private const int NAMESERVER_REQUEST_SIZE = 60;

        private const byte MSG_TYPE_LOOKUP_PORT = 2;
        private const byte STATUS_SUCCESS = 0;

        public MainWindow()
        {
            InitializeComponent();
        }

        //*******************************************************
        // Button click handler - starts the transfer asynchronously
        private async void StartTransfer_Click(object sender, RoutedEventArgs e)
        {
            btnStart.IsEnabled = false;
            txtStatus.Text = "Starting transfer...";

            try
            {
                await Task.Run(() => DoTransfer());
                txtStatus.Text = "Transfer complete!";
            }
            catch (Exception ex)
            {
                txtStatus.Text = $"Error: {ex.Message}";
                MessageBox.Show($"Transfer failed: {ex.Message}", "Error",
                              MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnStart.IsEnabled = true;
            }
        }

        //*******************************************************
        // Perform the actual data transfer
        private void DoTransfer()
        {
            string host = "";
            int nsPort = 0;
            string serviceName = "";
            int packetSize = 0;
            long totalBytes = 0;
            long delayMicros = 0;

            Dispatcher.Invoke(() =>
            {
                host = txtHost.Text;
                nsPort = int.Parse(txtPort.Text);
                serviceName = txtServiceName.Text;
                packetSize = int.Parse(txtPacketSize.Text);
                totalBytes = long.Parse(txtTotalBytes.Text);
                delayMicros = long.Parse(txtDelay.Text);
            });

            int serverPort = LookupService(host, nsPort, serviceName);
            if (serverPort <= 0)
            {
                throw new Exception("Failed to lookup service from nameserver");
            }

            Dispatcher.Invoke(() =>
            {
                txtServerPort.Text = serverPort.ToString();
                txtStatus.Text = $"Connected to server on port {serverPort}";
            });

            SendData(host, serverPort, packetSize, totalBytes, delayMicros);
        }

        //*******************************************************
        // Query nameserver to get the server's port
        private int LookupService(string host, int nsPort, string serviceName)
        {
            try
            {
                using (UdpClient client = new UdpClient())
                {
                    client.Connect(host, nsPort);

                    byte[] request = CreateNameserverRequest(
                        MSG_TYPE_LOOKUP_PORT, serviceName);
                    client.Send(request, request.Length);

                    IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);
                    byte[] response = client.Receive(ref remoteEP);

                    if (response.Length < 4)
                    {
                        throw new Exception("Invalid nameserver response");
                    }

                    if (response[1] != STATUS_SUCCESS)
                    {
                        throw new Exception(
                            $"Nameserver error: status {response[1]}");
                    }

                    int port = (response[2] << 8) | response[3];
                    return port;
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Nameserver lookup failed: {ex.Message}");
            }
        }

        //*******************************************************
        // Create a nameserver request packet
        private byte[] CreateNameserverRequest(byte msgType, string serviceName)
        {
            byte[] request = new byte[NAMESERVER_REQUEST_SIZE];

            request[0] = msgType;
            request[1] = STATUS_SUCCESS;
            request[2] = 0;
            request[3] = 0;
            request[4] = 0;
            request[5] = 0;
            request[6] = 0;
            request[7] = 0;

            byte[] nameBytes = Encoding.ASCII.GetBytes(serviceName);
            int copyLen = Math.Min(nameBytes.Length, MAX_SERVICE_NAME_LEN);
            Array.Copy(nameBytes, 0, request, 8, copyLen);

            return request;
        }

        //*******************************************************
        // Send data packets to the server
        private void SendData(string host, int port, int packetSize,
                            long totalBytes, long delayMicros)
        {
            try
            {
                using (TcpClient client = new TcpClient(host, port))
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] buffer = new byte[packetSize];
                    long bytesSent = 0;
                    int packetCount = 0;

                    while (bytesSent < totalBytes)
                    {
                        stream.Write(buffer, 0, packetSize);
                        bytesSent += packetSize;
                        packetCount++;

                        if (delayMicros > 0)
                        {
                            MicrosecondWait(delayMicros);
                        }

                        if (packetCount % 100 == 0)
                        {
                            Dispatcher.Invoke(() =>
                            {
                                txtStatus.Text = 
                                    $"Sent {bytesSent}/{totalBytes} bytes";
                            });
                        }
                    }

                    Dispatcher.Invoke(() =>
                    {
                        txtStatus.Text = 
                            $"Sent {packetCount} packets, {bytesSent} bytes";
                    });
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Data transfer failed: {ex.Message}");
            }
        }

        //*******************************************************
        // Busy wait for specified microseconds
        private void MicrosecondWait(long usecs)
        {
            if (usecs <= 0) return;

            Stopwatch timer = Stopwatch.StartNew();
            long numMicros = 1000000 * timer.ElapsedTicks / 
                           Stopwatch.Frequency;

            while (numMicros < usecs)
            {
                numMicros = 1000000 * timer.ElapsedTicks / 
                          Stopwatch.Frequency;
            }
        }
    }
}
