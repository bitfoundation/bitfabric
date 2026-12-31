namespace System.Net.Http;

public static class HttpRequestExtensions
{
    private static readonly ConcurrentDictionary<(Type ControllerType, string ActionName, string ParameterTypes, Type Subject), bool> apiChecks = new();

    extension(HttpRequestMessage request)
    {
        /// <summary>
        /// <inheritdoc cref="AuthorizedApiAttribute"/>
        /// </summary>
        public bool HasAuthorizedApiAttribute()
        {
            return request.HasApiAttribute<AuthorizedApiAttribute>();
        }

        /// <summary>
        /// <see cref="ExternalApiAttribute"/>
        /// </summary>
        public bool HasExternalApiAttribute()
        {
            return request.HasApiAttribute<ExternalApiAttribute>();
        }

        /// <summary>
        /// Whether the caller, a controller's interface, takes the answer as one value. An <see cref="IAsyncEnumerable{T}"/> is
        /// read item by item, while the server still writes it.
        /// </summary>
        public bool HasWholeAnswer()
        {
            return request.CheckApi(typeof(IAsyncEnumerable<>),
                (_, method) => (method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(IAsyncEnumerable<>)) is false);
        }

        private bool HasApiAttribute<TApiAttribute>()
            where TApiAttribute : Attribute
        {
            return request.CheckApi(typeof(TApiAttribute),
                (controllerType, method) => controllerType.GetCustomAttribute<TApiAttribute>(inherit: true) is not null || method.GetCustomAttribute<TApiAttribute>() is not null);
        }

        /// <summary>The kept answer of <paramref name="check"/>, or false for a request no controller's interface sent.</summary>
        private bool CheckApi(Type subject, Func<Type, MethodInfo, bool> check)
        {
            if (request.Options.TryGetValue(new(RequestOptionNames.IControllerType), out Type? controllerType) is false)
                return false;

            var actionName = (string)request.Options.GetValueOrDefault(RequestOptionNames.ActionName)!;
            var parameterTypes = ((Dictionary<string, Type>)request.Options.GetValueOrDefault(RequestOptionNames.ActionParametersInfo)!).Select(p => p.Value).ToArray();

            return apiChecks.GetOrAdd((controllerType!, actionName, string.Join(',', parameterTypes.Select(t => t.FullName)), subject),
                _ => check(controllerType!, controllerType!.GetMethod(actionName, parameterTypes)!));
        }
    }
}
