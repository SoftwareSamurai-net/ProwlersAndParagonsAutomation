using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ProwlersAndParagonsAutomation.Engine;
using ProwlersAndParagonsAutomation.Web.Pages;

namespace ProwlersAndParagons.Web.Tests;

/// <summary>
/// The "I am a GM" flag's seam across <c>Campaigns.razor</c> — see <see cref="Identity.IsGm"/>.
///
/// <para><b>A visibility seam, not a permission.</b> Every assertion here is about what the
/// browser draws for an account that has, or has not, ticked the box — never about what the
/// server will accept. The server's own scoping is unchanged and is exercised elsewhere
/// (<c>tests/worker/memberships.test.mjs</c> and friends); a non-GM account used directly
/// against <see cref="AccountCampaignStore"/> or <see cref="ApiMembershipStore"/> in this file
/// would prove nothing about this flag.</para>
///
/// <para><b><see cref="FakeApi.SignedInIsGm"/> defaults true</b>, which is why every other test
/// in this project that signs somebody in and expects to see a campaign they run keeps working
/// unmodified; the tests here are the ones with an opinion about the flag, so they set it
/// explicitly in both directions.</para>
/// </summary>
public sealed class CampaignGmGateTests
{
    /// <summary>
    /// A GM — the fixture's own default — sees the NPC designer link and can start naming a
    /// campaign, same as before this flag existed.
    /// </summary>
    [Fact]
    public void AGmSeesTheNpcLinkAndCanNameACampaign()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("u_gm", "The GM");

        var page = ctx.Render<Campaigns>();

        Assert.Contains("Design an NPC", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Name a campaign", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// An account that has not ticked "I am a GM" sees neither the NPC link nor the means to
    /// start a campaign — nudged toward the flag instead of toward a control it cannot use.
    /// </summary>
    [Fact]
    public void AnAccountThatIsNotAGmSeesNeitherTheNpcLinkNorNameACampaign()
    {
        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("u_player", "A Player");
        ctx.Api.SignedInIsGm = false;

        var page = ctx.Render<Campaigns>();

        Assert.DoesNotContain("Design an NPC", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Name a campaign", page.Markup, StringComparison.Ordinal);
        Assert.Contains("I am a GM", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// <b>The flag never hides a player's own membership.</b> Joined through the real route, the
    /// same discipline <c>JoinLinkTests</c> holds this page to, so this is a test about what a
    /// member sees rather than about whether a join still works.
    /// </summary>
    [Fact]
    public async Task AnAccountThatIsNotAGmStillSeesTheGamesItIsIn()
    {
        const string campaignId = "g_0000000000000000000000";
        const string playerCharacter = "c_0000000000000000000000";

        using var ctx = new RenderContext();
        ctx.Api.SignedIn = ("u_gm", "The GM");

        var code = ctx.Api.Campaign(campaignId, "Nightfall",
            StoredCampaign.Write(new Campaign(campaignId, "Nightfall", "standard", 8, false)));

        ctx.Api.SignedIn = ("u_player", "A Player");
        ctx.Api.SignedInIsGm = false;

        var joined = await ctx.Services.GetRequiredService<ApiMembershipStore>()
            .JoinAsync(code, playerCharacter, "Ninefold");

        Assert.NotNull(joined);

        var page = ctx.Render<Campaigns>();

        // "Games you are in" lists the row by the character's own label, not the campaign's —
        // see the panel's own note in Campaigns.razor on why it reads off the character.
        Assert.Contains("Games you are in", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Ninefold", page.Markup, StringComparison.Ordinal);

        // The seam only ever withholds the GM-side half.
        Assert.DoesNotContain("Design an NPC", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Name a campaign", page.Markup, StringComparison.Ordinal);
    }
}
