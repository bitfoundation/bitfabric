using System.CommandLine;
using System.CommandLine.Parsing;
using Bit.Cli.Templates;

namespace Bit.Cli.Commands;

/// <summary>bit Boilerplate's parameters, as the options of bit new and bit diff.</summary>
public static class TemplateOptions
{
    /// <summary>
    /// The value each template option was given, and the tokens no option or argument took, in their order, which bit new hands to dotnet new as they are.
    /// A yes/no option written bare is true, and gives back a token after it that starts with '-': System.CommandLine reads an option it doesn't know,
    /// such as a template parameter bit doesn't offer, as the value of the option before it.
    /// </summary>
    public static (Dictionary<string, string> Values, IReadOnlyList<string> Unmatched) Read(ParseResult parseResult, IEnumerable<(TemplateParameter Parameter, Option<string?> Option)> options)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var givenBack = new HashSet<Token>(ReferenceEqualityComparer.Instance);

        foreach (var (parameter, option) in options)
        {
            if (parseResult.GetResult(option) is not { } result)
                continue;

            if (result.Tokens is not [var token])
            {
                values[parameter.Name] = "true";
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

        return (values, [.. parseResult.Tokens.Where(t => t.Type is TokenType.Argument && taken.Contains(t) is false).Select(t => t.Value)]);
    }
}
