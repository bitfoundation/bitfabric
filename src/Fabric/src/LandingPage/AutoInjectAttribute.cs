// [mirror] AutoInject attribute - keep in sync with:
// - src/Shared/Infrastructure/Attributes/AutoInjectAttribute.cs
// Internal and compiled into each of the landing page's projects (See Directory.Build.props). [Embedded] hides it from the
// projects that reference them, so the Workbench, which references the app's projects as well, sees only the app's, and
// the AutoInject generator finds one attribute there.
namespace Microsoft.Extensions.DependencyInjection
{
    [Microsoft.CodeAnalysis.Embedded]
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
    internal sealed partial class AutoInjectAttribute : Attribute
    {
    }
}

namespace Microsoft.CodeAnalysis
{
    /// <summary>The compiler's own marker of a type no other assembly sees (See AutoInjectAttribute above).</summary>
    [Embedded]
    internal sealed partial class EmbeddedAttribute : Attribute
    {
    }
}
