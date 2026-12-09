# Rewarded ads

## Purpose

A user watches an ad to earn something. The Upgrade account section of Settings shows a rewarded ad from Google Ad Manager, and a user who watches it to the end gets the reward. In the template the reward is a demo: nothing on the account changes, and the section says so. A reward a project grants for real starts from this section.

## Requirements

- **The Upgrade account section** (`/settings/upgradeaccount`, signed in) loads an ad, then offers Upgrade. Watching it to the end says the upgrade succeeded; closing it early says it failed. Each ad rewards once, and the next visit to the section loads a new one.
  - Acceptance: once advertising is agreed to, `/pages/settings?sw-section=upgradeaccount` offers Upgrade, and watching shows the success message.
- **Nothing loads before consent.** Google's ad script sets identifiers of its own as soon as it loads, so the section first asks for advertising consent and loads nothing until the user agrees. Agreeing there is the same decision as on the consent banner and in Privacy settings (`profile-and-privacy.md`). An ad already loaded doesn't show once consent is withdrawn.
  - Acceptance: the ad script isn't requested before the user agrees, and is right after, without a restart. A view where nothing was agreed yet shows the question (`/pages/settings?sw-section=upgradeaccount`).
- **It never spins forever.** No ad to serve, a slot that never renders, a device where rewarded ads aren't supported, or an ad script that can't load (offline, an ad blocker) ends within 15 seconds in "No ads are available right now. Please try again later.", and the next visit tries again.
  - Acceptance: once advertising is agreed to, `/pages/settings?sw-section=upgradeaccount&data=empty` shows that message instead of Upgrade, and `&data=loading` the spinner.
<!--#if (signalR == true)-->
- **Trouble with an ad gets help.** When the ad hasn't loaded after 5 seconds or failed to, or a watch has no result 3 seconds after Upgrade, the section offers "Having trouble watching ad?". It opens the AI chat with that question, and the chat gives fixes for the user's device, ad blockers and tracking prevention first (`ai-chat.md`).
<!--#endif-->
- **The ad unit** comes from Google Ad Manager, as `AdUnitPath` in the client's `appsettings.json`. The terms page names Google advertising and its identifiers, and the app's content security policy lets Google's ad servers through.

## Decisions

- **The consent check sits where the ad script loads**, not where a page asks for an ad: it is the only way to the script, so a page that forgets to check still can't load one.
- **Consent is checked again before an ad shows**, as withdrawing it doesn't remove an ad already loaded.
- **The section asks for consent itself**, because that is where the question is specific, and stores the answer as the banner does, so the Privacy toggle shows it rather than it being a "just this once" the user can't find again. An unanswered question is no fault with the ad, so it gets no trouble button.
- **Loading has a deadline of its own**: Google Publisher Tag reports nothing for a slot that never renders.
- **Only a ready ad is remembered.** Remembering a failure would make the next attempt look ready and offer an Upgrade no ad backs.

## Open questions

- The reward changes nothing on the account, and the server never learns of it: what a reward grants is the project's to decide.
<!--#if (signalR == true)-->
- An ad that fails to load right after the user agrees to advertising in the section itself gets no trouble button: `GrantAdvertisingConsent` loads it again without setting one.
<!--#endif-->
