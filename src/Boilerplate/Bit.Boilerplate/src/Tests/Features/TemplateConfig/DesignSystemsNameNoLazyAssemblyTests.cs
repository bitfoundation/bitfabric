using System.Xml.Linq;

namespace Boilerplate.Tests.Features.TemplateConfig;

[TestClass]
public class DesignSystemsNameNoLazyAssemblyTests
{
    /// <summary>
    /// <c>AppBitParams</c> builds the design system's defaults as the app starts, before a WebAssembly app has loaded any
    /// <c>BlazorWebAssemblyLazyLoad</c> assembly, so a default from one of them fails the app's start in a published
    /// WebAssembly app only: Blazor Server, the native apps and an AOT build load everything up front.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void DesignSystemsNameNoLazyAssembly()
    {
        var csproj = Path.Combine(GetSolutionRoot(), "src", "Client", "Boilerplate.Client.Web", "Boilerplate.Client.Web.csproj");
        var lazyAssemblies = XDocument.Load(csproj)
            .Descendants("BlazorWebAssemblyLazyLoad")
            .Select(item => Path.GetFileNameWithoutExtension((string)item.Attribute("Include")!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.IsGreaterThan(0, lazyAssemblies.Count, "Client.Web.csproj parsed to no lazy assemblies: the parser, not the project, is broken.");

        var failures = (from designSystem in AppDesignSystems.All
                        from parameters in designSystem.CreateParameters()
                        let assembly = parameters.GetType().Assembly.GetName().Name!
                        where lazyAssemblies.Contains(assembly)
                        select $"{designSystem.Name}: {parameters.GetType().Name} is in {assembly}, which loads lazily").ToArray();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    private static string GetSolutionRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Client", "Boilerplate.Client.Web")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("The folder holding src/Client/Boilerplate.Client.Web wasn't found above the test binaries.");
    }
}
