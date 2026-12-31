namespace Boilerplate.Shared.Infrastructure.Exceptions;

/// <summary>
/// For what the app itself refuses. Thrown on the server it answers 500, so the api refuses with
/// <see cref="BadRequestException"/> or another <see cref="RestException"/>.
/// </summary>
public partial class DomainLogicException : KnownException
{
    public DomainLogicException(string message)
        : base(message)
    {
    }

    public DomainLogicException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public DomainLogicException(LocalizedString message)
        : base(message)
    {
    }

    public DomainLogicException(LocalizedString message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
