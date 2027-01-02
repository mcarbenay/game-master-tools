using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Viginti.Rules;

/// <summary>What a formula may ask about.</summary>
public interface IScope
{
    decimal Value(string name);

    /// <summary>How many points, boxes or levels a gauge can hold.</summary>
    int Full(string gauge);

    /// <summary>Whether a box was just ticked, and still counts.</summary>
    bool Fresh(string gauge);

    /// <summary>How many dice show a face that fits.</summary>
    /// <param name="firstOnly">Leaves out the dice that others called for.</param>
    int Count(string dice, string comparison, decimal than, bool firstOnly);

    /// <summary>What each die is worth, in order.</summary>
    IReadOnlyList<int> Dice(string dice);

    /// <summary>How many were thrown, without those that others called for.</summary>
    int Size(string dice);
}

/// <summary>
/// A small calculation written in a pack, such as <c>(con + siz) / 10</c>. It reads numbers and gives one: it cannot
/// change anything, nor run for long. Something true is worth 1, something false 0.
/// </summary>
[JsonConverter(typeof(FormulaConverter))]
public sealed partial class Formula : IEquatable<Formula>
{
    public const int MaxLength = 1000;
    private const int MaxDepth = 50;
    private const decimal Most = 1_000_000_000;

    private readonly Node? _root;

    public Formula(string text)
    {
        Text = text;
        try
        {
            _root = new Parser(text).Read();
        }
        catch (FormatException mistake)
        {
            Problem = mistake.Message;
        }
    }

    public string Text { get; }

    /// <summary>Why it cannot be read, or null.</summary>
    public string? Problem { get; }

    /// <summary>Its value when it is a simple number, otherwise null.</summary>
    public int? Number => _root is Literal { Value: var value } && value == decimal.Truncate(value) ? (int)value : null;

    public static implicit operator Formula(int number) => new(number.ToString(CultureInfo.InvariantCulture));
    public static implicit operator Formula(string text) => new(text);

    public decimal Exactly(IScope scope) => (_root ?? throw new InvalidOperationException(Problem)).Read(scope);

    /// <summary>Rounded down.</summary>
    public int Read(IScope scope) => (int)decimal.Floor(Exactly(scope));

    public bool Holds(IScope scope) => Exactly(scope) != 0;

    /// <summary>Everything that it asks about, to check it beforehand.</summary>
    public IEnumerable<Mention> Mentions => _root?.Mentions ?? [];

    public bool Equals(Formula? other) => other?.Text == Text;
    public override bool Equals(object? other) => Equals(other as Formula);
    public override int GetHashCode() => Text.GetHashCode();
    public override string ToString() => Text;

    /// <param name="Kind">What the name must be.</param>
    /// <param name="Whole">Whether each die must be known, and not only how many of them fit.</param>
    public sealed record Mention(string Name, MentionKind Kind, bool Whole = false);

    public enum MentionKind
    {
        Value,
        Gauge,
        Dice,
    }

    public static bool Compare(decimal left, string comparison, decimal right) => comparison switch
    {
        "=" => left == right,
        "!=" => left != right,
        "<" => left < right,
        "<=" => left <= right,
        ">" => left > right,
        _ => left >= right,
    };

    private abstract record Node
    {
        public abstract decimal Read(IScope scope);
        public virtual IEnumerable<Mention> Mentions => [];
        protected static decimal Keep(decimal value) => Math.Clamp(value, -Most, Most);
    }

    private sealed record Literal(decimal Value) : Node
    {
        public override decimal Read(IScope scope) => Value;
    }

    private sealed record Name(string Id) : Node
    {
        public override decimal Read(IScope scope) => Keep(scope.Value(Id));
        public override IEnumerable<Mention> Mentions => [new(Id, MentionKind.Value)];
    }

    private sealed record Operation(string Operator, Node Left, Node Right) : Node
    {
        public override decimal Read(IScope scope)
        {
            decimal left = Left.Read(scope);
            // The second part is left alone when the first one is enough.
            if (Operator == "and")
                return left != 0 && Right.Read(scope) != 0 ? 1 : 0;
            if (Operator == "or")
                return left != 0 || Right.Read(scope) != 0 ? 1 : 0;
            decimal right = Right.Read(scope);
            return Operator switch
            {
                "+" => Keep(left + right),
                "-" => Keep(left - right),
                "*" => Keep(left * right),
                "/" => right == 0 ? 0 : Keep(Divide(left, right)),
                _ => Compare(left, Operator, right) ? 1 : 0,
            };
        }

