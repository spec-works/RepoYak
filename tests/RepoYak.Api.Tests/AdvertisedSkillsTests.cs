using System.Text;
using System.Text.Json;
using A2A;

namespace RepoYak.Api.Tests;

public sealed class AdvertisedSkillsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"advertised-{Guid.NewGuid():N}");
    private readonly List<string> _warnings = [];

    public AdvertisedSkillsTests() => Directory.CreateDirectory(_root);

    private string Write(string directory, string frontmatter)
    {
        var path = Path.Combine(_root, directory.Replace('/', Path.DirectorySeparatorChar), "SKILL.md");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"---\n{frontmatter}\n---\n# Runtime instructions\n");
        return path;
    }

    private static string Skill(string name, string metadata = "repoyak.advertise: \"true\"",
        string description = "Useful skill.") =>
        $"name: {name}\ndescription: {description}\nmetadata:\n  {metadata.Replace("\n", "\n  ")}";

    private List<AgentSkill> Discover() => new RepositoryKnowledge(_root).AdvertisedSkills("test-agent", _warnings.Add);

    [Theory]
    [InlineData("\"true\"", true)]
    [InlineData("'true'", true)]
    [InlineData("!!str true", true)]
    [InlineData("! true", true)]
    [InlineData("true", false)]
    [InlineData("\"True\"", false)]
    [InlineData("\"yes\"", false)]
    [InlineData("\"1\"", false)]
    [InlineData("\"false\"", false)]
    [InlineData("null", false)]
    [InlineData("True", false)]
    [InlineData("1", false)]
    [InlineData("0x10", false)]
    [InlineData("0o10", false)]
    [InlineData("1e3", false)]
    [InlineData(".inf", false)]
    [InlineData("~", false)]
    public void OptInRequiresExactString(string value, bool advertised)
    {
        Write("example", Skill("example", $"repoyak.advertise: {value}"));
        Assert.Equal(advertised ? 1 : 0, Discover().Count);
    }

    [Fact]
    public void NoOptInPreservesGenericSkillAndRuntimeDiscovery()
    {
        Write("skills/internal", "name: internal\ndescription: Private helper.");
        var knowledge = new RepositoryKnowledge(_root);
        Assert.Empty(Discover());
        Assert.Contains(Path.Combine(_root, "skills"), knowledge.SkillDirectories);
        var identity = new RepositoryIdentity("agent", "Readme prose.");
        var before = AgentCards.Create("http://localhost", "agent", identity);
        var after = AgentCards.Create("http://localhost", "agent", identity, Discover());
        Assert.Equal(JsonSerializer.Serialize(before, A2AJsonUtilities.DefaultOptions),
            JsonSerializer.Serialize(after, A2AJsonUtilities.DefaultOptions));
    }

    [Fact]
    public void MappingParsesFoldedYamlAndOmitsInheritedModes()
    {
        Write(".github/skills/report", Skill("report", """
            repoyak.advertise: "true"
            repoyak.tags: " Telemetry, usage, TELEMETRY, , WorkIQ "
            repoyak.examples: >-
              Report usage |
              Compare months | |
            repoyak.description: >-
              Public card
              description.
            repoyak.future: "ignored"
            """));
        Write(".agents/skills/alpha", Skill("alpha"));
        var card = AgentCards.Create("http://localhost", "agent", new("agent", "README"), Discover());
        Assert.Equal(new[] { "agentic-workspace", "alpha", "report" }, card.Skills.Select(s => s.Id));
        Assert.Contains(AtifTrajectory.MediaType, card.DefaultOutputModes);
        Assert.Contains(AtifTrajectory.MediaType, card.Skills[0].OutputModes!);
        var skill = card.Skills[2];
        Assert.Equal("report", skill.Name);
        Assert.Equal("Public card description.", skill.Description);
        Assert.Equal(new[] { "Telemetry", "usage", "WorkIQ" }, skill.Tags);
        Assert.Equal(new[] { "Report usage", "Compare months" }, skill.Examples);
        Assert.Equal(new[] { "skill" }, card.Skills[1].Tags);
        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(card, A2AJsonUtilities.DefaultOptions));
        var mapped = wire.RootElement.GetProperty("skills")[2];
        Assert.False(mapped.TryGetProperty("inputModes", out _));
        Assert.False(mapped.TryGetProperty("outputModes", out _));
        Assert.False(wire.RootElement.GetProperty("skills")[1].TryGetProperty("examples", out _));
        var roundTrip = JsonSerializer.Deserialize<AgentCard>(wire.RootElement.GetRawText(), A2AJsonUtilities.DefaultOptions)!;
        Assert.Equal(3, roundTrip.Skills.Count);
        Assert.Empty(_warnings);
    }

    [Theory]
    [InlineData("name: [broken")]
    [InlineData("description: text\nmetadata: {repoyak.advertise: \"true\"}")]
    [InlineData("name: example\nmetadata: {repoyak.advertise: \"true\"}")]
    [InlineData("name: example\ndescription: []\nmetadata: {repoyak.advertise: \"true\"}")]
    [InlineData("name: example\ndescription: ''\nmetadata: {repoyak.advertise: \"true\"}")]
    [InlineData("name: example\ndescription: true\nmetadata: {repoyak.advertise: \"true\"}")]
    [InlineData("name: example\ndescription: text\nmetadata: []")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", other: 42}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", other: false}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", other: null}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", other: [x]}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", 12: value}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", repoyak.advertise: \"false\"}")]
    [InlineData("name: example\ndescription: text\nmetadata: {repoyak.advertise: \"true\", other: first, !!str other: second}")]
    [InlineData("name: example\ndescription: text\nmetadata: {other: first, !!str other: second}")]
    [InlineData("name: example\n!!str name: other\ndescription: text\nmetadata: {repoyak.advertise: \"true\"}")]
    public void InvalidYamlOrTypesWarnWithoutAffectingSiblings(string yaml)
    {
        var path = Write("example", yaml);
        Write("valid", Skill("valid"));
        Assert.Equal("valid", Assert.Single(Discover()).Id);
        Assert.Contains(_warnings, warning => warning.Contains(path) && warning.Contains("test-agent"));
    }

    [Fact]
    public void CoreSchemaStringsAndAliasesRemainStrings()
    {
        Write("example", Skill("example", """
            repoyak.advertise: &opt "true"
            repoyak.future: *opt
            repoyak.tags: yes, 2026-12-11
            repoyak.description: !!str 123
            """));
        var skill = Assert.Single(Discover());
        Assert.Equal("123", skill.Description);
        Assert.Equal(new[] { "yes", "2026-12-11" }, skill.Tags);
        Assert.Empty(_warnings);
    }

    [Fact]
    public void ExplicitStringTagsOnKeysAreEquivalentToImplicitStringKeys()
    {
        Write("example", """
            !!str name: example
            !!str description: text
            !!str metadata:
              !!str repoyak.advertise: "true"
            """);
        Assert.Equal("example", Assert.Single(Discover()).Id);
        Assert.Empty(_warnings);
    }

    [Fact]
    public void DiscoveryUsesRuntimeTraversalAndEmptyListsUseDefaults()
    {
        Write("bin/excluded", Skill("excluded"));
        Write(".git/excluded", Skill("excluded"));
        Write("node_modules/excluded", Skill("excluded"));
        Write("nested/skills/visible", Skill("visible",
            "repoyak.advertise: \"true\"\nrepoyak.tags: ', , '\nrepoyak.examples: '| |'"));
        var skill = Assert.Single(Discover());
        Assert.Equal("visible", skill.Id);
        Assert.Equal(new[] { "skill" }, skill.Tags);
        Assert.Null(skill.Examples);
        Assert.Empty(_warnings);
    }

    [Theory]
    [InlineData("Example")]
    [InlineData("-example")]
    [InlineData("example-")]
    [InlineData("two--words")]
    [InlineData("under_score")]
    [InlineData("two words")]
    [InlineData("''")]
    [InlineData("123")]
    [InlineData("mismatch")]
    public void InvalidNamesAreWithheld(string name)
    {
        Write("example", Skill(name));
        Assert.Empty(Discover());
        Assert.Single(_warnings);
    }

    [Fact]
    public void NameLengthUnicodeAndOrdinalOrdering()
    {
        Write(new string('a', 64), Skill(new string('a', 64)));
        Write(new string('b', 65), Skill(new string('b', 65)));
        Write("éclair", Skill("éclair"));
        Write("zebra", Skill("zebra"));
        Assert.Equal(new[] { new string('a', 64), "zebra", "éclair" }, Discover().Select(s => s.Id));
        Assert.Single(_warnings);
    }

    [Fact]
    public void DuplicateAndReservedNamesAreAllWithheldAndWarnWithPaths()
    {
        var paths = new[]
        {
            Write("one/example", Skill("example")),
            Write("two/example", Skill("example")),
            Write("three/EXAMPLE", Skill("EXAMPLE")),
            Write("agentic-workspace", Skill("agentic-workspace"))
        };
        Assert.Empty(Discover());
        Assert.All(paths, path => Assert.Contains(_warnings, warning => warning.Contains(path)));
    }

    [Theory]
    [InlineData("''")]
    [InlineData("'   '")]
    public void EmptyOverrideIsWithheldRatherThanFallingBack(string value)
    {
        Write("example", Skill("example", $"repoyak.advertise: \"true\"\nrepoyak.description: {value}"));
        Assert.Empty(Discover());
        Assert.Single(_warnings);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(33)]
    public void SkillCountIsLimitedAfterOrdinalSort(int count)
    {
        for (var i = count - 1; i >= 0; i--) Write($"skill-{i:00}", Skill($"skill-{i:00}"));
        var skills = Discover();
        Assert.Equal(32, skills.Count);
        Assert.Equal(Enumerable.Range(0, 32).Select(i => $"skill-{i:00}"), skills.Select(s => s.Id));
        Assert.Equal(count == 32 ? 0 : 1, _warnings.Count);
        if (count > 32) Assert.Contains("skill-32", Assert.Single(_warnings));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LimitsWarnOncePerSkillPerLimitAndDoNotModifyFile(int excess)
    {
        var description = new string('d', 300 + excess);
        var tags = string.Join(",", Enumerable.Range(0, 10 + excess).Select(i => i + new string('t', 99 + excess)));
        var examples = string.Join("|", Enumerable.Range(0, 5 + excess).Select(i => i + new string('e', 99 + excess)));
        var path = Write("example", Skill("example",
            $"repoyak.advertise: \"true\"\nrepoyak.tags: '{tags}'\nrepoyak.examples: '{examples}'", description));
        var original = File.ReadAllText(path);
        var skill = Assert.Single(Discover());
        Assert.Equal(300, skill.Description.Length);
        Assert.Equal(10, skill.Tags.Count);
        Assert.Equal(5, skill.Examples!.Count);
        Assert.All(skill.Tags.Concat(skill.Examples), text => Assert.True(text.Length <= 100));
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Equal(excess == 0 ? 0 : 5, _warnings.Count);
        if (excess > 0)
        {
            foreach (var limit in new[] { "300 description", "10 tags", "5 examples",
                "100 characters per tags", "100 characters per examples" })
                Assert.Single(_warnings, warning => warning.Contains(limit));
        }
        Assert.All(_warnings, warning =>
        {
            Assert.Contains("test-agent", warning);
            Assert.Contains("example", warning);
        });
    }

    [Fact]
    public void UnicodeTruncationCountsScalarsWithoutSplittingSurrogates()
    {
        var text = string.Concat(Enumerable.Repeat("\U0001F680", 301));
        Write("example", Skill("example",
            $"repoyak.advertise: \"true\"\nrepoyak.tags: '{text}'\nrepoyak.examples: '{text}'", text));
        var skill = Assert.Single(Discover());
        Assert.Equal(300, skill.Description.EnumerateRunes().Count());
        Assert.Equal(100, Assert.Single(skill.Tags).EnumerateRunes().Count());
        Assert.Equal(100, Assert.Single(skill.Examples!).EnumerateRunes().Count());
        Assert.DoesNotContain("\uFFFD", Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(skill.Description)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinkedOutsideSkillsAreExcluded(bool directoryLink)
    {
        var outside = Path.Combine(Path.GetTempPath(), $"outside-{Guid.NewGuid():N}");
        Directory.CreateDirectory(outside);
        var link = Path.Combine(_root, directoryLink ? "linked" : "SKILL.md");
        try
        {
            var target = Path.Combine(outside, "SKILL.md");
            File.WriteAllText(target, $"---\n{Skill("outside")}\n---\n");
            if (directoryLink) Directory.CreateSymbolicLink(link, outside);
            else File.CreateSymbolicLink(link, target);
            Write("inside", Skill("inside"));
            Assert.Equal("inside", Assert.Single(Discover()).Id);
        }
        finally
        {
            if (directoryLink && Directory.Exists(link)) Directory.Delete(link);
            else if (File.Exists(link)) File.Delete(link);
            Directory.Delete(outside, true);
        }
    }

    [Fact]
    public void OutsideDirectoryJunctionIsExcludedOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var outside = Path.Combine(Path.GetTempPath(), $"junction-{Guid.NewGuid():N}");
        Directory.CreateDirectory(outside);
        var link = Path.Combine(_root, "outside");
        try
        {
            File.WriteAllText(Path.Combine(outside, "SKILL.md"), $"---\n{Skill("outside")}\n---\n");
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                Environment.GetEnvironmentVariable("ComSpec")!,
                $"/c mklink /J \"{link}\" \"{outside}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
            Assert.Empty(Discover());
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            Directory.Delete(outside, true);
        }
    }

    public void Dispose() => Directory.Delete(_root, true);
}
