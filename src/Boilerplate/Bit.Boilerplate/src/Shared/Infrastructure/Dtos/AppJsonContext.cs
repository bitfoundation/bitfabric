//+:cnd:noEmit
//#if (sample == true && offlineDb != true)
using Boilerplate.Shared.Features.Todo;
//#endif
//#if (module == "Admin")
using Boilerplate.Shared.Features.Dashboard;
//#endif
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
//#endif
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif
//#if (signalR == true)
using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Shared.Infrastructure.Dtos.SignalR;
//#endif
using Boilerplate.Shared.Features.Statistics;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Features.Identity.OAuth.Dtos;
using Boilerplate.Shared.Features.AppSettings.Dtos;
using Boilerplate.Shared.Features.Audit.Dtos;
using Boilerplate.Shared.Features.BackgroundJobs.Dtos;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Shared.Infrastructure.Dtos;

/// <summary>
/// https://devblogs.microsoft.com/dotnet/try-the-new-system-text-json-source-generator/
/// </summary>
[JsonSourceGenerationOptions(
  AllowTrailingCommas = true,
  PropertyNameCaseInsensitive = true,
  GenerationMode = JsonSourceGenerationMode.Default,
  PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase

)]


[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(Dictionary<string, string?>))]
[JsonSerializable(typeof(TimeSpan))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(Guid[]))]
[JsonSerializable(typeof(IAsyncEnumerable<string>))] // DiagnosticController.PerformDiagnostic
[JsonSerializable(typeof(GitHubStats))]
[JsonSerializable(typeof(NugetStatsDto))]
[JsonSerializable(typeof(AppProblemDetails))]
[JsonSerializable(typeof(HealthReportDto))]
[JsonSerializable(typeof(DeploymentConfigurationDto))]
[JsonSerializable(typeof(BitFabricSettingsDto))]
[JsonSerializable(typeof(OAuthAuthorizeRequestDto))]
[JsonSerializable(typeof(OAuthConsentDto))]
[JsonSerializable(typeof(OAuthApprovalDto))]
[JsonSerializable(typeof(OAuthClientDto))]
[JsonSerializable(typeof(List<OAuthClientDto>))]
[JsonSerializable(typeof(RevokeOAuthClientRequestDto))]
[JsonSerializable(typeof(AppSettingsDto))]
[JsonSerializable(typeof(AppSettingRowDto))]
[JsonSerializable(typeof(PagedResponse<AuditEntryDto>))]
[JsonSerializable(typeof(List<AuditPersonDto>))]
[JsonSerializable(typeof(BackgroundJobsOverviewDto))]
[JsonSerializable(typeof(BackgroundJobsHistoryDto))]
[JsonSerializable(typeof(PagedResponse<BackgroundJobDto>))]
[JsonSerializable(typeof(BackgroundJobDetailsDto))]
[JsonSerializable(typeof(List<RecurringJobDto>))]
//#if (notification == true)
[JsonSerializable(typeof(PushNotificationSubscriptionDto))]
//#endif
//#if (sample == true && offlineDb != true)
[JsonSerializable(typeof(TodoItemDto))]
[JsonSerializable(typeof(PagedResponse<TodoItemDto>))]
[JsonSerializable(typeof(List<TodoItemDto>))]
//#endif
//#if (module == "Admin" || module == "Sales")
[JsonSerializable(typeof(CategoryDto))]
[JsonSerializable(typeof(List<CategoryDto>))]
[JsonSerializable(typeof(PagedResponse<CategoryDto>))]
[JsonSerializable(typeof(ProductDto))]
[JsonSerializable(typeof(List<ProductDto>))]
[JsonSerializable(typeof(PagedResponse<ProductDto>))]
[JsonSerializable(typeof(ProductRatingDto))]
[JsonSerializable(typeof(ProductReviewDto))]
[JsonSerializable(typeof(PagedResponse<ProductReviewDto>))]
//#endif
//#if (module == "Sales")
//#if (database == "PostgreSQL" || database == "SqlServer")
[JsonSerializable(typeof(List<ProductRecommendationDto>))]
[JsonSerializable(typeof(ShownProductsDto))]
//#endif
//#endif
//#if (module == "Admin")
[JsonSerializable(typeof(List<ProductsCountPerCategoryResponseDto>))]
[JsonSerializable(typeof(ReviewsSummaryResponseDto))]
//#endif

//#if (multitenant == true)
[JsonSerializable(typeof(TenantDto))]
[JsonSerializable(typeof(List<TenantDto>))]
[JsonSerializable(typeof(PagedResponse<TenantDto>))]
[JsonSerializable(typeof(TenantProfileDto))]
[JsonSerializable(typeof(InviteUserToTenantRequestDto))]
[JsonSerializable(typeof(CloseTenantRequestDto))]
[JsonSerializable(typeof(List<TenantInvitationDto>))]
//#endif
//#if (signalR == true)
[JsonSerializable(typeof(DiagnosticLogDto[]))]
[JsonSerializable(typeof(AiChatMessage))]
[JsonSerializable(typeof(List<SystemPromptDto>))]
[JsonSerializable(typeof(BackgroundJobProgressDto))]
[JsonSerializable(typeof(SynthesizeSpeechRequestDto))]
[JsonSerializable(typeof(TranscribeSpeechResponseDto))]
[JsonSerializable(typeof(StartVoiceCallRequestDto))]
[JsonSerializable(typeof(StartVoiceCallResponseDto))]
[JsonSerializable(typeof(HumanFollowUpRequestDto))]
[JsonSerializable(typeof(HumanFollowUpResponseDto))]
[JsonSerializable(typeof(PagedResponse<SupportRequestDto>))]
[JsonSerializable(typeof(AnswerSupportRequestDto))]
//#endif
public partial class AppJsonContext : JsonSerializerContext
{
}
