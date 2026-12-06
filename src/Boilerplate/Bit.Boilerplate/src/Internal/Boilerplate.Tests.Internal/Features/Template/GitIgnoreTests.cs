namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class GitIgnoreTests
{
    /// <summary>
    /// Both pipelines write the android release keystore into <c>src/Client/Boilerplate.Client.Maui/</c>, and
    /// a developer reproducing a signed build locally puts their own there. A `git add .` then
    /// commits the play store upload key, which cannot be quietly rotated once it is public - recovery needs a
    /// Google-assisted key reset. The <c>.gitignore</c> a new project starts with is the template's.
    /// </summary>
    [TestMethod]
    public void GitIgnore_Should_CoverSigningMaterial()
    {
        var rules = File.ReadAllLines(Path.Combine(TemplateTree.Root, ".gitignore")).Select(line => line.Trim()).ToHashSet();

        string[] missing = [.. ((string[])["*.keystore", "*.jks", "*.p12", "*.p8", "*.pfx"]).Where(pattern => rules.Contains(pattern) is false)];

        Assert.IsEmpty(missing,
            $".gitignore has no rule for {string.Join(", ", missing)}. cd-template.yml materialises Boilerplate.keystore " +
            "into a tracked source directory, and the documented local workflow puts a real one at the same path.");
    }
}
