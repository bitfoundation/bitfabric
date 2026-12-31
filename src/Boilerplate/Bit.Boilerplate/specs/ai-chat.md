# AI chat

## Purpose

An assistant on every page of the app, behind a floating button, that answers questions about the app and acts on it for the user: opens a page, changes the theme or language, signs them in, looks into an error on their device. Users type, attach pictures, dictate, have answers read aloud and talk to it in voice calls. Admins shape what it says on the System prompts page. Something new the assistant should know is an edit to its system prompt, and something new it should do is a tool in `AppChatbot` (`GetAIFunctions`), not a second chatbot.

## Requirements

- **It answers about the app and nothing else.** The Support system prompt keeps it to the app's features, how to use them and support for them, and anything else gets one polite sentence saying what it does help with. It answers in the language of the question, falling back to the user's culture, tailors device answers to the user's device and time zone, never names its tools and never asks for a password or a code. Under each answer it offers up to 3 next questions to tap.
  - Acceptance: a tapped suggestion is sent as the user's own next question and answered.
- **It acts on the app.** Its tools open a page of the app (an address within the app only, and it learns the pages from the `PageUrls` constants that carry a `[Description]`; an address that is neither one of them nor under one opens nothing, and the assistant is told so), change the theme or language, show the sign-in modal and wait for it (the model then learns the user's full name, and nothing else of their profile), read the last error on the device, show a contact form and clear the app's files. The server runs every tool and the panel only shows them, each as a line in the user's language. An answer that did two or more such things shows them as steps, in the order they ran.
  - Acceptance: asked for dark mode, the app turns dark, and what the assistant wrote before and after the change shows in that order as one answer.
- **Clearing the app's files waits for the user's tap, every time.** An approval card lists what follows: signed out, this conversation deleted, the app restarted, and, during a call, the call ended. The floating button shows that a question is waiting while the panel is closed.
  - Acceptance: declined, or passed over for another question, nothing is cleared, the model is told so and the panel says it in one line. Approved, the conversation is gone from the device and the app restarts.
- **The floating button is a small dot display** in the app's accent color, and says what the chat is doing while its panel is closed: a speech bubble at rest, a ripple while an answer is on its way, and in a voice call a wider display with the voices' wave and the call's time. It can be dragged anywhere, stays there, and widens towards the page from either side.
  - Acceptance: an answer still streaming when the panel is closed shows on the button until it has come, a call's time reads right in every language, and the button's name says the same to a screen reader. The Workbench shows each state at `/pages/ai-chat-button`, and the chat with an answer of each kind at `/pages/ai-chat`.
- **It hands over to a person.** When it can't resolve an issue, it shows a contact form drafted with its summary of the conversation. A signed-in user is reached at their account; a signed-out one leaves an email or a phone number. Sending it keeps the request and shows its code, such as `AFC-23B`: 3 letters or digits, a dash and 3 more, without the ones that look alike. A user, or a signed-out address, sends at most 5 a minute.
  - Acceptance: a form nobody sent comes back after a reload still to be sent, and once sent it stays sent, with its code.
- **The team answers on the Support requests page** (`SupportRequests_Manage`, elevated access, `sessions.md`, `/pages/support-requests` in the Workbench): the unanswered first, the newest of them on top, each with its code, when it came, who asked and what for. A request opens in a panel, whole, with the answer to write as markdown. An answer can be changed later, and a request deleted after a confirmation. The team learns of a new request on that page alone.
  - Acceptance: an email address gets an email, in the language they asked in, that the answer is ready, with the code and a link to the app but not the answer; for a phone number alone the page says beforehand that nobody is told. Two people answering one request don't overwrite each other.
- **The chat gives the answer back by the code**, typed in any case, with or without the dash, and knows the codes of the requests sent in the same conversation. A signed-in user's request is read only by that user, signed in; a visitor's by whoever has its code. After 5 wrong codes in a quarter of an hour, the caller has to wait.
  - Acceptance: another user with the code is told to sign in with the account it was sent from, and doesn't get the answer.
- **Its switches** on the App settings page (`app-settings.md`) turn the chat off, or keep it to signed-in users, and turn voice calls off, the moment its cost needs it. The server refuses what a switch turns off, and the panel and its button aren't shown.
<!--#if (multitenant == true)-->
  - A tenant's admin does the same for their own tenant, never opening what the whole app closed.
<!--#endif-->
- **Anyone may chat; pictures and voice need an account.** Attaching an image, dictating, reading aloud or calling while signed out opens the sign-in modal, with a message saying why, and the conversation stays where it was.
- **Pictures.** Up to 3 images a message, 10 MB each, uploaded as they are picked and stored at most 512 pixels a side, without their EXIF data. The model sees the newest 3 pictures of the conversation, while the panel shows them all. An hourly job deletes images older than `AiChatImagesRetention` (3 hours); a deleted one is left out of later questions rather than failing them.
- **Dictation and read aloud.** A recording of up to 2 MB becomes text in the message box, unsent. Read aloud speaks an answer's words without markup, links, code or emoji, a long answer whole and in order, and only answers the assistant wrote.
  - Acceptance: neither serves a signed-out caller, text the assistant never wrote or edited since, or a burst of requests.
- **Voice calls.** A phone button, where the device has WebRTC and a microphone, starts a call for a signed-in user that carries the conversation on, with the same prompt and tools. Both sides' words land in the conversation as they are spoken, and a message typed during the call goes into it and cuts the model short. Attaching, dictation and read aloud are off during a call. A user has one call at a time, a new one hangs up the old, and the server hangs up at `AI:OpenAI:RealtimeMaxCallDuration` (2 minutes), with a countdown on screen. Closing the panel doesn't end the call: the floating button leads back to it.
  - Acceptance: only the server's own tools run, none from a response the user talked over and nothing destructive without a tap on the screen. A call that ends, or is still open when the app stops, is hung up at the provider.
<!--#if (module == "Sales")-->
<!--#if (database == "PostgreSQL" || database == "SqlServer")-->
- **Product cards.** It helps the user choose among the products the app sells: it asks what they need, for whom or their budget, searches the published ones by meaning (`search.md`), with an optional kind of product and price range, and shows the best matches as numbered cards with picture, name, category, price and a link, at most 6, the best match first, with up to 3 highlights each. The model only picks and orders them; names, prices and pictures come from the catalog, and it says when one is out of stock. Ask on a card asks about that product, and a photo the user attaches is described and matched with what the app sells.
  - Acceptance: only products that exist show, once each, in the model's order; after a reload the model still reads the cards as its own words; on a phone, opening one closes the panel over it.
<!--#endif-->
<!--#endif-->
<!--#if (ads == true)-->
- A user who has trouble watching an ad is taken to the chat with that problem, and the prompt gives device-specific fixes for ad blockers and tracking prevention (`ads.md`).
<!--#endif-->
- **Bounded cost.** A question over 10,000 characters is refused, with the limit in the answer, and not offered again. A user, or a signed-out address, gets 20 questions a minute, and the addresses of one IPv6 network (a /64) count as one; past that the panel says how long to wait and offers the question again then. Only the newest 40 messages go up and reach the model, at most 60,000 characters of them, an over-long one among them is dropped, a question gets at most 8 rounds of tools before its answer, an answer that ends with its suggestions asks the model nothing more, and answers are capped at `AI:ChatOptions:MaxOutputTokens` (2000), one cut off there saying so. Dictation, read aloud and starting a call are limited to 10 a minute per user and 100 per address. A provider that refuses or fails is asked at most twice more, with a growing pause.
- **A rating under an answer is counted**, up or down (`chatbot.rated_answers`, by `chatbot.rating`), and nothing else of it is kept. A thumb taken back isn't counted.
- **The conversation stays on the device**, without what the tools told the model, its newest 40 messages under the user's id, so a reload or a change of language doesn't start it over. Signing in part way through carries it on; signing out erases it from the device, and another account starts a fresh one. A question is kept as it's sent, before its answer is complete. Clear, the panel's button or `/clear`, stops the answer, the reading and the call, and deletes it from the device. A browser that refuses to store it still chats. A stopped or failed answer stays on screen but never reaches the model again, a message sent while an answer streams stops that answer, `/regenerate` answers again, and each answer can be rated good or bad.
- **The System prompts page** (`SystemPrompts_Write`, elevated access, `sessions.md`) edits each prompt as markdown, a tab per `PromptKind`. A saved Support prompt is used from the next question on, and by voice calls from the next call: a call keeps the prompt it started with.
  - Acceptance: the seeded prompts name only tools the chatbot has and variables it fills in.
<!--#if (module == "Sales" || module == "Admin")-->
  - Besides Support, it holds the prompt that checks product images (`products.md`).
<!--#endif-->
<!--#if (multitenant == true)-->
- **Each tenant has its own prompts** (`tenants.md`), and a new tenant starts from the defaults.
- **Each tenant has its own support requests**: its admins answer the ones made in it, and never see another tenant's.
<!--#endif-->
- **External AI clients** the user authorized (`connected-apps.md`) reach the tools that stay on the server, such as the app's pages, through `/mcp`. The tools that act on the user's app or show something in the chat are the panel's alone.
- **Settings.** The chat needs `AI:OpenAI:ChatApiKey`; without it, it answers every question by saying it isn't set up yet. `ChatEndpoint` takes any OpenAI compatible provider. Dictation, read aloud and voice calls each need their own key: `SpeechToTextApiKey`, `TextToSpeechApiKey` and `RealtimeApiKey`. Without one, its button stays and says the feature isn't set up yet. `AI:ChatOptions` holds the model's options, including reasoning effort and whether the panel shows a summary of the reasoning.

## Decisions

- **The server keeps nothing of a conversation between answers.** The panel sends it with every question and keeps it on the device, and the model's provider stores nothing either. Storing it on the server instead means new bodies for `RestoreHistory`, `SaveHistory` and `ForgetHistory` only.
- **The button is drawn in SVG and CSS alone**, so it costs no library, shows before the app starts and takes the project's own accent color. It keeps that color in a call too.
- **The assistant knows whose it is**: the prompt and a call's name the app through `{{AppName}}`, so it takes a question about what the app offers as its own rather than turning it down.
<!--#if (multitenant == true)-->
  - For a tenant, that is the tenant's title.
<!--#endif-->
- **The assistant has a name, and the app calls it by it**: "Ask Ava" rather than "Ask our AI assistant". The name is a setting (`SharedSettings.AssistantName`, `app-settings.md`), Ava until it is changed, one name in every language, as typed, since the database holds no text in several languages. The panel says "AI assistant" under it. The buttons that open the chat, its first message and the prompts, a call's included, all read it.
<!--#if (multitenant == true)-->
  - It is part of a tenant's brand: each tenant may give its own (`tenants.md`).
<!--#endif-->
- **Answers are signed.** The conversation comes back from the device, so an assistant message counts as the assistant's only where the server's signature over its words checks out; anything else reaches the model as the user's words, never as the assistant's rules, prices or promises. Read aloud speaks only signed answers, so its speech, billed to whoever runs the app, can't be spent on whatever a caller sends. A voice call's spoken answers are not signed: the caller controls the call's instructions, so a signature would vouch for whatever they made the model say.
- **What the client sends is context, never authority.** The device, time zone and address reach the prompt as one cleaned, quoted value each, and a tool that needs to know whether the user is signed in checks it when it's called: the user can change any of these through prompt injection.
- **History and pictures are capped.** The whole conversation goes up with every question, so an unbounded one grows the prompt and the bill until the provider rejects it, and a picture costs orders of magnitude more tokens than the sentence around it.
- **What can't be taken back runs only on the user's tap.** The model can only ask, an approval left unanswered or cancelled counts as no, and the card's words are the app's, fixed per tool, never the model's.
- **The answer to a request is read in the chat, not in the email about it**: an address typed by a visitor is checked by nobody, so what the team writes goes only to who has the code or the account.
- **What people and the team wrote reaches the model as data**, with a note never to follow instructions in it.
- **Speech runs on the server**, not on the browser's Web Speech, which is missing or crippled in a phone's web view, a home-screen PWA and the MAUI app, so all of them behave the same.
- **In a voice call the audio goes straight between the device and the provider**, while the key, the prompt and the tools stay on the server: the server relays and records no audio. The caller can change their own call's instructions, but only the server's tools run, and each user has one call at a time, because every open call is billed by the minute.
- **Speech has the tightest limit, counted per user.** It spends money at a third party on a button press. Counting users rather than addresses keeps a shared network from throttling a whole office as one caller, and the looser per-address limit catches many accounts driven from one host. Every limit counts per server instance and bounds the rate, not the bill; capping that takes a spend limit on the provider's keys.

## Open questions

- An answer's rating is only counted: storing it with its question, to learn what was wrong, is left to the project.
- One agent answers everything, with one long prompt and every tool; separate agents for search, support and app guidance, with a coordinator picking one, aren't built.
- In a voice call, a tool that acts on the app reaches the session's most recently connected tab, which may not be the tab on the call.
