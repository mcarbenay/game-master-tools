using System.Net;
using System.Text;
using GameMaster.Server.Discovery;
using Xunit;

namespace GameMaster.Server.Tests;

public class DiscoveryTests
{
    private static readonly IPAddress Here = IPAddress.Parse("192.168.1.20");
    private readonly TableRecords _records = new("game-master", 5080);

    [Theory]
    [InlineData("_viginti._tcp.local", 12)]
    [InlineData("_VIGINTI._tcp.local", 255)]
    [InlineData("_services._dns-sd._udp.local", 12)]
    [InlineData("game-master._viginti._tcp.local", 33)]
    [InlineData("game-master-viginti.local", 1)]
    public void Answers_whoever_looks_for_the_table(string name, int type)
    {
        byte[] answer = _records.Answer(Question(name, type), Here, direct: false)!;

        Assert.Equal(new byte[] { 0, 0, 0x84, 0, 0, 0, 0, 5 }, answer[..8]);
        // Port 5080, then the address as the last thing said.
        byte[] server = [0x13, 0xD8, .. Name("game-master-viginti.local")];
        Assert.True(answer.AsSpan().IndexOf(server) > 0);
        Assert.Equal(Here.GetAddressBytes(), answer[^4..]);
    }

    [Theory]
    [InlineData("_wled._tcp.local", 12)]
    [InlineData("_viginti._tcp.local", 1)]
    [InlineData("game-master.local", 1)]
    public void Leaves_the_other_questions_to_others(string name, int type) =>
        Assert.Null(_records.Answer(Question(name, type), Here, direct: false));

    [Fact]
    public void Finds_its_question_among_others_even_shortened()
    {
        byte[] two = [.. Question("_wled._tcp.local", 12), 8, .. "_viginti"u8, 0xC0, 12 + 6, 0, 12, 0, 1];
        two[5] = 2;

        Assert.NotNull(_records.Answer(two, Here, direct: false));
    }

    [Fact]
    public void Repeats_the_question_to_who_asks_from_another_port()
    {
        byte[] question = Question("_viginti._tcp.local", 12);
        question[0] = 0xAB;

        byte[] answer = _records.Answer(question, Here, direct: true)!;

        Assert.Equal(0xAB, answer[0]);
        Assert.Equal(1, answer[5]);
        Assert.Equal(question[12..], answer[12..question.Length]);
    }

    [Fact]
    public void Survives_what_makes_no_sense()
    {
        byte[] question = Question("_viginti._tcp.local", 12);
        for (int length = 0; length < question.Length; length++)
            Assert.Null(_records.Answer(question.AsSpan(0, length), Here, direct: false));
        // A name that points to itself.
        Assert.Null(_records.Answer([0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0xC0, 12, 0, 12, 0, 1], Here, direct: false));
        // The answer of another table is not a question.
        Assert.Null(_records.Answer(_records.Hello(Here), Here, direct: false));
    }

    private static byte[] Question(string name, int type) =>
        [0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. Name(name), 0, (byte)type, 0, 1];

    private static byte[] Name(string name) =>
        [.. name.Split('.').SelectMany(label => Encoding.ASCII.GetBytes(label).Prepend((byte)label.Length)), 0];
}
