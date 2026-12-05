namespace Testcontainers.SourceGenerators;

/// <summary>
/// Writes indented C# source lines.
/// </summary>
internal sealed class SourceBuilder
{
    private const string IndentUnit = "    ";

    private readonly List<string> _lines = new List<string>();

    private int _indent;

    public IReadOnlyList<string> Lines => _lines;

    public SourceBuilder Line(string line = "")
    {
        _lines.Add(line.Length == 0 ? line : string.Concat(Enumerable.Repeat(IndentUnit, _indent)) + line);
        return this;
    }

    public SourceBuilder AppendLines(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            Line(line);
        }

        return this;
    }

    public SourceBuilder OpenBlock(string line)
    {
        Line(line);
        Line("{");
        _indent++;
        return this;
    }

    public SourceBuilder CloseBlock()
    {
        _indent--;
        Line("}");
        return this;
    }

    public override string ToString()
    {
        return string.Join("\n", _lines) + "\n";
    }
}
