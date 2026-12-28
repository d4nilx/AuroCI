using AuroCI.Core.Templates;
using AuroCI.Core.Templates.Node;
using YamlDotNet.RepresentationModel;

namespace AuroCI.Tests;

public class TemplateTest
{
    private const string ProjectName = "MyApp";

    // Finds every template by reflection, so new templates are covered automatically.
    private static readonly Dictionary<string, BaseTemplate> Templates =
        typeof(BaseTemplate).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(BaseTemplate)) && !t.IsAbstract && t != typeof(NodeTemplate))
            .Select(t => (Key: t.Name, Template: (BaseTemplate)Activator.CreateInstance(t)!))
            .Concat(Enum.GetValues<NodeProjectType>()
                .Select(n => (Key: $"Node{n}", Template: (BaseTemplate)new NodeTemplate(n))))
            .ToDictionary(x => x.Key, x => x.Template);

    public static TheoryData<string> TemplateKeys => new(Templates.Keys);

    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Generate_FileName_IsRecognizedByGitHub(string key)
    {
        Assert.Matches(@"^[a-z0-9-]+\.ya?ml$", Templates[key].Name);
    }

    [Fact]
    public void Generate_FileNames_AreUnique()
    {
        var names = Templates.Values.Select(t => t.Name).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Generate_ProducesValidWorkflow(string key)
    {
        var root = Parse(Generate(key));

        Assert.Contains(ProjectName, Scalar(root, "name"));

        var on = Assert.IsType<YamlMappingNode>(root["on"]);
        foreach (var trigger in new[] { "push", "pull_request" })
        {
            var branches = Assert.IsType<YamlSequenceNode>(on[trigger]["branches"]);
            Assert.Equal("main", Assert.IsType<YamlScalarNode>(Assert.Single(branches)).Value);
        }

        var jobs = Assert.IsType<YamlMappingNode>(root["jobs"]);
        Assert.NotEmpty(jobs.Children);

        foreach (var job in jobs.Children.Values.Cast<YamlMappingNode>())
        {
            Assert.False(string.IsNullOrWhiteSpace(Scalar(job, "runs-on")));
            Assert.NotEmpty(Assert.IsType<YamlSequenceNode>(job["steps"]));
        }

        // Every step must do exactly one thing: call an action or run a command.
        Assert.All(Steps(root), step => Assert.True(Has(step, "uses") ^ Has(step, "run")));
    }

    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Generate_LeavesNoBrokenPlaceholders(string key)
    {
        var yaml = Generate(key);

        Assert.DoesNotContain("projectName", yaml);
        Assert.DoesNotContain("{{{", yaml);
        Assert.DoesNotContain("}}}", yaml);
    }

    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Generate_UploadArtifactSteps_HaveNameAndPath(string key)
    {
        var uploads = Steps(Parse(Generate(key)))
            .Where(s => Has(s, "uses") && Scalar(s, "uses").StartsWith("actions/upload-artifact@"));

        Assert.All(uploads, step =>
        {
            var with = Assert.IsType<YamlMappingNode>(step["with"]);
            Assert.False(string.IsNullOrWhiteSpace(Scalar(with, "name")));
            Assert.False(string.IsNullOrWhiteSpace(Scalar(with, "path")));
        });
    }

    // The build step uses Release, so "dotnet test --no-build" must look for Release too.
    [Theory]
    [MemberData(nameof(TemplateKeys))]
    public void Generate_DotnetTestWithoutBuild_UsesReleaseConfiguration(string key)
    {
        var commands = Steps(Parse(Generate(key)))
            .Where(s => Has(s, "run"))
            .Select(s => Scalar(s, "run"))
            .Where(c => c.Contains("dotnet test") && c.Contains("--no-build"));

        Assert.All(commands, c => Assert.Contains("-c Release", c));
    }

    private static string Generate(string key)
    {
        using var fixture = new TempDirectoryFixture();
        var template = Templates[key];

        template.Generate(ProjectName, fixture.Path);

        return File.ReadAllText(Path.Combine(fixture.Path, ".github", "workflows", template.Name));
    }

    private static YamlMappingNode Parse(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return Assert.IsType<YamlMappingNode>(Assert.Single(stream.Documents).RootNode);
    }

    private static IEnumerable<YamlMappingNode> Steps(YamlMappingNode root) =>
        ((YamlMappingNode)root["jobs"]).Children.Values
            .SelectMany(job => (YamlSequenceNode)job["steps"])
            .Cast<YamlMappingNode>();

    private static bool Has(YamlMappingNode node, string key) => node.Children.ContainsKey(key);

    private static string Scalar(YamlMappingNode node, string key) =>
        Assert.IsType<YamlScalarNode>(node[key]).Value ?? "";
}
