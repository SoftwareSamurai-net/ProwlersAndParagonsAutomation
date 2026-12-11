using Bunit;
using ProwlersAndParagonsAutomation.Web.Pages;

namespace ProwlersAndParagons.Web.Tests;

/// <summary>
/// The GM's own NPC page at <c>/campaign/npc</c> — rendered, not just read as source, for the
/// same reason every other page in this project is: a request wired wrong, a result field
/// mislabelled, or a save that silently does nothing are all invisible to a test that greps a
/// <c>.razor</c> file.
///
/// <para><b>Designed client-side through the same <c>NpcDesigner</c> the headless npc command
/// and <c>design_npc</c> wrap</b> — <see cref="RenderContext"/> wires the real
/// <c>data/rules/*.json</c>, so a request that designs here against invented data and wrongly
/// against the rulebook would have been tested for nothing.</para>
///
/// <para><b>Designing and reading a result needs no account, by design</b> — a signed-out visitor
/// can still design and read a result. Only "keep it" is gated, and it now takes the account's
/// own "I am a GM" flag as well as being signed in; see <see cref="FakeApi.SignedInIsGm"/> and
/// the note at the top of <c>DesignNpc.razor</c> for why the rest of the page stays open to
/// everyone while the nav link to it in <c>Campaigns.razor</c> is itself gated on the flag.</para>
/// </summary>
public sealed class DesignNpcTests
{
    private const string Foe = "foe";
    private const string Tier = "standard";

    [Fact]
    public void RendersAFormWithFoeAsTheDefaultKind()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();

        Assert.Equal(Foe, page.Find("#npc-kind").GetAttribute("value"));
        Assert.NotNull(page.Find("#npc-name"));
        Assert.Contains("Design it", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void ASignedOutVisitorSeesNoSaveControlButCanStillDesign()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        Fill(page, name: "Test Foe", powers: "blast", talents: "charm");
        page.Find("button.primary").Click();

        Assert.Contains("Test Foe", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Save to my characters", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Sign in", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void DesigningAFoeShowsEdgeHealthAndTheWholeBudgetSpent()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        Fill(page, name: "Mindbender", powers: "blast", talents: "charm");
        page.Find("button.primary").Click();

        Assert.Contains("Mindbender", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Edge", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Health", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Hero Points", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void DesigningAnExtraShowsAStatBlockWithNoBudgetOrHeroPoints()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        page.Find("#npc-kind").Change("extra");
        page.Find("#npc-name").Input("A Civilian");
        page.Find("button.primary").Click();

        Assert.Contains("Civilian", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Hero Points", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Edge", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Gear", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void DesigningAMookShowsItsMinionNote()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        page.Find("#npc-kind").Change("mook");
        page.Find("#npc-threat").Change("6");
        page.Find("#npc-specialty").Input("blast");
        page.Find("button.primary").Click();

        Assert.Contains("As a Minion", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void WeakAbilitiesOnAMookAreHalvedRoundedUp()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        page.Find("#npc-kind").Change("mook");
        page.Find("#npc-threat").Change("6");
        page.Find("#npc-weak").Input("intellect");
        page.Find("button.primary").Click();

        // Threat 6, weak Intellect: half of 6 rounded up is 3.
        Assert.Contains("Intellect 3d", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void PastingGarbageJsonShowsAProblemRatherThanCrashing()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        ByText(page, "Paste JSON instead").Click();
        page.Find("#npc-json").Input("not json at all {{{");
        page.Find("button.primary").Click();

        Assert.Contains("not a request", page.Markup, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AMookRequestWithNoThreatIsRefusedRatherThanCrashing()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        page.Find("#npc-kind").Change("mook");
        page.Find("#npc-threat").Change("");
        page.Find("button.primary").Click();

        // NpcDesigner.DesignStatBlock throws ArgumentException for a missing Threat rank (Ch.8
        // p.111); the page catches it into _problem and shows it, rather than crashing the render.
        Assert.Contains("needs 'threat'", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASignedInGmCanSaveADesignedFoeToTheirOwnCharacters()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct_gm", "The GM");

        var page = ctx.Render<DesignNpc>();
        await page.WaitForAssertionAsync(() => Assert.DoesNotContain("Looking", page.Markup));

        Fill(page, name: "Saveable Foe", powers: "blast", talents: "charm");
        page.Find("button.primary").Click();

        Assert.Contains("Save to my characters", page.Markup, StringComparison.Ordinal);

        ByText(page, "Save to my characters").Click();

        await page.WaitForAssertionAsync(
            () => Assert.Contains("Kept, under your own characters.", page.Markup, StringComparison.Ordinal));
    }

    /// <summary>
    /// Designing and reading still work for an account that is signed in but has not ticked
    /// "I am a GM" — only the control that would keep the result is withheld, with a nudge rather
    /// than silence, same as a signed-out visitor is nudged toward an account instead.
    /// </summary>
    [Fact]
    public async Task ASignedInAccountThatIsNotAGmCanDesignButNotKeep()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("acct_player", "A Player");
        ctx.Api.SignedInIsGm = false;

        var page = ctx.Render<DesignNpc>();
        await page.WaitForAssertionAsync(() => Assert.DoesNotContain("Looking", page.Markup));

        Fill(page, name: "Unkeepable Foe", powers: "blast", talents: "charm");
        page.Find("button.primary").Click();

        Assert.Contains("Unkeepable Foe", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Save to my characters", page.Markup, StringComparison.Ordinal);
        Assert.Contains("I am a GM", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void RerollChangesTheSeedShownInTheField()
    {
        using var ctx = new RenderContext();

        var page = ctx.Render<DesignNpc>();
        var before = page.Find("#npc-seed").GetAttribute("value");

        ByText(page, "Reroll").Click();

        var after = page.Find("#npc-seed").GetAttribute("value");
        Assert.NotEqual(before, after);
    }

    private static void Fill(IRenderedComponent<DesignNpc> page, string name, string powers, string talents)
    {
        page.Find("#npc-name").Input(name);
        page.Find("#npc-tier").Change(Tier);
        page.Find("#npc-powers").Input(powers);
        page.Find("#npc-talents").Input(talents);
    }

    private static AngleSharp.Dom.IElement ByText(IRenderedComponent<DesignNpc> page, string text) =>
        page.FindAll("button").First(b => b.TextContent.Trim() == text);
}
