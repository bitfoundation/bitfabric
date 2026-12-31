using System.Reflection;
using Boilerplate.Shared.Infrastructure.Services.Contracts;

namespace Boilerplate.Tests.Features.Json;

[TestClass]
public class EveryCallFindsItsJsonTypesTests
{
    /// <summary>
    /// The app reads and writes json with generated code only, so a type a call takes or returns without its
    /// [JsonSerializable] line fails the call in the app while everything builds.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void EveryCall_Should_FindItsJsonTypes()
    {
        var options = new JsonSerializerOptions(AppJsonContext.Default.Options);
        options.TypeInfoResolverChain.Add(IdentityJsonContext.Default);

        var controllers = typeof(IAppController).Assembly.GetTypes()
            .Where(type => type.IsInterface && type != typeof(IAppController) && type.IsAssignableTo(typeof(IAppController)))
            .ToArray();

        var missing = controllers.SelectMany(controller => controller.GetMethods())
            .SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(AnswerOf(method)))
            .Where(type => type != typeof(CancellationToken) && type != typeof(void) && type.IsEnum is false) // An enum is a part of the address.
            .Distinct()
            .Where(type => options.TryGetTypeInfo(type, out _) is false)
            .ToArray();

        Assert.IsNotEmpty(controllers);
        Assert.IsEmpty(missing, $"Without a [JsonSerializable] line: {string.Join(", ", missing.Select(type => type.ToString()))}");
    }

    private static Type AnswerOf(MethodInfo method)
    {
        if (method.ReturnType == typeof(Task))
            return typeof(void);

        return method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)
            ? method.ReturnType.GetGenericArguments()[0]
            : method.ReturnType;
    }
}
