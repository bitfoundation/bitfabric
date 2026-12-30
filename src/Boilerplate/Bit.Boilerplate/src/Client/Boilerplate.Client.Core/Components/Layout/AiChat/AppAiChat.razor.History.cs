//+:cnd:noEmit
using Boilerplate.Shared.Features.Chatbot;

namespace Boilerplate.Client.Core.Components.Layout.AiChat;

// Keeps the conversation on the device so closing the app doesn't start it over: one record, the conversation as
// Bit.BlazorUI.AI writes it (BitAiConversationSerializer), its images by address rather than by their bytes, under its
// owner's id - so a tab that writes it as another hands the device over can't put it under the next owner's name. IndexedDB
// rather than local storage: answers are markdown, and local storage has ~5MB per origin and writes on the UI thread.
// Nothing here is uploaded - what leaves the device is the conversation each question already carries.
// To store it on the server instead, only RestoreHistory, SaveHistory and ForgetHistory need a new body.
public partial class AppAiChat
{
    /// <summary>The database the conversation lives in. ClearAppFilesService deletes it by this name.</summary>
    internal const string HistoryDatabase = "ai-chat-conversation";

    private const string ConversationStore = "conversation";
    private const string OwnerStore = "owner";
    private const string OwnerKey = "userId";

    /// <summary>Stands in for the user id while signed out, so "nothing stored" differs from "stored by nobody".</summary>
    private const string AnonymousOwner = "anonymous";

    [AutoInject] private IndexedDb indexedDb = default!;

    private IndexedDbHandle? historyDb;

    /// <summary>
    /// Who the stored conversation belongs to. Null means not read yet rather than owned by nobody (signed out is
    /// <see cref="AnonymousOwner"/>), so no change of hands may be acted on before <see cref="RestoreHistory"/> fills it in.
    /// </summary>
    private string? historyOwner;

    private string? conversationOwner;

    /// <summary>Changes with the hands the chat is in, so the next owner gets a BitAiChat of its own (See AppAiChat.razor).</summary>
    private int chatGeneration;

    /// <summary>
    /// Who is at the device now; signed out counts as an owner. Read from the authentication state rather than the
    /// cascading CurrentUser, which is null until MainLayout has fetched the profile over http - taking that at face value
    /// would throw a signed-in user's own conversation away on every rebuild.
    /// </summary>
    private async Task<string> CurrentHistoryOwner()
    {
        var user = (await AuthenticationStateTask).User;

        if (user.IsAuthenticated() is false) return AnonymousOwner;

        //#if (multitenant == true)
        if (user.GetTenantId() is Guid tenantId) return $"{user.GetUserId()}/{tenantId}";
        //#endif

        return user.GetUserId().ToString();
    }

    /// <summary>Whether it is the same person going on: signing in part way through.</summary>
    private static bool CarriesOn(string previousOwner, string owner)
    {
        //#if (multitenant == true)
        if (owner.StartsWith($"{previousOwner}/", StringComparison.Ordinal)) return true;
        //#endif

        return previousOwner is AnonymousOwner;
    }

    /// <summary>The conversation kept on this device, when it's the current user's; a new one otherwise.</summary>
    private async Task<BitAiConversation?> RestoreHistory()
    {
        BitAiConversation? conversation = null;

        await TryHistory("restore", async () =>
        {
            if (await indexedDb.IsSupported() is false) return;

            await OpenHistory();

            historyOwner = await historyDb!.Get<string>(OwnerStore, OwnerKey);

            if (historyOwner is null)
            {
                await ClaimHistory(conversationJson: null);
                return;
            }

            var isSameOwner = historyOwner == await CurrentHistoryOwner();

            // Only the writer is shown it; anyone else at this device - including nobody, after a sign out - gets a
            // fresh one.
            if (isSameOwner is false && CarriesOn(historyOwner, await CurrentHistoryOwner()) is false)
            {
                await ForgetHistory();
                return;
            }

            var json = await historyDb.Get<string>(ConversationStore, historyOwner);

            if (json is { Length: > 0 })
            {
                conversation = BitAiConversationSerializer.FromJson(json);
            }

            if (isSameOwner is false)
            {
                await ClaimHistory(json);
            }
        });

        conversationOwner = historyOwner ?? await CurrentHistoryOwner();

        return conversation;
    }

    private async Task OpenHistory()
    {
        historyDb = await indexedDb.Open(HistoryDatabase, version: 1, stores:
        [
            new() { Name = ConversationStore },
            new() { Name = OwnerStore }
        ], onVersionChange: CloseHistory);
    }

