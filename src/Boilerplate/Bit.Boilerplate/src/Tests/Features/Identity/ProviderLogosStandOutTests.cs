namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The identity providers' logos on the sign-in page stay visible on their buttons, at rest and hovered, in light and
/// dark: a hovered button fills with the primary color, which is where a logo drawn in the page's text color vanished.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class ProviderLogosStandOutTests : AppPageTest
{
    // Every provider the app supports but Apple, which needs a real key.
    private const int providersCount = 6;

    // WCAG 2.2, SC 1.4.11: the parts of a graphic needed to understand it stand out from what is next to them at 3:1.
    private const double minimumContrast = 3;

    [TestMethod]
    public async Task ProviderLogos_Should_StandOutFromTheirButtons_InLightAndDark()
    {
        await using var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["Authentication:Google:ClientId"] = "not-a-real-client";
            configuration["Authentication:Google:ClientSecret"] = "not-a-real-secret";
            configuration["Authentication:GitHub:ClientId"] = "not-a-real-client";
            configuration["Authentication:GitHub:ClientSecret"] = "not-a-real-secret";
            configuration["Authentication:Twitter:ConsumerKey"] = "not-a-real-key";
            configuration["Authentication:Twitter:ConsumerSecret"] = "not-a-real-secret";
            configuration["Authentication:Facebook:AppId"] = "not-a-real-app";
            configuration["Authentication:Facebook:AppSecret"] = "not-a-real-secret";
            configuration["Authentication:AzureAD:TenantId"] = "00000000-0000-0000-0000-000000000000";
            configuration["Authentication:AzureAD:ClientId"] = "not-a-real-client";
            configuration["KEYCLOAK_HTTP"] = "http://keycloak.invalid/";
            configuration["Authentication:Keycloak:Realm"] = "dev";
        }).Start(TestContext.CancellationToken);

        List<string> problems = [];

        foreach (var colorScheme in (ColorScheme[])[ColorScheme.Light, ColorScheme.Dark])
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = colorScheme });
            await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Page.WaitForBlazorInteractive();

            var buttons = Page.Locator(".external-sign-in-button");
            await Expect(buttons).ToHaveCountAsync(providersCount);

            foreach (var button in await buttons.AllAsync())
            {
                problems.AddRange(await button.EvaluateAsync<string[]>(findFaintLogoScript, new { state = $"{colorScheme} at rest", minimumContrast }));

                await button.HoverAsync();

                problems.AddRange(await button.EvaluateAsync<string[]>(findFaintLogoScript, new { state = $"{colorScheme} hovered", minimumContrast }));
            }
        }

        Assert.IsEmpty(problems, $"In {AppDesignSystems.Current.Name}: {string.Join("; ", problems)}");
    }

    /// <summary>
    /// Once the button's transitions end, the contrast of each filled shape of its logo against what the button shows
    /// behind it: its own background over those of the elements it sits on.
    /// </summary>
    private const string findFaintLogoScript = """
        async (button, { state, minimumContrast }) => {
            await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
            await Promise.all(button.getAnimations({ subtree: true }).map(animation => animation.finished));

            const parse = value => {
                const numbers = value.match(/[\d.]+/g)?.map(Number) ?? [0, 0, 0, 0];
                return [numbers[0], numbers[1], numbers[2], numbers.length > 3 ? numbers[3] : 1];
            };
            const over = (top, bottom) => {
                const alpha = top[3] + bottom[3] * (1 - top[3]);
                return [0, 1, 2].map(i => (top[i] * top[3] + bottom[i] * bottom[3] * (1 - top[3])) / (alpha || 1)).concat(alpha);
            };
            const luminance = color => {
                const [r, g, b] = color.slice(0, 3).map(value => {
                    value /= 255;
                    return value <= 0.03928 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4);
                });
                return 0.2126 * r + 0.7152 * g + 0.0722 * b;
            };

            let behind = [0, 0, 0, 0];
            for (let element = button; element && behind[3] < 1; element = element.parentElement) {
                behind = over(behind, parse(getComputedStyle(element).backgroundColor));
            }
            behind = over(behind, [255, 255, 255, 1]);

            const problems = [];
            for (const shape of button.querySelectorAll('svg path')) {
                const fill = getComputedStyle(shape).fill;
                if (fill.startsWith('rgb') === false) continue;

                const [lighter, darker] = [luminance(over(parse(fill), behind)), luminance(behind)].sort((a, b) => b - a);
                const contrast = (lighter + 0.05) / (darker + 0.05);

                if (contrast < minimumContrast) {
                    problems.push(`${button.title}, ${state}: its logo (${fill}) on ${getComputedStyle(button).backgroundColor} is ${contrast.toFixed(2)}:1`);
                    break;
                }
            }
            return problems;
        }
        """;
}
