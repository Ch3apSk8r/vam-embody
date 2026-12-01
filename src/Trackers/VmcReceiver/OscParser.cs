using System;
using System.Collections.Generic;
using System.Text;

    // Minimal OSC 1.0 parser: messages, bundles (recursive), int32/float32/string.
    public static class OscParser
    {
        public static OscPacket Parse(byte[] data, int offset, int length)
        {
            var reader = new Reader(data, offset, length);
            return ParsePacket(reader);
        }

        private static OscPacket ParsePacket(Reader r)
        {
            var packet = new OscPacket();
            byte first = r.Peek();
            if (first == (byte)'#')
            {
                // Bundle: "#bundle" + timetag + elements
                string magic = r.ReadString();
                if (magic != "#bundle") throw new FormatException("Unknown packet magic: " + magic);
                r.Skip(8); // timetag
                while (r.Remaining > 0)
                {
                    int size = r.ReadInt32();
                    if (size < 0 || size > r.Remaining) throw new FormatException("Bad bundle element size " + size);
                    var sub = new Reader(r.Data, r.Pos, size);
                    var element = ParsePacket(sub);
                    foreach (var m in element.Messages) packet.Messages.Add(m);
                    r.Skip(size);
                }
            }
            else
            {
                packet.Messages.Add(ParseMessage(r));
            }
            return packet;
        }

        private static OscMessage ParseMessage(Reader r)
        {
            string address = r.ReadString();
            if (!address.StartsWith("/")) throw new FormatException("Bad address: " + address);

            // Type tag string; may be missing/omitted.
            string tags = "";
            if (r.Remaining > 0 && r.Peek() == (byte)',')
            {
                tags = r.ReadString();
            }

            var msg = new OscMessage { Address = address };
            if (tags.Length > 1)
            {
                for (int i = 1; i < tags.Length; i++)
                {
                    char t = tags[i];
                    switch (t)
                    {
                        case 'i': msg.Args.Add(new OscInt(r.ReadInt32())); break;
                        case 'f': msg.Args.Add(new OscFloat(r.ReadFloat32())); break;
                        case 's':
                        case 'S': msg.Args.Add(new OscString(r.ReadString())); break;
                        case 'T':
                        case 'F':
                        case 'N':
                        case 'I': break; // no bytes
                        case 'b':
                            ReadBlob(r); // discard
                            break;
                        default:
                            // Unknown type: spec says discard message.
                            throw new FormatException("Unsupported OSC type tag: " + t);
                    }
                }
            }
            return msg;
        }

        private static void ReadBlob(Reader r)
        {
            int size = r.ReadInt32();
            r.Skip(size);
        }

        private sealed class Reader
        {
            public readonly byte[] Data;
            public int Pos;
            public readonly int End;

            public Reader(byte[] data, int pos, int length)
            {
                Data = data;
                Pos = pos;
                End = pos + length;
            }

            public int Remaining { get { return End - Pos; } }

            public byte Peek()
            {
                if (Pos >= End) throw new FormatException("Unexpected end of packet");
                return Data[Pos];
            }

            public int ReadInt32()
            {
                if (Pos + 4 > End) throw new FormatException("Unexpected end of packet");
                int v = (Data[Pos] << 24) | (Data[Pos + 1] << 16) | (Data[Pos + 2] << 8) | Data[Pos + 3];
                Pos += 4;
                return v;
            }

            public float ReadFloat32()
            {
                if (Pos + 4 > End) throw new FormatException("Unexpected end of packet");
                // OSC floats are big-endian; BitConverter is little-endian, so reverse the bytes.
                var buf = new byte[4];
                buf[0] = Data[Pos + 3];
                buf[1] = Data[Pos + 2];
                buf[2] = Data[Pos + 1];
                buf[3] = Data[Pos];
                Pos += 4;
                return BitConverter.ToSingle(buf, 0);
            }

            public void Skip(int n)
            {
                if (Pos + n > End) throw new FormatException("Unexpected end of packet");
                Pos += n;
            }

            public string ReadString()
            {
                int start = Pos;
                while (Pos < End && Data[Pos] != 0) Pos++;
                if (Pos >= End) throw new FormatException("Unterminated string");
                string s = Encoding.UTF8.GetString(Data, start, Pos - start);
                // Skip null + padding to 4-byte boundary
                Pos++;
                int pad = (4 - (Pos % 4)) % 4;
                // Pos already past string; ensure 4-byte alignment relative to packet start
                // (packet contents are 4-byte aligned at Pos relative to Data base)
                Pos += pad;
                return s;
            }
        }
    }
