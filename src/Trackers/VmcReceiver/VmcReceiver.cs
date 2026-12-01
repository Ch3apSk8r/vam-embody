using System;
using System.Collections.Generic;

    public sealed class Pose
    {
        public float X, Y, Z, Qx, Qy, Qz, Qw, Sx, Sy, Sz, Ox, Oy, Oz;
        public bool HasFull = false; // v2.1+ extras present
        public override string ToString()
        {
            return string.Format("pos({0:0.###},{1:0.###},{2:0.###}) rot({3:0.###},{4:0.###},{5:0.###},{6:0.###})",
                X, Y, Z, Qx, Qy, Qz, Qw);
        }
    }

    public sealed class VmcState
    {
        public Pose Root = new Pose();
        public readonly Dictionary<string, Pose> Bones = new Dictionary<string, Pose>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, float> Blends = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Pose Camera = new Pose();
        public float CameraFov = -1f;
        public bool BlendApplySeen;
        public int MessageCount;
        public DateTime LastMessageTime = DateTime.MinValue;
    }

    public sealed class VmcHandler
    {
        public readonly VmcState State = new VmcState();

        public void Handle(OscMessage msg)
        {
            State.MessageCount++;
            State.LastMessageTime = DateTime.UtcNow;
            string addr = msg.Address;

            if (addr == "/VMC/Ext/Root/Pos" || addr == "/VMC/Ext/Root/Pos ")
            {
                HandleRoot(msg);
            }
            else if (addr == "/VMC/Ext/Bone/Pos")
            {
                HandleBone(msg);
            }
            else if (addr == "/VMC/Ext/Blend/Val")
            {
                HandleBlend(msg);
            }
            else if (addr == "/VMC/Ext/Blend/Apply")
            {
                State.BlendApplySeen = true;
            }
            else if (addr == "/VMC/Ext/Cam")
            {
                HandleCamera(msg);
            }
            else if (addr == "/VMC/Ext/OK")
            {
                // loaded/calibration/status - ignored for prototype
            }
            else if (addr == "/VMC/Ext/T")
            {
                // relative time - ignored
            }
            // Unknown addresses are ignored per spec.
        }

        private static string Str(OscValue v) { var s = v as OscString; return s != null ? s.Value : ""; }
        private static float F(OscValue v) { var f = v as OscFloat; if (f != null) return f.Value; var i = v as OscInt; return i != null ? i.Value : 0f; }

        private void HandleRoot(OscMessage msg)
        {
            if (msg.Args.Count < 8) return;
            var p = State.Root;
            p.X = F(msg.Args[1]); p.Y = F(msg.Args[2]); p.Z = F(msg.Args[3]);
            p.Qx = F(msg.Args[4]); p.Qy = F(msg.Args[5]); p.Qz = F(msg.Args[6]); p.Qw = F(msg.Args[7]);
            p.HasFull = false;
            if (msg.Args.Count >= 17)
            {
                p.Sx = F(msg.Args[8]); p.Sy = F(msg.Args[9]); p.Sz = F(msg.Args[10]);
                p.Ox = F(msg.Args[11]); p.Oy = F(msg.Args[12]); p.Oz = F(msg.Args[13]);
                p.HasFull = true;
            }
        }

        private void HandleBone(OscMessage msg)
        {
            if (msg.Args.Count < 8) return;
            string name = Str(msg.Args[0]);
            var p = new Pose
            {
                X = F(msg.Args[1]), Y = F(msg.Args[2]), Z = F(msg.Args[3]),
                Qx = F(msg.Args[4]), Qy = F(msg.Args[5]), Qz = F(msg.Args[6]), Qw = F(msg.Args[7])
            };
            State.Bones[name] = p;
        }

        private void HandleBlend(OscMessage msg)
        {
            if (msg.Args.Count < 2) return;
            string name = Str(msg.Args[0]);
            State.Blends[name] = F(msg.Args[1]);
        }

        private void HandleCamera(OscMessage msg)
        {
            if (msg.Args.Count < 9) return;
            var p = State.Camera;
            p.X = F(msg.Args[1]); p.Y = F(msg.Args[2]); p.Z = F(msg.Args[3]);
            p.Qx = F(msg.Args[4]); p.Qy = F(msg.Args[5]); p.Qz = F(msg.Args[6]); p.Qw = F(msg.Args[7]);
            State.CameraFov = F(msg.Args[8]);
        }
    }