        public override IEnumerable<Mention> Mentions => Left.Mentions.Concat(Right.Mentions);

        private static decimal Divide(decimal left, decimal right) =>
            Math.Abs(right) < 0.000_000_001m ? Math.Sign(left) * Math.Sign(right) * Most : left / right;
    }

    private sealed record Call(string Function, IReadOnlyList<Node> Values) : Node
    {
        public static readonly Dictionary<string, (int Least, int Most)> Known = new()
        {
            ["min"] = (1, 20), ["max"] = (1, 20), ["abs"] = (1, 1), ["floor"] = (1, 1), ["ceil"] = (1, 1), ["round"] = (1, 1),
            ["not"] = (1, 1), ["if"] = (3, 3), ["pick"] = (2, 50),
        };

        public override decimal Read(IScope scope)
        {
            decimal first = Values[0].Read(scope);
            return Function switch
            {
                "min" => Values.Min(value => value.Read(scope)),
                "max" => Values.Max(value => value.Read(scope)),
                "abs" => Math.Abs(first),
                "floor" => decimal.Floor(first),
                "ceil" => decimal.Ceiling(first),
                "round" => decimal.Floor(first + 0.5m),
                "not" => first == 0 ? 1 : 0,
                "if" => Values[first != 0 ? 1 : 2].Read(scope),
                _ => Values[(int)Math.Clamp(decimal.Floor(first) + 1, 1, Values.Count - 1)].Read(scope),
            };
        }

        public override IEnumerable<Mention> Mentions => Values.SelectMany(value => value.Mentions);
    }

    private sealed record GaugeCall(string Function, string Gauge) : Node
    {
        public static readonly string[] Known = ["full", "fresh"];
        public override decimal Read(IScope scope) => Function == "full" ? scope.Full(Gauge) : scope.Fresh(Gauge) ? 1 : 0;
        public override IEnumerable<Mention> Mentions => [new(Gauge, MentionKind.Gauge)];
    }

    private sealed record CountCall(string Dice, string Comparison, Node Than, bool FirstOnly) : Node
    {
        public override decimal Read(IScope scope) => scope.Count(Dice, Comparison, Than.Read(scope), FirstOnly);
        public override IEnumerable<Mention> Mentions => Than.Mentions.Append(new(Dice, MentionKind.Dice));
    }

    private sealed record DiceCall(string Function, string Dice, Node? Kept) : Node
    {
        public static readonly string[] Known = ["sum", "highest", "lowest", "size"];

        public override decimal Read(IScope scope)
        {
            if (Function == "size")
                return scope.Size(Dice);
            IReadOnlyList<int> faces = scope.Dice(Dice);
            if (Function == "sum")
                return Keep(faces.Sum(face => (decimal)face));
            int kept = Kept is null ? 1 : (int)decimal.Floor(Kept.Read(scope));
            return Keep((Function == "highest" ? faces.OrderDescending() : faces.Order()).Take(kept).Sum(face => (decimal)face));
        }

        public override IEnumerable<Mention> Mentions => (Kept?.Mentions ?? []).Append(new(Dice, MentionKind.Dice, Whole: Function != "size"));
    }

    /// <summary>From the loosest to the tightest: or, and, comparisons, + and -, * and /.</summary>
    private sealed partial class Parser
    {
        private static readonly string[] Comparisons = ["=", "!=", "<", "<=", ">", ">="];
        private static readonly string[] Words = ["and", "or", "not"];

        private readonly List<string> _tokens = [];
        private int _next;
        private int _depth;

        public Parser(string text)
        {
            if (text.Length > MaxLength)
                throw new FormatException(Texts.Say($"la formule est trop longue"));
            int end = 0;
            foreach (Match match in Token().Matches(text))
            {
                if (text[end..match.Index].Trim().Length > 0)
                    break;
                _tokens.Add(match.Value);
                end = match.Index + match.Length;
            }
            if (text[end..].Trim() is { Length: > 0 } rest)
                throw new FormatException(Texts.Say($"« {rest[0].ToString()} » n’a pas de sens dans une formule"));
        }

        private string? Peek => _next < _tokens.Count ? _tokens[_next] : null;

        public Node Read()
        {
            Node node = Or();
            return Peek is { } extra ? throw Unexpected(extra) : node;
        }

        private Node Or() => Chain(And, "or");
        private Node And() => Chain(Comparison, "and");
        private Node Sum() => Chain(Product, "+", "-");
        private Node Product() => Chain(Sign, "*", "/");

