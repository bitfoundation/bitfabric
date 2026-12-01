using System.Text;
using Net.Codecrete.QrCodeGenerator;

namespace Bit.Cli.Infrastructure;

/// <summary>
/// A QR code drawn in the terminal for a phone's camera: two modules to a character, as an upper half block whose
/// foreground is the top module and whose background is the bottom one, in black on white whatever the terminal's own
/// colors are, as cameras expect dark modules on a light ground.
/// </summary>
public static class TerminalQrCode
{
    private const int QuietZone = 2;

    /// <summary>Whether the console can draw one: a terminal, not redirected output, with colors and Unicode.</summary>
    public static bool CanDraw(CliServices cli) => cli.Environment.IsOutputRedirected is false
        && cli.Console.Unicode
        && cli.Console.Out.Profile.Capabilities.ColorSystem is not Spectre.Console.ColorSystem.NoColors;

    /// <summary>The code's modules with its quiet zone, by row and column; true is dark.</summary>
    internal static bool[,] Modules(string text)
    {
        var code = QrCode.EncodeText(text, QrCode.Ecc.Low);
        var size = code.Size + 2 * QuietZone;
        var modules = new bool[size, size];

        for (var y = 0; y < code.Size; y++)
        {
            for (var x = 0; x < code.Size; x++)
            {
                modules[y + QuietZone, x + QuietZone] = code.GetModule(x, y);
            }
        }

        return modules;
    }

    /// <summary>The lines to write, as Spectre markup.</summary>
    public static IReadOnlyList<string> Markup(string text)
    {
        var modules = Modules(text);
        var size = modules.GetLength(0);
        var lines = new List<string>();

        for (var y = 0; y < size; y += 2)
        {
            var line = new StringBuilder();

            for (var x = 0; x < size; x++)
            {
                var bottom = y + 1 < size && modules[y + 1, x];
                line.Append($"[{Color(modules[y, x])} on {Color(bottom)}]▀[/]");
            }

            lines.Add(line.ToString());
        }

        return lines;
    }

    private static string Color(bool dark) => dark ? "black" : "white";
}
