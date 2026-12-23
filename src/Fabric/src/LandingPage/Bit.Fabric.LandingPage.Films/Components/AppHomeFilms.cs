using static Bit.Fabric.LandingPage.Films.Components.AppHomeDevice;
using static Bit.Fabric.LandingPage.Films.Components.AppHomeMark;
using static Bit.Fabric.LandingPage.Films.Components.AppHomePerson;
using static Bit.Fabric.LandingPage.Films.Components.AppHomePicture;
using static Bit.Fabric.LandingPage.Films.Components.AppHomeTone;

namespace Bit.Fabric.LandingPage.Films.Components;

/// <summary>
/// Every feature's film, by the feature's id: a few scenes of the visitor's own app, on the device that shows the feature
/// best, each with the example that fits it best: a shop's orders and products, a team's tasks, the companies a SaaS serves.
/// Not one business for all of them, and no clinic: a visitor saw themselves as the patient, not as the one building the
/// app. Where people take turns, their faces show whose screen it is. Sample content that shows another language, such as
/// the right-to-left scenes, is written in that language and is not translated with the page. A feature with a note (the
/// database, the computers to build on) shows its few lines instead and has no film. One copy for the app's home page and
/// the Workbench's design of it.
/// </summary>
public sealed class AppHomeFilms(IStringLocalizer<LandingStrings> localizer)
{
    /// <summary>
    /// A film's captions as one text, for the prerendered page (bitfabric-internal/specs/home-page.md, "Search engines read
    /// the films"). The captions run on from scene to scene ("...on an iPhone too..."), so the dots where one hands over to
    /// the next become a comma.
    /// Here rather than in the home page, so the page holds no lambda typed with one of this library's types: a Blazor
    /// WebAssembly page that did would fail at its first lambda of any kind, before the library is loaded.
    /// </summary>
    public string CaptionsOf(string id) =>
        System.Text.RegularExpressions.Regex.Replace(string.Join(" ", Of(id).Select(scene => scene.Caption)), @"(\.\.\.|…)\s+(\.\.\.|…)", ", ");

