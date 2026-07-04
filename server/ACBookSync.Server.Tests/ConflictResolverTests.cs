using ACBookSync.Core.Entities;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;

namespace ACBookSync.Server.Tests;

public class ConflictResolverTests
{
    private readonly ConflictResolver _sut = new();

    [Fact]
    public void EvaluateMove_ClientConosceIlParentCorretto_NessunConflitto()
    {
        var toolbar = Guid.NewGuid();
        var other = Guid.NewGuid();

        var evaluation = _sut.EvaluateMove(actualCurrentParentGuid: toolbar, clientKnownParentGuid: toolbar, newParentGuid: other);

        Assert.False(evaluation.HasConflict);
        Assert.Equal(other, evaluation.WinningParentGuid);
    }

    [Fact]
    public void EvaluateMove_ParentAttualeDiversoDaQuelloAtteso_ConflittoRilevato()
    {
        var toolbar = Guid.NewGuid();
        var other = Guid.NewGuid();
        var mobile = Guid.NewGuid();

        // Il client credeva il nodo ancora sotto "toolbar", ma nel frattempo è già stato spostato in "other".
        var evaluation = _sut.EvaluateMove(actualCurrentParentGuid: other, clientKnownParentGuid: toolbar, newParentGuid: mobile);

        Assert.True(evaluation.HasConflict);
        Assert.Equal(other, evaluation.CompetingParentGuidA);
        Assert.Equal(mobile, evaluation.CompetingParentGuidB);
        Assert.Equal(mobile, evaluation.WinningParentGuid);
    }

    [Fact]
    public void IsUpdateOnDeletedNode_NodoTombstoned_RestituisceTrue()
    {
        var node = new BookmarkNode { IsDeleted = true };

        Assert.True(_sut.IsUpdateOnDeletedNode(node));
    }

    [Fact]
    public void IsUpdateOnDeletedNode_NodoVivo_RestituisceFalse()
    {
        var node = new BookmarkNode { IsDeleted = false };

        Assert.False(_sut.IsUpdateOnDeletedNode(node));
    }

    [Fact]
    public void ParentIsTombstoned_ParentNullo_RestituisceFalse()
    {
        Assert.False(_sut.ParentIsTombstoned(null));
    }

    [Fact]
    public void ParentIsTombstoned_ParentEliminato_RestituisceTrue()
    {
        var parent = new BookmarkNode { NodeType = NodeType.Folder, IsDeleted = true };

        Assert.True(_sut.ParentIsTombstoned(parent));
    }
}
