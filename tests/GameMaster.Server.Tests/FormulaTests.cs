using Viginti.Rules;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class FormulaTests
{
    private static readonly SheetValues Sheet = new(
        PackFile.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Packs", "vingt-faces.json"))),
        new Written(null, new Dictionary<string, int> { ["str"] = 7, ["level"] = 4 }, new Dictionary<string, GaugeState>(), new Dictionary<string, int>(), new Dictionary<string, int>()));

    [Theory]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4 - 1", 19)]
    [InlineData("-level + 10", 6)]
    [InlineData("str-mod", -2)] // a hyphen inside a name belongs to it
    [InlineData("str - level", 3)]
    [InlineData("floor(str / 2) + ceil(str / 2) + round(str / 3)", 9)]
    [InlineData("min(str, level, 9) + max(1, 2) + abs(0 - 3)", 9)]
    [InlineData("if(str > 6 and not level = 3, 1, 2)", 1)]
    [InlineData("str < 3 or level != 4", 0)]
    [InlineData("pick(2, 10, 20, 30)", 30)]
    [InlineData("pick(9, 10, 20, 30)", 30)]
    [InlineData("5 / 0", 0)]
    [InlineData("full(hp) - hp", 0)]
    public void Calculates(string formula, int value) => Assert.Equal(value, new Formula(formula).Read(Sheet));

    [Theory]
    [InlineData("2 +")]
    [InlineData("(1")]
    [InlineData("1 2")]
    [InlineData("min()")]
    [InlineData("boom(1)")]
    [InlineData("str # 2")]
    [InlineData("")]
    public void Refuses_what_it_does_not_understand(string formula) => Assert.NotNull(Problem(formula));

    [Fact]
    public void Refuses_what_would_never_end()
    {
        Assert.NotNull(Problem(new string('(', 5000) + "1" + new string(')', 5000)));
        Assert.NotNull(Problem(string.Join("+", Enumerable.Repeat("1", 5000))));
    }

    private static string? Problem(string formula) => new Formula(formula).Problem;
}
