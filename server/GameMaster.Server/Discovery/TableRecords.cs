using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace GameMaster.Server.Discovery;

/// <summary>What the table says of itself by multicast DNS (RFC 6762 and 6763), without the network.</summary>
/// <param name="machine">Name of this computer, which tells two tables apart.</param>
public sealed class TableRecords(string machine, int port)
{
    private const ushort Pointer = 12, Address = 1, Text = 16, Server = 33, Any = 255;
    private const ushort Internet = 1, Unique = 0x8001;

    private static readonly string[] Service = ["_viginti", "_tcp", "local"];
    /// <summary>Asked by those who list everything there is.</summary>
    private static readonly string[] Catalogue = ["_services", "_dns-sd", "_udp", "local"];

    private readonly string[] _table = [Label(machine), .. Service];
    // Not the name of the computer alone: Avahi may already answer for that one.
    private readonly string[] _host = [Label(machine) + "-viginti", "local"];

    /// <summary>The answer to a message received, or null when it does not ask for the table.</summary>
    /// <param name="direct">
    /// The question does not come from the usual port: the answer goes straight back, in the plain DNS that its sender knows.
    /// </param>
    public byte[]? Answer(ReadOnlySpan<byte> message, IPAddress local, bool direct)
    {
        if (message.Length < 12 || (message[2] & 0x80) != 0)
            return null;
        int questions = BinaryPrimitives.ReadUInt16BigEndian(message[4..]);
        int place = 12;
        bool asked = false;
        for (int question = 0; question < questions; question++)
        {
            if (ReadName(message, ref place) is not { } name || place + 4 > message.Length)
                return null;
            asked |= IsOurs(name, BinaryPrimitives.ReadUInt16BigEndian(message[place..]));
            place += 4;
        }
        if (!asked)
            return null;
        return direct ? Write(local, 10, message[..place]) : Write(local, null, default);
    }

    /// <summary>Said to everyone when the table arrives.</summary>
    public byte[] Hello(IPAddress local) => Write(local, null, default);

    /// <summary>Said when it leaves, so that nobody keeps looking for it there.</summary>
    public byte[] Goodbye(IPAddress local) => Write(local, 0, default);

    private bool IsOurs(string[] name, ushort type)
    {
        bool Is(string[] ours, params ushort[] types) =>
            (type == Any || types.Contains(type)) && name.SequenceEqual(ours, StringComparer.OrdinalIgnoreCase);
        return Is(Service, Pointer) || Is(Catalogue, Pointer) || Is(_table, Server, Text) || Is(_host, Address);
    }

    /// <param name="seconds">How long it may be remembered, or null for the usual times.</param>
    /// <param name="request">Header and questions to repeat, empty for an answer to everyone.</param>
    private byte[] Write(IPAddress local, uint? seconds, ReadOnlySpan<byte> request)
    {
        bool direct = request.Length > 0;
        ushort unique = direct ? Internet : Unique;
        List<byte> message = direct ? [.. request] : [.. new byte[12]];
        message[2] = 0x84; // An answer, from the one who knows.
        message[3] = 0;
        message[6] = 0;
        message[7] = 5;
        for (int index = 8; index < 12; index++)
            message[index] = 0;

        Record(message, Service, Pointer, Internet, seconds ?? 4500, Name(_table));
        Record(message, Catalogue, Pointer, Internet, seconds ?? 4500, Name(Service));
        Record(message, _table, Server, unique, seconds ?? 120, [0, 0, 0, 0, (byte)(port >> 8), (byte)port, .. Name(_host)]);
        Record(message, _table, Text, unique, seconds ?? 4500, [0]);
        Record(message, _host, Address, unique, seconds ?? 120, local.GetAddressBytes());
        return [.. message];
    }

    private static void Record(List<byte> message, string[] name, ushort type, ushort kind, uint seconds, byte[] data)
    {
        message.AddRange(Name(name));
        Span<byte> middle = stackalloc byte[10];
        BinaryPrimitives.WriteUInt16BigEndian(middle, type);
        BinaryPrimitives.WriteUInt16BigEndian(middle[2..], kind);
        BinaryPrimitives.WriteUInt32BigEndian(middle[4..], seconds);
        BinaryPrimitives.WriteUInt16BigEndian(middle[8..], (ushort)data.Length);
        message.AddRange(middle);
        message.AddRange(data);
    }

    private static byte[] Name(string[] labels) =>
        [.. labels.SelectMany(label => Encoding.ASCII.GetBytes(label).Prepend((byte)label.Length)), 0];

    /// <summary>A part of a name holds 63 characters at most.</summary>
    private static string Label(string text)
    {
        string kept = new([.. text.Where(c => char.IsAsciiLetterOrDigit(c) || c == '-').Take(50)]);
        return kept.Length > 0 ? kept : "table";
    }

    /// <summary>A name may end with the place of another one, already in the message. Null when it makes no sense.</summary>
    private static string[]? ReadName(ReadOnlySpan<byte> message, ref int place)
    {
        List<string> labels = [];
        int reading = place;
        bool elsewhere = false;
        for (int step = 0; step < 64 && reading < message.Length; step++)
        {
            int length = message[reading];
            if (length == 0)
            {
                if (!elsewhere)
                    place = reading + 1;
                return [.. labels];
            }
            if (length >= 0xC0)
            {
                if (reading + 1 >= message.Length)
                    return null;
                if (!elsewhere)
                    place = reading + 2;
                elsewhere = true;
                reading = ((length & 0x3F) << 8) | message[reading + 1];
                continue;
            }
            if (length > 63 || reading + 1 + length > message.Length)
                return null;
            labels.Add(Encoding.UTF8.GetString(message.Slice(reading + 1, length)));
            reading += 1 + length;
        }
        return null;
    }
}
