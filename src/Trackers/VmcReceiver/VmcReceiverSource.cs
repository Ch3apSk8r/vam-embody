using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

    // Runtime wrapper that owns the UDP listener and mirrors VMC root pose into a Unity Transform.
    public sealed class VmcReceiverSource
    {
        public const int DefaultPort = 39539;

        private readonly VmcHandler _handler = new VmcHandler();
        private UdpClient _client;
        private Thread _thread;
        private bool _running;

        public VmcState State => _handler.State;
        public Transform RootTransform { get; private set; }

        public void Start(int port, Transform rootTransform, Action<Exception> onError)
        {
            if (_running) return;
            RootTransform = rootTransform;
            _running = true;
            _client = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _client.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            catch (Exception ex)
            {
                _running = false;
                try { _client?.Close(); } catch { }
                _client = null;
                onError?.Invoke(ex);
                return;
            }
            _thread = new Thread(Run) { IsBackground = true, Name = "VMC-Receiver" };
            _thread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _client?.Close(); } catch { }
            _client = null;
            if (_thread != null && _thread.IsAlive)
            {
                try { _thread.Join(250); } catch { }
            }
            _thread = null;
        }

        // Applies the latest VMC bone pose to the given mirror Transform.
        public void UpdateBone(string boneName, Transform mirror)
        {
            if (mirror == null) return;
            var s = _handler.State;
            if (s.MessageCount == 0) return;
            Pose p;
            if (!s.Bones.TryGetValue(boneName, out p) || p == null) return;
            mirror.SetPositionAndRotation(
                new Vector3(p.X, p.Y, p.Z),
                new Quaternion(p.Qx, p.Qy, p.Qz, p.Qw));
        }

        // Called every frame; applies the latest VMC root pose to the mirror Transform.
        public void Update()
        {
            if (RootTransform == null) return;
            var s = _handler.State;
            if (s.MessageCount == 0) return;
            var p = s.Root;
            RootTransform.SetPositionAndRotation(
                new Vector3(p.X, p.Y, p.Z),
                new Quaternion(p.Qx, p.Qy, p.Qz, p.Qw));
        }

        private void Run()
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                byte[] buffer;
                try
                {
                    buffer = _client.Receive(ref remote);
                }
                catch (Exception)
                {
                    if (!_running) break;
                    Thread.Sleep(50);
                    remote = new IPEndPoint(IPAddress.Any, 0);
                    continue;
                }

                try
                {
                    var packet = OscParser.Parse(buffer, 0, buffer.Length);
                    foreach (var msg in packet.Messages)
                        _handler.Handle(msg);
                }
                catch (Exception)
                {
                    // Ignore malformed packets
                }

                remote = new IPEndPoint(IPAddress.Any, 0);
            }
        }
    }
