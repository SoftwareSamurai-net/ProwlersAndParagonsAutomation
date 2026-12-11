using Bunit;
using ProwlersAndParagonsAutomation.Web.Pages;

namespace ProwlersAndParagons.Web.Tests;

/// <summary>
/// The sign-in page, which is two pages depending on who is reading it.
///
/// <para><b>Written because a proof of this rendered the wrong half and looked fine.</b> The
/// signed-out form appeared under a heading saying "Signed in", because the harness had asked
/// who was here before it said — <see cref="Accounts"/> remembers the first answer, deliberately,
/// since every save and every load asks. Nothing on the page looked wrong.</para>
/// </summary>
public sealed class SignInPageTests
{
    [Fact]
    public void AVisitorWithNoAccountIsAskedForOneThingAndNoPassword()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<SignIn>();

        Assert.NotNull(page.Find("#signin-email"));

        // One field, and it is the address. A password box here would be the whole design gone.
        Assert.Empty(page.FindAll("input[type=password]"));
        Assert.Single(page.FindAll("input"));
    }

    [Fact]
    public void SomebodySignedInSeesTheirAccountRatherThanTheForm()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");

        var page = ctx.Render<SignIn>();

        Assert.Contains("player", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("#signin-email"));

        // And a way back out, which is the half of an account somebody on a shared machine needs.
        Assert.Contains("Sign out",
            page.FindAll("button").Select(b => b.TextContent.Trim()));
    }

    /// <summary>
    /// Asking for a link says the same thing whether or not the address has an account.
    ///
    /// <para>Anything else makes this page a way of asking whether somebody has an account here,
    /// one address at a time. The server answers 204 either way; what is asserted here is that
    /// the page does not undo that by saying something different.</para>
    /// </summary>
    [Fact]
    public void AskingForALinkSaysNothingAboutWhetherTheAddressHasAnAccount()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<SignIn>();
        page.Find("#signin-email").Input("stranger@example.test");
        page.Find("form").Submit();

        var said = page.Markup;

        // The positive control: a confirmation really was shown, so the three absences below
        // are absences from something rather than from a page that said nothing at all.
        Assert.Contains("Check your inbox", said, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("no account", said, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("not found", said, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("does not exist", said, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A site whose server is not there says so, rather than claiming a link is in flight.
    /// </summary>
    [Fact]
    public void AnUnreachableSiteIsNotReportedAsALinkSent()
    {
        using var ctx = new RenderContext();
        ctx.Api.Unreachable = true;

        var page = ctx.Render<SignIn>();
        page.Find("#signin-email").Input("player@example.test");
        page.Find("form").Submit();

        Assert.Contains("Could not reach", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("on its way", page.Markup, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Something that is not an address is refused before anything is sent.
    ///
    /// <para>The one refusal worth showing. Every other outcome is deliberately the same answer.</para>
    /// </summary>
    [Fact]
    public void SomethingThatIsNotAnAddressIsRefused()
    {
        using var ctx = new RenderContext();

        // The server decides what an address is, and that decision is tested against the server.
        // What is tested here is that the page passes its refusal on rather than swallowing it.
        ctx.Api.LinkRequestAnswer = System.Net.HttpStatusCode.BadRequest;

        var page = ctx.Render<SignIn>();
        page.Find("#signin-email").Input("not-an-address");
        page.Find("form").Submit();

        Assert.Contains("does not look like an email address", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>The box somebody signed in gets to change their name starts at what it is now.</summary>
    [Fact]
    public void TheNameBoxStartsAtTheAccountsCurrentName()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");

        var page = ctx.Render<SignIn>();

        Assert.Equal("player", page.Find("#display-name").GetAttribute("value"));
    }

    /// <summary>Saving a new name changes what the account is called, on this page and not just
    /// in the request that asked for it.</summary>
    [Fact]
    public void SavingANewNameChangesWhatTheAccountIsCalled()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");

        var page = ctx.Render<SignIn>();
        page.Find("#display-name").Input("Dorian");
        page.FindAll("button").Single(b => b.TextContent.Trim() == "Save name").Click();

        Assert.Equal("Dorian", ctx.Api.SignedIn?.DisplayName);
        Assert.Contains("Dorian", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A name the server refuses says so, rather than the page quietly acting as though nothing
    /// was asked. Read from <see cref="FakeApi.SignedIn"/> rather than only the markup, because a
    /// broken save that still shows the old name and no problem would satisfy a markup-only check.
    /// </summary>
    [Fact]
    public void ANameTheServerRefusesLeavesTheOldOneAndSaysSo()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");
        ctx.Api.RefuseDisplayNameChanges = true;

        var page = ctx.Render<SignIn>();
        page.Find("#display-name").Input("Dorian");
        page.FindAll("button").Single(b => b.TextContent.Trim() == "Save name").Click();

        Assert.Equal("player", ctx.Api.SignedIn?.DisplayName);
        Assert.Contains("could not be saved", page.Markup, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The "I am a GM" box starts unticked for a fresh account — the server's own default.
    /// </summary>
    [Fact]
    public void TheGmBoxStartsUntickedByDefault()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");

        // The fixture's own default is true — see the note on FakeApi.SignedInIsGm — because
        // most of this project's tests want GM tooling visible without an opinion on this flag.
        // This test is about the flag itself, so it states the real server's actual default for
        // a fresh account explicitly rather than inheriting the fixture's convenience default.
        ctx.Api.SignedInIsGm = false;

        var page = ctx.Render<SignIn>();

        Assert.False(page.Find("#is-gm").HasAttribute("checked"));
    }

    /// <summary>
    /// The box reflects an account that already has the flag on — the shape a backfilled GM's
    /// account is in the moment this page first renders for them.
    /// </summary>
    [Fact]
    public void TheGmBoxStartsTickedForAnAccountThatAlreadyHasTheFlagOn()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");
        ctx.Api.SignedInIsGm = true;

        var page = ctx.Render<SignIn>();

        Assert.True(page.Find("#is-gm").HasAttribute("checked"));
    }

    /// <summary>Ticking the box saves it, and the box's own state follows what was saved rather
    /// than what was clicked — the same discipline the name box is held to.</summary>
    [Fact]
    public void TickingTheGmBoxSavesIt()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");
        ctx.Api.SignedInIsGm = false;

        var page = ctx.Render<SignIn>();
        page.Find("#is-gm").Change(true);

        Assert.True(ctx.Api.SignedInIsGm);
        Assert.True(page.Find("#is-gm").HasAttribute("checked"));
    }

    /// <summary>Unticking it saves that too, not only the one-way trip to on.</summary>
    [Fact]
    public void UntickingTheGmBoxSavesIt()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");
        ctx.Api.SignedInIsGm = true;

        var page = ctx.Render<SignIn>();
        page.Find("#is-gm").Change(false);

        Assert.False(ctx.Api.SignedInIsGm);
        Assert.False(page.Find("#is-gm").HasAttribute("checked"));
    }

    /// <summary>
    /// A refusal says so and leaves the flag as it was — the same shape
    /// <see cref="ANameTheServerRefusesLeavesTheOldOneAndSaysSo"/> holds the name box to.
    /// </summary>
    [Fact]
    public void AGmFlagChangeTheServerRefusesLeavesItAsItWasAndSaysSo()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct-7", "player");
        ctx.Api.SignedInIsGm = false;
        ctx.Api.RefuseIsGmChanges = true;

        var page = ctx.Render<SignIn>();
        page.Find("#is-gm").Change(true);

        Assert.False(ctx.Api.SignedInIsGm);
        Assert.Contains("could not be saved", page.Markup, StringComparison.OrdinalIgnoreCase);
    }
}
