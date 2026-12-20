using System.Text.RegularExpressions;

namespace TrustCabinet.Application.Summaries;

/// <summary>
/// Puts back the product and technology names the Vietnamese speech model writes as Vietnamese syllables ("Chất Kinet",
/// "Trước shop", "GET 19"), before the transcript reaches the model writing the draft. The glossary in the draft's
/// rules (<see cref="SummaryWriter.Glossary"/>) was enough for a 35B model but the 7B one the server runs copied the
/// misheard forms as they were (draft of 20/12/2026), so the forms that mean nothing else are replaced in code.
/// A form that is also an ordinary word or abbreviation ("BK", "VS", "Postit") is left to the glossary.
/// Runs after <see cref="SpokenNumbers.Normalise"/>, so "ghét mười chín" arrives as "ghét 19". ADR-0114.
/// </summary>
public static class MisheardNames
{
    // Longest forms first: "Trớt Ebinet" must become TrustCabinet before "Ebinet" alone becomes eCabinet.
    private static readonly (Regex Heard, string Name)[] Fixes =
    [
        (Form(@"(?:Chất|Trớt|Trust)\s+(?:Kinet|Camb|Ebinet|Cabinet)"), "TrustCabinet"),
        (Form(@"(?:Trước|Chất|Trust)\s+(?:shop|soft)"), "TrustSoft"),
        (Form(@"(?:BK|BKAV)\s+(?:Evnet|Epinet|Ebinet|eCabinet|E\s+cabinet)"), "BKAV eCabinet"),
        (Form(@"EKBS|Ebinet|Evnet|E\s+cabinet"), "eCabinet"),
        (Form(@"FPCO|ASP\s+dot\s+net(?:\s+core)?"), "ASP.NET Core"),
        (Form(@"(?:Get|Ghét)\s+19"), "React 19"),
        (Form(@"Ty\s+script|Discript"), "TypeScript"),
        (Form(@"Gith\s+actions?"), "GitHub Actions"),
        (Form(@"(?:Pulli|Pul|Pun)\s+(?:web|quét)"), "pull request"),
        (Form(@"X\s+unit(?:\s+oxy)?"), "xUnit"),
        (Form(@"POS\s+rebit|Progest"), "PostgreSQL"),
        (Form(@"Like\s+kit"), "LiveKit"),
        (Form(@"Revie"), "Redis"),
        (Form(@"Gra"), "Jira"),
    ];

    public static string Fix(string text)
    {
        foreach (var (heard, name) in Fixes) text = heard.Replace(text, name);
        return text;
    }

    // Whole words only, so "Revie" leaves "review" alone and "Gra" leaves "Grab".
    private static Regex Form(string pattern)
        => new($@"(?<![\p{{L}}\p{{N}}])(?:{pattern})(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
