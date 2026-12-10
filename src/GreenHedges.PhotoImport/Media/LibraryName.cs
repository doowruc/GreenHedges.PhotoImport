using System.Globalization;
using System.Text.RegularExpressions;

namespace GreenHedges.PhotoImport.Media;

/// <summary>
/// The parts of a filed name, <c>yyyymmdd-hhmmss-model-(original name).ext</c>: when it was taken, the camera
/// model and the name the camera gave it.
/// </summary>
internal sealed partial record LibraryName(DateTime Taken, string Model, string OriginalName)
{
    public static LibraryName? TryParse(string fileName)
    {
        var match = Pattern().Match(fileName);

        if (!match.Success ||
            !DateTime.TryParseExact(match.Groups[1].Value + match.Groups[2].Value, "yyyyMMddHHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var taken))
        {
            return null;
        }

        return new LibraryName(taken, match.Groups[3].Value, match.Groups[4].Value);
    }

    // The model is greedy, so a model with hyphens (DMC-FZ330) is kept whole; the original name is the last (...).
    [GeneratedRegex(@"^(\d{8})-(\d{6})-(.+)-\(([^()]+)\)\.[^.]+$")]
    private static partial Regex Pattern();
}
