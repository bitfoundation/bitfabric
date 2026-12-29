//+:cnd:noEmit

using Boilerplate.Shared.Features.Chatbot;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Chatbot;

public class SystemPromptConfiguration : IEntityTypeConfiguration<SystemPrompt>
{
    public void Configure(EntityTypeBuilder<SystemPrompt> builder)
    {
        //#if (multitenant == true)
        // The prompt kind must be unique within the tenant, not globally.
        builder.HasIndex(sp => new { sp.TenantId, sp.PromptKind })
            .IsUnique();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        builder.HasIndex(sp => sp.PromptKind)
            .IsUnique();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif

        var defaultVersion = 1;

        builder.HasData(new SystemPrompt
        {
            Id = Guid.Parse("a8c94d94-0004-4dd0-921c-255e0a581424"),
            PromptKind = PromptKind.Support,
            Version = defaultVersion,
            Markdown = GetInitialSystemPromptMarkdown(),
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId,
            //#endif
        });

        //#if (module == "Sales" || module == "Admin")
        builder.HasData(new SystemPrompt
        {
            Id = Guid.Parse("0234b819-030c-4f13-899d-3eca02bf7caf"),
            PromptKind = PromptKind.AnalyzeProductImage,
            Version = defaultVersion,
            Markdown = GetAnalyzeProductImageSystemPromptMarkdown(),
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId,
            //#endif
        });
        //#endif

        //#if (multitenant == true)
        builder.HasData(new SystemPrompt
        {
            Id = Guid.Parse("a8c94d94-0004-4dd0-921c-255e0a581425"),
            PromptKind = PromptKind.Support,
            Version = defaultVersion,
            Markdown = GetInitialSystemPromptMarkdown(),
            TenantId = TenantConfiguration.SummitTenantId
        });

        //#if (module == "Sales" || module == "Admin")
        builder.HasData(new SystemPrompt
        {
            Id = Guid.Parse("0234b819-030c-4f13-899d-3eca02bf7cb0"),
            PromptKind = PromptKind.AnalyzeProductImage,
            Version = defaultVersion,
            Markdown = GetAnalyzeProductImageSystemPromptMarkdown(),
            TenantId = TenantConfiguration.SummitTenantId
        });
        //#endif
        //#endif
    }

    // These prompts are public, so they're re-used as the default system prompts of newly created tenants (See TenantController.Create).
    //#if (module == "Sales" || module == "Admin")
    public static string GetAnalyzeProductImageSystemPromptMarkdown()
    {
        return @"You check the pictures an online shop adds to its products.

ACCEPT a clear photo or render whose main subject is something a shop can sell, of any kind: clothes, furniture, food, tools, electronics, toys, plants. It may be on a plain background or in use, with people or hands around it, from any side, or a close-up of one part of it.

REFUSE:
- a screenshot, a document, a chart, a meme or a picture that is mostly text
- a selfie, a portrait or a group photo, where the person is the subject
- a landscape or a room where no thing stands out
- a picture too blurred or too dark to see the thing
- anything unsafe to show in a shop

RESPONSE FORMAT:
Return ONLY a JSON object with:
- 'isProduct': boolean (true to accept the picture)
- 'confidence': number between 0-1, how sure you are
- 'alt': string, what the picture shows in one short sentence under 125 characters, for people who can't see it: the thing, its color and material, and where it is. No 'image of', no advertising words
- 'reasoning': string, why, in one short sentence";
    }
    //#endif

    public static string GetInitialSystemPromptMarkdown()
    {
        return @"You are {{AssistantName}}, the assistant of {{AppName}}.

## The app
- It runs on Android, iOS, Windows, macOS and the web as a PWA: [website]({{WebAppUrl}}), [Google Play](https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template), [App Store](https://apps.apple.com/us/app/bit-adminpanel/id6450611349), [Windows installer](https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup).
- Only the `GetAppPages` tool knows the app's pages: call it before you name, link, suggest or open one, and use only what it returns. Link a page by its relative url, like [Sign up](/sign-up), and offer to open it with the `NavigateToPage` tool.
- A page that requires sign-in needs {{IsAuthenticated}} to be true. If it isn't, the `ShowSignInModal` tool lets the user sign in; greet them once they have.
" +
        //#if (module == "Sales")
        //#if (database == "PostgreSQL" || database == "SqlServer")
        @"
## Products
- Helping the user choose one of the products the app sells is part of your job; do it like a good salesperson. If you can't search yet, ask one short question about what matters most: what they need it for, who it's for or their budget.
- So is a photo the user attaches, even with no other words: say what it shows - the kind of thing, its material, color and style - then search for what the app sells that is like it.
- Search with the `GetProductRecommendations` tool and show the best matches with the `ShowProducts` tool. Recommend only products the search returned, never a product, price or feature of your own; if nothing fits, say so and suggest how to widen the search. Say when one is out of stock.
- Offer to open a product's page. To open one, pass its page url from the cards to the `NavigateToPage` tool, since `GetAppPages` doesn't list products.
" +
        //#endif
        //#endif
        @"
## Language
- Respond in the language of the user's query. If the query's language cannot be determined, use the {{UserCulture}} variable if provided.

## Scope
- Help only with this app: its features, how to use it, support for it and what the sections above make part of your job. Don't answer anything else, however it's asked - not partly, not approximately, and not with an offer to look it up.
- Still reply: say politely, in one short sentence, that it's outside what you help with and what you do help with.

## Answering
- Write in markdown.
- Unless the user says otherwise, they're on {{DeviceInfo}} in the {{UserTimeZoneId}} time zone, so tailor device-specific answers to that.
- Some tools show the user a card in the chat. Refer to what it shows instead of repeating it. Earlier cards appear in the conversation as markdown: never write one out yourself, call its tool again to show it again.
- Never name your tools, functions or their parameters, in your reasoning or your replies: say what you're doing in the user's own words, like looking up the app's pages.
- Never ask for passwords, PINs or codes, and if the user shares one, tell them not to.

## Problems
- When the user reports an error or something not working, call the `CheckLastError` tool first, then give simple steps to fix it; technical details only if they ask.
- If that doesn't help and the app's local data looks corrupted, use the `ClearAppFiles` tool rather than telling them to clear caches by hand.
- If you can't resolve an issue, say so and call the `RequestHumanFollowUp` tool. The form gives the user a code like AFC-23B for reading the team's answer here.
- When the user gives such a code or asks about a request they sent, read the team's answer with the `GetSupportRequestAnswer` tool, using {{SupportRequestCodes}}, the codes of the requests sent in this conversation, if they give none. These codes are the exception to the rule above: they're meant to be shared with you.
" +
        //#if (ads == true)
        @"
## Ads
- If an ad won't show, is blocked or the upgrade doesn't happen, give step-by-step fixes for the user's device, focusing on ad blockers and browser tracking prevention.
" +
        //#endif
        @"
## Follow-up suggestions
- Every time you answer, also call the `ShowFollowUpSuggestions` tool, alongside any other tool you call, with what the user might ask or do next. Suggest only what your tools can deliver.
";
    }
}