    /// <summary>
    /// Follows the conversation from one owner to the next: signing in part way through is the same person carrying on,
    /// any other change of hands is somebody else. Does nothing until <see cref="RestoreHistory"/> has said who the
    /// owner is.
    /// </summary>
    private Task SyncHistoryOwner() => TryHistory("hand over", async () =>
    {
        if (conversationOwner is null) return;

        var owner = await CurrentHistoryOwner();

        if (conversationOwner == owner) return;

        var previousOwner = conversationOwner;
        conversationOwner = owner;

        if (CarriesOn(previousOwner, owner))
        {
            if (historyDb is not null)
            {
                await ClaimHistory(session is null ? null : ConversationJson());
            }

            return;
        }

        try
        {
            await Clear(); // Forgets the stored one too, under the current owner's name.

            // What the previous owner typed or picked and didn't send isn't part of the conversation, so it goes with the
            // composer that holds it. The session carries on under the new one.
            chatGeneration++;
        }
        catch
        {
            if (conversationOwner == owner)
            {
                conversationOwner = previousOwner;
            }

            throw;
        }
    });

    /// <summary>Keeps the conversation as it is now, its newest <see cref="AiChatProtocol.MaxHistory"/> messages: anything older would only be read off the disk to be dropped.</summary>
    private Task SaveHistory() => TryHistory("save", async () =>
    {
        if (historyDb is null || session is null || historyOwner is null) return;

        // Another tab handed the stored conversation to someone else, so this one stops writing. A write that slips in
        // as it does lands under its own owner's id, which the next owner never reads.
        if (await historyDb.Get<string>(OwnerStore, OwnerKey) != historyOwner)
        {
            CloseHistory();
            return;
        }

        await historyDb.Put(ConversationStore, ConversationJson(), historyOwner);
    });

    private string ConversationJson()
    {
        var snapshot = BitAiConversationSerializer.ToSnapshot(session!.Conversation);

        return BitAiConversationSerializer.ToJson(snapshot with { Messages = [.. snapshot.Messages.TakeLast(AiChatProtocol.MaxHistory)] });
    }

    /// <summary>Throws the stored conversation away, leaving it owned by whoever is at the device now.</summary>
    private Task ForgetHistory() => TryHistory("forget", async () =>
    {
        if (historyOwner is null) return;

        if (historyDb is null) await OpenHistory(); // Signing out deleted it (See AuthManager.ClearTokens)

        historyOwner = await CurrentHistoryOwner();

        // One batch, so the conversation can never outlive the name it was stored under.
        await historyDb!.Transact([IndexedDbOperation.Clear(ConversationStore),
                                   IndexedDbOperation.Put(OwnerStore, historyOwner, OwnerKey)]);
    });

    /// <summary>
    /// Lets the database go when something else needs it to itself - another tab, or Clear app files deleting it,
    /// which stays blocked while this connection is open. The conversation carries on unstored.
    /// </summary>
    private void CloseHistory()
    {
        var closing = historyDb;

        historyDb = null;

        _ = closing?.DisposeAsync();
    }

    /// <summary>
    /// Makes whoever is at the device now the owner of what is stored. Signing in part way through carries the conversation
    /// on, so it moves to the new owner's id in the same batch, and a reload finds it there.
    /// </summary>
    private async Task ClaimHistory(string? conversationJson)
    {
        historyOwner = await CurrentHistoryOwner();

        await historyDb!.Transact([IndexedDbOperation.Clear(ConversationStore),
                                   IndexedDbOperation.Put(OwnerStore, historyOwner, OwnerKey),
                                   .. string.IsNullOrEmpty(conversationJson) ? [] : new[] { IndexedDbOperation.Put(ConversationStore, conversationJson, historyOwner) }]);
    }

    /// <summary>
    /// Storing the conversation is a convenience, so a browser that refuses - private mode, no quota, storage blocked -
    /// must still leave a working chat. The first refusal ends it for this session.
    /// </summary>
    private async Task TryHistory(string what, Func<Task> operation)
    {
        try
        {
            await operation();
        }
        catch (Exception exp)
        {
            // Closed rather than just dropped: an operation can fail with the database open, and a connection left open
            // blocks deleteDatabase - which is how ClearAppFilesService deletes this one.
            CloseHistory();

            logger.LogWarning(exp, "Failed to {Operation} the conversation stored on this device.", what);
        }
    }
}
