using ACBookSync.Core.Services;

namespace ACBookSync.Server.Tests;

public class FractionalIndexServiceTests
{
    [Fact]
    public void GetPositionForAppend_ListaVuota_RestituisceGapDiDefault()
    {
        var position = FractionalIndexService.GetPositionForAppend(null);

        Assert.Equal(FractionalIndexService.DefaultGap, position);
    }

    [Fact]
    public void GetPositionForAppend_ConMassimoEsistente_AggiungeGap()
    {
        var position = FractionalIndexService.GetPositionForAppend(100.0);

        Assert.Equal(100.0 + FractionalIndexService.DefaultGap, position);
    }

    [Fact]
    public void GetPositionBetween_DueValoriPresenti_RestituisceLaMedia()
    {
        var position = FractionalIndexService.GetPositionBetween(1.0, 2.0);

        Assert.Equal(1.5, position);
    }

    [Fact]
    public void GetPositionBetween_SoloAfter_SottraeIlGap()
    {
        var position = FractionalIndexService.GetPositionBetween(null, 100.0);

        Assert.Equal(100.0 - FractionalIndexService.DefaultGap, position);
    }

    [Fact]
    public void GetPositionBetween_SoloBefore_AggiungeIlGap()
    {
        var position = FractionalIndexService.GetPositionBetween(100.0, null);

        Assert.Equal(100.0 + FractionalIndexService.DefaultGap, position);
    }

    [Fact]
    public void NeedsRebalance_GapAmpio_RestituisceFalse()
    {
        Assert.False(FractionalIndexService.NeedsRebalance(1.0, 2.0));
    }

    [Fact]
    public void NeedsRebalance_GapTrascurabile_RestituisceTrue()
    {
        Assert.True(FractionalIndexService.NeedsRebalance(1.0, 1.0 + 1e-12));
    }

    [Fact]
    public void RebalanceSiblings_RiassegnaPosizioniEquidistanti()
    {
        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var g3 = Guid.NewGuid();

        var result = FractionalIndexService.RebalanceSiblings([g1, g2, g3]);

        Assert.Equal(FractionalIndexService.DefaultGap, result[g1]);
        Assert.Equal(FractionalIndexService.DefaultGap * 2, result[g2]);
        Assert.Equal(FractionalIndexService.DefaultGap * 3, result[g3]);
    }
}
