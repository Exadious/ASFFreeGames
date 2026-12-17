using System;
using System.Threading;
using System.Threading.Tasks;
using Maxisoft.ASF.FreeGames.Strategies;
using static ASFFreeGames.Commands.FreeGamesCommand;
using Xunit;

namespace Maxisoft.ASF.Tests;

public class FreeEditionTests {
    [Fact]
    public void IncludesBase() {
        var plan = SelectPlan(222621, 24010, new(1998885, [24010,222621], default), null);
        Assert.NotNull(plan);
        Assert.Null(plan.Starter);
    }

    [Fact]
    public void StarterThenDlc() {
        Edition dlc = new(1946142, [4680240], default);
        Edition starter = new(1768268, [4678800], default);
        Assert.Equal(starter, SelectPlan(4680240, 4678800, dlc, starter)?.Starter);
        Assert.Null(SelectPlan(4680240, 4678800, dlc, null));
        Assert.Null(SelectPlan(4680240, 4678800, dlc, starter with { Apps = [42] }));
        Assert.Null(SelectPlan(4680240, 4678800, dlc with { Apps = [4680240,4678800,42] }, starter));
        Assert.Null(SelectPlan(4680240, 4678800, dlc with { Apps = [42] }, starter));
    }

    [Theory]
    [InlineData(222621u,1998885u)]
    [InlineData(4680240u,1946142u)]
    [InlineData(4678800u,1768268u)]
    public async Task StoreMapping(uint app, uint sub) {
        if (Environment.GetEnvironmentVariable("ASF_EDITION_LIVE") != "1") return;
        Assert.Equal(sub, await SteamStore.FindFreeSub(app, CancellationToken.None));
    }
}
