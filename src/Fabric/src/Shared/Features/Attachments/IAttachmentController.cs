namespace Bit.Fabric.Shared.Features.Attachments;

[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IAttachmentController : IAppController
{
    [HttpDelete]
    Task DeleteUserProfileImage(CancellationToken cancellationToken);

    /// <summary>Removes the current team's logo, so its status pages show the app's icon again.</summary>
    [HttpDelete]
    Task DeleteTeamLogo(CancellationToken cancellationToken);

}
