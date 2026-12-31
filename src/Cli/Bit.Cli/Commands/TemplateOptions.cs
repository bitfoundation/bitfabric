using System.CommandLine;
using System.CommandLine.Parsing;
using Bit.Cli.Templates;

namespace Bit.Cli.Commands;

/// <summary>bit Boilerplate's parameters, as the options of bit new and bit diff.</summary>
public static class TemplateOptions
{
    /// <summary>
    /// The value each template option was given, the value of each of bit's own yes/no options written with a yes, no, 1 or 0
    /// after it, and the tokens no option or argument took, in their order, which bit new hands to dotnet new as they are.
    /// An option that needs a value and has none is empty. A yes/no option written bare is true, and gives back a token after it that starts with '-': System.CommandLine reads an option it doesn't know,
    /// such as a template parameter bit doesn't offer, as the value of the option before it. After one of bit's own it reads only true or false,
    /// so a yes, no, 1 or 0 there is taken here, the way the template's options take them.
    /// </summary>
    public static (Dictionary<string, string> Values, Dictionary<Option<bool>, bool> YesNo, IReadOnlyList<string> Unmatched) Read(ParseResult parseResult, IEnumerable<(TemplateParameter Parameter, Option<string?> Option)> options, IEnumerable<Option<bool>>? yesNoOptions = null)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var givenBack = new HashSet<Token>(ReferenceEqualityComparer.Instance);

        foreach (var (parameter, option) in options)
        {
            if (parseResult.GetResult(option) is not { } result)
                continue;

            if (result.Tokens is not [var token])
            {
                values[parameter.Name] = parameter.Type is TemplateParameterType.Bool ? "true" : "";
            }
            else if (parameter.Type is TemplateParameterType.Bool && token.Value.StartsWith('-'))
            {
                values[parameter.Name] = "true";
                givenBack.Add(token);
            }
            else
            {
                values[parameter.Name] = token.Value;
            }
        }

        var taken = new HashSet<Token>(parseResult.CommandResult.Children.SelectMany(c => c.Tokens).Where(t => givenBack.Contains(t) is false), ReferenceEqualityComparer.Instance);
        var tokens = parseResult.Tokens.ToList();
        var yesNo = new Dictionary<Option<bool>, bool>();

        foreach (var option in yesNoOptions ?? [])
        {
            if (parseResult.GetResult(option) is not { Tokens: [], IdentifierToken: { } identifier })
                continue;

            var next = tokens.FindIndex(t => ReferenceEquals(t, identifier)) + 1;

            if (next is > 0 && next < tokens.Count && tokens[next] is { Type: TokenType.Argument } token && taken.Contains(token) is false && TemplateParameter.ParseYesNo(token.Value) is { } value)
            {
                yesNo[option] = value;
                taken.Add(token);
            }
        }

        return (values, yesNo, [.. tokens.Where(t => t.Type is TokenType.Argument && taken.Contains(t) is false).Select(t => t.Value)]);
    }
}
