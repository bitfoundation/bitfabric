using System.Reflection;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The part of OData the app's pages send a server, run over a stand-in's sample rows the way the server's [EnableQuery] runs it
/// over its database: $filter, $orderby, $skip and $top, with the total before paging. $filter takes and, or, not and
/// parentheses, eq, ne, gt, ge, lt, le and in, and contains, startswith, endswith and tolower; a literal is compared as the
/// type of the property it meets, so an enum is its name in quotes, a Guid bare and a date in ISO 8601.
/// </summary>
public static class WorkbenchODataQuery
{
    public static PagedResponse<T> Apply<T>(IEnumerable<T> rows, IReadOnlyDictionary<string, object?> query)
    {
        var filter = Read(query, "$filter");
        var orderBy = Read(query, "$orderby");

        if (string.IsNullOrWhiteSpace(filter) is false)
        {
            var predicate = new Parser(filter).ParseFilter();
            rows = rows.Where(row => predicate(row!) is true);
        }

        if (string.IsNullOrWhiteSpace(orderBy) is false)
        {
            IOrderedEnumerable<T>? ordered = null;

            foreach (var clause in orderBy.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var descending = clause.EndsWith(" desc", StringComparison.OrdinalIgnoreCase);
                var expression = new Parser(descending || clause.EndsWith(" asc", StringComparison.OrdinalIgnoreCase) ? clause[..clause.LastIndexOf(' ')] : clause).ParseFilter();
                Func<T, object?> key = row => expression(row!);

                ordered = (ordered, descending) switch
                {
                    (null, false) => rows.OrderBy(key, Comparer.Instance),
                    (null, true) => rows.OrderByDescending(key, Comparer.Instance),
                    (_, false) => ordered.ThenBy(key, Comparer.Instance),
                    (_, true) => ordered.ThenByDescending(key, Comparer.Instance)
                };
            }

            rows = ordered ?? rows;
        }

        var all = rows.ToArray();
        IEnumerable<T> page = all;

        if (int.TryParse(Read(query, "$skip"), out var skip))
        {
            page = page.Skip(skip);
        }

        if (int.TryParse(Read(query, "$top"), out var top))
        {
            page = page.Take(top);
        }

        return new([.. page], all.Length);
    }

    private static string? Read(IReadOnlyDictionary<string, object?> query, string key) => query.TryGetValue(key, out var value) ? value?.ToString() : null;

    private static object? PropertyOf(object row, string name)
    {
        var property = row.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
            ?? throw new NotSupportedException($"{row.GetType().Name} has no property {name} to query.");

        return property.GetValue(row);
    }

    /// <summary>Compares a property's value with a literal, reading the literal as the property's type.</summary>
    private static int? Compare(object? left, object? right)
    {
        if (left is null || right is null)
            return left is null && right is null ? 0 : null;

        (left, right) = (Coerce(left, right), Coerce(right, left));

        return left is not string && left is IComparable comparable && left.GetType() == right.GetType()
            ? comparable.CompareTo(right)
            : string.CompareOrdinal(left.ToString(), right.ToString());
    }

    private static object Coerce(object value, object other) => (value, other) switch
    {
        (Enum e, _) => e.ToString(),
        (Literal literal, Guid) => Guid.Parse(literal.Text),
        (Literal literal, DateTimeOffset) => DateTimeOffset.Parse(literal.Text, CultureInfo.InvariantCulture),
        (Literal literal, DateTime) => DateTime.Parse(literal.Text, CultureInfo.InvariantCulture),
        (Literal literal, bool) => bool.Parse(literal.Text),
        (Literal literal, decimal or double or float or int or long) => decimal.Parse(literal.Text, CultureInfo.InvariantCulture),
        (Literal literal, _) => literal.Text,
        (decimal or double or float or int or long, Literal) => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
        _ => value
    };

    /// <summary>A value written in the query, read as the type of what it is compared with.</summary>
    private sealed record Literal(string Text)
    {
        public override string ToString() => Text;
    }

    private sealed class Comparer : IComparer<object?>
    {
        public static readonly Comparer Instance = new();

        public int Compare(object? x, object? y) => x is null ? (y is null ? 0 : -1) : y is null ? 1 : WorkbenchODataQuery.Compare(x, y) ?? 0;
    }

    private sealed class Parser(string text)
    {
        private readonly List<string> tokens = Tokenize(text);
        private int position;

        public Func<object, object?> ParseFilter()
        {
            var expression = ParseOr();

            if (position < tokens.Count)
                throw new NotSupportedException($"The Workbench can't read '{tokens[position]}' in the filter {text}.");

            return expression;
        }