    public AppHomeFilmScene[] Of(string id) => id switch
    {
        // Every platform, from one project. Its apps on every platform have no film: their card says it all
        "website" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSearchEnginesReadEveryPageOfYour)],
                [new FilmField(localizer[nameof(LandingStrings.AppHomeHandmadeCoffeeMugs)], Typing: true),
                 new FilmRow(BitIconName.Globe, localizer[nameof(LandingStrings.AppHomeHandmadeMugsMadeToOrder)], "yourapp.com", Mark: New) { At = 2.2 },
                 new FilmRow(BitIconName.Globe, localizer[nameof(LandingStrings.AppHomeAnotherShop)], "example.com") { At = 2.4 }], Browser) { Url = "google.com" },
            new(localizer[nameof(LandingStrings.AppHomeAndItOpensAtOnceEvenOnASlowPhone)], [.. ShopHome]) { Url = "yourapp.com" }
        ],
        "admin-panel" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheBackOfficeForYouAndYourTeamThe)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppDashboardTitle)]), new FilmStat("128", localizer[nameof(LandingStrings.AppHomeOrdersThisWeek)]), new FilmBars([40, 55, 35, 70, 60, 85, 75])], Browser) { Url = "yourapp.com/admin" },
            new(localizer[nameof(LandingStrings.AppHomeEveryOrderInADataGridToSearchSortAnd)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), OrdersGrid], Browser) { Url = "yourapp.com/admin/orders" },
            new(localizer[nameof(LandingStrings.AppHomeTheUsersAndWhatEachOfThemMayDo)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeUsers)]), new FilmRow(BitIconName.Contact, "Emma", "emma@yourapp.com", localizer[nameof(LandingStrings.AppHomeAdmin)]) { Person = Emma },
                 new FilmRow(BitIconName.Contact, "Lucas", "lucas@yourapp.com", localizer[nameof(LandingStrings.CalendarResourceColumnHeader)]) { Person = Lucas },
                 new FilmRow(BitIconName.Contact, "Sara", "sara@example.com", localizer[nameof(LandingStrings.AppHomeCustomer)]) { Person = Sara }], Browser) { Url = "yourapp.com/admin/users" },
            new(localizer[nameof(LandingStrings.AppHomeAndTheSettingsInTheSameProjectAsYour)],
                [new FilmTitle(localizer[nameof(LandingStrings.SettingsTitle)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeFreeShipping)], End: localizer[nameof(LandingStrings.AppHomeOver), "$50"]),
                 new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeOrderEmails)], End: localizer[nameof(LandingStrings.ThemeStateOn)], EndTone: Good)], Browser) { Url = "yourapp.com/admin/settings" }
        ],
        "tenants" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourOneAppServesManyCompaniesEmma)],
                [new FilmStep("Acme Coffee"), new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1042], localizer[nameof(LandingStrings.AppHomeEspressoBeans)], "$48"),
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1043], localizer[nameof(LandingStrings.AssistantStockOatMilk)], "$12")], Laptop) { Url = "yourapp.com", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeLucasWorksAtBloomFlowersAndSeesOnly)],
                [new FilmStep("Bloom Flowers"), new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 77], localizer[nameof(LandingStrings.AppHomeSpringBouquet)], "$30"),
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 78], localizer[nameof(LandingStrings.AppHomeRedRoses)], "$45")], Laptop) { Url = "yourapp.com", Person = Lucas },
            new(localizer[nameof(LandingStrings.AppHomeAndSaraWhoWorksForBothPicksThe)],
                [new FilmAppBar(localizer[nameof(LandingStrings.NewProjectSampleOrders)], Sara), new FilmTitle(localizer[nameof(LandingStrings.AppHomeSwitchCompany)]),
                 new FilmChoice("Acme Coffee", Mark: Picked), new FilmChoice("Bloom Flowers", Tap: 1.4)], Laptop) { Url = "yourapp.com", Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeItSGDPRFriendlyTooUsersCanTakeTheir)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourData)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeDownloadMyData)], Tap: 1.4, Outline: true), new FilmButton(localizer[nameof(LandingStrings.AppHomeDeleteMyAccount)], Outline: true)], Laptop) { Url = "yourapp.com", Person = Sara }
        ],
        "gdpr" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEachUserPicksWhatTheyAllow)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourPrivacyChoices)]),
                 new FilmRow(BitIconName.BarChartVerticalFill, localizer[nameof(LandingStrings.AppHomeUsageStatistics)], End: localizer[nameof(LandingStrings.ThemeStateOn)], EndTone: Good),
                 new FilmRow(BitIconName.Money, localizer[nameof(LandingStrings.AppHomePersonalizedAds)], End: localizer[nameof(LandingStrings.ThemeStateOff)], Mark: New) { At = 1 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeDownloadsEverythingTheAppKeepsAbout)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeDownloadYourData)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeDownloadMyData)], Tap: 1),
                 new FilmRow(BitIconName.Download, "your-data.zip", localizer[nameof(LandingStrings.AppHomeProfileOrdersAndFiles)], Mark: New) { At = 1.6 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndDeletesTheirAccountWithAllItHeld)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeAccount)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeDeleteMyAccount)], Tap: 1, Tone: Bad, Outline: true),
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeYourAccountAndItsDataAreDeleted)]) { At = 1.8 }]) { Person = Sara }
        ],
        "offline" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeNoConnectionTheAppKeepsWorkingAnd)],
                [new FilmNote(localizer[nameof(LandingStrings.AppHomeOffline)], Bad), new FilmTitle(localizer[nameof(LandingStrings.ThemeNotes)]),
                 new FilmRow(BitIconName.Edit, localizer[nameof(LandingStrings.AppHomeOrderMoreBoxes)], End: localizer[nameof(LandingStrings.AppHomeSavedHere)], Mark: New) { At = 1 },
                 new FilmRow(BitIconName.Edit, localizer[nameof(LandingStrings.AppHomeCallTheSupplier)], End: localizer[nameof(LandingStrings.AppHomeSavedHere)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndWhenItSBackEverythingSyncsBy)],
                [new FilmNote(localizer[nameof(LandingStrings.AppHomeBackOnline)]), new FilmTitle(localizer[nameof(LandingStrings.ThemeNotes)]),
                 new FilmRow(BitIconName.Edit, localizer[nameof(LandingStrings.AppHomeOrderMoreBoxes)], End: localizer[nameof(LandingStrings.AppHomeSynced)], EndTone: Good, Mark: New) { At = .8 },
                 new FilmRow(BitIconName.Edit, localizer[nameof(LandingStrings.AppHomeCallTheSupplier)], End: localizer[nameof(LandingStrings.AppHomeSynced)], EndTone: Good, Mark: New) { At = 1.1 }])
        ],

        // Sign-in
        "force-update" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeWhenAnOldVersionHasToGoEveryoneStill)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders,
                 new FilmSheet(localizer[nameof(LandingStrings.AppHomeTimeForAnUpdateThisOneIsRequiredTo)], localizer[nameof(LandingStrings.AppHomeUpdate)], Tap: 2) { At = .8 }]) { Label = localizer[nameof(LandingStrings.AppHomeVersion), "2.3"] },
            new(localizer[nameof(LandingStrings.AppHomeATapAndTheyReOnTheNewOne)],
                [new FilmNote(localizer[nameof(LandingStrings.AppHomeVersion), "2.4"]), new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders]) { Label = localizer[nameof(LandingStrings.AppHomeVersion), "2.4"] },
            new(localizer[nameof(LandingStrings.AppHomeAndOnTheWebAndOnWindowsTheAppUpdates)],
                [new FilmNote(localizer[nameof(LandingStrings.AppHomeUpdatedToVersion), "2.4"]) { At = .5 }, new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders], Browser) { Url = "yourapp.com" }
        ],
        "social" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeUsersSignInWithAnAccountTheyAlready)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignIn)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeContinueWithGoogle)], Tap: 1.4, Outline: true), new FilmButton(localizer[nameof(LandingStrings.AppHomeContinueWithApple)], Outline: true),
                 new FilmButton(localizer[nameof(LandingStrings.AppHomeContinueWithMicrosoft)], Outline: true)]),
            new(localizer[nameof(LandingStrings.AppHomePickItWithOneTap)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeChooseAnAccount)]), new FilmRow(BitIconName.Contact, "Sara", "sara@gmail.com") { Person = Sara, Tap = 1.2 },
                 new FilmRow(BitIconName.AddFriend, localizer[nameof(LandingStrings.AppHomeUseAnotherAccount)])]) { Url = "accounts.google.com" },
            new(localizer[nameof(LandingStrings.AppHomeAndTheyReInNoPasswordNoFormNoEmailTo)],
                [new FilmDone(localizer[nameof(LandingStrings.AppHomeWelcomeSara)], Sub: localizer[nameof(LandingStrings.AppHomeNoExtraSteps)])]),
            new(localizer[nameof(LandingStrings.AppHomeGoogleAppleMicrosoftGitHubXFacebook)],
                [new FilmLogos(localizer[nameof(LandingStrings.AppHomeAndManyMoreReadyToSwitchOn)])])
        ],
        "two-step" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYouSignInWithYourPhoneNumber)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignIn)]), new FilmField("+31 6 1234 5678"), new FilmButton(localizer[nameof(LandingStrings.AppHomeSendCode)], Tap: 1.2)]) { Milliseconds = 2600 },
            new(localizer[nameof(LandingStrings.AppHomeTheCodeArrivesBySMSAndThePhoneOffers)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeStep1Of2)]), new FilmTitle(localizer[nameof(LandingStrings.AppHomeEnterTheCodeWeSent)]), new FilmCode("482913", Fill: false),
                 new FilmBanner(localizer[nameof(LandingStrings.AppHomeMessages)], localizer[nameof(LandingStrings.AppHomeYourCodeIs), "482913"]) { At = .4 },
                 new FilmSheet(localizer[nameof(LandingStrings.AppHomeLetTheAppReadThisOneCode)], localizer[nameof(LandingStrings.AssistantApprove)], Tap: 2.3) { At = 1.1 }]) { Milliseconds = 3400 },
            new(localizer[nameof(LandingStrings.AppHomeOneTapAndTheCodeIsInNothingToCopy)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeStep1Of2)]), new FilmTitle(localizer[nameof(LandingStrings.AppHomeEnterTheCodeWeSent)]), new FilmCode("482913"), new FilmNote(localizer[nameof(LandingStrings.AppHomeFilledInByItself)]) { At = 1 }]) { Milliseconds = 2600 },
            new(localizer[nameof(LandingStrings.AppHomeTheSecondStepMustBeAnotherWaySMSWas)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeStep2Of2)]), new FilmTitle(localizer[nameof(LandingStrings.AppHomeOneMoreWayToProveItSYou)]),
                 new FilmChoice(localizer[nameof(LandingStrings.AppHomeTextMessage)], localizer[nameof(LandingStrings.AppHomeUsedInStep1)], Used), new FilmChoice(localizer[nameof(LandingStrings.AppHomeAuthenticatorApp)], Mark: Picked, Tap: 1.6), new FilmChoice(localizer[nameof(LandingStrings.AppHomeEmail)])]) { Milliseconds = 3800 },
            new(localizer[nameof(LandingStrings.AppHomeTheCodeFromAnAuthenticatorAppProves)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeStep2Of2)]), new FilmTitle(localizer[nameof(LandingStrings.AppHomeEnterTheCodeFromYourApp)]), new FilmCode("731904")]) { Milliseconds = 2600 },
            new(localizer[nameof(LandingStrings.AppHomeSignedInWithTwoDifferentProofs)], [new FilmDone(localizer[nameof(LandingStrings.AppHomeYouReSignedIn)])]) { Milliseconds = 3000 }
        ],
        // Magic links and quick sign-in, each a card and a film of its own
        "magic" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeNoPasswordToRememberTheAppEmailsYouA)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignIn)]), new FilmField("sara@example.com", localizer[nameof(LandingStrings.AppHomeEmail)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeEmailMeALink)], Tap: 1.2)]),
            new(localizer[nameof(LandingStrings.AppHomeTheSameEmailHasA6DigitCode)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeTapToSignInToYourApp)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignIn)], Tap: 2.4),
                 new FilmText(localizer[nameof(LandingStrings.AppHomeOrEnterThisCode)]) { At = .6 }, new FilmCode("530172") { At = .8 }]) { Url = "mail.example.com" },
            new(localizer[nameof(LandingStrings.AppHomeOneTapOnTheLinkOrTheCodeAndYouReIn)], [new FilmDone(localizer[nameof(LandingStrings.AppHomeYouReSignedIn)])])
        ],
        "quick-sign-in" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSaraIsChattingWithYourAppSAIAssistant)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoYouHaveTheBlueMugInStock)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeYes4LargeOnesAreLeft)]) { At = .9 },
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomePutOneAsideForMe)], Mine: true) { At = 1.8 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAtHerThirdMessageItAsksHerToSignIn)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoYouHaveTheBlueMugInStock)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeYes4LargeOnesAreLeft)]),
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomePutOneAsideForMe)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeSignInAndIllPutItAsideForYou)]) { At = .4 },
                 new FilmDialog(localizer[nameof(LandingStrings.AppHomeSignInToContinue)], [new FilmField("sara@example.com", localizer[nameof(LandingStrings.AppHomeEmail)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignIn)], Tap: 2.6)]) { At = 1.2 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndTheChatGoesOnWhereItWas)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomePutOneAsideForMe)], Mine: true), new FilmNote(localizer[nameof(LandingStrings.AppHomeSignedInNothingLost)]) { At = .3 },
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoneSaraALargeBlueMugIsYoursUntil)]) { At = 1 }]) { Person = Sara }
        ],
        "return-url" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSaraLikesAMugOnHerPhoneAndHasToSign)],
                [.. ProductPage, new FilmButton(localizer[nameof(LandingStrings.AppHomeAddToCart)], Tap: 1.2)]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeSoSheAsksForALinkByEmail)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignIn)]), new FilmField("sara@example.com", localizer[nameof(LandingStrings.AppHomeEmail)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeEmailMeALink)], Tap: 1.2)]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeOpensTheEmailOnHerComputer)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeInbox)]), new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeYourApp)], localizer[nameof(LandingStrings.AppHomeTapToSignInToYourApp)], Mark: New),
                 new FilmButton(localizer[nameof(LandingStrings.AppHomeSignIn)], Tap: 1.4)], Laptop) { Url = "mail.example.com", Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndLandsOnThatSameMugSignedIn)],
                [new FilmNote(localizer[nameof(LandingStrings.AppHomeSignedIn)]) { At = .4 }, .. ProductPage], Laptop) { Url = "yourapp.com/products/blue-mug", Person = Sara }
        ],
        // Face ID and fingerprint, each a card and a film of its own
        "face-id" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSignInWithoutAPassword)], [new FilmTitle(localizer[nameof(LandingStrings.AppHomeWelcomeBack)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignInWithFaceID)], Tap: 1.2)]),
            new(localizer[nameof(LandingStrings.AppHomeThePhoneLooksAtYourFace)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeFaceID)]), new FilmPicture(Face), new FilmText(localizer[nameof(LandingStrings.AppHomeHoldThePhoneInFrontOfYou)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndYouReIn)], [new FilmDone(localizer[nameof(LandingStrings.AppHomeYouReSignedIn)])])
        ],
        "fingerprint" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSignInWithoutAPassword)], [new FilmTitle(localizer[nameof(LandingStrings.AppHomeWelcomeBack)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignInWithYourFingerprint)], Tap: 1.2)]),
            new(localizer[nameof(LandingStrings.AppHomeYouTouchTheSensor)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeFingerprint)]), new FilmPicture(Fingerprint), new FilmText(localizer[nameof(LandingStrings.AppHomeTouchTheSensorWithYourFinger)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndYouReIn)], [new FilmDone(localizer[nameof(LandingStrings.AppHomeYouReSignedIn)])])
        ],
        "elevated" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeDeletingAUserIsSensitive)],
                [.. UsersList(lucasGone: false), new FilmNote(localizer[nameof(LandingStrings.AppHomeSignedIn2HoursAgo)], Neutral)], Browser) { Url = "yourapp.com/admin/users" },
            new(localizer[nameof(LandingStrings.AppHomeSoFirstTheAppAsksYouToProveItSYou)],
                [.. UsersList(lucasGone: false),
                 new FilmDialog(localizer[nameof(LandingStrings.AppHomeIsItReallyYou)], [new FilmText(localizer[nameof(LandingStrings.AppHomeEnterTheCodeWeSentBeforeYouDelete)]), new FilmCode("519204") { At = 1.1 }, new FilmButton(localizer[nameof(LandingStrings.AppHomeConfirm)], Tap: 2.7)]) { At = .3 }],
                Browser) { Url = "yourapp.com/admin/users" },
            new(localizer[nameof(LandingStrings.AppHomeThenLucasIsDeletedAndForAFewMinutes)],
                [.. UsersList(lucasGone: true), new FilmNote(localizer[nameof(LandingStrings.AppHomeLucasWasDeleted)]) { At = .3 }, new FilmNote(localizer[nameof(LandingStrings.AppHomeUnlockedFor500)], Neutral) { At = .8 }], Browser) { Url = "yourapp.com/admin/users" }
        ],
        "privileged" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSaySaraSPlanAllowsTwoDevicesAtOnce)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignedInOn)]), new FilmRow(BitIconName.CellPhone, localizer[nameof(LandingStrings.AppHomePhone)], localizer[nameof(LandingStrings.AppHomeThisDevice)], Mark: New),
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeOfDevices), 1, 2], Neutral)]) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomePhone)], Milliseconds = 5200 },
            new(localizer[nameof(LandingStrings.AppHomeThenOnHerLaptopTwoOfTwo)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignedInOn)]), new FilmRow(BitIconName.CellPhone, localizer[nameof(LandingStrings.AppHomePhone)]),
                 new FilmRow(BitIconName.ThisPC, localizer[nameof(LandingStrings.AppHomeLaptop)], localizer[nameof(LandingStrings.AppHomeThisDevice)], Mark: New), new FilmNote(localizer[nameof(LandingStrings.AppHomeOfDevices), 2, 2], Neutral)], Laptop) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndHerTabletHitsTheWallTwoIsTheLimit)],
                [new FilmDone(localizer[nameof(LandingStrings.AppHomeTooManyDevices)], Bad, localizer[nameof(LandingStrings.AppHomeYourPlanAllowsAtOnce), 2]),
                 new FilmRow(BitIconName.CellPhone, localizer[nameof(LandingStrings.AppHomePhone)], End: localizer[nameof(LandingStrings.AppHomeSignOut)], EndTone: Bad) { Tap = 2.4 }, new FilmRow(BitIconName.ThisPC, localizer[nameof(LandingStrings.AppHomeLaptop)])],
                Tablet) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeTablet)] },
            new(localizer[nameof(LandingStrings.AppHomeAndThenTheTabletComesInAsOnStreaming)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignedInOn)]), new FilmRow(BitIconName.ThisPC, localizer[nameof(LandingStrings.AppHomeLaptop)]),
                 new FilmRow(BitIconName.Tablet, localizer[nameof(LandingStrings.AppHomeTablet)], localizer[nameof(LandingStrings.AppHomeThisDevice)], Mark: New) { At = .4 },
                 new FilmRow(BitIconName.CellPhone, localizer[nameof(LandingStrings.AppHomePhone)], End: localizer[nameof(LandingStrings.SignedOut)], Mark: Used), new FilmNote(localizer[nameof(LandingStrings.AppHomeOfDevices), 2, 2], Neutral)],
                Tablet) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeTablet)] }
        ],
        "accounts" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSaraAndEmmaShareTheShopSTabletSaraIs)],
                [new FilmAppBar(localizer[nameof(LandingStrings.AppHomeTasks)], Sara), new FilmStep("sara@acme.com"), .. SaraTasks], Tablet) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeEmmaOpensTheMenuAndPicksHerOwn)],
                [new FilmAppBar(localizer[nameof(LandingStrings.AppHomeTasks)], Sara, Tap: .3), new FilmStep("sara@acme.com"), .. SaraTasks,
                 new FilmMenu([new FilmRow(BitIconName.Contact, "Sara", "sara@acme.com", Mark: Picked) { Person = Sara },
                     new FilmRow(BitIconName.Contact, "Emma", "emma@acme.com") { Person = Emma, Tap = 2 },
                     new FilmRow(BitIconName.AddFriend, localizer[nameof(LandingStrings.AppHomeAddAnotherAccount)]),
                     new FilmRow(BitIconName.Settings, localizer[nameof(LandingStrings.NewProjectSampleProfile)], Mark: Off), new FilmRow(BitIconName.Sunny, localizer[nameof(LandingStrings.ThemeLight)], Mark: Off)]) { At = .8 }], Tablet) { Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndSheSInHersWhileSaraStaysSignedIn)],
                [new FilmAppBar(localizer[nameof(LandingStrings.AppHomeTasks)], Emma), new FilmStep("emma@acme.com"),
                 new FilmRow(BitIconName.Task, localizer[nameof(LandingStrings.AppHomeUpdateThePrices)], End: localizer[nameof(LandingStrings.AssistantToday)], Mark: New) { At = .2 },
                 new FilmRow(BitIconName.Task, localizer[nameof(LandingStrings.AppHomeReplyToNoah)], End: localizer[nameof(LandingStrings.AppHomeMon)], Mark: New) { At = .35 },
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeSwitchedSaraIsStillSignedIn)]) { At = .8 }], Tablet) { Person = Emma }
        ],
        "groups" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEachUserSeesTheFeaturesOfTheirGroupA)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeMember)]), new FilmTitle(localizer[nameof(LandingStrings.ThemeOverlayMenu)]), .. MemberMenu]) { Person = Noah },
            new(localizer[nameof(LandingStrings.AppHomeEarlyAdoptersSeeNewOnesFirst)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeEarlyAdopter)]), new FilmTitle(localizer[nameof(LandingStrings.ThemeOverlayMenu)]), .. MemberMenu,
                 new FilmRow(BitIconName.Robot, localizer[nameof(LandingStrings.AppHomeAIReports)], End: localizer[nameof(LandingStrings.AppHomeNew)], Mark: New, EndTone: Accent) { At = .4 }]) { Person = Lucas },
            new(localizer[nameof(LandingStrings.AppHomeHigherPlansGetPremiumOnes)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomePremium)]), new FilmTitle(localizer[nameof(LandingStrings.ThemeOverlayMenu)]), .. MemberMenu, new FilmRow(BitIconName.Diamond, localizer[nameof(LandingStrings.AppHomeExports)], Mark: New) { At = .4 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndSensitiveOnesStayWithTheAdmins)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeAdmin)]), new FilmTitle(localizer[nameof(LandingStrings.ThemeOverlayMenu)]), .. MemberMenu, new FilmRow(BitIconName.Permissions, localizer[nameof(LandingStrings.AppHomeUsersAndRoles)], Mark: New) { At = .4 }]) { Person = Emma }
        ],
        "ai-sign-in" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYouAskTheAIYouUseEveryDay)],
                [AskForMugs, new FilmBubble(localizer[nameof(LandingStrings.AppHomeINeedToSignInToYourappComForYouFirst)]) { At = 1.2 }], Browser) { Url = "grok.com" },
            new(localizer[nameof(LandingStrings.AppHomeItSignsInToYourAppWithOAuth21AndYou)],
                [AskForMugs, new FilmDialog("yourapp.com", [new FilmText(localizer[nameof(LandingStrings.AppHomeGrokWantsToSeeYourOrdersAndOrderFor)]), new FilmButton(localizer[nameof(LandingStrings.AssistantApprove)], Tap: 1.8)]) { At = .3 }], Browser) { Url = "yourapp.com/sign-in" },
            new(localizer[nameof(LandingStrings.AppHomeAndThenItActsForYouInsideYourApp)],
                [AskForMugs, new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoneTwoBlueMugsArrivingOnFriday), "$48"]) { At = .6 }], Browser) { Url = "grok.com" }
        ],
        // Single sign-on, reCAPTCHA, and the firewall with DDoS protection, each a card and a film of its own
        "sso" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSingleSignOnWithKeycloakStaffSignIn)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignIn)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignInWithYourCompany)], Tap: 1.4), new FilmText(localizer[nameof(LandingStrings.AppHomeOrWithYourEmail)])], Browser) { Url = "yourapp.com/sign-in", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeOnTheirCompanySOwnSignInPage)],
                [new FilmTitle("Acme"), new FilmField("emma@acme.com", localizer[nameof(LandingStrings.AppHomeEmail)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeSignIn)], Tap: 1.4)], Browser) { Url = "sso.acme.com", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndTheyReInWithNoNewPasswordToKeep)],
                [new FilmAppBar(localizer[nameof(LandingStrings.AppDashboardTitle)], Emma), new FilmNote(localizer[nameof(LandingStrings.AppHomeSignedIn)]) { At = .4 },
                 new FilmStat("128", localizer[nameof(LandingStrings.AppHomeOrdersThisWeek)])], Browser) { Url = "yourapp.com/admin", Person = Emma }
        ],
        "recaptcha" =>
        [
            new(localizer[nameof(LandingStrings.AppHomePeopleGetThroughWithOneTap)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeCreateAnAccount)]), new FilmField("sara@example.com", localizer[nameof(LandingStrings.AppHomeEmail)]), new FilmChoice(localizer[nameof(LandingStrings.AppHomeIMNotARobot)], Mark: Picked, Tap: 1.2)], Browser) { Url = "yourapp.com/sign-up", Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeWhileBotsAreTurnedAwayBeforeTheyMake)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSignUpsToday)]), new FilmRow(BitIconName.Contact, "Sara", "sara@example.com", localizer[nameof(LandingStrings.AppHomeNew)], EndTone: Good) { Person = Sara },
                 new FilmRow(BitIconName.Blocked2, localizer[nameof(LandingStrings.AppHomeAttemptsByBots), "1,240"], End: localizer[nameof(LandingStrings.AppHomeBlocked)], Mark: New, EndTone: Bad) { At = .7 }], Browser) { Url = "yourapp.com/admin/users" }
        ],
        "firewall" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAWebApplicationFirewallStopsAttacks)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeTraffic)]),
                 new FilmRow(BitIconName.Shield, localizer[nameof(LandingStrings.AppHomeAnAttackOnAKnownSecurityFlaw)], End: localizer[nameof(LandingStrings.AppHomeBlocked)], Mark: New, EndTone: Bad) { At = .6 },
                 new FilmRow(BitIconName.People, localizer[nameof(LandingStrings.AppHomeYourUsers)], End: localizer[nameof(LandingStrings.AppHomeServed)], EndTone: Good)], Browser),
            new(localizer[nameof(LandingStrings.AppHomeAndAFloodOfTrafficMeantToTakeItDown)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeTraffic)]),
                 new FilmRow(BitIconName.Shield, localizer[nameof(LandingStrings.AppHomeAFloodOf2MillionRequestsAMinute)], End: localizer[nameof(LandingStrings.AppHomeBlocked)], Mark: New, EndTone: Bad) { At = .6 },
                 new FilmRow(BitIconName.People, localizer[nameof(LandingStrings.AppHomeYourUsers)], End: localizer[nameof(LandingStrings.AppHomeServed)], EndTone: Good)], Browser)
        ],

        // The AI assistant
        "focused" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeItAnswersAboutYourApp)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeHowDoIReturnAnOrder)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeOpenOrdersTapTheOrderThenReturnIt)]) { At = 1 }]),
            new(localizer[nameof(LandingStrings.AppHomeAndPolitelyTurnsTheRestDown)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeWhoWinsTheMatchTonight)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeICanOnlyHelpWithOurShopAnythingAbout)]) { At = 1 }])
        ],
        "device-support" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAskedInEdgeOnWindows)],
                [HowToInstall, new FilmBubble(localizer[nameof(LandingStrings.AppHomeClickTheInstallButtonAtTheEndOfEdgeS)]) { At = 1 }], Desktop) { Label = "Windows · Edge" },
            new(localizer[nameof(LandingStrings.AppHomeAndOnAnAndroidPhoneTheAnswerFitsThe)],
                [HowToInstall, new FilmBubble(localizer[nameof(LandingStrings.AppHomeOpenChromeSMenuAndTapAddToHomeScreen)]) { At = 1 }]) { Label = "Android · Chrome" }
        ],
        "search-data" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeItSearchesYourAppSOwnData)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoYouHaveTheBlueMugInStock)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeYesInTwoSizes)]) { At = 1 },
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeBlueMugSmall)], End: localizer[nameof(LandingStrings.AssistantUnitsLeft), 12], Mark: New) { At = 1.4 },
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeBlueMugLarge)], End: localizer[nameof(LandingStrings.AssistantUnitsLeft), 4], Mark: New) { At = 1.6 }]),
            new(localizer[nameof(LandingStrings.AppHomeInTheUserSOwnLanguage)],
                [new FilmBubble("ماگ آبی موجود دارید؟", Mine: true), new FilmBubble("بله، در دو اندازه:") { At = 1 },
                 new FilmRow(BitIconName.ShoppingCart, "ماگ آبی، کوچک", End: "۱۲ عدد", Mark: New) { At = 1.4 },
                 new FilmRow(BitIconName.ShoppingCart, "ماگ آبی، بزرگ", End: "۴ عدد", Mark: New) { At = 1.6 }]) { Rtl = true }
        ],
        "images" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeItWritesTheAltTextOfEveryImage)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeNewProduct)]), new FilmPicture(Photo), new FilmField(localizer[nameof(LandingStrings.AppHomeABlueMugOnAWoodenTableInTheSun)], localizer[nameof(LandingStrings.AppHomeAltTextWrittenByAI)], Typing: true) { At = .6 }]),
            new(localizer[nameof(LandingStrings.AppHomeAndTurnsInappropriateOnesAway)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeNewProduct)]), new FilmPicture(Blocked), new FilmNote(localizer[nameof(LandingStrings.AppHomeThisImageCanTBePosted)], Bad) { At = .8 }])
        ],
        "handover" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeWhenTheAssistantCanTHelp)],
                [ChargedTwice, new FilmBubble(localizer[nameof(LandingStrings.AppHomeICanTLookIntoPaymentsSoIMAskingA)]) { At = 1 }]),
            new(localizer[nameof(LandingStrings.AppHomeAPersonTakesOverWithTheWhole)],
                [ChargedTwice, new FilmNote(localizer[nameof(LandingStrings.AppHomeEmmaJoinedTheChat)], Neutral) { At = .4 }, new FilmBubble(localizer[nameof(LandingStrings.AppHomeHiSaraIMEmmaIVeRefundedTheSecond)]) { At = 1.2 }])
        ],
        // The confirm card is the chat's own (UserApprovalCard), with its texts: a tap on screen, not a typed yes
        "human-in-the-loop" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAskedToClearTheAppSDataOnThisDevice)],
                [ClearAppData, .. ClearAppDataCard(at: 1, tap: 2.8)]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeItAsksForATapOnAConfirmCardSoNothing)],
                [ClearAppData, .. ClearAppDataCard(at: 0, tap: null), new FilmNote(localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesApproved)]) { At = .5 }]) { Person = Sara }
        ],
        "voice" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTalkToIt)], [new FilmPicture(Voice, localizer[nameof(LandingStrings.AppHomeListening)]), new FilmBubble(localizer[nameof(LandingStrings.AppHomeWhereSMyOrder)], Mine: true) { At = 1.6 }]),
            new(localizer[nameof(LandingStrings.AppHomeHearItAnswer)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeWhereSMyOrder)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeOnItsWayItArrivesOnFridayMorning)]) { At = .4 }, new FilmNote(localizer[nameof(LandingStrings.AppHomeReadingItOutLoud)], Accent) { At = .8 }]),
            new(localizer[nameof(LandingStrings.AppHomeOrGiveItAFileToRead)],
                [new FilmRow(BitIconName.Attach, "invoice.pdf", "240 KB", Mark: New), new FilmBubble(localizer[nameof(LandingStrings.AppHomeThisInvoiceIsDueOnMonday), "$240"]) { At = 1 }])
        ],
        "brain" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYouTellYourAIAssistantHowToBehaveIn)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeAIAssistantSettings)]), new FilmField(localizer[nameof(LandingStrings.AppHomeBeBriefAndWarmTellPeopleAboutThis)], localizer[nameof(LandingStrings.AppHomeInstructions)], Typing: true),
                 new FilmButton(localizer[nameof(LandingStrings.Save)], Tap: 2.4), new FilmNote(localizer[nameof(LandingStrings.AppHomeSavedAndLiveNow)]) { At = 2.8 }], Laptop) { Url = "yourapp.com/admin/assistant", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndAMomentLaterItTalksToYour)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeHi)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeHiSaraThisWeekEveryMugIs20OffShallI)]) { At = .8 }]) { Person = Sara }
        ],
        "agentic" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeItDoesnTOnlyAnswerItActsWithTheTools)],
                [ChangeOrder, new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeLookingAtOrder), 1044], Mark: New) { At = .8 },
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeChangingTheMug)], Mark: New) { At = 1.6 }]),
            new(localizer[nameof(LandingStrings.AppHomeBuiltOnMicrosoftAgentFramework)],
                [ChangeOrder, new FilmBubble(localizer[nameof(LandingStrings.AppHomeDoneOrderHasTheBlueMugNowIEmailedYou), 1044]) { At = .5 },
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1044], localizer[nameof(LandingStrings.AppHomeBlueMug)], "$24", Mark: New) { At = 1 }])
        ],
        // The app's MCP server in grok.com, with bit Fabric itself as the example
        "mcp" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeForExampleBitFabricItselfInGrokCom)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeAddCustomConnector)]), new FilmField("https://api.bitfabric.co/mcp", localizer[nameof(LandingStrings.AppHomeServerUrl)], Typing: true),
                 new FilmButton(localizer[nameof(LandingStrings.Add)], Tap: 2.4)], Browser) { Url = "grok.com", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeSignInOnceAndAllowIt)],
                [new FilmTitle("bit Fabric"), new FilmField("emma@yourapp.com", localizer[nameof(LandingStrings.AppHomeEmail)]),
                 new FilmText(localizer[nameof(LandingStrings.AppHomeGrokWantsToSeeYourSitesHealth)]), new FilmButton(localizer[nameof(LandingStrings.AssistantApprove)], Tap: 1.8)], Browser) { Url = "bitfabric.co/sign-in", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeThenAskAboutYourSitesHealth)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeGiveMeAStatusReportOnMySitesHealth)], Mine: true), new FilmBubble(localizer[nameof(LandingStrings.AppHomeHereSHowYourSitesAreDoing)]) { At = 1 },
                 new FilmRow(BitIconName.Globe, "yourapp.com", localizer[nameof(LandingStrings.AppHomeAllHealthy)], "✓", Mark: New, EndTone: Good) { At = 1.4 },
                 new FilmRow(BitIconName.Globe, "shop.yourapp.com", localizer[nameof(LandingStrings.AppHomeEmailIsnTAnswering)], "✕", New, Bad) { At = 1.7 }], Browser) { Url = "grok.com", Person = Emma }
        ],

        // Languages
        "rtl" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeInEnglishTheAppReadsFromLeftToRight)],
                [new FilmTitle("Welcome"), new FilmText("Handmade mugs, shipped in a day."), new FilmRow(BitIconName.ShoppingCart, "Blue mug", End: "$24"), new FilmButton("Shop now")]) { Label = "English", Rtl = false },
            new(localizer[nameof(LandingStrings.AppHomeInPersianAndArabicTheWholeAppTurns)],
                [new FilmTitle("خوش آمدید"), new FilmText("ماگ‌های دست‌ساز، با ارسال یک‌روزه."), new FilmRow(BitIconName.ShoppingCart, "ماگ آبی", End: "۲۴ دلار"), new FilmButton("همین حالا بخرید")]) { Label = "فارسی", Rtl = true }
        ],
        "time-zone" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEachUserPicksTheTimeZoneTheyWantToSee)],
                [new FilmTitle(localizer[nameof(LandingStrings.ThemeOverlayMenu)]), new FilmRow(BitIconName.Clock, localizer[nameof(LandingStrings.AppHomeTimeZone)], End: localizer[nameof(LandingStrings.AppHomeTehran)], Mark: Picked),
                 new FilmRow(BitIconName.Calendar, localizer[nameof(LandingStrings.AppHomeCalendar)], End: localizer[nameof(LandingStrings.AppHomeGregorian)])]),
            new(localizer[nameof(LandingStrings.AppHomeEveryTimeInTheAppIsShownInIt)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrderArrives), 1042], localizer[nameof(LandingStrings.AppHome7November)], localizer[nameof(LandingStrings.AppHome1030TehranTime)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndInAnotherCalendarIfTheyLike)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrderArrives), 1042], "۱۶ آبان ۱۴۰۵", "10:30"), new FilmNote(localizer[nameof(LandingStrings.AppHomePersianCalendar)], Neutral)])
        ],
        "translator" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAddALanguageAndTheAITranslatesThe)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeLanguages)]), English,
                 new FilmRow(BitIconName.LocaleLanguage, "Français", End: localizer[nameof(LandingStrings.AppHomeTranslating)], Mark: New, EndTone: Accent) { At = .6 }], Browser) { Url = "yourapp.com/admin/languages" },
            new(localizer[nameof(LandingStrings.AppHomeInMoments)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeLanguages)]), English, new FilmRow(BitIconName.LocaleLanguage, "Français", End: "100%", EndTone: Good)], Browser) { Url = "yourapp.com/admin/languages" },
            new(localizer[nameof(LandingStrings.AppHomeAndYourAppSpeaksIt)],
                [new FilmTitle("Bienvenue"), new FilmText("Des tasses faites main, livrées en un jour."), new FilmButton("Acheter")]) { Label = "Français", Rtl = false }
        ],
        "found" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEachLanguageHasPagesOfItsOwnWhich)],
                [new FilmField("tasses faites main"), new FilmRow(BitIconName.Globe, "Tasses faites main, livrées en un jour", "yourapp.com/fr", Mark: New) { At = .8 }], Browser) { Url = "google.com", Rtl = false },
            new(localizer[nameof(LandingStrings.AppHomeSoPeopleFindYouInTheirOwnLanguage)],
                [new FilmField("ماگ دست‌ساز"), new FilmRow(BitIconName.Globe, "ماگ‌های دست‌ساز، با ارسال یک‌روزه", "yourapp.com/fa", Mark: New) { At = .8 }], Browser) { Url = "google.com", Rtl = true }
        ],

        // The Workbench
        "any-ai" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeWhicheverAIYouUse)],
                [new FilmChips(Agents, 0), new FilmBubble(localizer[nameof(LandingStrings.AppHomeMakeTheSignUpPageFriendlier)], Mine: true) { At = .6 },
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomeHereItIsInTheWorkbenchOnEveryDevice)]) { At = 1.5 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeDesignsYourPagesInTheWorkbenchNotIn)],
                [new FilmChips(Agents, 1), .. SignUpPage], Browser) { Url = "localhost/pages/sign-up" }
        ],
        "real-components" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeInTheWorkbenchPagesAreDrawnWithYour)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeInTheWorkbench)]), DraggedCalendar], Browser) { Url = "localhost/pages/calendar" },
            new(localizer[nameof(LandingStrings.AppHomeAndInYourAppItSTheVerySameCalendarSo)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeInYourApp)]), DraggedCalendar], Browser) { Url = "yourapp.com/calendar" }
        ],
        "states" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEveryStateOfAPageIsOneClickAwayReady)],
                [new FilmChips(States, 0), .. Orders], Browser) { Url = "localhost/workbench" },
            new(localizer[nameof(LandingStrings.AppHomeLoading)], [new FilmChips(States, 1), new FilmRow(BitIconName.ShoppingCart, "· · ·", Mark: Off), new FilmRow(BitIconName.ShoppingCart, "· · ·", Mark: Off)], Browser) { Url = "localhost/workbench" },
            new(localizer[nameof(LandingStrings.AppHomeEmpty)], [new FilmChips(States, 2), new FilmText(localizer[nameof(LandingStrings.AppHomeNoOrdersYet)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeAddAProduct)], Outline: true)], Browser) { Url = "localhost/workbench" },
            new(localizer[nameof(LandingStrings.AppHomeOrFailedOnPhonesTabletsAndDesktopsIn)],
                [new FilmChips(States, 3), new FilmNote(localizer[nameof(LandingStrings.AppHomeCouldnTLoadTheOrders)], Bad), new FilmButton(localizer[nameof(LandingStrings.PosRetry)], Outline: true)], Browser) { Url = "localhost/workbench" }
        ],
        // Side by side, store screenshots and flows, each a card of its own
        "side-by-side" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheWorkbenchShowsOnePageOnAPhoneA)],
                [new FilmFrames([new(Phone, "iPhone"), new(Tablet, "iPad"), new(Desktop, "Windows")])], Browser) { Url = "localhost/pages/orders" },
            new(localizer[nameof(LandingStrings.AppHomeInLightDarkAndRightToLeftTooSoA)],
                [new FilmFrames([new(Phone, localizer[nameof(LandingStrings.ThemeLight)]) { Dark = false, Rtl = false }, new(Phone, localizer[nameof(LandingStrings.Dark)]) { Dark = true, Rtl = false }, new(Phone, "فارسی") { Dark = false, Rtl = true },
                     new(Desktop, $"{localizer[nameof(LandingStrings.Dark)]} · فارسی") { Dark = true, Rtl = true }], ChangeAt: 1.6)], Browser) { Url = "localhost/pages/orders" }
        ],
        "screenshots" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAskYourAIForTheStoreScreenshots)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeMakeTheStoreScreenshots)], Mine: true) { At = .4 },
                 new FilmRow(BitIconName.CellPhone, "App Store", End: "✓", Mark: New, EndTone: Good) { At = 1 },
                 new FilmRow(BitIconName.CellPhone, "Google Play", End: "✓", Mark: New, EndTone: Good) { At = 1.3 },
                 new FilmRow(BitIconName.WindowsLogo, "Microsoft Store", End: "✓", Mark: New, EndTone: Good) { At = 1.6 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeAndTheWorkbenchMakesThemPixelExact)],
                [new FilmFrames([new(Phone, "App Store") { Caption = localizer[nameof(LandingStrings.AppHomeAllYourOrders)] },
                     new(Phone, "Google Play") { Caption = localizer[nameof(LandingStrings.AppHomePayInOneTap)], Tone = Good },
                     new(Desktop, "Microsoft Store") { Caption = localizer[nameof(LandingStrings.AppHomeWorksOffline)] }])], Browser) { Url = "localhost/pages/screenshots" }
        ],
        "flows" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheWorkbenchDrawsHowYourPagesLeadTo)], [new FilmFlow(CheckoutFlow)], Browser) { Url = "localhost/boards/checkout" },
            new(localizer[nameof(LandingStrings.AppHomeSoTheWholeTeamSeesTheJourneyAtA)],
                [new FilmFlow(CheckoutFlow), new FilmNote(localizer[nameof(LandingStrings.AppHomeSharedWithTheTeam)], Neutral) { At = 2.4 }], Laptop) { Url = "localhost/boards/checkout" }
        ],

        // Growth
        "review" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAtAHappyMoment)], [new FilmDone(localizer[nameof(LandingStrings.AppHomeOrderPlaced)], Sub: localizer[nameof(LandingStrings.AppHomeArrivingOnFriday)])]),
            new(localizer[nameof(LandingStrings.AppHomeTheAppAsksForARatingInTheStoreSOwn)],
                [new FilmDone(localizer[nameof(LandingStrings.AppHomeOrderPlaced)], Sub: localizer[nameof(LandingStrings.AppHomeArrivingOnFriday)]),
                 new FilmDialog(localizer[nameof(LandingStrings.AppHomeEnjoyingTheApp)], [new FilmText(localizer[nameof(LandingStrings.AppHomeTapAStarToRateItOnGooglePlay)]), new FilmTitle("★★★★★"), new FilmButton(localizer[nameof(LandingStrings.AppHomeSubmit)], Tap: 2)]) { At = .4 }])
        ],
        "messages" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourAppSendsEmails)],
                [new FilmDone(localizer[nameof(LandingStrings.AppHomeOrderPlaced)]), new FilmBanner(localizer[nameof(LandingStrings.AppHomeMail)], localizer[nameof(LandingStrings.AppHomeYourOrderIsConfirmed), 1044]) { At = .8 }]),
            new(localizer[nameof(LandingStrings.AppHomeAndTextMessagesFromYourOwnApp)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders, new FilmBanner(localizer[nameof(LandingStrings.AppHomeMessages)], localizer[nameof(LandingStrings.AppHomeYourOrderShipsToday), 1044]) { At = .6 }])
        ],
        "push" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeNotificationsReachUsersOnTheWeb)],
                [new FilmTitle("10:24"), new FilmBanner(localizer[nameof(LandingStrings.AppHomeYourApp)], localizer[nameof(LandingStrings.AppHomeYourOrderIsOutForDelivery)]) { At = .5 }]) { Label = localizer[nameof(LandingStrings.AppHomeLockScreen)] },
            new(localizer[nameof(LandingStrings.AppHomeAndInsideTheOpenAppLiveAsThings)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders, new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1045], localizer[nameof(LandingStrings.AppHomeJustPlaced)], "$26", Mark: New) { At = 1 }], Browser) { Url = "yourapp.com/admin" }
        ],
        "links" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEmmaSendsSaraALinkToAMug)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeMessages)]), new FilmBubble(localizer[nameof(LandingStrings.AppHomeLookAtThisOne)]), new FilmButton("yourapp.com/p/blue-mug", Tap: 1.4, Outline: true)]) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeHasTheApp)] },
            new(localizer[nameof(LandingStrings.AppHomeSaraHasYourAppSoTheLinkOpensRightIn)],
                [new FilmAppBar(localizer[nameof(LandingStrings.AppHomeYourApp)]), .. ProductPage, new FilmButton(localizer[nameof(LandingStrings.AppHomeAddToCart)])]) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeHasTheApp)] },
            new(localizer[nameof(LandingStrings.AppHomeNoahGetsTheSameLinkButDoesnTHaveThe)],
                [new FilmStep(localizer[nameof(LandingStrings.AppHomeMessages)]), new FilmBubble(localizer[nameof(LandingStrings.AppHomeLookAtThisOne)]), new FilmButton("yourapp.com/p/blue-mug", Tap: 1.4, Outline: true)]) { Person = Noah, Label = localizer[nameof(LandingStrings.AppHomeNoApp)] },
            new(localizer[nameof(LandingStrings.AppHomeSoItOpensTheSamePageInHisBrowserWith)],
                [.. ProductPage, new FilmButton(localizer[nameof(LandingStrings.AppHomeGetTheApp)], Outline: true)]) { Url = "yourapp.com/p/blue-mug", Person = Noah, Label = localizer[nameof(LandingStrings.AppHomeNoApp)] }
        ],
        "ads" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeUsersCanEarnSomethingByWatchingAnAd)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeGet50Coins)]), new FilmText(localizer[nameof(LandingStrings.AppHomeSpendThemOnADiscountOnYourNextOrder)]), new FilmButton(localizer[nameof(LandingStrings.AppHomeWatchAnAd)], Tap: 1.3)]),
            new(localizer[nameof(LandingStrings.AppHomeTheyWatchItToTheEnd)], [new FilmPicture(Video, localizer[nameof(LandingStrings.AppHomeAd015)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndGetTheirReward)], [new FilmDone(localizer[nameof(LandingStrings.AppHome50Coins)])])
        ],
        // Each platform pays the way its store asks: a card through Stripe on the web, the App Store in the iPhone app and
        // Google Play in the Android one, all in one list in the admin panel
        "payments" =>
        [
            new(localizer[nameof(LandingStrings.AppHomePaymentsOnTheWeb)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectFilmCheckout)]), .. Cart, new FilmRow(BitIconName.PaymentCard, localizer[nameof(LandingStrings.AppHomeCardEndingIn), "4242"], "Stripe"),
                 new FilmButton(localizer[nameof(LandingStrings.AppHomePay), "$48"], Tap: 1.4), new FilmNote(localizer[nameof(LandingStrings.AppHomePaid)]) { At = 2 }], Browser) { Url = "yourapp.com/checkout", Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomePaymentsOnIPhone)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeProPlan)]), new FilmText(localizer[nameof(LandingStrings.AppHomeProPlanText)]),
                 new FilmSheet(localizer[nameof(LandingStrings.AppHomeStorePlan), "App Store", "$9.99"], localizer[nameof(LandingStrings.AppHomeSubscribe)], Tap: 1.8) { At = .6 }]) { Label = "iPhone", Person = Lucas },
            new(localizer[nameof(LandingStrings.AppHomePaymentsOnAndroid)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeProPlan)]), new FilmText(localizer[nameof(LandingStrings.AppHomeProPlanText)]),
                 new FilmSheet(localizer[nameof(LandingStrings.AppHomeStorePlan), "Google Play", "$9.99"], localizer[nameof(LandingStrings.AppHomeSubscribe)], Tap: 1.8) { At = .6 }]) { Label = "Android", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomePaymentsInTheAdminPanel)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomePayments)]),
                 new FilmRow(BitIconName.Contact, "Sara", "Stripe", "$48") { Person = Sara },
                 new FilmRow(BitIconName.Contact, "Lucas", "App Store", "$9.99") { Person = Lucas },
                 new FilmRow(BitIconName.Contact, "Emma", "Google Play", "$9.99", Mark: New) { Person = Emma, At = .6 }], Browser) { Url = "yourapp.com/admin/payments" }
        ],

        // The admin panel
        "live-dashboard" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheDashboardShowsWhatIsHappening)],
                [new FilmTitle(localizer[nameof(LandingStrings.AssistantToday)]), new FilmStat("41", localizer[nameof(LandingStrings.AppHomeOrders)]), new FilmBars([30, 45, 40, 60, 50, 70, 55])], Browser) { Url = "yourapp.com/admin" },
            new(localizer[nameof(LandingStrings.AppHomeAndUpdatesByItselfAsAnOrderComesIn)],
                [new FilmTitle(localizer[nameof(LandingStrings.AssistantToday)]), new FilmStat("42", localizer[nameof(LandingStrings.AppHomeOrders)]) { At = .5 }, new FilmBars([30, 45, 40, 60, 50, 70, 75]),
                 new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1045], localizer[nameof(LandingStrings.AppHomeJustPlaced)], "$26", Mark: New) { At = .5 }], Browser) { Url = "yourapp.com/admin" }
        ],
        "concurrency" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeEmmaOpensTheBlueMugSPageItS24)], [.. MugPrice("$24")], Laptop) { Url = "yourapp.com/admin/products/12", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeLucasOpensTheSamePageAtTheSameTime)], [.. MugPrice("$24")], Laptop) { Url = "yourapp.com/admin/products/12", Person = Lucas },
            new(localizer[nameof(LandingStrings.AppHomeEmmaChangesThePriceTo26AndSavesIt)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeBlueMug)]), new FilmField("$26", localizer[nameof(LandingStrings.AppHomePrice)], Typing: true), new FilmButton(localizer[nameof(LandingStrings.Save)], Tap: 2), new FilmNote(localizer[nameof(LandingStrings.AppHomeSaved)]) { At = 2.4 }],
                Laptop) { Url = "yourapp.com/admin/products/12", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeThenLucasStillOnTheOldPageChangesIt)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeBlueMug)]), new FilmField("$22", localizer[nameof(LandingStrings.AppHomePrice)], Typing: true), new FilmButton(localizer[nameof(LandingStrings.Save)], Tap: 2),
                 new FilmDialog(localizer[nameof(LandingStrings.AppHomeThisChanged)], [new FilmText(localizer[nameof(LandingStrings.AppHomeEmmaChangedThePriceTo26WhileYouWere)]),
                     new FilmButton(localizer[nameof(LandingStrings.AppHomeSeeTheChange)], Tap: 3.8)]) { At = 2.5 }], Laptop) { Url = "yourapp.com/admin/products/12", Person = Lucas }
        ],

        // Windows
        "portable" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeOneFileAndNoInstaller)], [new FilmStep(localizer[nameof(LandingStrings.AppHomeDownloads)]), new FilmRow(BitIconName.Download, "YourApp.exe", "48 MB", Mark: New) { At = .3 }], Desktop),
            new(localizer[nameof(LandingStrings.AppHomeOpenItAndItRunsOnWindows7AndLater)], [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders], Desktop)
        ],
        "updates" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeWhenYouReleaseANewVersion)], [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders, new FilmBanner(localizer[nameof(LandingStrings.AppHomeYourApp)], localizer[nameof(LandingStrings.AppHomeUpdatingToVersion), "2.4"]) { At = .8 }], Desktop),
            new(localizer[nameof(LandingStrings.AppHomeEveryUserHasItWithoutDoingAnything)], [new FilmNote(localizer[nameof(LandingStrings.AppHomeVersion), "2.4"]), new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders], Desktop)
        ],
        "kiosk" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAWindowsAppUsuallyHasTheTaskbarAnd)], [.. OrderHere], Desktop),
            new(localizer[nameof(LandingStrings.AppHomeInKioskModeYourAppAloneFillsThe)], [.. OrderHere], Kiosk),
            new(localizer[nameof(LandingStrings.AppHomeAndNobodyCanLeaveItOrOpenAnything)],
                [.. OrderHere, new FilmNote(localizer[nameof(LandingStrings.AppHomeOnlyThisApp)], Neutral) { At = .4 }], Kiosk)
        ],

        // Batteries included
        "components" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeADataGridToSearchSortAndPageThrough)], [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), OrdersGrid], Browser) { Url = "yourapp.com/admin/orders" },
            new(localizer[nameof(LandingStrings.AppHomeAFullCalendar)], [new FilmCalendar(localizer[nameof(LandingStrings.AppHomeNovember)], CalendarEvents)], Browser) { Url = "yourapp.com/admin/calendar" },
            new(localizer[nameof(LandingStrings.AppHomeChartsAnd100MoreReadyToUse)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeSales)]), new FilmStat("$12,480", localizer[nameof(LandingStrings.AppHomeThisMonth)]), new FilmBars([20, 35, 50, 45, 65, 80, 90])], Browser) { Url = "yourapp.com/admin/reports" }
        ],
        "image-editor" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeCropAPhotoInTheApp)], [new FilmTitle(localizer[nameof(LandingStrings.AppHomeProductPhoto)]), new FilmPicture(Crop), new FilmTools(EditorTools, 0)]),
            new(localizer[nameof(LandingStrings.AppHomeTurnIt)], [new FilmTitle(localizer[nameof(LandingStrings.AppHomeProductPhoto)]), new FilmPicture(Rotate), new FilmTools(EditorTools, 1)]),
            new(localizer[nameof(LandingStrings.AppHomeResizeItDrawOnItAndMoreWithout)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeProductPhoto)]), new FilmPicture(Photo, "1080 × 1080"), new FilmTools(EditorTools), new FilmNote(localizer[nameof(LandingStrings.AppHomeSaved)]) { At = .6 }])
        ],
        "scanner" =>
        [
            new(localizer[nameof(LandingStrings.AppHomePointTheCameraAtACode)], [new FilmTitle(localizer[nameof(LandingStrings.AppHomeAddStock)]), new FilmPicture(Scan, localizer[nameof(LandingStrings.AppHomeHoldTheBarcodeInTheFrame)])]),
            new(localizer[nameof(LandingStrings.AppHomeAndTheAppReadsItAtOnce)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeAddStock)]), new FilmRow(BitIconName.QRCode, localizer[nameof(LandingStrings.AppHomeBlueMug)], localizer[nameof(LandingStrings.AppHomeInStock), 13], "+1", New, Good)])
        ],
        "rebrand" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeShowTheAIASiteOrADesignYouLike)],
                [.. BrandPage("Bloom Flowers", localizer[nameof(LandingStrings.AppHomeFreshFlowersDeliveredToday)])], Browser) { Url = "bloomflowers.com", Restyled = true },
            new(localizer[nameof(LandingStrings.AppHomeAskItToGiveYourAppThatLook)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeMakeMyAppLookLikeBloomflowersCom)], Mine: true) { At = .4 },
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomeOnItItsColorsFontsAndCornersOnEvery)]) { At = 1.4 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeAndEveryPageOfYourAppTakesIt)],
                [.. BrandPage(localizer[nameof(LandingStrings.AppHomeYourShop)], localizer[nameof(LandingStrings.AppHomeHandmadeMugsShippedInADay)])], Browser) { Url = "yourapp.com", Restyled = true }
        ],
        "port" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeBringOverAnAppYouAlreadyHave)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeTheOldApp)]), new FilmRow(BitIconName.People, localizer[nameof(LandingStrings.NewProjectSampleCustomers)]), new FilmRow(BitIconName.Money, localizer[nameof(LandingStrings.AppHomeInvoices)]), new FilmRow(BitIconName.BarChartVerticalFill, localizer[nameof(LandingStrings.AppHomeReports)])], Desktop),
            new(localizer[nameof(LandingStrings.AppHomeFeatureByFeatureWithItsBusinessRules)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeBringOverOurOldInvoicingApp)], Mine: true),
                 new FilmRow(BitIconName.People, localizer[nameof(LandingStrings.NewProjectSampleCustomers)], End: "✓", EndTone: Good) { At = .6 },
                 new FilmRow(BitIconName.Money, localizer[nameof(LandingStrings.AppHomeInvoices)], End: localizer[nameof(LandingStrings.AppHomeNow)], Mark: New, EndTone: Accent) { At = 1 },
                 new FilmRow(BitIconName.BarChartVerticalFill, localizer[nameof(LandingStrings.AppHomeReports)], End: localizer[nameof(LandingStrings.CalendarNextButtonTitle)]) { At = 1.2 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeAndItRunsOnEveryPlatform)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeInvoices)]), new FilmRow(BitIconName.Money, "INV-1042", "Sara", "$240"), new FilmRow(BitIconName.Money, "INV-1043", "Noah", "$80")])
        ],
        "deploy" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAskYourAIToPutTheAppOnline)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomePutMyAppOnline)], Mine: true), new FilmRow(BitIconName.Server, localizer[nameof(LandingStrings.AppHomeYourServer)], localizer[nameof(LandingStrings.AppHomeSettingUp)], Mark: New) { At = 1 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeItGoesToYourOwnServerAndDomain)],
                [new FilmRow(BitIconName.Server, localizer[nameof(LandingStrings.AppHomeYourServer)], End: "✓", EndTone: Good), new FilmRow(BitIconName.Globe, "yourapp.com", End: localizer[nameof(LandingStrings.NewProjectSampleLive)], EndTone: Good) { At = .4 },
                 new FilmRow(BitIconName.Lock, "HTTPS", End: "✓", EndTone: Good) { At = .8 }, new FilmRow(BitIconName.Shield, localizer[nameof(LandingStrings.AppHomeFirewall)], End: "✓", EndTone: Good) { At = 1.2 }], Editor)
        ],
        "troubleshoot" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSomethingSWrongOnYourLiveAppTellYour)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeSomeUsersCanTCheckOutSinceThis)], Mine: true),
                 new FilmRow(BitIconName.Bug, localizer[nameof(LandingStrings.AppHomeErrors)], localizer[nameof(LandingStrings.AppHomeCheckoutFailedUsers), 37], localizer[nameof(LandingStrings.AppHomeRead)], New) { At = .8 },
                 new FilmRow(BitIconName.Search, localizer[nameof(LandingStrings.AppHomeLogsAndBackgroundJobs)], End: localizer[nameof(LandingStrings.AppHomeRead)]) { At = 1.3 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeFindsTheCauseAndFixesItWithATestThat)],
                [new FilmRow(BitIconName.Search, localizer[nameof(LandingStrings.AppHomeTheCause)], localizer[nameof(LandingStrings.AppHomeDiscountCodesWithASpaceAtTheEnd)], "✓", EndTone: Good) { At = .3 },
                 new FilmRow(BitIconName.TestBeaker, localizer[nameof(LandingStrings.AppHomeATestThatFailsWithoutTheFix)], End: "✓", EndTone: Good) { At = .8 },
                 new FilmRow(BitIconName.Code, localizer[nameof(LandingStrings.AppHomeTheFix)], End: "✓", EndTone: Good) { At = 1.3 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeSoCheckoutWorksAgainAndStaysThatWay)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourOrder)]), .. Cart, new FilmButton(localizer[nameof(LandingStrings.AppHomePlaceOrder)], Tap: .8), new FilmNote(localizer[nameof(LandingStrings.AppHomeOrderPlaced2)]) { At = 1.5 }]) { Person = Sara }
        ],
        // dev-mcp: the visitor's own AI reads the live app, read-only, when a third party's service breaks
        "dev-mcp" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeAThirdPartyServiceStoppedWorkingThis)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeShippingRatesFromShipFastHavenTWorked)], Mine: true),
                 new FilmRow(BitIconName.PlugConnected, "dev-mcp", localizer[nameof(LandingStrings.AppHomeProductionReadOnly)], "✓", EndTone: Good) { At = .8 },
                 new FilmRow(BitIconName.Search, localizer[nameof(LandingStrings.AppHomeLogsAndBackgroundJobs)], localizer[nameof(LandingStrings.AppHomeShipFastAnswersWithAnErrorSince0800)], localizer[nameof(LandingStrings.AppHomeRead)], New) { At = 1.3 },
                 new FilmRow(BitIconName.Database, localizer[nameof(LandingStrings.AppHomeDatabase)], localizer[nameof(LandingStrings.AppHomeOrdersWaitingForARate), 23], localizer[nameof(LandingStrings.AppHomeRead)], New) { At = 1.8 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeSoYourOwnAINotBitFabricFindsThe)],
                [new FilmRow(BitIconName.Search, localizer[nameof(LandingStrings.AppHomeTheCause)], localizer[nameof(LandingStrings.AppHomeShipFastMovedToANewVersionOfIts)], "✓", EndTone: Good) { At = .3 },
                 new FilmRow(BitIconName.TestBeaker, localizer[nameof(LandingStrings.AppHomeATestThatFailsWithoutTheFix)], End: "✓", EndTone: Good) { At = .8 },
                 new FilmRow(BitIconName.Code, localizer[nameof(LandingStrings.AppHomeTheFix)], End: "✓", EndTone: Good) { At = 1.3 },
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeNothingChangedOnTheLiveApp)], Neutral) { At = 1.8 }], Editor)
        ],
        "ai-dlc" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheAIWorksLikeATeamOfExperienced)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeAddDiscountCodes)], Mine: true), new FilmRow(BitIconName.Chat, localizer[nameof(LandingStrings.AppHomeRequirements)], End: "✓", EndTone: Good) { At = .6 },
                 new FilmRow(BitIconName.Edit, localizer[nameof(LandingStrings.AppHomePlan)], End: "✓", EndTone: Good) { At = 1 },
                 new FilmRow(BitIconName.Color, localizer[nameof(LandingStrings.AppHomeDesign)], End: localizer[nameof(LandingStrings.AppHomeWaitingForYou)], Mark: New, EndTone: Accent) { At = 1.4 }], Editor),
            new(localizer[nameof(LandingStrings.AppHomeThenTheCodeWithAutomatedUITests)],
                [new FilmRow(BitIconName.Code, localizer[nameof(LandingStrings.AppHomeCode)], End: "✓", EndTone: Good), new FilmRow(BitIconName.TestBeaker, localizer[nameof(LandingStrings.AppHomeUITests)], End: localizer[nameof(LandingStrings.AppHomePassed), 48], Mark: New, EndTone: Good) { At = .6 },
                 new FilmRow(BitIconName.Rocket, localizer[nameof(LandingStrings.AppHomeReadyToShip)], End: "✓", EndTone: Good) { At = 1.1 }], Editor)
        ],

        "up-to-date" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeOurTeamMakes500ImprovementsAMonth)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeWhatSNew)]), new FilmStat("500+", localizer[nameof(LandingStrings.AppHomeImprovementsThisMonth)]),
                 new FilmRow(BitIconName.Shield, localizer[nameof(LandingStrings.AppHomeSecurityFixes)]) { At = .6 },
                 new FilmRow(BitIconName.SpeedHigh, localizer[nameof(LandingStrings.AppHomeFasterPages)]) { At = .9 },
                 new FilmRow(BitIconName.Puzzle, localizer[nameof(LandingStrings.AppHomeNewComponents)]) { At = 1.2 }], Browser) { Url = "bitfabric.co/yourapp" },
            new(localizer[nameof(LandingStrings.AppHomeYourAIBringsThemIntoYourProjectKeeps)],
                [new FilmBubble(localizer[nameof(LandingStrings.AppHomeUpdateMyProject)], Mine: true),
                 new FilmRow(BitIconName.PostUpdate, localizer[nameof(LandingStrings.AppHomeThisMonthSImprovements)], End: "✓", EndTone: Good) { At = .6 },
                 new FilmRow(BitIconName.People, localizer[nameof(LandingStrings.AppHomeYourTeamSChanges)], End: localizer[nameof(LandingStrings.AppHomeKept)], EndTone: Good) { At = 1 },
                 new FilmRow(BitIconName.TestBeaker, localizer[nameof(LandingStrings.AppHomeBuildAndTests)], End: "✓", EndTone: Good) { At = 1.4 }], Editor)
        ],

        // Fast, and watched over
        "caching" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeTheFirstVisitLoadsThePageFromYour)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeHandmadeMugsMadeToOrder)]), new FilmStat(localizer[nameof(LandingStrings.AppHomeS), "1.2"], localizer[nameof(LandingStrings.AppHomeTheFirstVisit)])]) { Url = "yourapp.com" },
            new(localizer[nameof(LandingStrings.AppHomeAfterThatItComesFromCloseToTheUser)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeHandmadeMugsMadeToOrder)]), new FilmStat(localizer[nameof(LandingStrings.AppHomeS), "0.1"], localizer[nameof(LandingStrings.AppHomeEveryVisitAfterIt)]), new FilmNote(localizer[nameof(LandingStrings.AppHomeFromTheCache)], Neutral) { At = .5 }]) { Url = "yourapp.com" }
        ],
        "telemetry" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeWhenSomethingBreaksForAUser)], [new FilmDone(localizer[nameof(LandingStrings.AssistantSomethingWentWrong)], Bad, localizer[nameof(LandingStrings.AppHomeWeVeBeenToldAndWeReOnIt)])]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeYouHearAboutItFirstWithWhatItTakesTo)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeErrors)]), new FilmRow(BitIconName.Bug, localizer[nameof(LandingStrings.AppHomeCheckoutFailed)], localizer[nameof(LandingStrings.AppHomeAndroid15Version), "2.4"], localizer[nameof(LandingStrings.AppHomeUsers2), 3], New, Bad) { At = .4 }], Browser)
        ],
        // A film like the other cards', in place of its few lines and drawn the way they are
        "zero-downtime" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeSaraIsInTheMiddleOfAChatOnVersion), "2.3"],
                [WhereSMyOrder, new FilmBubble(localizer[nameof(LandingStrings.AppHomeOnItsWayItArrivesOnFridayMorning)]) { At = .9 }]) { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeVersion), "2.3"] },
            new(localizer[nameof(LandingStrings.AppHomeWhileVersionStartsNextToItTheDatabase), "2.4"],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourServer)]),
                 new FilmRow(BitIconName.Server, localizer[nameof(LandingStrings.AppHomeVersion), "2.3"], End: localizer[nameof(LandingStrings.AppHomeServing)], EndTone: Good),
                 new FilmRow(BitIconName.Database, localizer[nameof(LandingStrings.AppHomeDatabase)], End: localizer[nameof(LandingStrings.AppHomeUpdated)], Mark: New, EndTone: Good) { At = .6 },
                 new FilmRow(BitIconName.Server, localizer[nameof(LandingStrings.AppHomeVersion), "2.4"], End: localizer[nameof(LandingStrings.AppHomeReady)], Mark: New, EndTone: Good) { At = 1.3 }], Browser),
            new(localizer[nameof(LandingStrings.AppHomeAndHerChatReconnectsByItselfWithin)],
                [WhereSMyOrder, new FilmBubble(localizer[nameof(LandingStrings.AppHomeOnItsWayItArrivesOnFridayMorning)]),
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeUpdatedToVersion), "2.4"], Neutral) { At = .4 }, new FilmBubble(localizer[nameof(LandingStrings.AppHomeThanks)], Mine: true) { At = 1.1 }])
                { Person = Sara, Label = localizer[nameof(LandingStrings.AppHomeVersion), "2.4"] }
        ],

        // We watch over it once it's live: the visitor's project on bitfabric.co, and what their customers see
        "health" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeBitFabricChecksEveryPartOfYourApp)],
                [new FilmTitle("yourapp.com"), new FilmStep(Locations), .. HealthOf(emailDown: false),
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeNeverYourDataOrYourUsers)], Neutral) { At = 1.4 }], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeSeesTheMomentOneOfThemStopsAnswering)],
                [new FilmTitle("yourapp.com"), new FilmStep(Locations), .. HealthOf(emailDown: true)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndTellsYouWhatBrokeForYourUsersAnd)],
                [new FilmTitle("yourapp.com"), new FilmDone(localizer[nameof(LandingStrings.AppHomeEmailIsnTAnswering)], Bad, localizer[nameof(LandingStrings.AppHomeSince1002From3Regions)]),
                 new FilmBanner("bit Fabric", localizer[nameof(LandingStrings.AppHomeYourappComSignInWithAnEmailedCodeIs)]) { At = .6 }]) { Person = Emma }
        ],
        // The domain the app sends from, in its health check: DMARC goes missing, and the owner hears it before codes land in spam
        "email-delivery" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeBitFabricChecksYourEmailSSPFAndDMARC)],
                [new FilmTitle("yourapp.com"), new FilmStep("noreply@yourapp.com"), .. EmailDeliveryOf(dmarcMissing: false)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeSeesTheMomentOneGoesMissing)],
                [new FilmTitle("yourapp.com"), new FilmStep("noreply@yourapp.com"), .. EmailDeliveryOf(dmarcMissing: true)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndTellsYouBeforeYourCodesLandInSpam)],
                [new FilmTitle("yourapp.com"), new FilmDone(localizer[nameof(LandingStrings.AppHomeYourEmailsMayLandInSpam)], Bad, localizer[nameof(LandingStrings.AppHomeDMARCIsMissingOnYourappCom)]),
                 new FilmBanner("bit Fabric", localizer[nameof(LandingStrings.AppHomeYourappComSignInCodesMayLandInSpam)]) { At = .6 }]) { Person = Emma }
        ],
        // The app's other sites in its health check: the blog goes down, and the report says how
        "websites" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourLandingPageBlogAndDocsWatchedWith)],
                [new FilmTitle("yourapp.com"), new FilmStep(Locations), .. WebsitesOf(blogDown: false)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeYourBlogStopsAnswering)],
                [new FilmTitle("yourapp.com"), new FilmStep(Locations), .. WebsitesOf(blogDown: true)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndYouHearWhatWentWrong)],
                [new FilmTitle("yourapp.com"), new FilmDone(localizer[nameof(LandingStrings.AppHomeYourBlogIsnTAnswering)], Bad, localizer[nameof(LandingStrings.AppHomeSince1002From3Regions)]),
                 new FilmBanner("bit Fabric", localizer[nameof(LandingStrings.AppHomeBlogYourappComAnswers503ServiceUnavailable)]) { At = .6 }]) { Person = Emma }
        ],
        "security-scan" => ScanFilm(localizer[nameof(LandingStrings.AppHomeSecurity)], 45, 100,
            localizer[nameof(LandingStrings.AppHomeBitFabricLooksAtYourLiveAppTheWay)],
            [(BitIconName.PasswordField, localizer[nameof(LandingStrings.AppHomeTheDemoAdminSPasswordStillWorks)]), (BitIconName.Code, localizer[nameof(LandingStrings.AppHomeYourAPISDocsAreOpenToEveryone)]), (BitIconName.ShieldAlert, localizer[nameof(LandingStrings.AppHomeNoContentSecurityPolicy)])],
            localizer[nameof(LandingStrings.AppHomeFixTheSecurityFindings)]),
        "performance-scan" => ScanFilm(localizer[nameof(LandingStrings.AppHomePerformance)], 64, 98,
            localizer[nameof(LandingStrings.AppHomeBitFabricTimesYourLiveAppSPagesAfter)],
            [(BitIconName.Photo2, localizer[nameof(LandingStrings.AppHomeImagesAreBiggerThanTheyNeedToBe)]), (BitIconName.SpeedHigh, localizer[nameof(LandingStrings.AppHomePagesArenTCached)]), (BitIconName.Code, localizer[nameof(LandingStrings.AppHomeAScriptHoldsUpTheFirstPage)])],
            localizer[nameof(LandingStrings.AppHomeFixThePerformanceFindings)]),
        "seo-scan" => ScanFilm(localizer[nameof(LandingStrings.AppHomeSEO)], 82, 100,
            localizer[nameof(LandingStrings.AppHomeBitFabricReadsYourLiveAppTheWay)],
            [(BitIconName.Globe, localizer[nameof(LandingStrings.AppHomeGoogleSees3PagesEmpty)]), (BitIconName.Copy, localizer[nameof(LandingStrings.AppHomeTwoPagesShareOneTitle)]), (BitIconName.TextDocument, localizer[nameof(LandingStrings.AppHomeProductPagesHaveNoDescription)])],
            localizer[nameof(LandingStrings.AppHomeFixTheSEOFindings)]),
        "accessibility-scan" => ScanFilm(localizer[nameof(LandingStrings.Accessibility)], 76, 100,
            localizer[nameof(LandingStrings.AppHomeBitFabricChecksThatEveryoneCanUse)],
            [(BitIconName.Contrast, localizer[nameof(LandingStrings.AppHomeGreyPricesAreHardToRead)]), (BitIconName.ButtonControl, localizer[nameof(LandingStrings.AppHomeAButtonHasNoNameForScreenReaders)]), (BitIconName.Photo2, localizer[nameof(LandingStrings.AppHomeTwoImagesHaveNoDescription)])],
            localizer[nameof(LandingStrings.AppHomeFixTheAccessibilityFindings)]),
        // The status notice: the app tells its users about an incident even while its own server is down
        "status-notice" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourServerIsCompletelyDownYetYourApp)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders,
                 new FilmNote(localizer[nameof(LandingStrings.AppHomePlacingOrdersIsnTWorkingRightNow)], Bad) { At = .6 }]) { Person = Sara },
            new(localizer[nameof(LandingStrings.AppHomeAndEachUpdateYouPostOnYourStatusPage)],
                [new FilmTitle(localizer[nameof(LandingStrings.NewProjectSampleOrders)]), .. Orders,
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeUpdateOrdersShouldGoThroughAgain)], Neutral) { At = .6 }], Laptop) { Url = "yourapp.com", Person = Sara }
        ],
        "status-page" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourCustomersGetAStatusPageOnYourOwn)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourAppSStatus)]), new FilmNote(localizer[nameof(LandingStrings.AppHomeEverythingIsWorking)]), .. StatusOf(emailDown: false)], Browser) { Url = "status.yourapp.com", Person = Noah },
            new(localizer[nameof(LandingStrings.AppHomeThatSaysWhatIsBrokenInTheirWordsThe)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourAppSStatus)]), new FilmNote(localizer[nameof(LandingStrings.AppHomeSignInWithEmailIsnTWorkingSMSAnd)], Bad), .. StatusOf(emailDown: true)], Browser) { Url = "status.yourapp.com", Person = Noah },
            new(localizer[nameof(LandingStrings.AppHomeAndOnceItSBackHowReliableYouVeBeen)],
                [new FilmTitle(localizer[nameof(LandingStrings.AppHomeYourAppSStatus)]), new FilmNote(localizer[nameof(LandingStrings.AppHomeEverythingIsWorking)]),
                 new FilmStat("99.96%", localizer[nameof(LandingStrings.AppHomeWorkingTheLast90Days)]) { At = .4 },
                 new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeSignInWithEmail)], localizer[nameof(LandingStrings.AppHomeFixedAt1041After39Minutes)], "✓", EndTone: Good) { At = .9 }], Browser) { Url = "status.yourapp.com", Person = Noah }
        ],

        // Alerts where the team already talks: the app's email stops, Slack hears it, and Teams hears that it's over
        "alerts" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeYourAppSEmailStopsAnswering)],
                [new FilmTitle("yourapp.com"), new FilmStep(Locations), .. HealthOf(emailDown: true)], Browser) { Url = "bitfabric.co/yourapp", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeYourTeamHearsItInSlack)],
                [new FilmAppBar("# yourapp-alerts", Emma),
                 new FilmRow(BitIconName.Heart, "bit Fabric", localizer[nameof(LandingStrings.AppHomeYourappComSignInWithAnEmailedCodeIs)]) { At = .3 },
                 new FilmButton(localizer[nameof(LandingStrings.AppHomeIMOnIt)], Tap: 1.3, Outline: true) { At = .6 },
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeEmmaIsOnIt)]) { At = 1.6 }]) { Label = "Slack", Person = Emma },
            new(localizer[nameof(LandingStrings.AppHomeAndInTeamsWhenItSOver)],
                [new FilmAppBar("Ops", Lucas),
                 new FilmRow(BitIconName.Heart, "bit Fabric", localizer[nameof(LandingStrings.AppHomeEmailWorksAgainFixedAt1041After39)], End: "✓", EndTone: Good) { At = .3 },
                 new FilmNote(localizer[nameof(LandingStrings.AppHomeAPromptForYourAIIsReady)], Neutral) { At = .9 },
                 new FilmBubble(localizer[nameof(LandingStrings.AppHomeWhyWasEmailDownFrom1002To1041)], Mine: true) { At = 1.3 }], Laptop) { Label = "Microsoft Teams", Person = Lucas }
        ],

        // Agents and computers
        "agents" =>
        [
            new(localizer[nameof(LandingStrings.AppHomeUseGitHubCopilotClaudeOrGemini)], [new FilmChips(Agents, 0), .. GiftCards], Editor),
            new(localizer[nameof(LandingStrings.AppHomeOrAModelRunningOnYourOwnComputer)], [new FilmChips(Agents, Agents.Length - 1), .. GiftCards], Editor)
        ],

        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "This feature has no film.")
    };

    // The pieces several films share

    /// <summary>Where bit Fabric checks an app from by default: Germany, plus Eastern North America and Oceania.</summary>
    private string Locations => localizer[nameof(LandingStrings.AppHomeGermanyNorthAmericaOceania)];

    /// <summary>A project's parts as bit Fabric's monitoring sees them, with email down or not.</summary>
    private AppHomeFilmPart[] HealthOf(bool emailDown) =>
    [
        new FilmRow(BitIconName.Database, localizer[nameof(LandingStrings.AppHomeDatabase)], localizer[nameof(LandingStrings.AppHomeMs), 12], "✓", EndTone: Good),
        emailDown
            ? new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeEmail)], localizer[nameof(LandingStrings.AppHomeNotAnsweringSince1002)], "✕", New, Bad) { At = .5 }
            : new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeEmail)], localizer[nameof(LandingStrings.AppHomeMs), 40], "✓", EndTone: Good),
        new FilmRow(BitIconName.Message, "SMS", localizer[nameof(LandingStrings.AppHomeMs), 85], "✓", EndTone: Good)
    ];

    /// <summary>The records of the domain the app sends from, as its email delivery check reads them, with DMARC missing or not.</summary>
    private AppHomeFilmPart[] EmailDeliveryOf(bool dmarcMissing) =>
    [
        new FilmRow(BitIconName.Mail, "SPF", localizer[nameof(LandingStrings.AppHomeWhoMaySendEmailAsYourappCom)], "✓", EndTone: Good),
        dmarcMissing
            ? new FilmRow(BitIconName.Shield, "DMARC", localizer[nameof(LandingStrings.AppHomeMissingFromYourappComSDNS)], "✕", New, Bad) { At = .5 }
            : new FilmRow(BitIconName.Shield, "DMARC", localizer[nameof(LandingStrings.AppHomeWhatInboxesDoWithAFake)], "✓", EndTone: Good)
    ];

    /// <summary>The app's other sites, as its health check lists them: the landing page, a WordPress blog and the docs.</summary>
    private AppHomeFilmPart[] WebsitesOf(bool blogDown) =>
    [
        new FilmRow(BitIconName.Website, "www.yourapp.com", localizer[nameof(LandingStrings.AppHomeLandingPage)], "✓", EndTone: Good),
        blogDown
            ? new FilmRow(BitIconName.Blog, "blog.yourapp.com", "503 Service Unavailable", "✕", New, Bad) { At = .5 }
            : new FilmRow(BitIconName.Blog, "blog.yourapp.com", "WordPress", "✓", EndTone: Good),
        new FilmRow(BitIconName.Documentation, "docs.yourapp.com", localizer[nameof(LandingStrings.AppHomeDocs)], "✓", EndTone: Good)
    ];

    /// <summary>A status page's parts, in the words of the app's own users.</summary>
    private AppHomeFilmPart[] StatusOf(bool emailDown) =>
    [
        emailDown
            ? new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeSignInWithEmail)], localizer[nameof(LandingStrings.AppHomeSince1003)], localizer[nameof(LandingStrings.AppHomePartialOutage)], New, Bad) { At = .4 }
            : new FilmRow(BitIconName.Mail, localizer[nameof(LandingStrings.AppHomeSignInWithEmail)], End: localizer[nameof(LandingStrings.AppHomeWorking)], EndTone: Good),
        new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.NewProjectSampleOrders)], End: localizer[nameof(LandingStrings.AppHomeWorking)], EndTone: Good),
        new FilmRow(BitIconName.Ringer, localizer[nameof(LandingStrings.ThemeToggle)], End: localizer[nameof(LandingStrings.AppHomeWorking)], EndTone: Good)
    ];

    /// <summary>
    /// A scanner's film: the scan of the live app with its score and what to fix first, then the visitor's AI fixing it all
    /// from the prompt the report prepares, and the next scan's score.
    /// </summary>
    private AppHomeFilmScene[] ScanFilm(string score, int before, int after, string scans, (string Icon, string Text)[] findings, string ask) =>
    [
        new(scans,
            [new FilmScore(before, score), .. findings.Select((finding, i) => new FilmRow(finding.Icon, finding.Text, End: i == 0 ? localizer[nameof(LandingStrings.AppHomeUrgent)] : localizer[nameof(LandingStrings.AppHomeImportant)], EndTone: i == 0 ? Bad : Neutral) { At = .5 + i * .3 })],
            Browser) { Url = "bitfabric.co/yourapp" },
        new(localizer[nameof(LandingStrings.AppHomeEachFindingComesWithAFixYourAI)],
            [new FilmBubble(ask, Mine: true), .. findings.Select((finding, i) => new FilmRow(finding.Icon, finding.Text, End: "✓", EndTone: Good) { At = .6 + i * .4 }),
             new FilmRow(BitIconName.TestBeaker, localizer[nameof(LandingStrings.AppHomeBuildAndTests)], End: "✓", EndTone: Good) { At = .6 + findings.Length * .4 }], Editor),
        new(localizer[nameof(LandingStrings.AppHomeAndTheNextScanShowsIt)],
            [new FilmScore(after, score), .. findings.Select((finding, i) => new FilmRow(finding.Icon, finding.Text, End: localizer[nameof(LandingStrings.AppHomeFixed)], EndTone: Good) { At = .5 + i * .2 })],
            Browser) { Url = "bitfabric.co/yourapp" }
    ];

    private AppHomeFilmPart[] Orders =>
    [
        new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1042], localizer[nameof(LandingStrings.AppHomeEmma2Mugs)], "$48"),
        new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeOrder2), 1043], localizer[nameof(LandingStrings.AppHomeNoahATeapot)], "$35")
    ];

    private FilmGrid OrdersGrid => new(
        [localizer[nameof(LandingStrings.AppHomeOrder)], localizer[nameof(LandingStrings.AppHomeCustomer)], localizer[nameof(LandingStrings.AppHomeTotal)], localizer[nameof(LandingStrings.AppHomeStatus)]],
        [
            ["1044", "Sara", "$26", localizer[nameof(LandingStrings.AppHomeNew)]],
            ["1043", "Noah", "$35", localizer[nameof(LandingStrings.AppHomePaid)]],
            ["1042", "Emma", "$48", localizer[nameof(LandingStrings.AppHomeShipped)]]
        ],
        localizer[nameof(LandingStrings.AppHomeOf), 1, 3, 128],
        Sorted: 0);

    private AppHomeFilmPart[] Cart => [new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.AppHomeBlueMug)], "× 2", "$48")];

    private AppHomeFilmPart[] ShopHome =>
    [
        new FilmTitle(localizer[nameof(LandingStrings.AppHomeHandmadeMugsMadeToOrder)]),
        new FilmText(localizer[nameof(LandingStrings.AppHomeMadeByHandInSmallBatchesAndShippedIn)]),
        new FilmButton(localizer[nameof(LandingStrings.AppHomeShopNow)])
    ];

    private AppHomeFilmPart[] ProductPage =>
    [
        new FilmPicture(Photo),
        new FilmTitle(localizer[nameof(LandingStrings.AppHomeBlueMug)]),
        new FilmText(localizer[nameof(LandingStrings.AppHomeHandmade350Ml), "$24"])
    ];

    private AppHomeFilmPart[] UsersList(bool lucasGone) =>
    [
        new FilmTitle(localizer[nameof(LandingStrings.AppHomeUsers)]),
        new FilmRow(BitIconName.Contact, "Emma", localizer[nameof(LandingStrings.AppHomeAdmin)], localizer[nameof(LandingStrings.AppHomeYou)]) { Person = Emma },
        lucasGone
            ? new FilmRow(BitIconName.Contact, "Lucas", localizer[nameof(LandingStrings.CalendarResourceColumnHeader)], localizer[nameof(LandingStrings.AppHomeDeleted)], Used, Bad) { Person = Lucas }
            : new FilmRow(BitIconName.Contact, "Lucas", localizer[nameof(LandingStrings.CalendarResourceColumnHeader)], localizer[nameof(LandingStrings.AssistantDelete)], EndTone: Bad) { Person = Lucas, Tap = 1.4 },
        new FilmRow(BitIconName.Contact, "Noah", localizer[nameof(LandingStrings.CalendarResourceColumnHeader)], localizer[nameof(LandingStrings.AssistantDelete)], EndTone: Bad) { Person = Noah }
    ];

    private AppHomeFilmPart[] SaraTasks =>
    [
        new FilmRow(BitIconName.Task, localizer[nameof(LandingStrings.AppHomeShipTheSpringMenu)], End: localizer[nameof(LandingStrings.AssistantToday)]),
        new FilmRow(BitIconName.Task, localizer[nameof(LandingStrings.AppHomeCallTheRoaster)], End: localizer[nameof(LandingStrings.AppHomeFri)])
    ];

    private AppHomeFilmPart[] MemberMenu => [new FilmRow(BitIconName.Home, localizer[nameof(LandingStrings.AppHomeHome)]), new FilmRow(BitIconName.ShoppingCart, localizer[nameof(LandingStrings.NewProjectSampleOrders)])];

    private FilmBubble AskForMugs => new(localizer[nameof(LandingStrings.AppHomeOrderMeTwoBlueMugsOnYourappCom)], Mine: true);

    private FilmBubble HowToInstall => new(localizer[nameof(LandingStrings.AppHomeHowDoIInstallTheApp)], Mine: true);

    private FilmBubble ChargedTwice => new(localizer[nameof(LandingStrings.AppHomeIWasChargedTwiceForMyOrder)], Mine: true);

    private FilmBubble ChangeOrder => new(localizer[nameof(LandingStrings.AppHomeChangeTheMugInMyLastOrderToTheBlue)], Mine: true);

    private FilmBubble WhereSMyOrder => new(localizer[nameof(LandingStrings.AppHomeWhereSMyOrder)], Mine: true);

    private FilmBubble ClearAppData => new(localizer[nameof(LandingStrings.AppHomeClearTheAppSDataOnThisDevice)], Mine: true);

    /// <summary>The chat's confirm card for clearing the app's files, with its own texts, and its button tapped when <paramref name="tap"/> is given.</summary>
    private AppHomeFilmPart[] ClearAppDataCard(double at, double? tap) =>
    [
        new FilmRow(BitIconName.Warning, localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesTitle)],
            $"{localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesSignOut)]} · {localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesRestart)]}", Mark: at > 0 ? New : None) { At = at },
        new FilmButton(localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesApprove)], Tap: tap) { At = at },
        new FilmButton(localizer[nameof(LandingStrings.AiChatApprovalClearAppFilesDecline)], Outline: true) { At = at }
    ];

    private string[] CheckoutFlow => [localizer[nameof(LandingStrings.AppHomeProducts)], localizer[nameof(LandingStrings.AppHomeCart)], localizer[nameof(LandingStrings.AppHomeSignIn)], localizer[nameof(LandingStrings.NewProjectFilmCheckout)]];

    private FilmRow English => new(BitIconName.LocaleLanguage, "English", End: "100%", EndTone: Good);

    private string[] Agents => ["Copilot", "Codex", "Claude", "Gemini", "Antigravity", "Cursor", localizer[nameof(LandingStrings.AppHomeALocalModel)]];

    private string[] States => [localizer[nameof(LandingStrings.AppHomeReady)], localizer[nameof(LandingStrings.DataLoading)], localizer[nameof(LandingStrings.DataEmpty)], localizer[nameof(LandingStrings.AppHomeFailed)]];

    private static string[] EditorTools => [BitIconName.Crop, BitIconName.Rotate, BitIconName.Brush];

    private AppHomeFilmPart[] SignUpPage =>
    [
        new FilmTitle(localizer[nameof(LandingStrings.AppHomeCreateYourAccount)]),
        new FilmField("sara@example.com", localizer[nameof(LandingStrings.AppHomeEmail)]),
        new FilmButton(localizer[nameof(LandingStrings.AppHomeCreateMyAccount)])
    ];

    private FilmEvent[] CalendarEvents =>
    [
        new(6, localizer[nameof(LandingStrings.RoleDemo)]),
        new(9, localizer[nameof(LandingStrings.AppHomeCall)], Neutral),
        new(14, localizer[nameof(LandingStrings.AppHomeLaunch)], Good),
        new(17, localizer[nameof(LandingStrings.AppHomeLunch)], Neutral),
        new(22, localizer[nameof(LandingStrings.ReviewTab)]),
        new(27, localizer[nameof(LandingStrings.AppHomeTrip)], Neutral)
    ];

    /// <summary>The calendar with its launch dragged two days later, the same in the Workbench and in the app.</summary>
    private FilmCalendar DraggedCalendar => new(localizer[nameof(LandingStrings.AppHomeNovember)], CalendarEvents, Moving: 2, MovesTo: 16, MoveAt: 1.2);

    private AppHomeFilmPart[] MugPrice(string price) => [new FilmTitle(localizer[nameof(LandingStrings.AppHomeBlueMug)]), new FilmField(price, localizer[nameof(LandingStrings.AppHomePrice)])];

    private AppHomeFilmPart[] OrderHere =>
    [
        new FilmTitle(localizer[nameof(LandingStrings.AppHomeWelcome)]),
        new FilmText(localizer[nameof(LandingStrings.AppHomeOrderHereAndPickItUpAtTheCounter)]),
        new FilmButton(localizer[nameof(LandingStrings.AppHomeStartYourOrder)])
    ];

    private AppHomeFilmPart[] BrandPage(string name, string text) =>
    [
        new FilmTitle(name),
        new FilmText(text),
        new FilmButton(localizer[nameof(LandingStrings.AppHomeShopNow)])
    ];

    private AppHomeFilmPart[] GiftCards =>
    [
        new FilmBubble(localizer[nameof(LandingStrings.AppHomeAddAPageForGiftCards)], Mine: true) { At = .5 },
        new FilmBubble(localizer[nameof(LandingStrings.AppHomeOnItHereSThePlanFirst)]) { At = 1.3 }
    ];
}
