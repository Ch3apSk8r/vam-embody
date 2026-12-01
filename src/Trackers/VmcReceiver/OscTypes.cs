using System;
using System.Collections.Generic;

// OSC data types (OSC-string, int32, float32).
public abstract class OscValue { }

public sealed class OscString : OscValue
{
    public readonly string Value;
    public OscString(string v) { Value = v ?? ""; }
    public override string ToString() { return Value; }
}

public sealed class OscInt : OscValue
{
    public readonly int Value;
    public OscInt(int v) { Value = v; }
    public override string ToString() { return Value.ToString(); }
}

public sealed class OscFloat : OscValue
{
    public readonly float Value;
    public OscFloat(float v) { Value = v; }
    public override string ToString() { return Value.ToString(System.Globalization.CultureInfo.InvariantCulture); }
}

public sealed class OscMessage
{
    public string Address;
    public readonly List<OscValue> Args = new List<OscValue>();

    public override string ToString()
    {
        return "/" + Address + " (" + Args.Count + " args)";
    }
}

public sealed class OscPacket
{
    public readonly List<OscMessage> Messages = new List<OscMessage>();
}