        private Func<object, object?> ParseOr()
        {
            var left = ParseAnd();

            while (Accept("or"))
            {
                var (first, second) = (left, ParseAnd());
                left = row => first(row) is true || second(row) is true;
            }

            return left;
        }

        private Func<object, object?> ParseAnd()
        {
            var left = ParseNot();

            while (Accept("and"))
            {
                var (first, second) = (left, ParseNot());
                left = row => first(row) is true && second(row) is true;
            }

            return left;
        }

        private Func<object, object?> ParseNot()
        {
            if (Accept("not"))
            {
                var operand = ParseNot();
                return row => operand(row) is not true;
            }

            return ParseComparison();
        }

        private Func<object, object?> ParseComparison()
        {
            if (Accept("("))
            {
                var inner = ParseOr();
                Expect(")");
                return inner;
            }

            var left = ParseOperand();

            if (Accept("in"))
            {
                Expect("(");
                List<Func<object, object?>> values = [ParseOperand()];
                while (Accept(","))
                {
                    values.Add(ParseOperand());
                }
                Expect(")");
                return row => values.Any(value => Compare(left(row), value(row)) == 0);
            }

            if (position < tokens.Count && tokens[position].ToLowerInvariant() is "eq" or "ne" or "gt" or "ge" or "lt" or "le")
            {
                var op = tokens[position++].ToLowerInvariant();
                var right = ParseOperand();

                return row =>
                {
                    var comparison = Compare(left(row), right(row));
                    return op switch
                    {
                        "eq" => comparison == 0,
                        "ne" => comparison != 0,
                        "gt" => comparison > 0,
                        "ge" => comparison >= 0,
                        "lt" => comparison < 0,
                        _ => comparison <= 0
                    };
                };
            }

            return left;
        }

        private Func<object, object?> ParseOperand()
        {
            var token = tokens[position++];

            if (token.StartsWith('\''))
            {
                var literal = new Literal(token[1..^1].Replace("''", "'"));
                return _ => literal;
            }

            if (Accept("("))
            {
                List<Func<object, object?>> args = [];
                if (Accept(")") is false)
                {
                    do
                    {
                        args.Add(ParseOperand());
                    } while (Accept(","));
                    Expect(")");
                }

                string? Text(object row, int index) => args[index](row)?.ToString();

                return token.ToLowerInvariant() switch
                {
                    "tolower" => row => Text(row, 0)?.ToLowerInvariant(),
                    "toupper" => row => Text(row, 0)?.ToUpperInvariant(),
                    "contains" => row => Text(row, 0)?.Contains(Text(row, 1) ?? string.Empty, StringComparison.Ordinal) is true,
                    "startswith" => row => Text(row, 0)?.StartsWith(Text(row, 1) ?? string.Empty, StringComparison.Ordinal) is true,
                    "endswith" => row => Text(row, 0)?.EndsWith(Text(row, 1) ?? string.Empty, StringComparison.Ordinal) is true,
                    _ => throw new NotSupportedException($"The Workbench can't run the function {token} of the filter {text}.")
                };
            }

            if (token is "null")
                return _ => null;

            if (char.IsLetter(token[0]) && Guid.TryParse(token, out _) is false && token is not ("true" or "false"))
                return row => PropertyOf(row, token);

            var value = new Literal(token);
            return _ => value;
        }

        private bool Accept(string token)
        {
            if (position < tokens.Count && tokens[position].Equals(token, StringComparison.OrdinalIgnoreCase))
            {
                position++;
                return true;
            }

            return false;
        }

        private void Expect(string token)
        {
            if (Accept(token) is false)
                throw new NotSupportedException($"The Workbench expected '{token}' in the filter {text}.");
        }

        private static List<string> Tokenize(string text)
        {
            List<string> tokens = [];

            for (var i = 0; i < text.Length;)
            {
                var c = text[i];

                if (char.IsWhiteSpace(c))
                {
                    i++;
                }
                else if (c is '(' or ')' or ',')
                {
                    tokens.Add(c.ToString());
                    i++;
                }
                else if (c is '\'')
                {
                    var end = i + 1;
                    while (end < text.Length)
                    {
                        if (text[end] is '\'')
                        {
                            // Two quotes in a row are a quote in the text, as ODataQuery writes one.
                            if (end + 1 < text.Length && text[end + 1] is '\'')
                            {
                                end += 2;
                                continue;
                            }

                            break;
                        }

                        end++;
                    }
                    tokens.Add(text[i..Math.Min(end + 1, text.Length)]);
                    i = end + 1;
                }
                else
                {
                    var end = i;
                    while (end < text.Length && char.IsWhiteSpace(text[end]) is false && text[end] is not ('(' or ')' or ','))
                    {
                        end++;
                    }
                    tokens.Add(text[i..end]);
                    i = end;
                }
            }

            return tokens;
        }
    }
}
