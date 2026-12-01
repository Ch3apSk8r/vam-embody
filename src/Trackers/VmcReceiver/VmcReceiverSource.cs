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
        private readonly System.Collections.Generic.Dictionary<string, Transform> _boneMirrors = new System.Collections.Generic.Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);

        public VmcState State => _handler.State;
        public Transform RootTransform { get; private set; }

        public void RegisterBoneMirror(string boneName, Transform mirror)
        {
            _boneMirrors[boneName] = mirror;
        }

        public void UnregisterBoneMirror(string boneName)
        {
            _boneMirrors.Remove(boneName);
        }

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

        // Called every frame; applies the latest VMC root pose to the mirror Transform and every registered bone mirror.
        public void Update()
        {
            var s = _handler.State;
            if (s.MessageCount == 0) return;

            if (RootTransform != null)
            {
                var r = s.Root;
                RootTransform.SetPositionAndRotation(
                    new Vector3(r.X, r.Y, r.Z),
                    new Quaternion(r.Qx, r.Qy, r.Qz, r.Qw));
            }

            foreach (var kvp in _boneMirrors)
            {
                Pose p;
                if (kvp.Value == null) continue;
                if (!s.Bones.TryGetValue(kvp.Key, out p) || p == null) continue;
                kvp.Value.SetPositionAndRotation(
                    new Vector3(p.X, p.Y, p.Z),
                    new Quaternion(p.Qx, p.Qy, p.Qz, p.Qw));
            }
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