        private Node Comparison()
        {
            Node left = Sum();
            return Peek is { } sign && Comparisons.Contains(sign) ? new Operation(Take(), left, Sum()) : left;
        }

        private Node Chain(Func<Node> part, params string[] operators)
        {
            Node left = part();
            while (Peek is { } sign && operators.Contains(sign))
                left = new Operation(Take(), left, part());
            return left;
        }

        private Node Sign()
        {
            if (++_depth > MaxDepth)
                throw new FormatException(Texts.Say($"la formule est trop longue"));
            Node node = Peek switch
            {
                "-" => new Operation(Take(), new Literal(0), Sign()),
                // Written without parentheses, it goes with the whole comparison.
                "not" when _tokens.ElementAtOrDefault(_next + 1) != "(" => new Call(Take(), [Comparison()]),
                _ => One(),
            };
            _depth--;
            return node is Operation { Left: Literal { Value: 0 }, Operator: "-", Right: Literal { Value: var value } } ? new Literal(-value) : node;
        }

        private Node One()
        {
            string token = Take();
            if (token == "(")
            {
                Node inside = Or();
                Expect(")");
                return inside;
            }
            if (char.IsAsciiDigit(token[0]) && decimal.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number))
                return number <= Most ? new Literal(number) : throw Unexpected(token);
            if (!IsName(token) && !(token == "not" && Peek == "("))
                throw Unexpected(token);
            return Peek == "(" ? Function(token) : new Name(token);
        }

        private Node Function(string function)
        {
            Expect("(");
            Node node;
            if (GaugeCall.Known.Contains(function))
                node = new GaugeCall(function, TakeName());
            else if (function is "count" or "first")
            {
                string dice = TakeName();
                string comparison = Take();
                node = Comparisons.Contains(comparison) ? new CountCall(dice, comparison, Sum(), function == "first") : throw Unexpected(comparison);
            }
            else if (DiceCall.Known.Contains(function))
            {
                string dice = TakeName();
                Node? kept = null;
                if (function is "highest" or "lowest" && Peek == ",")
                {
                    Take();
                    kept = Sum();
                }
                node = new DiceCall(function, dice, kept);
            }
            else if (Call.Known.TryGetValue(function, out (int Least, int Most) arity))
            {
                List<Node> values = [Or()];
                while (Peek == ",")
                {
                    Take();
                    values.Add(Or());
                }
                if (values.Count < arity.Least || values.Count > arity.Most)
                    throw new FormatException(Texts.Say($"« {function} » n’a pas le bon nombre de valeurs"));
                node = new Call(function, values);
            }
            else
                throw new FormatException(Texts.Say($"« {function} » n’est pas une fonction"));
            Expect(")");
            return node;
        }

        private string Take() => Peek is not null ? _tokens[_next++] : throw new FormatException(Texts.Say($"la formule n’est pas finie"));

        private string TakeName() => Take() is var token && IsName(token) ? token : throw Unexpected(token);

        private void Expect(string token)
        {
            string found = Take();
            if (found != token)
                throw Unexpected(found);
        }

        private static bool IsName(string token) => char.IsAsciiLetterOrDigit(token[0]) && !Words.Contains(token) && token.Any(char.IsAsciiLetterLower);

        private static FormatException Unexpected(string token) => new(Texts.Say($"« {token} » n’est pas à sa place dans la formule"));

        /// <summary>A hyphen inside a name belongs to it: a subtraction needs spaces.</summary>
        [GeneratedRegex(@"[a-z0-9]+(?:-[a-z0-9]+)+|[0-9]+\.[0-9]+|[a-z0-9]+|!=|<=|>=|[-+*/()=<>,]")]
        private static partial Regex Token();
    }
}

/// <summary>Written as a number, or as a text.</summary>
public sealed class FormulaConverter : JsonConverter<Formula>
{
    public override Formula Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.Number => new Formula(reader.GetInt32().ToString(CultureInfo.InvariantCulture)),
        JsonTokenType.String => new Formula(reader.GetString()!),
        _ => throw new JsonException(),
    };

    public override void Write(Utf8JsonWriter writer, Formula value, JsonSerializerOptions options)
    {
        if (value.Number is { } number && number.ToString(CultureInfo.InvariantCulture) == value.Text)
            writer.WriteNumberValue(number);
        else
            writer.WriteStringValue(value.Text);
    }
}
