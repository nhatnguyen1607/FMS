using System.Text;

namespace Fms.Shared.Infrastructure;

/// <summary>One row of a CSV file. The origin is the file name and the line number.</summary>
internal sealed record CsvRow(string Origin, IReadOnlyDictionary<string, string> Values)
{
    internal string this[string column] => Values[column];
}

/// <summary>Reads a UTF-8 file with a header row. Excel separates with commas or semicolons, depending on the language of the computer.</summary>
internal static class CsvTable
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    internal static async Task<List<CsvRow>> ReadAsync(string path, string[] columns, List<string> problems, CancellationToken ct)
    {
        var file = Path.GetFileName(path);
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync(path, StrictUtf8, ct);
        }
        catch (DecoderFallbackException)
        {
            problems.Add($"{file}: tệp phải lưu ở dạng CSV UTF-8.");
            return [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problems.Add($"{file}: không đọc được tệp. Hãy kiểm tra quyền đọc và đóng chương trình đang mở tệp.");
            return [];
        }

        var separator = lines.Length > 0 && lines[0].Contains(';') ? ';' : ',';
        var header = lines.Length > 0 ? Split(lines[0], separator) : null;
        if (header is null || !header.Order().SequenceEqual(columns.Order()))
        {
            problems.Add($"{file}: dòng đầu phải có đúng các cột {string.Join(", ", columns)}.");
            return [];
        }

        var rows = new List<CsvRow>();
        for (var index = 1; index < lines.Length; index++)
        {
            if (string.IsNullOrWhiteSpace(lines[index].Replace(separator, ' '))) continue;
            var origin = $"{file} dòng {index + 1}";
            if (Split(lines[index], separator) is { } values && values.Count == header.Count)
                rows.Add(new(origin, header.Zip(values).ToDictionary(pair => pair.First, pair => pair.Second)));
            else
                problems.Add($"{origin}: số ô không khớp với dòng đầu hoặc thiếu dấu ngoặc kép.");
        }
        return rows;
    }

    /// <summary>Returns null when a quotation mark is not closed. A value never spans several lines.</summary>
    private static List<string>? Split(string line, char separator)
    {
        var values = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (character == '"' && quoted && index + 1 < line.Length && line[index + 1] == '"')
            {
                value.Append('"');
                index++;
            }
            else if (character == '"') quoted = !quoted;
            else if (character == separator && !quoted)
            {
                values.Add(value.ToString().Trim());
                value.Clear();
            }
            else value.Append(character);
        }
        values.Add(value.ToString().Trim());
        return quoted ? null : values;
    }
}
