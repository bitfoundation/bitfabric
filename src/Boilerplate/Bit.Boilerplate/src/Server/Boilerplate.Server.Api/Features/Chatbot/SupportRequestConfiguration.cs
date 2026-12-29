namespace Boilerplate.Server.Api.Features.Chatbot;

public class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> builder)
    {
        builder.HasIndex(request => request.Code)
               .IsUnique();

        builder.HasOne(request => request.User)
               .WithMany()
               .HasForeignKey(request => request.UserId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
