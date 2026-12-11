using System.Text;
using System.Text.RegularExpressions;
using A2A;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace RepoYak.Api;

internal static class AdvertisedSkills
{
    public static List<AgentSkill> Read(IEnumerable<string> paths, string agentId, Action<string> warn)
    {
        var candidates = new List<(string Path, string Name, string Description, Dictionary<string, string> Metadata)>();
        void Invalid(string path, string reason) => warn($"Agent {agentId}: skill {path} not advertised: {reason}.");

        foreach (var path in paths)
        {
            try
            {
                using var reader = File.OpenText(path);
                if (reader.ReadLine()?.Trim('\uFEFF', ' ', '\t') != "---")
                {
                    continue;
                }
                var yaml = new StringBuilder();
                string? line;
                while ((line = reader.ReadLine()) is not null && line != "---")
                {
                    yaml.AppendLine(line);
                }
                if (line is null)
                {
                    Invalid(path, "unterminated YAML front matter");
                    continue;
                }
                var stream = new YamlStream();
                stream.Load(new StringReader(yaml.ToString()));
                if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode root
                    || !TryFields(root, out var fields))
                {
                    Invalid(path, "front matter must be a mapping with unique string keys");
                    continue;
                }
                var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
                if (fields.TryGetValue("metadata", out var metadataNode))
                {
                    if (metadataNode is not YamlMappingNode map
                        || !TryFields(map, out var entries) || entries.Values.Any(value => !IsString(value)))
                    {
                        Invalid(path, "metadata must be a map of strings with unique keys");
                        continue;
                    }
                    foreach (var pair in entries)
                    {
                        metadata.Add(pair.Key, ((YamlScalarNode)pair.Value).Value ?? string.Empty);
                    }
                }
                if (!metadata.TryGetValue("repoyak.advertise", out var optIn) || optIn != "true")
                {
                    continue;
                }
                if (!fields.TryGetValue("name", out var nameNode)
                    || !IsString(nameNode) || string.IsNullOrWhiteSpace(((YamlScalarNode)nameNode).Value)
                    || !fields.TryGetValue("description", out var descriptionNode)
                    || !IsString(descriptionNode) || string.IsNullOrWhiteSpace(((YamlScalarNode)descriptionNode).Value))
                {
                    Invalid(path, "name and description must be nonempty strings");
                    continue;
                }
                candidates.Add((path, ((YamlScalarNode)nameNode).Value!,
                    ((YamlScalarNode)descriptionNode).Value!, metadata));
            }
            catch (Exception exception) when (exception is YamlException or IOException or UnauthorizedAccessException)
            {
                // Parser diagnostics can include private workspace text; log the path and failure type only.
                Invalid(path, $"cannot read valid YAML ({exception.GetType().Name})");
            }
        }

        var result = new List<AgentSkill>();
        foreach (var group in candidates.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var item in group)
            {
                if (group.Count() > 1)
                {
                    Invalid(item.Path, $"duplicate name {item.Name}");
                    continue;
                }
                if (item.Name.Equals("agentic-workspace", StringComparison.OrdinalIgnoreCase))
                {
                    Invalid(item.Path, "reserved name agentic-workspace");
                    continue;
                }
                if (!ValidName(item.Name)
                    || !item.Name.Equals(Path.GetFileName(Path.GetDirectoryName(item.Path)), StringComparison.Ordinal))
                {
                    Invalid(item.Path, $"invalid Agent Skills name {item.Name} or parent directory mismatch");
                    continue;
                }
                var description = item.Metadata.GetValueOrDefault("repoyak.description", item.Description);
                if (string.IsNullOrWhiteSpace(description))
                {
                    Invalid(item.Path, "description override must not be empty");
                    continue;
                }
                void Limit(string limit) => warn($"Agent {agentId}: skill {item.Name} ({item.Path}): applied limit {limit}.");
                var tags = Split(item.Metadata.GetValueOrDefault("repoyak.tags"), ',')
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (tags.Count == 0) tags.Add("skill");
                var examples = Split(item.Metadata.GetValueOrDefault("repoyak.examples"), '|');
                result.Add(new AgentSkill
                {
                    Id = item.Name,
                    Name = item.Name,
                    Description = Truncate(description, 300, () => Limit("300 description characters")),
                    Tags = LimitValues(tags, 10, "tags", Limit),
                    Examples = examples.Count == 0 ? null : LimitValues(examples, 5, "examples", Limit)
                });
            }
        }
        result.Sort((left, right) => StringComparer.Ordinal.Compare(left.Id, right.Id));
        if (result.Count > 32)
        {
            warn($"Agent {agentId}: applied limit 32 advertised skills; dropped {string.Join(", ", result.Skip(32).Select(s => s.Id))}.");
            result.RemoveRange(32, result.Count - 32);
        }
        return result;
    }

    private static bool ValidName(string name) =>
        name.EnumerateRunes().Count() is >= 1 and <= 64
        && name[0] != '-' && name[^1] != '-' && !name.Contains("--", StringComparison.Ordinal)
        && name.EnumerateRunes().All(rune => rune.Value == '-'
            || (Rune.IsLetterOrDigit(rune) && Rune.ToLowerInvariant(rune) == rune));

    private static bool TryFields(YamlMappingNode mapping, out Dictionary<string, YamlNode> fields)
    {
        fields = new(StringComparer.Ordinal);
        foreach (var pair in mapping.Children)
        {
            if (!IsString(pair.Key) || !fields.TryAdd(((YamlScalarNode)pair.Key).Value ?? string.Empty, pair.Value))
                return false;
        }
        return true;
    }

    private static List<string> Split(string? value, char separator) =>
        value?.Split(separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList() ?? [];

    private static List<string> LimitValues(List<string> values, int count, string field, Action<string> limit)
    {
        if (values.Count > count) limit($"{count} {field}");
        var tooLong = false;
        // Check dropped values too, but warn only once for this skill and field length.
        var truncated = values.Select(value => Truncate(value, 100, () => tooLong = true)).ToList();
        if (tooLong) limit($"100 characters per {field} value");
        return truncated.Take(count).ToList();
    }

    private static string Truncate(string value, int maxRunes, Action warn)
    {
        var length = 0;
        var count = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (count++ == maxRunes)
            {
                warn();
                return value[..length];
            }
            length += rune.Utf16SequenceLength;
        }
        return value;
    }

    private static bool IsString(YamlNode node)
    {
        if (node is not YamlScalarNode scalar) return false;
        if (!scalar.Tag.IsEmpty) return scalar.Tag == "tag:yaml.org,2002:str" || scalar.Tag == "!";
        if (scalar.Style != ScalarStyle.Plain) return true;
        // YAML 1.2 core schema: plain booleans, nulls and numbers are not metadata strings.
        return scalar.Value is { Length: > 0 } value && !Regex.IsMatch(value,
            @"\A(?:null|Null|NULL|~|true|True|TRUE|false|False|FALSE|[-+]?(?:[0-9]+|0o[0-7]+|0x[0-9a-fA-F]+|(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][-+]?[0-9]+)?|\.inf|\.Inf|\.INF)|\.nan|\.NaN|\.NAN)\z",
            RegexOptions.CultureInvariant);
    }
}
